using System;
using System.Collections.Generic;
using Sandbox.Definitions;
using Sandbox.Game.Entities;
using Sandbox.ModAPI;
using VRage.Game.Entity;
using VRage.Game.ModAPI;
using VRage.Game.ObjectBuilders.Components;
using VRage.ModAPI;
using VRage.Utils;
using VRageMath;

namespace UpgradableShipTools
{
    /// <summary>
    /// Welder and grinder. Their speed and reach are fixed in the game, so the server adds work of its own while the
    /// tool is on: extra welding/grinding on blocks inside the normal reach (Speed) and full work on blocks between
    /// the normal and the upgraded reach (Yield = range). Same cadence and per-block share as vanilla.
    /// </summary>
    public abstract class ShipToolLogic : ToolLogic
    {
        protected IMyShipToolBase Tool;
        protected MyShipToolDefinition Definition;
        Vector3 sensorCenter;    // grid space
        bool sensorFound;
        int tick;

        readonly List<MyEntity> entities = new List<MyEntity>();
        readonly List<IMySlimBlock> targets = new List<IMySlimBlock>();
        readonly Dictionary<string, IMyModelDummy> dummies = new Dictionary<string, IMyModelDummy>();

        protected float RangeBonus { get { return Rules.RangePerStep * Yield; } }
        protected float SpeedBonus { get { return Rules.SpeedPerStep * Speed; } }

        protected abstract MySafeZoneAction ZoneAction { get; }
        protected abstract float WorldSpeed { get; }
        protected abstract bool CanWorkOn(IMyCubeGrid grid);
        protected abstract bool Wants(IMySlimBlock block);
        protected abstract void Work(IMySlimBlock block, float amount, bool insideNormalReach);

        protected override void OnReady()
        {
            Tool = (IMyShipToolBase)Block;
            Definition = MyDefinitionManager.Static.GetCubeBlockDefinition(Block.BlockDefinition) as MyShipToolDefinition;
        }

        protected override void ApplyEffects() { }

        protected override bool NeedsServerWork()
        {
            return Definition != null && (Speed > 0f || Yield > 0f);
        }

        protected override string YieldText()
        {
            return "Range: +" + Pct(RangeBonus);
        }

        public override void UpdateAfterSimulation10()
        {
            // Vanilla tools act every 250 ms or more, which is every second 10-frame update.
            if (++tick < 2) return;
            tick = 0;
            if (!Tool.IsActivated || !Tool.IsFunctional || !Powered) return;
            try
            {
                Activate();
            }
            catch (Exception e)
            {
                MyLog.Default.WriteLine("UpgradableShipTools: " + GetType().Name + " failed: " + e);
            }
        }

        /// <summary>The vanilla sensor sphere centre: the model's detector_shiptool dummy, pushed forward by SensorOffset.</summary>
        bool FindSensor()
        {
            if (sensorFound) return true;
            if (Block.Model == null) return false;
            dummies.Clear();
            Block.Model.GetDummies(dummies);
            foreach (var pair in dummies)
            {
                if (!pair.Key.ToLowerInvariant().Contains("detector_shiptool")) continue;
                Matrix m = pair.Value.Matrix * Block.LocalMatrix;
                sensorCenter = m.Translation + m.Forward * Definition.SensorOffset;
                sensorFound = true;
                break;
            }
            dummies.Clear();
            return sensorFound;
        }

        /// <summary>Whether the sphere touches the block's own box in its grid (the world AABB of a turned grid is too big).</summary>
        static bool Touches(BoundingSphereD sphere, IMySlimBlock block)
        {
            IMyCubeGrid grid = block.CubeGrid;
            Vector3D local = Vector3D.Transform(sphere.Center, grid.WorldMatrixNormalizedInv);
            double half = grid.GridSize / 2;
            var box = new BoundingBoxD(new Vector3D(block.Min) * grid.GridSize - new Vector3D(half), new Vector3D(block.Max) * grid.GridSize + new Vector3D(half));
            return box.Contains(new BoundingSphereD(local, sphere.Radius)) != ContainmentType.Disjoint;
        }

        void Activate()
        {
            if (!FindSensor()) return;
            Vector3D center = Vector3D.Transform(sensorCenter, Block.CubeGrid.WorldMatrix);
            var normal = new BoundingSphereD(center, Definition.SensorRadius);
            var reach = new BoundingSphereD(center, Definition.SensorRadius * (1f + RangeBonus));

            if (!MySessionComponentSafeZones.IsActionAllowed(reach.GetBoundingBox(), ZoneAction, Block.OwnerId))
                return;

            entities.Clear();
            targets.Clear();
            MyGamePruningStructure.GetAllTopMostEntitiesInSphere(ref reach, entities);
            foreach (MyEntity entity in entities)
            {
                var grid = entity as IMyCubeGrid;
                if (grid == null || grid.Physics == null || !grid.Physics.Enabled || !CanWorkOn(grid)) continue;
                foreach (IMySlimBlock block in grid.GetBlocksInsideSphere(ref reach))
                    if (block != Block.SlimBlock && Wants(block))
                        targets.Add(block);
            }
            entities.Clear();
            if (targets.Count == 0) return;

            // Vanilla: amount per activation = world multiplier * 4 * 0.25 / min(4, targets).
            float share = WorldSpeed / Math.Min(4, targets.Count);
            foreach (IMySlimBlock block in targets)
            {
                bool inside = RangeBonus <= 0f || Touches(normal, block);
                float factor = inside ? SpeedBonus : 1f + SpeedBonus;
                if (factor > 0f)
                    Work(block, share * factor, inside);
            }
            targets.Clear();
        }
    }
}
