using VRage.Game;

namespace CompressedHydrogen
{
    // TDU variant: needs TDU Server Mod Pack v2 (workshop 3730259538) for Caisirium gas and the tank's components.
    public static partial class CH_Config
    {
        public const string Variant = "TDU";

        /// <summary>Gas the compressor uses up besides hydrogen.</summary>
        public const string AdditiveName = "Caisirium";
        public static readonly MyDefinitionId AdditiveId = MyDefinitionId.Parse("MyObjectBuilder_GasProperties/Caisirium");

        /// <summary>Liters of additive per liter of HP gas. 0.02 = a full HP tank (45,000 L) costs 900 L.</summary>
        public const double AdditivePerHP = 0.02;
    }
}
