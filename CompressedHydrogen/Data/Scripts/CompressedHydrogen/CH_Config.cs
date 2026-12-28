using VRage.Game;
using VRage.ObjectBuilders;

namespace CompressedHydrogen
{
    /// <summary>
    /// Balance values and IDs in one place. Compressor output and ice consumption are
    /// defined in CH_CubeBlocks.sbc (IceConsumptionPerSecond x IceToGasRatio).
    /// The additive gas (AdditiveName, AdditiveId, AdditivePerHP) is in CH_Variant.cs, which Stage-Mod.ps1
    /// copies in from Variants\TDU or Variants\Vanilla.
    /// </summary>
    public static partial class CH_Config
    {
        public const string CompressorSubtype = "CH_HydrogenCompressor";
        // The valve (1x1x2 inline housing). The subtype name is kept from when there were two variants.
        public const string ValveSubtype = "CH_HighPressureValveInline";
        public const string TankSubtype = "CH_HighPressureTankSmall";

        public static bool IsValve(string subtype)
        {
            return subtype == ValveSubtype;
        }

        public static readonly MyDefinitionId HighPressureId = MyDefinitionId.Parse("MyObjectBuilder_GasProperties/HighPressureHydrogen");
        public static readonly MyDefinitionId HydrogenId = MyDefinitionId.Parse("MyObjectBuilder_GasProperties/Hydrogen");
        // Gas rates, valve flow and block values an admin can change live in CH_Settings (CH_Settings.Current).

        /// <summary>How often (in Update10 steps) the tank lists are rebuilt. 10 = every ~1.7 s.</summary>
        public const int RescanEvery = 10;

        /// <summary>Length of one Update10 step in seconds.</summary>
        public const double StepSeconds = 10.0 / 60.0;
    }
}
