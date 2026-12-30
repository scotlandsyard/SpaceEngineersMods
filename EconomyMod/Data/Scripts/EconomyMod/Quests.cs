using System;
using System.Collections.Generic;
using Sandbox.Game;
using Sandbox.ModAPI;
using VRage.Game.ModAPI;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace EconomyMod
{
    // Server-wide questlines: a chain of contracts written in a tagged contract block's Custom Data.
    // One step is open at a time; when anyone finishes it, the next step goes up (on its own block, if At= says so).
    // A failed or abandoned step is simply posted again. After the last step: the Done message and a cooldown.
    //
    //   [Questline: Andros relief]
    //   Intro=A solar storm knocked out Andros station.
    //   Done=Andros is back online.
    //   CooldownHours=48
    //   Repeat=true
    //
    //   [Step: Andros relief 1]
    //   Type=Acquisition
    //   Needs=Component/PowerCell 50
    //   Pays=100000
    //   Text=Bring power cells to keep the medbay running.
    //
    // Steps use the same keys as [Contract: name] (Type, Needs, To, Pays, Deposit, Minutes, Reputation), plus
    // At= (the contract block to post on, by name; default this block) and Text= (announced in chat).
    //
    // Planned: per-player questlines from the same text (each player runs their own copy).
    public partial class EconomySession
    {
        const string QuestPrefix = "Questline:";
        const string StepPrefix = "Step:";
        const string Announcer = "Contracts";

        bool questDirty;      // a questline step was just finished: check again shortly
        int questDirtyTicks;

        class QuestDef
        {
            public string Name;
            public string Intro, Done;
            public double CooldownHours;
            public bool Repeat;
            public readonly SortedDictionary<int, string> Steps = new SortedDictionary<int, string>(); // number -> section
        }

        void Questlines(List<IMyTerminalBlock> blocks, long now)
        {
            var live = new HashSet<string>();
            var homes = new HashSet<long>();
            foreach (var block in blocks)
            {
                homes.Add(block.EntityId);
                string data = block.CustomData ?? "";
                if (data.IndexOf(QuestPrefix, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var ini = new MyIni();
                if (!ini.TryParse(data)) continue;
                foreach (var quest in ReadQuests(ini))
                {
                    live.Add(block.EntityId + "|" + quest.Name);
                    RunQuest(block, blocks, ini, quest, now);
                }
            }

            // Questlines deleted from a block that is still in use: take their untaken step down and forget them
            foreach (var t in new List<Tracked>(State.Contracts.Values))
                if (t.Quest.Length > 0 && !live.Contains(t.Quest) && homes.Contains(HomeOf(t.Quest))) Withdraw(t);
            var gone = new List<string>();
            foreach (var key in State.Quests.Keys) if (!live.Contains(key) && homes.Contains(HomeOf(key))) gone.Add(key);
            foreach (var key in gone) State.Quests.Remove(key);
        }

        static long HomeOf(string key)
        {
            long id;
            int bar = key.IndexOf('|');
            return bar > 0 && long.TryParse(key.Substring(0, bar), out id) ? id : 0;
        }

        static List<QuestDef> ReadQuests(MyIni ini)
        {
            var sections = new List<string>();
            ini.GetSections(sections);
            var quests = new Dictionary<string, QuestDef>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in sections)
            {
                if (!s.StartsWith(QuestPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                var q = new QuestDef { Name = s.Substring(QuestPrefix.Length).Trim() };
                if (q.Name.Length == 0 || quests.ContainsKey(q.Name)) continue;
                q.Intro = ini.Get(s, "Intro").ToString("").Trim();
                q.Done = ini.Get(s, "Done").ToString("").Trim();
                q.CooldownHours = Math.Max(0, ini.Get(s, "CooldownHours").ToDouble(24));
                q.Repeat = ini.Get(s, "Repeat").ToBoolean(true);
                quests[q.Name] = q;
            }
            // [Step: <questline name> <number>]
            foreach (var s in sections)
            {
                if (!s.StartsWith(StepPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                string rest = s.Substring(StepPrefix.Length).Trim();
                int space = rest.LastIndexOf(' ');
                int number;
                QuestDef q;
                if (space <= 0 || !int.TryParse(rest.Substring(space + 1), out number) || number < 1) continue;
                if (!quests.TryGetValue(rest.Substring(0, space).Trim(), out q)) continue;
                q.Steps[number] = s;
            }
            return new List<QuestDef>(quests.Values);
        }

        void RunQuest(IMyTerminalBlock home, List<IMyTerminalBlock> blocks, MyIni ini, QuestDef quest, long now)
        {
            string key = home.EntityId + "|" + quest.Name;
            QuestState state;
            if (!State.Quests.TryGetValue(key, out state)) State.Quests[key] = state = new QuestState();
            if (quest.Steps.Count == 0) { WarnOnce(home, quest.Name, "questline has no [Step: " + quest.Name + " 1] sections"); return; }

            var steps = new List<string>(quest.Steps.Values);

            // Last step finished
            if (state.Step > steps.Count)
            {
                if (quest.Done.Length > 0) Announce(quest.Name + ": " + quest.Done);
                state.Step = 0;
                state.CooldownUntil = now + (long)(quest.CooldownHours * TimeSpan.TicksPerHour);
                state.Completed = !quest.Repeat;
                return;
            }

            Tracked open = null;
            foreach (var t in State.Contracts.Values) if (t.Quest == key) { open = t; break; }

            if (state.Step == 0)
            {
                if (open != null) Withdraw(open);
                if (state.Completed || state.CooldownUntil > now) return;
                state.Step = 1;
                if (quest.Intro.Length > 0) Announce(quest.Name + ": " + quest.Intro);
            }

            string section = steps[state.Step - 1];
            IMyTerminalBlock at = home;
            string atName = ini.Get(section, "At").ToString("").Trim();
            if (atName.Length > 0)
            {
                at = null;
                foreach (var b in blocks) if (string.Equals(b.CustomName, atName, StringComparison.OrdinalIgnoreCase)) { at = b; break; }
                if (at == null) { WarnOnce(home, section, "At must be the name of a tagged contract block on this server"); return; }
            }

            IMyContract contract;
            int reward;
            string signature, error;
            double unused;
            if (!BuildHandPlaced(ini, section, at, blocks, out contract, out reward, out signature, out unused, out error))
            {
                WarnOnce(home, section, error);
                return;
            }
            signature += "|" + at.EntityId;

            if (open != null)
            {
                bool taken = open.SeenActive || MyAPIGateway.ContractSystem.IsContractActive(open.ContractId);
                if (taken || open.Signature == signature) return;
                Withdraw(open); // edited while nobody had it: post the new version
            }

            var posted = Post(at, contract, reward, false, "", signature, 0, now);
            if (posted == null) return;
            posted.Quest = key;

            string text = ini.Get(section, "Text").ToString("").Trim();
            Announce(quest.Name + " (step " + state.Step + " of " + steps.Count + "): " + (text.Length > 0 ? text + " " : "") +
                "Contract at " + at.CustomName + " on " + at.CubeGrid.CustomName + ", pays " + reward.ToString("N0") + ".");
        }

        static void Announce(string text)
        {
            MyVisualScriptLogicProvider.SendChatMessage(text, Announcer, 0, "Blue");
        }

        // Called every frame: a finished step goes up again a couple of seconds later, not at the next check.
        void QuestTick()
        {
            if (!questDirty) return;
            if (++questDirtyTicks < 120) return;
            questDirty = false;
            questDirtyTicks = 0;
            if (Config.Contracts != ContractMode.HandPlaced && Config.Contracts != ContractMode.Both) return;
            long now = DateTime.UtcNow.Ticks;
            Reconcile(now);
            var blocks = new List<IMyTerminalBlock>();
            foreach (var b in Blocks) if (Qualifies(b)) blocks.Add(b);
            Questlines(blocks, now);
        }

        string QuestList()
        {
            if (State.Quests.Count == 0) return "No questlines yet (they start at the next check after you add one).";
            var parts = new List<string>();
            foreach (var q in State.Quests)
            {
                string name = q.Key.Substring(q.Key.IndexOf('|') + 1);
                string where = q.Value.Step > 0 ? "step " + q.Value.Step : q.Value.Completed ? "done (no repeat)" :
                    q.Value.CooldownUntil > DateTime.UtcNow.Ticks ? "cooldown " + new TimeSpan(q.Value.CooldownUntil - DateTime.UtcNow.Ticks).TotalHours.ToString("0.0") + " h" : "waiting to start";
                parts.Add(name + ": " + where);
            }
            return string.Join("; ", parts);
        }

        string QuestReset(string name)
        {
            int n = 0;
            foreach (var q in State.Quests)
            {
                if (!q.Key.Substring(q.Key.IndexOf('|') + 1).Equals(name, StringComparison.OrdinalIgnoreCase)) continue;
                foreach (var t in new List<Tracked>(State.Contracts.Values)) if (t.Quest == q.Key) Withdraw(t);
                q.Value.Step = 0;
                q.Value.CooldownUntil = 0;
                q.Value.Completed = false;
                n++;
            }
            return n == 0 ? "No questline called '" + name + "'." : "Reset '" + name + "'. It starts again at the next check (/econ refresh to start now).";
        }
    }
}
