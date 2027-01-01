using System;
using System.Collections.Generic;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Game.ModAPI.Ingame.Utilities;

namespace EconomyMod
{
    public enum ContractMode { Off, HandPlaced, Random, Both }
    public enum FundingMode { SimpleStore, OwnerBudget }

    // The server's settings file, EconomyMod.ini in the world's Storage folder.
    // Written with the defaults on first load; admins edit it, then /econ reload (or restart).
    public class EconomyConfig
    {
        public const string FileName = "EconomyMod.ini";

        public ContractMode Contracts = ContractMode.Both;
        public string Tag = "[Contracts]";
        public HashSet<string> FactionTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public bool PlayerOwnedBlocks = false;
        public bool CapHandPlacedPays = true;
        public int RefreshMinutes = 10;
        public int MaxNewPerRefresh = 20;
        public int DurationMinutes = 120;
        public int CollateralPercent = 0;
        public int Reputation = 1;

        public int MaxRandomPerBlock = 3;
        public double RotateHours = 6;
        public bool RandomAcquisition = true;
        public bool RandomHauling = true;
        public long MinReward = 20000;
        public long MaxReward = 300000;
        public double AcquisitionMultiplier = 1.5;
        public double MaxVolumeLitres = 20000;
        public double HaulingMinKm = 2;
        public double HaulingMaxKm = 60;
        public long HaulingBase = 20000;
        public long HaulingPerKm = 2500;
        public List<MyDefinitionId> Items = new List<MyDefinitionId>();

        public FundingMode Funding = FundingMode.SimpleStore;

        public Dictionary<MyDefinitionId, long> Prices = new Dictionary<MyDefinitionId, long>();
        public double StoreCapPercent = 75;

        public int JobCount = 12;
        public int JobShow = 4;
        public double JobRotateHours = 24;
        public double JobCooldownHours = 12;
        public int JobClaims = 1;
        public int JobItemsMax = 2;
        public long JobMinPays = 50000;
        public long JobMaxPays = 500000;
        public double JobPayMultiplier = 0.75;
        public double JobRange = 250;
        public double JobMaxVolumeLitres = 30000;

        public readonly List<string> Errors = new List<string>();

        const string DefaultItems =
            "Component/SteelPlate, Component/InteriorPlate, Component/Construction, Component/MetalGrid, " +
            "Component/SmallTube, Component/LargeTube, Component/Motor, Component/Computer, Component/Display, " +
            "Component/BulletproofGlass, Component/Girder, Component/Thrust, Component/Reactor, Component/PowerCell, " +
            "Component/SolarCell, Component/Detector, Component/RadioCommunication, Component/Medical, " +
            "Component/Superconductor, Component/GravityGenerator, Component/Explosives, " +
            "Ingot/Iron, Ingot/Nickel, Ingot/Silicon, Ingot/Cobalt, Ingot/Magnesium, Ingot/Silver, Ingot/Gold, " +
            "Ingot/Platinum, Ingot/Uranium";

