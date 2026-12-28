using System;
using System.Collections.Generic;
using Sandbox.Definitions;
using Sandbox.ModAPI;
using VRage.Game;
using VRage.Game.ModAPI;

namespace CompressedHydrogen
{
    /// <summary>
    /// Finds gas tanks that are conveyor-connected to a block and draws gas from them.
    /// </summary>
    public static class CH_Tanks
    {
        static readonly List<IMyGasTank> s_all = new List<IMyGasTank>();

        /// <summary>
        /// Fills <paramref name="result"/> with all working, non-stockpiling tanks of gas
        /// <paramref name="gasId"/> that are conveyor-connected to <paramref name="origin"/>.
        /// </summary>
        public static void Collect(IMyTerminalBlock origin, MyDefinitionId gasId, List<IMyGasTank> result, bool excludeValves = false)
        {
            result.Clear();
            var originInv = origin.GetInventory();
            if (originInv == null)
                return;

            var gts = MyAPIGateway.TerminalActionsHelper.GetTerminalSystemForGrid(origin.CubeGrid);
            if (gts == null)
                return;

            s_all.Clear();
            gts.GetBlocksOfType(s_all);
            foreach (var tank in s_all)
            {
                if (tank == origin || tank.Closed)
                    continue;
                if (excludeValves && CH_Config.IsValve(tank.BlockDefinition.SubtypeName))
                    continue;
                if (StoredGas(tank) != gasId)
                    continue;

                var inv = tank.GetInventory();
                if (inv == null || !originInv.IsConnectedTo(inv))
                    continue;

                result.Add(tank);
            }
            s_all.Clear();
        }

        public static MyDefinitionId StoredGas(IMyGasTank tank)
        {
            var def = tank.SlimBlock.BlockDefinition as MyGasTankDefinition;
            return def != null ? def.StoredGasId : default(MyDefinitionId);
        }

        static bool Usable(IMyGasTank tank)
        {
            return !tank.Closed && tank.IsWorking && !tank.Stockpile;
        }

        /// <summary>Total gas available for drawing, in liters.</summary>
        public static double Available(List<IMyGasTank> tanks)
        {
            double sum = 0;
            foreach (var tank in tanks)
                if (Usable(tank))
                    sum += tank.FilledRatio * tank.Capacity;
            return sum;
        }

        /// <summary>Total capacity of all usable tanks, in liters.</summary>
        public static double Capacity(List<IMyGasTank> tanks)
        {
            double sum = 0;
            foreach (var tank in tanks)
                if (Usable(tank))
                    sum += tank.Capacity;
            return sum;
        }

        /// <summary>
        /// Draws up to <paramref name="liters"/> from the tanks (call on the server only).
        /// Returns the amount actually drawn.
        /// </summary>
        public static double Drain(List<IMyGasTank> tanks, double liters)
        {
            double taken = 0;
            foreach (var tank in tanks)
            {
                if (liters - taken <= 0)
                    break;
                if (!Usable(tank) || tank.Capacity <= 0)
                    continue;

                double inTank = tank.FilledRatio * tank.Capacity;
                double take = Math.Min(inTank, liters - taken);
                if (take <= 0)
                    continue;

                tank.ChangeFilledRatio((inTank - take) / tank.Capacity, true);
                taken += take;
            }
            return taken;
        }
    }
}
