using System;
using System.Collections.Generic;
using Sandbox.Definitions;
using Sandbox.ModAPI;
using Sandbox.ModAPI.Contracts;
using VRage.Game;
using VRage.Game.ModAPI;
using VRage.Game.ModAPI.Ingame.Utilities;
using VRageMath;

namespace EconomyMod
{
    public partial class EconomySession
    {
        const string SectionPrefix = "Contract:";
        readonly Random rnd = new Random();

        // ---------- the check, every RefreshMinutes ----------

        void Refresh()
        {
            cargoChecked.Clear();
            long now = DateTime.UtcNow.Ticks;
            Reconcile(now);
            if (Config.Contracts == ContractMode.Off) return;
            ReadStorePrices();

            var blocks = new List<IMyTerminalBlock>();
            foreach (var b in Blocks) if (Qualifies(b)) blocks.Add(b);

            // What the mod already has open on each block
            var randomCount = new Dictionary<long, int>();
            var handPlaced = new Dictionary<long, Dictionary<string, Tracked>>();
            foreach (var t in State.Contracts.Values)
            {
                if (t.Quest.Length > 0) continue;
                if (t.Random)
                {
                    int n;
                    randomCount.TryGetValue(t.BlockId, out n);
                    randomCount[t.BlockId] = n + 1;
                }
                else
                {
                    Dictionary<string, Tracked> byName;
                    if (!handPlaced.TryGetValue(t.BlockId, out byName)) handPlaced[t.BlockId] = byName = new Dictionary<string, Tracked>();
                    byName[t.Name] = t;
                }
            }

            int budget = Config.MaxNewPerRefresh;
            bool doHand = Config.Contracts == ContractMode.HandPlaced || Config.Contracts == ContractMode.Both;
            bool doRandom = Config.Contracts == ContractMode.Random || Config.Contracts == ContractMode.Both;

            if (doHand) Questlines(blocks, now);

            foreach (var block in blocks)
            {
                if (doHand)
                {
                    Dictionary<string, Tracked> open;
                    handPlaced.TryGetValue(block.EntityId, out open);
                    budget = HandPlaced(block, blocks, open, now, budget);
                }
                if (doRandom)
                {
                    int have;
                    randomCount.TryGetValue(block.EntityId, out have);
                    for (; have < Config.MaxRandomPerBlock && budget > 0; have++, budget--)
                        if (!PostRandom(block, blocks, now)) break;
                }
                if (budget <= 0) break;
            }
        }

        // Notice contracts that ended, and take down stale ones.
        void Reconcile(long now)
        {
            var cs = MyAPIGateway.ContractSystem;
            var ended = new List<Tracked>();
            var stale = new List<Tracked>();
            long rotate = (long)(Config.RotateHours * TimeSpan.TicksPerHour);

            foreach (var t in State.Contracts.Values)
            {
                if (t.Finished || cs.GetContractById(t.ContractId) == null) { ended.Add(t); continue; }
                if (cs.IsContractActive(t.ContractId)) { t.SeenActive = true; continue; }
                if (MyAPIGateway.Entities.GetEntityById(t.BlockId) == null) stale.Add(t);
                else if (t.Random && rotate > 0 && now - t.CreatedUtc > rotate) stale.Add(t);
                else if (t.Random && Config.Contracts != ContractMode.Random && Config.Contracts != ContractMode.Both) stale.Add(t);
                else if (!t.Random && Config.Contracts != ContractMode.HandPlaced && Config.Contracts != ContractMode.Both) stale.Add(t);
            }

            foreach (var t in stale) Withdraw(t);

            foreach (var t in ended)
            {
                State.Contracts.Remove(t.ContractId);
                if (t.Finished)
                {
                    // Paid out to the player: nothing comes back to the owner
                    State.Finished++;
                    QuestState q;
                    if (t.Quest.Length > 0 && State.Quests.TryGetValue(t.Quest, out q) && q.Step > 0) q.Step++;
                }
                else
                {
                    // Failed, abandoned or deleted: the game gave the reward back to the block owner.
                    if (t.SeenActive) State.Failed++;
                    AddCredit(t);
                }
                if (!t.Random && t.CooldownHours > 0)
                    State.Cooldowns[EconomyState.CooldownKey(t.BlockId, t.Name)] = now + (long)(t.CooldownHours * TimeSpan.TicksPerHour);
            }

            // Forget cooldowns that ran out
            var done = new List<string>();
            foreach (var d in State.Cooldowns) if (d.Value <= now) done.Add(d.Key);
            foreach (var key in done) State.Cooldowns.Remove(key);
        }

