using System;

namespace UpgradableShipTools
{
    /// <summary>
    /// Balance numbers. One "step" is the effect of one vanilla upgrade module; modded modules that use the
    /// same upgrade names count as their share of a vanilla module. Each tool has 8 ports (2 per module), so at most four steps per type.
    /// </summary>
    public static class Rules
    {
        public const string Productivity = "Productivity";
        public const string Effectiveness = "Effectiveness";
        public const string PowerEfficiency = "PowerEfficiency";

        // What a vanilla module adds per connected port (CubeBlocks_Production.sbc, game 1.211). The game applies a
        // module once for each of its ports that touches one of ours; a large module has 2, so a module counts twice.
        public const float PortsPerModule = 2f;
        public const float VanillaSpeedModule = 0.5f;            // Productivity, additive
        public const float VanillaYieldModule = 1.0905077f;      // Effectiveness, multiplicative
        public const float VanillaPowerModule = 1.2228445f;      // PowerEfficiency, multiplicative

        public const float MaxSteps = 4f;

        public const float SpeedPerStep = 0.25f;       // all tools: +25% work speed per Speed module
        public const float DrillYieldPerStep = 0.15f;  // drill: +15% ore per Yield module
        public const float RangePerStep = 0.25f;       // welder/grinder: +25% reach per Yield module
        public const float PowerSavingPerStep = 0.8f;  // all tools: x0.8 power per Power module
        public const float SpeedPowerCost = 0.5f;      // +50% power per Speed module
        public const float YieldPowerCost = 0.3f;      // +30% power per Yield module

        public static float SpeedSteps(float productivity)
        {
            return Clamp(productivity / VanillaSpeedModule / PortsPerModule);
        }

        public static float YieldSteps(float effectiveness)
        {
            return effectiveness <= 1f ? 0f : Clamp((float)(Math.Log(effectiveness) / Math.Log(VanillaYieldModule) / PortsPerModule));
        }

        public static float PowerSteps(float powerEfficiency)
        {
            return powerEfficiency <= 1f ? 0f : Clamp((float)(Math.Log(powerEfficiency) / Math.Log(VanillaPowerModule) / PortsPerModule));
        }

        public static float PowerMultiplier(float speed, float yield, float power)
        {
            return (1f + SpeedPowerCost * speed) * (1f + YieldPowerCost * yield) * (float)Math.Pow(PowerSavingPerStep, power);
        }

        static float Clamp(float steps)
        {
            if (float.IsNaN(steps) || steps < 0f) return 0f;
            return steps > MaxSteps ? MaxSteps : steps;
        }
    }
}