        public static string DefaultText()
        {
            return
"; ECONOMY MOD SETTINGS (this server only)\n" +
";\n" +
"; Lines starting with ; are notes and are ignored. Keep notes on their own line.\n" +
"; Edit, save, then type  /econ reload  as an admin (or restart the server).\n" +
"; Delete this file to get the defaults back.\n" +
"\n" +
"[Contracts]\n" +
"; Off | HandPlaced | Random | Both\n" +
";  HandPlaced = contracts written in a contract block's Custom Data (see the README)\n" +
";  Random     = the mod makes contracts on its own\n" +
"Mode=Both\n" +
"; Contract blocks whose name contains this text get mod contracts\n" +
"Tag=[Contracts]\n" +
"; Optional: also every contract block owned by these factions (tags, separated by commas)\n" +
"FactionTags=\n" +
"; Allow blocks owned by players (their own money pays the rewards). NPC-owned blocks are always allowed.\n" +
"PlayerOwnedBlocks=false\n" +
"; Lower a hand-placed or questline acquisition's Pays to StoreCapPercent of the cheapest store price for the same items\n" +
"CapHandPlacedPays=true\n" +
"; How often the mod checks the blocks and posts new contracts (minutes)\n" +
"RefreshMinutes=10\n" +
"; At most this many new contracts per check, over all blocks\n" +
"MaxNewPerRefresh=20\n" +
"; Time a player has once they accept (minutes)\n" +
"DurationMinutes=120\n" +
"; Deposit the player pays on accept, as a percent of the reward (given back when they finish)\n" +
"CollateralPercent=0\n" +
"; Reputation with the block owner's faction for finishing\n" +
"Reputation=1\n" +
"\n" +
"[Random]\n" +
"; Random contracts open at the same time on one block\n" +
"MaxPerBlock=3\n" +
"; Remove a random contract nobody took after this many hours (a new one replaces it)\n" +
"RotateHours=6\n" +
"Acquisition=true\n" +
"Hauling=true\n" +
"; Rewards are picked between these (credits)\n" +
"MinReward=20000\n" +
"MaxReward=300000\n" +
"; Acquisition: reward = item price x amount x this\n" +
"AcquisitionMultiplier=1.5\n" +
"; Acquisition: most cargo one contract asks for (litres)\n" +
"MaxVolumeLitres=20000\n" +
"; Hauling: only between tagged blocks with the same owner, this far apart (km)\n" +
"HaulingMinKm=2\n" +
"HaulingMaxKm=60\n" +
"; Hauling: reward = HaulingBase + HaulingPerKm x distance\n" +
"HaulingBase=20000\n" +
"HaulingPerKm=2500\n" +
"; Items random acquisition contracts ask for: Type/Name, separated by commas\n" +
"Items=" + DefaultItems + "\n" +
"\n" +
"[Funding]\n" +
"; SimpleStore = like Simple Store: the mod gives an NPC owner the reward before posting, so only finished\n" +
";               contracts add money to the server. Player-owned blocks are never topped up.\n" +
"; OwnerBudget = the reward comes from the block owner's real balance; keep NPC owners funded yourself.\n" +
"Mode=SimpleStore\n" +
"\n" +
"[Prices]\n" +
"; Item prices used for rewards (and later for Job Board exports). Left out = the game's own minimal price.\n" +
"; Example:\n" +
"; Component/SteelPlate=60\n" +
"; Never pay more per item than this percent of the cheapest store selling it (0 = no cap),\n" +
"; so buying an item and handing it in always loses money\n" +
"StoreCapPercent=75\n" +
"\n" +
"[JobBoard]\n" +
"; For  /econ jobboard : writes generated delivery jobs into a Judge's Job Board block near you\n" +
"; Jobs in the pool, and how many the board shows at once\n" +
"Jobs=12\n" +
"Show=4\n" +
"RotateHours=24\n" +
"CooldownHours=12\n" +
"Claims=1\n" +
"; Most different items one job asks for\n" +
"ItemsPerJob=2\n" +
"MinPays=50000\n" +
"MaxPays=500000\n" +
"; Job pays = item price x this (Judge's own list suggests 75%), capped by StoreCapPercent\n" +
"PayMultiplier=0.75\n" +
"MaxVolumeLitres=30000\n" +
"Range=250\n" +
"\n" +
"[Stores]\n" +
"; LeaveAlone = hand-placed stores are not touched (the only option for now)\n" +
"Mode=LeaveAlone\n";
        }

        public static EconomyConfig Load()
        {
            string text = null;
            try
            {
                if (MyAPIGateway.Utilities.FileExistsInWorldStorage(FileName, typeof(EconomySession)))
                {
                    using (var r = MyAPIGateway.Utilities.ReadFileInWorldStorage(FileName, typeof(EconomySession)))
                        text = r.ReadToEnd();
                }
                else
                {
                    text = DefaultText();
                    using (var w = MyAPIGateway.Utilities.WriteFileInWorldStorage(FileName, typeof(EconomySession)))
                        w.Write(text);
                    EconomySession.Log("Wrote default " + FileName);
                }
            }
            catch (Exception e) { EconomySession.Log("Config read failed: " + e.Message); }

            var config = Parse(text ?? DefaultText());
            foreach (var error in config.Errors) EconomySession.Log("Config: " + error);
            return config;
        }