        // Take an untaken contract down; the game refunds the reward to the block owner.
        bool Withdraw(Tracked t)
        {
            if (MyAPIGateway.ContractSystem.IsContractActive(t.ContractId)) return false;
            MyAPIGateway.ContractSystem.RemoveContract(t.ContractId);
            State.Contracts.Remove(t.ContractId);
            AddCredit(t);
            return true;
        }

        int ClearUntaken()
        {
            var list = new List<Tracked>(State.Contracts.Values);
            int n = 0;
            foreach (var t in list) if (Withdraw(t)) n++;
            return n;
        }

        void AddCredit(Tracked t)
        {
            if (!t.Funded) return;
            long have;
            State.Credit.TryGetValue(t.OwnerId, out have);
            State.Credit[t.OwnerId] = have + t.Reward;
        }

        // ---------- which blocks ----------

        internal bool Qualifies(IMyTerminalBlock block)
        {
            if (block == null || block.Closed || block.MarkedForClose || !block.IsFunctional) return false;
            long owner = block.OwnerId;
            if (owner == 0) return false;
            if (!IsNpc(owner) && !Config.PlayerOwnedBlocks) return false;
            if (Config.Tag.Length > 0 && (block.CustomName ?? "").IndexOf(Config.Tag, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (Config.FactionTags.Count > 0)
            {
                var faction = MyAPIGateway.Session.Factions.TryGetPlayerFaction(owner);
                if (faction != null && Config.FactionTags.Contains(faction.Tag)) return true;
            }
            return false;
        }

        static bool IsNpc(long identityId)
        {
            return identityId != 0 && MyAPIGateway.Players.TryGetSteamId(identityId) == 0;
        }

        static int ToReward(double value)
        {
            if (value < 1) return 1;
            if (value > int.MaxValue) return int.MaxValue;
            return (int)Math.Round(value);
        }

        // ---------- hand-placed: [Contract: name] sections in the block's Custom Data ----------

        int HandPlaced(IMyTerminalBlock block, List<IMyTerminalBlock> blocks, Dictionary<string, Tracked> open, long now, int budget)
        {
            var ini = new MyIni();
            var sections = new List<string>();
            string data = block.CustomData ?? "";
            if (data.IndexOf(SectionPrefix, StringComparison.OrdinalIgnoreCase) >= 0 && ini.TryParse(data)) ini.GetSections(sections);

            var seen = new HashSet<string>();
            foreach (var section in sections)
            {
                if (!section.StartsWith(SectionPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                string name = section.Substring(SectionPrefix.Length).Trim();
                if (name.Length == 0 || !seen.Add(name)) continue;

                string error;
                IMyContract contract;
                int reward;
                string signature;
                double cooldown;
                if (!BuildHandPlaced(ini, section, block, blocks, out contract, out reward, out signature, out cooldown, out error))
                {
                    WarnOnce(block, name, error);
                    continue;
                }

                Tracked existing;
                if (open != null && open.TryGetValue(name, out existing))
                {
                    if (existing.Signature == signature || existing.SeenActive || MyAPIGateway.ContractSystem.IsContractActive(existing.ContractId)) continue;
                    Withdraw(existing); // edited while untaken: post the new version
                }
                else if (State.Cooldowns.ContainsKey(EconomyState.CooldownKey(block.EntityId, name))) continue;

                if (budget <= 0) break;
                if (Post(block, contract, reward, false, name, signature, cooldown, now) != null) budget--;
            }

            // Sections that were deleted: take their untaken contracts down
            if (open != null)
                foreach (var t in new List<Tracked>(open.Values))
                    if (!seen.Contains(t.Name)) Withdraw(t);
            return budget;
        }

        bool BuildHandPlaced(MyIni ini, string section, IMyTerminalBlock block, List<IMyTerminalBlock> blocks,
            out IMyContract contract, out int reward, out string signature, out double cooldown, out string error)
        {
            contract = null;
            reward = 0;
            error = null;
            string type = ini.Get(section, "Type").ToString("Acquisition").Trim();
            string needs = ini.Get(section, "Needs").ToString("").Trim();
            string to = ini.Get(section, "To").ToString("").Trim();
            string pays = ini.Get(section, "Pays").ToString("").Replace(",", "").Trim();
            string deposit = ini.Get(section, "Deposit").ToString("0").Replace(",", "").Trim();
            int minutes = ini.Get(section, "Minutes").ToInt32(Config.DurationMinutes);
            int reputation = ini.Get(section, "Reputation").ToInt32(Config.Reputation);
            cooldown = ini.Get(section, "CooldownHours").ToDouble(12);
            signature = type + "|" + needs + "|" + to + "|" + pays + "|" + deposit + "|" + minutes + "|" + reputation;

            long paysValue, depositValue;
            if (!long.TryParse(pays, out paysValue) || paysValue <= 0 || paysValue > int.MaxValue) { error = "Pays must be credits, 1 to " + int.MaxValue.ToString("N0"); return false; }
            if (!long.TryParse(deposit, out depositValue) || depositValue < 0 || depositValue > int.MaxValue) { error = "bad Deposit"; return false; }
            reward = (int)paysValue;

            if (type.Equals("Acquisition", StringComparison.OrdinalIgnoreCase) || type.Equals("Delivery", StringComparison.OrdinalIgnoreCase))
            {
                // One item per contract (the game's acquisition contract takes one): "Component/SteelPlate 500"
                var bits = needs.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                MyDefinitionId item;
                int amount;
                if (needs.IndexOf(',') >= 0) { error = "Needs takes one item per contract"; return false; }
                if (bits.Length != 2 || !int.TryParse(bits[1], out amount) || amount <= 0 || !EconomyConfig.TryItem(bits[0], out item))
                {
                    error = "Needs must be Type/Name amount, e.g. Component/SteelPlate 500";
                    return false;
                }
                // Never more than StoreCapPercent of what a store charges for the same items (buy-and-hand-in loses money)
                long offer;
                if (Config.CapHandPlacedPays && Config.StoreCapPercent > 0 && cheapestOffer.TryGetValue(item, out offer))
                {
                    long cap = Math.Max(1, (long)(offer * (double)amount * Config.StoreCapPercent / 100.0));
                    if (reward > cap) { reward = (int)Math.Min(int.MaxValue, cap); WarnOnce(block, section, "Pays lowered to " + reward.ToString("N0") + " (StoreCapPercent of the cheapest store price)"); }
                }
                contract = new MyContractAcquisition(block.EntityId, reward, (int)depositValue, Math.Max(0, minutes), block.EntityId, item, amount) { RewardReputation = Math.Max(0, reputation) };
                return true;
            }
            if (type.Equals("Hauling", StringComparison.OrdinalIgnoreCase))
            {
                IMyTerminalBlock end = null;
                foreach (var b in blocks)
                    if (b != block && b.OwnerId == block.OwnerId && string.Equals(b.CustomName, to, StringComparison.OrdinalIgnoreCase)) { end = b; break; }
                if (end == null) { error = "To must be the name of another tagged contract block with the same owner, on this server"; return false; }
                contract = new MyContractHauling(block.EntityId, reward, (int)depositValue, Math.Max(0, minutes), end.EntityId) { RewardReputation = Math.Max(0, reputation) };
                return true;
            }
            error = "Type must be Acquisition or Hauling";
            return false;
        }

        readonly HashSet<string> warned = new HashSet<string>();
        void WarnOnce(IMyTerminalBlock block, string name, string error)
        {
            string key = block.EntityId + "|" + name + "|" + error;
            if (warned.Add(key)) Log("'" + block.CustomName + "' [Contract: " + name + "] not posted: " + error);
        }

        // ---------- random ----------

        bool PostRandom(IMyTerminalBlock block, List<IMyTerminalBlock> blocks, long now)
        {
            bool hauling = Config.RandomHauling && (!Config.RandomAcquisition || rnd.Next(2) == 0);
            IMyContract contract = null;
            int reward = 0;
            if (hauling) contract = RandomHauling(block, blocks, out reward);
            if (contract == null && Config.RandomAcquisition) contract = RandomAcquisition(block, out reward);
            if (contract == null) return false;
            return Post(block, contract, reward, true, "", "", 0, now) != null;
        }

        IMyContract RandomAcquisition(IMyTerminalBlock block, out int reward)
        {
            reward = 0;
            if (Config.Items.Count == 0) return null;
            for (int tries = 0; tries < 5; tries++)
            {
                var id = Config.Items[rnd.Next(Config.Items.Count)];
                var def = EconomyConfig.ItemDef(id);
                double each = UnitPay(id, Config.AcquisitionMultiplier);
                if (def == null || each < 1) continue;

                double target = Config.MinReward + rnd.NextDouble() * (Config.MaxReward - Config.MinReward);
                int amount = (int)Math.Max(1, Math.Round(target / each));
                int byVolume = (int)Math.Max(1, Math.Floor(Config.MaxVolumeLitres / 1000.0 / Math.Max(def.Volume, 0.000001)));
                amount = Math.Min(amount, byVolume);

                reward = ToReward(amount * each);
                return new MyContractAcquisition(block.EntityId, reward, Collateral(reward), Config.DurationMinutes, block.EntityId, id, amount) { RewardReputation = Config.Reputation };
            }
            return null;
        }

        IMyContract RandomHauling(IMyTerminalBlock block, List<IMyTerminalBlock> blocks, out int reward)
        {
            reward = 0;
            var ends = new List<IMyTerminalBlock>();
            Vector3D from = block.GetPosition();
            foreach (var b in blocks)
            {
                if (b == block || b.OwnerId != block.OwnerId) continue;
                double km = Vector3D.Distance(from, b.GetPosition()) / 1000.0;
                if (km >= Config.HaulingMinKm && km <= Config.HaulingMaxKm) ends.Add(b);
            }
            if (ends.Count == 0) return null;
            var end = ends[rnd.Next(ends.Count)];
            double distance = Vector3D.Distance(from, end.GetPosition()) / 1000.0;
            reward = ToReward(Config.HaulingBase + Config.HaulingPerKm * distance);
            return new MyContractHauling(block.EntityId, reward, Collateral(reward), Config.DurationMinutes, end.EntityId) { RewardReputation = Config.Reputation };
        }

        int Collateral(int reward) { return (int)((long)reward * Config.CollateralPercent / 100); }

        // ---------- posting and funding ----------

        Tracked Post(IMyTerminalBlock block, IMyContract contract, int reward, bool random, string name, string signature, double cooldown, long now)
        {
            if (contract is MyContractAcquisition && !HasDeliveryCargo(block))
                WarnOnce(block, random ? "random" : name, "no cargo container connected to this block by conveyor: players can't hand in acquisition contracts here (the items go into that cargo)");
            long owner = block.OwnerId;
            bool fund = Config.Funding == FundingMode.SimpleStore && IsNpc(owner);
            if (fund) Fund(owner, reward, false);

            var result = MyAPIGateway.ContractSystem.AddContract(contract);
            if (!result.Success && fund)
            {
                // The credit we counted on wasn't there (e.g. an admin changed the balance): give the full reward and try once more.
                Fund(owner, reward, true);
                result = MyAPIGateway.ContractSystem.AddContract(contract);
                if (!result.Success) Credit(owner, reward); // the money is in the owner's account; reuse it next time
            }
            if (!result.Success)
            {
                WarnOnce(block, random ? "random" : name, fund
                    ? "the game refused the contract (does the NPC owner have a bank account?)"
                    : "the game refused the contract (the owner can't cover the reward, or the contract is invalid)");
                return null;
            }

            var t = new Tracked
            {
                ContractId = result.ContractId,
                BlockId = block.EntityId,
                OwnerId = owner,
                Random = random,
                Name = name ?? "",
                Signature = signature ?? "",
                CooldownHours = cooldown,
                CreatedUtc = now,
                Reward = reward,
                Funded = fund,
            };
            State.Contracts[t.ContractId] = t;
            Hook(t);
            return t;
        }

        // The game pushes handed-in items from the contract block into conveyor-connected inventories.
        // Checked once per block per check: one pass over its grid's blocks.
        readonly Dictionary<long, bool> cargoChecked = new Dictionary<long, bool>();
        readonly List<IMySlimBlock> gridBlocks = new List<IMySlimBlock>();

        bool HasDeliveryCargo(IMyTerminalBlock block)
        {
            bool ok;
            if (cargoChecked.TryGetValue(block.EntityId, out ok)) return ok;
            var own = block.GetInventory(0);
            if (own != null)
            {
                gridBlocks.Clear();
                block.CubeGrid.GetBlocks(gridBlocks, b => b.FatBlock is IMyCargoContainer);
                foreach (var b in gridBlocks)
                {
                    var inv = b.FatBlock.GetInventory(0);
                    if (inv != null && own.IsConnectedTo(inv)) { ok = true; break; }
                }
                gridBlocks.Clear();
            }
            cargoChecked[block.EntityId] = ok;
            return ok;
        }

        // SimpleStore funding: make sure the NPC owner holds the reward, reusing refunds first.
        void Fund(long owner, int reward, bool ignoreCredit)
        {
            long have = 0;
            if (!ignoreCredit) State.Credit.TryGetValue(owner, out have);
            if (have >= reward)
            {
                State.Credit[owner] = have - reward;
                return;
            }
            long add = reward - have;
            MyAPIGateway.Players.RequestChangeBalance(owner, add);
            State.Minted += add;
            State.Credit[owner] = 0;
        }

        void Credit(long owner, int amount)
        {
            long have;
            State.Credit.TryGetValue(owner, out have);
            State.Credit[owner] = have + amount;
        }

        // The game forgets per-contract callbacks on reload, so they are set again on load.
        void Hook(Tracked t)
        {
            var c = MyAPIGateway.ContractSystem.GetContractById(t.ContractId);
            if (c == null) return;
            c.OnContractSucceeded = () =>
            {
                t.Finished = true;
                if (t.Quest.Length > 0) questDirty = true;
            };
        }

        void HookAll()
        {
            foreach (var t in State.Contracts.Values) Hook(t);
        }
    }
}
