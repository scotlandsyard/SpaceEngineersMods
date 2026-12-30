using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Sandbox.ModAPI;

namespace EconomyMod
{
    // One contract the mod posted. The game saves the contract itself; this is only the mod's bookkeeping.
    public class Tracked
    {
        public long ContractId;
        public long BlockId;
        public long OwnerId;
        public bool Random;
        public string Name = "";      // hand-placed: the [Contract: name] it came from
        public string Signature = ""; // hand-placed: its settings, to notice edits
        public long CreatedUtc;
        public int Reward;
        public bool Funded;           // the mod topped up the owner for it (SimpleStore funding)
        public bool SeenActive;
        public bool Finished;
        public double CooldownHours;  // hand-placed: wait this long after it ends before posting it again
        public string Quest = "";     // questline step: the questline key (blockId|name)
    }

    // Where a server-wide questline is: Step 0 = not running, else the step that is open (or about to be posted).
    public class QuestState
    {
        public int Step;
        public long CooldownUntil;
        public bool Completed;
    }

    // Saved as tab-separated text in the world's Storage folder (EconomyModState.txt).
    public class EconomyState
    {
        const string FileName = "EconomyModState.txt";
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public readonly Dictionary<long, Tracked> Contracts = new Dictionary<long, Tracked>();
        public readonly Dictionary<string, long> Cooldowns = new Dictionary<string, long>(); // blockId|name -> UTC ticks
        public readonly Dictionary<long, long> Credit = new Dictionary<long, long>();         // NPC owner -> refunds the mod can reuse
        public readonly Dictionary<string, QuestState> Quests = new Dictionary<string, QuestState>();
        public long Minted;
        public long Finished;
        public long Failed;

        public static string CooldownKey(long blockId, string name) { return blockId + "|" + name; }

        public static EconomyState Load()
        {
            var s = new EconomyState();
            try
            {
                if (!MyAPIGateway.Utilities.FileExistsInWorldStorage(FileName, typeof(EconomySession))) return s;
                string text;
                using (var r = MyAPIGateway.Utilities.ReadFileInWorldStorage(FileName, typeof(EconomySession)))
                    text = r.ReadToEnd();
                foreach (var line in text.Split('\n'))
                {
                    var f = line.TrimEnd('\r').Split('\t');
                    if (f.Length < 2) continue;
                    if (f[0] == "C" && f.Length >= 13)
                    {
                        var t = new Tracked
                        {
                            ContractId = long.Parse(f[1], Inv),
                            BlockId = long.Parse(f[2], Inv),
                            OwnerId = long.Parse(f[3], Inv),
                            Random = f[4] == "R",
                            CreatedUtc = long.Parse(f[5], Inv),
                            Reward = int.Parse(f[6], Inv),
                            Funded = f[7] == "1",
                            SeenActive = f[8] == "1",
                            Finished = f[9] == "1",
                            Name = f[10],
                            Signature = f[11],
                            CooldownHours = double.Parse(f[12], Inv),
                            Quest = f.Length > 13 ? f[13] : "",
                        };
                        s.Contracts[t.ContractId] = t;
                    }
                    else if (f[0] == "D" && f.Length >= 3) s.Cooldowns[f[1]] = long.Parse(f[2], Inv);
                    else if (f[0] == "Q" && f.Length >= 5)
                        s.Quests[f[1]] = new QuestState { Step = int.Parse(f[2], Inv), CooldownUntil = long.Parse(f[3], Inv), Completed = f[4] == "1" };
                    else if (f[0] == "K" && f.Length >= 3) s.Credit[long.Parse(f[1], Inv)] = long.Parse(f[2], Inv);
                    else if (f[0] == "M" && f.Length >= 4)
                    {
                        s.Minted = long.Parse(f[1], Inv);
                        s.Finished = long.Parse(f[2], Inv);
                        s.Failed = long.Parse(f[3], Inv);
                    }
                }
                EconomySession.Log("Loaded state: " + s.Contracts.Count + " contract(s)");
            }
            catch (Exception e) { EconomySession.Log("State read failed, starting empty: " + e.Message); }
            return s;
        }

        public void Save()
        {
            try
            {
                var b = new StringBuilder();
                b.Append("M\t").Append(Minted.ToString(Inv)).Append('\t').Append(Finished.ToString(Inv)).Append('\t').Append(Failed.ToString(Inv)).Append('\n');
                foreach (var t in Contracts.Values)
                {
                    b.Append("C\t").Append(t.ContractId.ToString(Inv)).Append('\t').Append(t.BlockId.ToString(Inv)).Append('\t')
                     .Append(t.OwnerId.ToString(Inv)).Append('\t').Append(t.Random ? "R" : "H").Append('\t')
                     .Append(t.CreatedUtc.ToString(Inv)).Append('\t').Append(t.Reward.ToString(Inv)).Append('\t')
                     .Append(t.Funded ? "1" : "0").Append('\t').Append(t.SeenActive ? "1" : "0").Append('\t')
                     .Append(t.Finished ? "1" : "0").Append('\t').Append(Clean(t.Name)).Append('\t').Append(Clean(t.Signature)).Append('\t').Append(t.CooldownHours.ToString(Inv)).Append('\t').Append(Clean(t.Quest)).Append('\n');
                }
                foreach (var d in Cooldowns) b.Append("D\t").Append(Clean(d.Key)).Append('\t').Append(d.Value.ToString(Inv)).Append('\n');
                foreach (var k in Credit) b.Append("K\t").Append(k.Key.ToString(Inv)).Append('\t').Append(k.Value.ToString(Inv)).Append('\n');
                foreach (var q in Quests) b.Append("Q\t").Append(Clean(q.Key)).Append('\t').Append(q.Value.Step.ToString(Inv)).Append('\t').Append(q.Value.CooldownUntil.ToString(Inv)).Append('\t').Append(q.Value.Completed ? "1" : "0").Append('\n');
                using (var w = MyAPIGateway.Utilities.WriteFileInWorldStorage(FileName, typeof(EconomySession)))
                    w.Write(b.ToString());
            }
            catch (Exception e) { EconomySession.Log("State save failed: " + e.Message); }
        }

        static string Clean(string text) { return (text ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' '); }
    }
}