        public static EconomyConfig Parse(string text)
        {
            var c = new EconomyConfig();
            var ini = new MyIni();
            MyIniParseResult result;
            if (!ini.TryParse(text, out result))
            {
                c.Errors.Add("could not read the file (" + result.ToString() + "), using defaults");
                ini.TryParse(DefaultText());
            }

            c.Contracts = Enum(ini, "Contracts", "Mode", c.Contracts, c.Errors);
            c.Tag = ini.Get("Contracts", "Tag").ToString(c.Tag).Trim();
            foreach (var tag in ini.Get("Contracts", "FactionTags").ToString("").Split(','))
                if (tag.Trim().Length > 0) c.FactionTags.Add(tag.Trim());
            c.PlayerOwnedBlocks = ini.Get("Contracts", "PlayerOwnedBlocks").ToBoolean(c.PlayerOwnedBlocks);
            c.CapHandPlacedPays = ini.Get("Contracts", "CapHandPlacedPays").ToBoolean(c.CapHandPlacedPays);
            c.RefreshMinutes = Math.Max(1, ini.Get("Contracts", "RefreshMinutes").ToInt32(c.RefreshMinutes));
            c.MaxNewPerRefresh = Math.Max(1, ini.Get("Contracts", "MaxNewPerRefresh").ToInt32(c.MaxNewPerRefresh));
            c.DurationMinutes = Math.Max(0, ini.Get("Contracts", "DurationMinutes").ToInt32(c.DurationMinutes));
            c.CollateralPercent = Math.Max(0, Math.Min(100, ini.Get("Contracts", "CollateralPercent").ToInt32(c.CollateralPercent)));
            c.Reputation = Math.Max(0, ini.Get("Contracts", "Reputation").ToInt32(c.Reputation));

            c.MaxRandomPerBlock = Math.Max(0, ini.Get("Random", "MaxPerBlock").ToInt32(c.MaxRandomPerBlock));
            c.RotateHours = Math.Max(0, ini.Get("Random", "RotateHours").ToDouble(c.RotateHours));
            c.RandomAcquisition = ini.Get("Random", "Acquisition").ToBoolean(c.RandomAcquisition);
            c.RandomHauling = ini.Get("Random", "Hauling").ToBoolean(c.RandomHauling);
            c.MinReward = Math.Max(1, Long(ini, "Random", "MinReward", c.MinReward));
            c.MaxReward = Math.Max(c.MinReward, Long(ini, "Random", "MaxReward", c.MaxReward));
            c.AcquisitionMultiplier = Math.Max(0.01, ini.Get("Random", "AcquisitionMultiplier").ToDouble(c.AcquisitionMultiplier));
            c.MaxVolumeLitres = Math.Max(1, ini.Get("Random", "MaxVolumeLitres").ToDouble(c.MaxVolumeLitres));
            c.HaulingMinKm = Math.Max(0, ini.Get("Random", "HaulingMinKm").ToDouble(c.HaulingMinKm));
            c.HaulingMaxKm = Math.Max(c.HaulingMinKm, ini.Get("Random", "HaulingMaxKm").ToDouble(c.HaulingMaxKm));
            c.HaulingBase = Math.Max(0, Long(ini, "Random", "HaulingBase", c.HaulingBase));
            c.HaulingPerKm = Math.Max(0, Long(ini, "Random", "HaulingPerKm", c.HaulingPerKm));
            foreach (var item in ini.Get("Random", "Items").ToString(DefaultItems).Split(','))
            {
                if (item.Trim().Length == 0) continue;
                MyDefinitionId id;
                if (TryItem(item, out id)) c.Items.Add(id);
                else c.Errors.Add("unknown item in [Random] Items: " + item.Trim());
            }

            c.Funding = Enum(ini, "Funding", "Mode", c.Funding, c.Errors);

            c.JobCount = Math.Max(1, Math.Min(50, ini.Get("JobBoard", "Jobs").ToInt32(c.JobCount)));
            c.JobShow = Math.Max(0, ini.Get("JobBoard", "Show").ToInt32(c.JobShow));
            c.JobRotateHours = Math.Max(0, ini.Get("JobBoard", "RotateHours").ToDouble(c.JobRotateHours));
            c.JobCooldownHours = Math.Max(0, ini.Get("JobBoard", "CooldownHours").ToDouble(c.JobCooldownHours));
            c.JobClaims = Math.Max(1, ini.Get("JobBoard", "Claims").ToInt32(c.JobClaims));
            c.JobItemsMax = Math.Max(1, Math.Min(5, ini.Get("JobBoard", "ItemsPerJob").ToInt32(c.JobItemsMax)));
            c.JobMinPays = Math.Max(1, Long(ini, "JobBoard", "MinPays", c.JobMinPays));
            c.JobMaxPays = Math.Max(c.JobMinPays, Long(ini, "JobBoard", "MaxPays", c.JobMaxPays));
            c.JobPayMultiplier = Math.Max(0.01, ini.Get("JobBoard", "PayMultiplier").ToDouble(c.JobPayMultiplier));
            c.JobMaxVolumeLitres = Math.Max(1, ini.Get("JobBoard", "MaxVolumeLitres").ToDouble(c.JobMaxVolumeLitres));
            c.JobRange = Math.Max(1, ini.Get("JobBoard", "Range").ToDouble(c.JobRange));

            var keys = new List<MyIniKey>();
            ini.GetKeys("Prices", keys);
            foreach (var key in keys)
            {
                if (key.Name.Equals("StoreCapPercent", StringComparison.OrdinalIgnoreCase)) { c.StoreCapPercent = Math.Max(0, ini.Get(key).ToDouble(c.StoreCapPercent)); continue; }
                MyDefinitionId id;
                long price;
                if (!TryItem(key.Name, out id)) { c.Errors.Add("unknown item in [Prices]: " + key.Name); continue; }
                if (!long.TryParse(ini.Get(key).ToString("").Replace(",", "").Trim(), out price) || price < 0)
                {
                    c.Errors.Add("bad price for " + key.Name);
                    continue;
                }
                c.Prices[id] = price;
            }
            return c;
        }

