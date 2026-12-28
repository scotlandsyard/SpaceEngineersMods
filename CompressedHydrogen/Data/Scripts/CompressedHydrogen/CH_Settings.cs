using System;

namespace CompressedHydrogen
{
    /// <summary>
    /// Values a server admin can change in the world's CompressedHydrogen.xml (see CH_Session). The defaults here
    /// must match CH_CubeBlocks.sbc and CH_Variant.cs. Public fields, because the file is read with XmlSerializer.
    /// </summary>
    public class CH_Settings
    {
        /// <summary>The settings in use this session (defaults until CH_Session has loaded them).</summary>
        public static CH_Settings Current = new CH_Settings();

        public int SettingsVersion = 1;

        // Gas
        public double HydrogenPerHP = 1.0;
        public double AdditivePerHP = CH_Config.AdditivePerHP;
        public double ValveMaxLitersPerSecond = 1000;

        // Hydrogen Compressor (output in L/s = CompressorIcePerSecond x CompressorIceToGasRatio)
        public float CompressorIcePerSecond = 10;
        public float CompressorIceToGasRatio = 50;
        public float CompressorPowerMW = 1000;

        // High Pressure Hydrogen Tank
        public float TankCapacityLiters = 45000;
        public float TankExplosionMaxRadius = 5;
        public float TankExplosionDamagePerLiter = 0.0003f;
        public float TankLeakPercent = 0.025f;

        /// <summary>Clamps every value into a safe range; reports each change through <paramref name="log"/>.</summary>
        public void Validate(Action<string> log)
        {
            HydrogenPerHP = Clamp("HydrogenPerHP", HydrogenPerHP, 0.1, 10, log);
            AdditivePerHP = Clamp("AdditivePerHP", AdditivePerHP, 0, 10, log);
            ValveMaxLitersPerSecond = Clamp("ValveMaxLitersPerSecond", ValveMaxLitersPerSecond, 1, 100000, log);
            CompressorIcePerSecond = (float)Clamp("CompressorIcePerSecond", CompressorIcePerSecond, 0.01, 1000, log);
            CompressorIceToGasRatio = (float)Clamp("CompressorIceToGasRatio", CompressorIceToGasRatio, 0.1, 10000, log);
            CompressorPowerMW = (float)Clamp("CompressorPowerMW", CompressorPowerMW, 0, 100000, log);
            TankCapacityLiters = (float)Clamp("TankCapacityLiters", TankCapacityLiters, 1000, 10000000, log);
            TankExplosionMaxRadius = (float)Clamp("TankExplosionMaxRadius", TankExplosionMaxRadius, 0, 50, log);
            TankExplosionDamagePerLiter = (float)Clamp("TankExplosionDamagePerLiter", TankExplosionDamagePerLiter, 0, 1, log);
            TankLeakPercent = (float)Clamp("TankLeakPercent", TankLeakPercent, 0, 1, log);
        }

        static double Clamp(string name, double value, double min, double max, Action<string> log)
        {
            if (double.IsNaN(value) || double.IsInfinity(value))
            {
                log(name + " is not a number; using " + min);
                return min;
            }
            if (value < min || value > max)
            {
                double fixedValue = Math.Max(min, Math.Min(max, value));
                log(name + " = " + value + " is outside " + min + " to " + max + "; using " + fixedValue);
                return fixedValue;
            }
            return value;
        }

        /// <summary>Help text written at the top of the settings file.</summary>
        public const string FileHelp = @"
  Compressed Hydrogen server settings. The server reads this file when the world starts; restart to apply changes.
  Players get the server's values automatically. Delete this file to get the defaults back.
  With Nexus, every sector server needs the same file in its own world.

  HydrogenPerHP               liters of hydrogen used per liter of High Pressure gas (also what the valve gives back)
  AdditivePerHP               liters of the compressor's extra gas (named in its terminal info) per liter of HP gas; 0 = none needed
  ValveMaxLitersPerSecond     most hydrogen one High Pressure Valve can release per second
  CompressorIcePerSecond      ice the compressor uses per second, in kg
  CompressorIceToGasRatio     liters of HP gas per kg of ice; output (L/s) = ice per second x this
  CompressorPowerMW           power the compressor draws while compressing, in MW
  TankCapacityLiters          High Pressure Tank capacity; existing tanks keep their fill percentage
  TankExplosionMaxRadius      explosion radius of a full tank, in meters
  TankExplosionDamagePerLiter explosion damage per liter stored
  TankLeakPercent             how fast a damaged tank leaks (0.025 = the mod's default)
";
    }
}
