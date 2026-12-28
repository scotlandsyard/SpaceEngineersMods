using System;
using Sandbox.Definitions;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Game.Components;

namespace CompressedHydrogen
{
    /// <summary>
    /// Loads the server settings and applies them to the block definitions before any block is created.
    /// Server (and single player): reads CompressedHydrogen.xml from the world's mod storage, writing the defaults
    /// if it's missing, and puts the values in a world variable. World variables are part of the world data every
    /// client downloads on join, so clients read the same values in their own LoadData, before their blocks load.
    /// </summary>
    [MySessionComponentDescriptor(MyUpdateOrder.NoUpdate)]
    public class CH_Session : MySessionComponentBase
    {
        const string FileName = "CompressedHydrogen.xml";
        const string VariableName = "CompressedHydrogen.Settings";

        static readonly MyDefinitionId CompressorId = MyDefinitionId.Parse("MyObjectBuilder_OxygenGenerator/" + CH_Config.CompressorSubtype);
        static readonly MyDefinitionId TankId = MyDefinitionId.Parse("MyObjectBuilder_OxygenTank/" + CH_Config.TankSubtype);
        static readonly MyDefinitionId ValveId = MyDefinitionId.Parse("MyObjectBuilder_OxygenTank/" + CH_Config.ValveSubtype);

        public override void LoadData()
        {
            CH_Settings settings = null;
            try
            {
                if (MyAPIGateway.Multiplayer.IsServer)
                {
                    settings = LoadFromFile();
                }
                else
                {
                    string xml;
                    if (MyAPIGateway.Utilities.GetVariable(VariableName, out xml) && !string.IsNullOrEmpty(xml))
                        settings = MyAPIGateway.Utilities.SerializeFromXML<CH_Settings>(xml);
                    else
                        Log("no settings from the server; using defaults");
                }
            }
            catch (Exception e)
            {
                Log("reading the settings failed, using defaults: " + e.Message);
            }

            if (settings == null)
                settings = new CH_Settings();
            settings.Validate(Log);

            if (MyAPIGateway.Multiplayer.IsServer)
                MyAPIGateway.Utilities.SetVariable(VariableName, MyAPIGateway.Utilities.SerializeToXML(settings));

            CH_Settings.Current = settings;
            Apply(settings);
        }

        protected override void UnloadData()
        {
            CH_Settings.Current = new CH_Settings();
        }

        /// <summary>Reads the admin's file; writes the defaults (with help text) if there is none. Server only.</summary>
        static CH_Settings LoadFromFile()
        {
            if (MyAPIGateway.Utilities.FileExistsInWorldStorage(FileName, typeof(CH_Session)))
            {
                string text;
                using (var reader = MyAPIGateway.Utilities.ReadFileInWorldStorage(FileName, typeof(CH_Session)))
                    text = reader.ReadToEnd();
                // A broken file is left alone (the admin may be editing it); the defaults are used meanwhile.
                return MyAPIGateway.Utilities.SerializeFromXML<CH_Settings>(text);
            }

            var defaults = new CH_Settings();
            string xml = MyAPIGateway.Utilities.SerializeToXML(defaults);
            int declarationEnd = xml.IndexOf("?>");
            string comment = "<!--" + CH_Settings.FileHelp + "-->";
            xml = declarationEnd >= 0
                ? xml.Substring(0, declarationEnd + 2) + "\r\n" + comment + xml.Substring(declarationEnd + 2)
                : comment + "\r\n" + xml;
            using (var writer = MyAPIGateway.Utilities.WriteFileInWorldStorage(FileName, typeof(CH_Session)))
                writer.Write(xml);
            Log("wrote default settings to the world storage (" + FileName + ")");
            return defaults;
        }

        /// <summary>Changes the block definitions. Runs before blocks are created, so every block uses the new values.</summary>
        static void Apply(CH_Settings s)
        {
            var compressor = MyDefinitionManager.Static.GetCubeBlockDefinition(CompressorId) as MyOxygenGeneratorDefinition;
            if (compressor != null)
            {
                compressor.IceConsumptionPerSecond = s.CompressorIcePerSecond;
                compressor.OperationalPowerConsumption = s.CompressorPowerMW;
                if (compressor.ProducedGases != null)
                {
                    for (int i = 0; i < compressor.ProducedGases.Count; i++)
                    {
                        var gas = compressor.ProducedGases[i];
                        if (gas.Id != CH_Config.HighPressureId)
                            continue;
                        gas.IceToGasRatio = s.CompressorIceToGasRatio;
                        compressor.ProducedGases[i] = gas;
                    }
                }
            }
            else
            {
                Log("compressor definition not found");
            }

            var tank = MyDefinitionManager.Static.GetCubeBlockDefinition(TankId) as MyGasTankDefinition;
            if (tank != null)
            {
                tank.Capacity = s.TankCapacityLiters;
                tank.GasExplosionNeededVolumeToReachMaxRadius = s.TankCapacityLiters;
                tank.GasExplosionMaxRadius = s.TankExplosionMaxRadius;
                tank.GasExplosionDamageMultiplier = s.TankExplosionDamagePerLiter;
                tank.LeakPercent = s.TankLeakPercent;
            }
            else
            {
                Log("tank definition not found");
            }

            // G menu / block info texts, written from the values in use so they match the server's settings.
            if (compressor != null)
                compressor.DescriptionString = CompressorDescription(s);
            if (tank != null)
                tank.DescriptionString = "Stores " + Liters(s.TankCapacityLiters) + " of High Pressure Hydrogen from a Hydrogen Compressor. "
                    + "Thrusters cannot use it directly; a High Pressure Valve converts it back to hydrogen. "
                    + "Handle with care: a full tank explodes violently (radius up to " + s.TankExplosionMaxRadius.ToString("0.#") + " m).";
            var valve = MyDefinitionManager.Static.GetCubeBlockDefinition(ValveId);
            if (valve != null)
                valve.DescriptionString = "Inline valve in a closed housing, conveyor ports on both ends. Releases High Pressure Hydrogen from connected "
                    + "high pressure tanks as regular hydrogen, up to " + Liters(s.ValveMaxLitersPerSecond) + "/s ("
                    + s.HydrogenPerHP.ToString("0.##") + " L of hydrogen per L of HP gas). Its fill level mirrors the connected "
                    + "high pressure tanks. Larger ships need several valves.";
        }

        static string CompressorDescription(CH_Settings s)
        {
            double output = s.CompressorIcePerSecond * s.CompressorIceToGasRatio;
            string uses = s.HydrogenPerHP.ToString("0.##") + " L of hydrogen";
            if (s.AdditivePerHP > 0)
                uses += " and " + s.AdditivePerHP.ToString("0.###") + " L of " + CH_Config.AdditiveName.ToLowerInvariant();
            string power = s.CompressorPowerMW >= 1000
                ? (s.CompressorPowerMW / 1000).ToString("0.##") + " GW"
                : s.CompressorPowerMW.ToString("0.##") + " MW";
            return "Compresses hydrogen into High Pressure Hydrogen for small grid high pressure tanks. Output: up to "
                + Liters(output) + "/s. Per liter it draws " + uses + " from connected tanks. Needs "
                + s.CompressorIcePerSecond.ToString("0.##") + " kg/s of ice for cooling and " + power + " of power while compressing.";
        }

        static string Liters(double liters)
        {
            return liters.ToString("#,0") + " L";
        }

        static void Log(string message)
        {
            VRage.Utils.MyLog.Default.WriteLineAndConsole("CompressedHydrogen: " + message);
        }
    }
}
