using System;
using System.Collections.Generic;
using Sandbox.Common.ObjectBuilders;
using Sandbox.Definitions;
using Sandbox.Game.Entities;
using Sandbox.ModAPI;
using VRage;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.ModAPI;
using VRage.Game.ObjectBuilders.Components;
using VRage.ModAPI;
using VRage.ObjectBuilders;
using VRage.Utils;
using VRage.Voxels;
using VRageMath;

namespace UpgradableShipTools
{
    /// <summary>
    /// Yield: the drill's own harvest multiplier (vanilla API). Speed: the drill cuts once every 90 frames and a mod
    /// can't change that, so the server makes extra cuts of the same sphere, with the same ore per voxel as vanilla.
    /// An extra cut only removes rock that is still there, so it helps when the ship pushes forward, not when it sits still.
    /// </summary>
    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_Drill), false, "UST_LargeDrill")]
    public class DrillLogic : ToolLogic
    {
        const int VanillaCutFrames = 90;
        // Vanilla's ship mining system scales removed content by this before turning it into ore (MyFakes.ENABLE_REMOVED_VOXEL_CONTENT_HACK).
        const float RemovedContentScale = 4.62f;

        IMyShipDrill drill;
        MyShipDrillDefinition definition;
        float pending;

        readonly MyStorageData storageData = new MyStorageData();
        readonly Dictionary<byte, int> removed = new Dictionary<byte, int>();

        protected override void OnReady()
        {
            drill = (IMyShipDrill)Block;
            definition = MyDefinitionManager.Static.GetCubeBlockDefinition(Block.BlockDefinition) as MyShipDrillDefinition;
        }

        protected override void ApplyPower(float multiplier)
        {
            drill.PowerConsumptionMultiplier = multiplier;
        }

        protected override void ApplyEffects()
        {
            drill.DrillHarvestMultiplier = 1f + Rules.DrillYieldPerStep * Yield;
        }

        protected override bool NeedsServerWork()
        {
            return Speed > 0f && definition != null;
        }

        protected override string YieldText()
        {
            return "Yield: +" + Pct(Rules.DrillYieldPerStep * Yield) + " ore";
        }

        public override void UpdateAfterSimulation10()
        {
            if (!(drill.Enabled || drill.IsActivated) || !drill.IsFunctional || !Powered)
            {
                pending = 0f;
                return;
            }
            pending += Rules.SpeedPerStep * Speed * 10f / VanillaCutFrames;
            if (pending < 1f) return;
            pending -= 1f;
            try
            {
                ExtraCut();
            }
            catch (Exception e)
            {
                MyLog.Default.WriteLine("UpgradableShipTools: drill extra cut failed: " + e);
            }
        }

        void ExtraCut()
        {
            if (!MyAPIGateway.Session.SessionSettings.EnableVoxelDestruction) return;

            bool clearing = drill.TerrainClearingMode;
            MatrixD local = drill.LocalMatrix;
            Vector3D center = Vector3D.Transform(local.Translation + local.Forward * definition.CutOutOffset, drill.CubeGrid.WorldMatrix);
            float radius = definition.CutOutRadius * (clearing ? definition.DiscardingMultiplier : 1f);
            var sphere = new BoundingSphereD(center, radius);

            if (!MySessionComponentSafeZones.IsActionAllowed(sphere.GetBoundingBox(), MySafeZoneAction.Drilling, drill.OwnerId))
                return;

            var found = MyAPIGateway.Session.VoxelMaps.GetOverlappingWithSphere(ref sphere) as MyVoxelBase;
            if (found == null) return;
            MyVoxelBase root = found.RootVoxel ?? found;
            if (root.GetOrePriority() == -1) return;
            IMyVoxelBase voxel = root;
            if (voxel.Storage == null) return;

            // Sphere in storage coordinates, the way the vanilla mining system computes it.
            Vector3D c = Vector3D.Transform(center, voxel.WorldMatrixNormalizedInv) + root.SizeInMetresHalf + root.StorageMin;
            Vector3I size = voxel.Storage.Size;
            Vector3I min = Vector3I.Max(Vector3I.Floor(c - radius) - 1, Vector3I.Zero);
            Vector3I max = Vector3I.Min(Vector3I.Ceiling(c + radius) + 1, size - 1);
            if (min.X > max.X || min.Y > max.Y || min.Z > max.Z) return;

            storageData.Resize(min, max);
            voxel.Storage.ReadRange(storageData, MyStorageDataTypeFlags.ContentAndMaterial, 0, min, max);

            removed.Clear();
            int total = 0;
            Vector3I p;
            for (p.Z = min.Z; p.Z <= max.Z; p.Z++)
                for (p.Y = min.Y; p.Y <= max.Y; p.Y++)
                    for (p.X = min.X; p.X <= max.X; p.X++)
                    {
                        Vector3I rel = p - min;
                        byte content = storageData.Content(ref rel);
                        if (content == 0) continue;
                        float signed = (float)(new Vector3D(p.X, p.Y, p.Z) - c).Length() - radius;
                        if (signed >= 1f) continue;
                        byte after = signed <= -1f ? (byte)0 : (byte)((signed + 1f) * 127.5f);
                        if (after >= content) continue;
                        byte material = storageData.Material(ref rel);
                        int amount;
                        removed.TryGetValue(material, out amount);
                        removed[material] = amount + content - after;
                        total += content - after;
                    }
            if (total == 0) return; // nothing left in front of the drill: no cut, no network traffic

            if (!clearing && !CollectOre())
                return; // inventory full: don't cut what we can't keep

            IMyVoxelShapeSphere shape = MyAPIGateway.Session.VoxelMaps.GetSphereVoxelHand();
            shape.Center = center;
            shape.Radius = radius;
            MyAPIGateway.Session.VoxelMaps.CutOutShape(voxel, shape);
        }

        bool CollectOre()
        {
            IMyInventory inventory = drill.GetInventory(0);
            if (inventory == null) return false;
            float ratio = MathHelper.Clamp(0.009f * drill.DrillHarvestMultiplier * MyAPIGateway.Session.SessionSettings.HarvestRatioMultiplier, 0f, 1f);

            var items = new List<MyObjectBuilder_Ore>();
            var amounts = new List<MyFixedPoint>();
            float volume = 0f;
            foreach (var entry in removed)
            {
                MyVoxelMaterialDefinition material = MyDefinitionManager.Static.GetVoxelMaterialDefinition(entry.Key);
                if (material == null || string.IsNullOrEmpty(material.MinedOre)) continue;
                var ore = MyObjectBuilderSerializer.CreateNewObject<MyObjectBuilder_Ore>(material.MinedOre);
                ore.MaterialTypeName = material.Id.SubtypeId;
                MyPhysicalItemDefinition item = MyDefinitionManager.Static.GetPhysicalItemDefinition(ore.GetId());
                if (item == null || item.Volume <= 0f) continue;
                float oreVolume = entry.Value * RemovedContentScale / 255f * ratio * material.MinedOreRatio;
                items.Add(ore);
                amounts.Add((MyFixedPoint)(oreVolume / item.Volume));
                volume += oreVolume;
            }
            if ((float)(inventory.MaxVolume - inventory.CurrentVolume) < volume) return false;
            for (int i = 0; i < items.Count; i++)
                if (amounts[i] > 0)
                    inventory.AddItems(amounts[i], items[i]);
            return true;
        }
    }
}
