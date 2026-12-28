using VRage.Game;

namespace CompressedHydrogen
{
    // Vanilla variant: no other mods needed. Oxygen replaces TDU's Caisirium.
    public static partial class CH_Config
    {
        public const string Variant = "Vanilla";

        /// <summary>Gas the compressor uses up besides hydrogen.</summary>
        public const string AdditiveName = "Oxygen";
        public static readonly MyDefinitionId AdditiveId = MyDefinitionId.Parse("MyObjectBuilder_GasProperties/Oxygen");

        /// <summary>Liters of additive per liter of HP gas. 0.1 = a full HP tank (45,000 L) costs 4,500 L.</summary>
        public const double AdditivePerHP = 0.1;
    }
}