        // "Component/SteelPlate" -> the item's definition id, only if the game knows the item.
        public static bool TryItem(string text, out MyDefinitionId id)
        {
            text = (text ?? "").Trim();
            if (!text.StartsWith("MyObjectBuilder_")) text = "MyObjectBuilder_" + text;
            if (!MyDefinitionId.TryParse(text, out id)) return false;
            return ItemDef(id) != null;
        }

        // GetPhysicalItemDefinition returns some other item (and logs a critical line) for an unknown id.
        internal static Sandbox.Definitions.MyPhysicalItemDefinition ItemDef(MyDefinitionId id)
        {
            Sandbox.Definitions.MyPhysicalItemDefinition def;
            return Sandbox.Definitions.MyDefinitionManager.Static.TryGetPhysicalItemDefinition(id, out def) ? def : null;
        }

        static long Long(MyIni ini, string section, string key, long fallback)
        {
            long value;
            return long.TryParse(ini.Get(section, key).ToString("").Replace(",", "").Trim(), out value) ? value : fallback;
        }

        static T Enum<T>(MyIni ini, string section, string key, T fallback, List<string> errors) where T : struct
        {
            string text = ini.Get(section, key).ToString("").Trim();
            if (text.Length == 0) return fallback;
            T value;
            if (System.Enum.TryParse(text, true, out value)) return value;
            errors.Add("bad [" + section + "] " + key + "=" + text + ", using " + fallback);
            return fallback;
        }
    }
}
