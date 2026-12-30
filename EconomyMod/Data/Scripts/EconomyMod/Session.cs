using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.Common.ObjectBuilders;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Game.Components;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRage.ObjectBuilders;
using VRage.Utils;

namespace EconomyMod
{
    // Server: owns the config, the bookkeeping and every contract change. Clients: only pass /econ commands on.
    [MySessionComponentDescriptor(MyUpdateOrder.AfterSimulation)]
    public partial class EconomySession : MySessionComponentBase
    {
        public static EconomySession Instance;

        // Kept clear of Judge's Job Board (48213-48217).
        public const ushort Channel = 39174;
        const string Command = "/econ";
        const int TicksPerMinute = 60 * 60;

        internal EconomyConfig Config;
        internal EconomyState State;
        internal readonly HashSet<IMyTerminalBlock> Blocks = new HashSet<IMyTerminalBlock>();

        bool isServer;
        bool ready;
        int tick;
        int nextRefresh = 60 * 60; // first check a minute after load
        double lastRefreshMs;
        DateTime lastRefreshUtc;

        public static void Log(string text) { MyLog.Default.WriteLineAndConsole("[EconomyMod] " + text); }

        public override void LoadData()
        {
            Instance = this;
        }

        public override void BeforeStart()
        {
            isServer = MyAPIGateway.Session.IsServer;
            MyAPIGateway.Multiplayer.RegisterSecureMessageHandler(Channel, OnMessage);
            if (!MyAPIGateway.Utilities.IsDedicated) MyAPIGateway.Utilities.MessageEnteredSender += OnChat;
            if (!isServer) return;

            Config = EconomyConfig.Load();
            State = EconomyState.Load();
            HookAll();
            ready = true;
        }

        protected override void UnloadData()
        {
            if (MyAPIGateway.Multiplayer != null) MyAPIGateway.Multiplayer.UnregisterSecureMessageHandler(Channel, OnMessage);
            if (MyAPIGateway.Utilities != null) MyAPIGateway.Utilities.MessageEnteredSender -= OnChat;
            Blocks.Clear();
            Instance = null;
        }

        public override void SaveData()
        {
            if (isServer && State != null) State.Save();
        }

        public override void UpdateAfterSimulation()
        {
            if (!ready) return;
            QuestTick();
            if (++tick < nextRefresh) return;
            tick = 0;
            nextRefresh = Config.RefreshMinutes * TicksPerMinute;
            RunRefresh();
        }

        void RunRefresh()
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try { Refresh(); }
            catch (Exception e) { Log("Refresh failed: " + e); }
            lastRefreshMs = watch.Elapsed.TotalMilliseconds;
            lastRefreshUtc = DateTime.UtcNow;
        }

        internal void Register(IMyTerminalBlock block) { if (MyAPIGateway.Session.IsServer) Blocks.Add(block); }
        internal void Unregister(IMyTerminalBlock block) { Blocks.Remove(block); }

        // ---------- commands ----------

        void OnChat(ulong sender, string text, ref bool sendToOthers)
        {
            if (text == null || !(text.Equals(Command, StringComparison.OrdinalIgnoreCase) || text.StartsWith(Command + " ", StringComparison.OrdinalIgnoreCase))) return;
            sendToOthers = false;
            if (isServer) Handle(MyAPIGateway.Multiplayer.MyId, text);
            else MyAPIGateway.Multiplayer.SendMessageToServer(Channel, Encoding.UTF8.GetBytes(text));
        }

        void OnMessage(ushort channel, byte[] bytes, ulong sender, bool fromServer)
        {
            try
            {
                string text = Encoding.UTF8.GetString(bytes);
                if (fromServer && !isServer) MyAPIGateway.Utilities.ShowMessage("Economy", text);
                else if (isServer && !fromServer) Handle(sender, text);
            }
            catch (Exception e) { Log("Message failed: " + e.Message); }
        }

        void Reply(ulong steamId, string text)
        {
            if (steamId == MyAPIGateway.Multiplayer.MyId && !MyAPIGateway.Utilities.IsDedicated) MyAPIGateway.Utilities.ShowMessage("Economy", text);
            else MyAPIGateway.Multiplayer.SendMessageTo(Channel, Encoding.UTF8.GetBytes(text), steamId);
        }

        void Handle(ulong steamId, string text)
        {
            if (!ready) return;
            var parts = text.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string sub = parts.Length > 1 ? parts[1].ToLowerInvariant() : "help";

            if (MyAPIGateway.Session.GetUserPromoteLevel(steamId) < MyPromoteLevel.Admin)
            {
                Reply(steamId, "Economy commands are for admins.");
                return;
            }

            switch (sub)
            {
                case "status": Reply(steamId, Status()); break;
                case "reload":
                    Config = EconomyConfig.Load();
                    Reply(steamId, Config.Errors.Count == 0 ? "Settings reloaded." : "Settings reloaded with " + Config.Errors.Count + " problem(s): " + string.Join("; ", Config.Errors));
                    break;
                case "refresh":
                    RunRefresh();
                    Reply(steamId, "Checked now. " + Status());
                    break;
                case "jobboard": JobBoardCommand(steamId, parts); break;
                case "quests": Reply(steamId, QuestList()); break;
                case "quest":
                    if (parts.Length > 3 && parts[2].Equals("reset", StringComparison.OrdinalIgnoreCase))
                        Reply(steamId, QuestReset(string.Join(" ", parts, 3, parts.Length - 3)));
                    else Reply(steamId, "/econ quest reset <questline name>");
                    break;
                case "clear":
                    Reply(steamId, "Removed " + ClearUntaken() + " untaken mod contract(s). Taken ones run to the end.");
                    break;
                default:
                    Reply(steamId, "/econ status | reload | refresh | clear | jobboard [write [force]] | quests | quest reset <name>");
                    break;
            }
        }

        string Status()
        {
            int qualifying = 0;
            foreach (var b in Blocks) if (Qualifies(b)) qualifying++;
            int random = 0, hand = 0, active = 0;
            foreach (var t in State.Contracts.Values)
            {
                if (t.Random) random++; else hand++;
                if (MyAPIGateway.ContractSystem.IsContractActive(t.ContractId)) active++;
            }
            return "Contracts " + Config.Contracts + ", funding " + Config.Funding + ". Contract blocks " + Blocks.Count + ", in use " + qualifying +
                ". Open mod contracts: " + random + " random, " + hand + " hand-placed, " + active + " taken. Finished " + State.Finished +
                ", failed " + State.Failed + ", credits created " + State.Minted.ToString("N0") +
                ". Last check " + (lastRefreshUtc == default(DateTime) ? "not yet" : lastRefreshMs.ToString("0.0") + " ms") + ".";
        }
    }

    // Every contract block registers itself, so the mod never searches the world for them.
    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_ContractBlock), false)]
    public class ContractBlockLogic : MyGameLogicComponent
    {
        IMyTerminalBlock block;

        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            block = Entity as IMyTerminalBlock;
            NeedsUpdate |= MyEntityUpdateEnum.BEFORE_NEXT_FRAME;
        }

        public override void UpdateOnceBeforeFrame()
        {
            if (block == null || block.CubeGrid == null || block.CubeGrid.Physics == null) return; // projections
            if (EconomySession.Instance != null) EconomySession.Instance.Register(block);
        }

        public override void Close()
        {
            if (block != null && EconomySession.Instance != null) EconomySession.Instance.Unregister(block);
        }
    }
}
