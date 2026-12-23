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

namespace UpgradableShipTools
{
    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_ShipWelder), false, "UST_LargeWelder")]
    public class WelderLogic : ShipToolLogic
    {
        // Vanilla MyShipWelder: WELDER_MAX_REPAIR_BONE_MOVEMENT_SPEED * 250 ms.
        const float MaxBoneMovement = 0.6f * 250f * 0.001f;
        readonly Dictionary<string, int> missing = new Dictionary<string, int>();

        protected override MySafeZoneAction ZoneAction { get { return MySafeZoneAction.Welding; } }
        protected override float WorldSpeed { get { return MyAPIGateway.Session.WelderSpeedMultiplier; } }

        protected override bool CanWorkOn(IMyCubeGrid grid)
        {
            return true; // vanilla welders also weld their own grid
        }

        protected override bool Wants(IMySlimBlock block)
        {
            return !block.IsFullIntegrity || block.HasDeformation;
        }

        protected override void Work(IMySlimBlock block, float amount, bool insideNormalReach)
        {
            IMyInventory inventory = Tool.GetInventory(0);
            if (inventory == null) return;

            // Vanilla only pulls parts for blocks in its own reach.
            if (!insideNormalReach && Tool.UseConveyorSystem)
                PullMissing(block, inventory);

            // Never be the weld that turns a block on: that step checks the owner's block and PCU limits, which a
            // mod can't do, so it stays with the vanilla welder (normal reach). We stop just short of it.
            var definition = block.BlockDefinition as MyCubeBlockDefinition;
            if (definition != null && definition.IntegrityPointsPerSec > 0f)
            {
                float critical = block.MaxIntegrity * definition.CriticalIntegrityRatio;
                if (block.Integrity <= critical && block.Integrity + amount * definition.IntegrityPointsPerSec > critical)
                    amount = (critical - block.Integrity) / definition.IntegrityPointsPerSec * 0.99f;
            }

            block.MoveItemsToConstructionStockpile(inventory);
            if (amount > 0f)
                block.IncreaseMountLevel(amount, Block.OwnerId, inventory, MaxBoneMovement, false, MyOwnershipShareModeEnum.Faction);
        }

        void PullMissing(IMySlimBlock block, IMyInventory inventory)
        {
            missing.Clear();
            block.GetMissingComponents(missing);
            foreach (var entry in missing)
            {
                var id = new MyDefinitionId(typeof(MyObjectBuilder_Component), entry.Key);
                MyFixedPoint short_ = entry.Value - inventory.GetItemAmount(id);
                if (short_ > 0)
                    Block.CubeGrid.ConveyorSystem.PullItem(id, short_, Block, inventory, false);
            }
            missing.Clear();
        }
    }

    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_ShipGrinder), false, "UST_LargeGrinder")]
    public class GrinderLogic : ShipToolLogic
    {
        protected override MySafeZoneAction ZoneAction { get { return MySafeZoneAction.Grinding; } }
        protected override float WorldSpeed { get { return MyAPIGateway.Session.GrinderSpeedMultiplier; } }

        protected override bool CanWorkOn(IMyCubeGrid grid)
        {
            if (grid == Block.CubeGrid) return false; // vanilla grinders skip their own grid
            var cubeGrid = grid as MyCubeGrid;
            return cubeGrid != null && !cubeGrid.Immune && cubeGrid.Editable;
        }

        protected override bool Wants(IMySlimBlock block)
        {
            return true;
        }

        protected override void Work(IMySlimBlock block, float amount, bool insideNormalReach)
        {
            IMyInventory inventory = Tool.GetInventory(0);
            if (inventory == null) return;

            // Same damage events as vanilla grinding, so protection mods and server plugins still get their say.
            var info = new MyDamageInformation(false, amount, MyDamageType.Grind, Block.EntityId);
            MyAPIGateway.Session.DamageSystem.RaiseBeforeDamageApplied(block, ref info);
            if (info.Amount <= 0f) return;

            block.DecreaseMountLevel(info.Amount, inventory, false);
            block.MoveItemsFromConstructionStockpile(inventory);
            MyAPIGateway.Session.DamageSystem.RaiseAfterDamageApplied(block, info);

            if (!block.ComponentStack.IsFullyDismounted) return;
            IMyCubeBlock fat = block.FatBlock;
            if (fat != null && fat.HasInventory)
                for (int i = 0; i < fat.InventoryCount; i++)
                {
                    IMyInventory source = fat.GetInventory(i);
                    for (int item = source.ItemCount - 1; item >= 0; item--)
                        source.TransferItemTo(inventory, item, null, true, null, false);
                }
            block.SpawnConstructionStockpile();
            block.CubeGrid.RazeBlock(block.Min);
        }
    }
}
