using System;
using System.Collections.Generic;
using Sandbox.Common.ObjectBuilders;
using Sandbox.Definitions;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.ModAPI;
using VRage.Game.ObjectBuilders.Definitions;
using VRage.ModAPI;
using VRage.ObjectBuilders;

namespace EconomyMod
{
    // One price table for everything the mod pays out (contracts and Job Board exports).
    // Base price = [Prices] override, else the game's minimal price. What a job pays per item is capped
    // below the cheapest store selling that item, so buying it and handing it in always loses money.
    public partial class EconomySession
    {
        internal readonly HashSet<IMyTerminalBlock> Stores = new HashSet<IMyTerminalBlock>();
        readonly Dictionary<MyDefinitionId, long> cheapestOffer = new Dictionary<MyDefinitionId, long>();
        readonly List<IMyStoreItem> storeItems = new List<IMyStoreItem>();

        internal void RegisterStore(IMyTerminalBlock block) { if (MyAPIGateway.Session.IsServer) Stores.Add(block); }
        internal void UnregisterStore(IMyTerminalBlock block) { Stores.Remove(block); }

        internal long Price(MyDefinitionId id)
        {
            long price;
            if (Config.Prices.TryGetValue(id, out price)) return price;
            return MinimalPrice(id, 0);
        }

        // The game's own minimal price. Only ores and a few items have one in their definition; the rest are
        // worked out from their blueprints, the same way the game's economy does it (that part isn't open to
        // mods, and with the economy off nothing fills it in).
        readonly Dictionary<MyDefinitionId, long> minimalPrices = new Dictionary<MyDefinitionId, long>();

        long MinimalPrice(MyDefinitionId id, int depth)
        {
            long cached;
            if (minimalPrices.TryGetValue(id, out cached)) return cached;
            long price = 0;
            var def = EconomyConfig.ItemDef(id);
            if (def != null && def.MinimalPricePerUnit != -1) price = Math.Max(0, def.MinimalPricePerUnit);
            else if (def != null && depth < 8)
            {
                MyBlueprintDefinitionBase bp;
                if (MyDefinitionManager.Static.TryGetBlueprintDefinitionByResultId(id, out bp) && bp != null)
                {
                    var session = MyAPIGateway.Session;
                    float efficiency = def.IsIngot ? 1f : Math.Max(0.01f, session.AssemblerEfficiencyMultiplier);
                    double inputs = 0;
                    foreach (var item in bp.Prerequisites)
                        inputs += (long)(MinimalPrice(item.Id, depth + 1) * ((float)item.Amount / efficiency));
                    float speed = def.IsIngot ? session.RefinerySpeedMultiplier : session.AssemblerSpeedMultiplier;
                    foreach (var result in bp.Results)
                    {
                        if (result.Id != id || (float)result.Amount == 0f) continue;
                        double time = def.IsIngot ? 1 : 1 + Math.Log(bp.BaseProductionTimeInSeconds + 1) / Math.Max(0.01f, speed);
                        price = (long)(inputs / (float)result.Amount * time);
                        break;
                    }
                }
            }
            minimalPrices[id] = price;
            return price;
        }

        // Credits per item a job may pay: base price x multiplier, capped by the store price.
        internal double UnitPay(MyDefinitionId id, double multiplier)
        {
            double pay = Price(id) * multiplier;
            long offer;
            if (Config.StoreCapPercent > 0 && cheapestOffer.TryGetValue(id, out offer))
                pay = Math.Min(pay, offer * Config.StoreCapPercent / 100.0);
            return pay;
        }

        // Called before each check and export: reads what stores sell right now. Only offers count
        // (items a player can buy); a few stores x their items, no world search.
        void ReadStorePrices()
        {
            cheapestOffer.Clear();
            foreach (var block in Stores)
            {
                var store = block as IMyStoreBlock;
                if (store == null || block.Closed) continue;
                storeItems.Clear();
                store.GetStoreItems(storeItems);
                foreach (var item in storeItems) AddOffer(item);
            }
            // The game's own NPC stations (economy on): their items aren't on the store blocks
            foreach (var faction in MyAPIGateway.Session.Factions.Factions.Values)
            {
                foreach (var station in faction.Stations)
                {
                    if (station == null || station.StoreItems == null) continue;
                    foreach (var item in station.StoreItems) AddOffer(item);
                }
            }
        }

        void AddOffer(IMyStoreItem item)
        {
            if (item == null || item.StoreItemType != StoreItemTypes.Offer || !item.Item.HasValue || item.Amount <= 0 || item.PricePerUnit <= 0) return;
            MyDefinitionId id = item.Item.Value;
            long have;
            if (!cheapestOffer.TryGetValue(id, out have) || item.PricePerUnit < have) cheapestOffer[id] = item.PricePerUnit;
        }
    }

    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_StoreBlock), false)]
    public class StoreBlockLogic : MyGameLogicComponent
    {
        IMyTerminalBlock block;

        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            block = Entity as IMyTerminalBlock;
            NeedsUpdate |= MyEntityUpdateEnum.BEFORE_NEXT_FRAME;
        }

        public override void UpdateOnceBeforeFrame()
        {
            if (block == null || block.CubeGrid == null || block.CubeGrid.Physics == null) return;
            if (EconomySession.Instance != null) EconomySession.Instance.RegisterStore(block);
        }

        public override void Close()
        {
            if (block != null && EconomySession.Instance != null) EconomySession.Instance.UnregisterStore(block);
        }
    }
}
