using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.Common.ObjectBuilders;
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI;
using VRage.Game.Components;
using VRage.ModAPI;
using VRage.ObjectBuilders;

namespace CompressedHydrogen
{
    /// <summary>
    /// Valve logic. The block is technically a hydrogen tank, but acts as a "window" onto the
    /// connected HP tanks: its fill level is kept in sync with theirs. Whatever thrusters and
    /// engines draw from it is measured and taken from the HP tanks.
    ///
    /// As a result the HUD hydrogen gauge (and any PB script reading hydrogen tanks) shows the
    /// HP reserve instead of a small, constantly fluctuating buffer.
    /// </summary>
    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_OxygenTank), false, CH_Config.ValveSubtype)]
    public class CH_Valve : MyGameLogicComponent
    {
        IMyGasTank m_block;
        MyResourceSourceComponent m_source;
        MyResourceSinkComponent m_sink;

        readonly List<IMyGasTank> m_hpTanks = new List<IMyGasTank>();
        int m_step;

        double m_hpAvailable, m_hpCapacity;
        double m_lastSetLiters = -1; // fill level last set by the script (-1 = never)
        double m_debt;               // drawn but not yet taken from the HP tanks
        double m_lastFlow;           // L/s during the last step (server only)

        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            m_block = (IMyGasTank)Entity;
            NeedsUpdate |= MyEntityUpdateEnum.BEFORE_NEXT_FRAME;
        }

        public override void UpdateOnceBeforeFrame()
        {
            if (m_block.CubeGrid?.Physics == null)
                return;

            m_source = m_block.Components.Get<MyResourceSourceComponent>();
            m_sink = m_block.Components.Get<MyResourceSinkComponent>();
            ApplyResourceLimits();

            m_block.AppendingCustomInfo += AppendInfo;
            NeedsUpdate |= MyEntityUpdateEnum.EACH_10TH_FRAME;
        }

        /// <summary>
        /// Output: vanilla limits tanks to 5 % of their capacity per second; the valve uses its own throughput.
        /// Input: blocked. Otherwise e.g. an O2/H2 generator could pump into the valve and the gas would be lost.
        /// </summary>
        void ApplyResourceLimits()
        {
            if (m_source != null)
                m_source.SetMaxOutputByType(CH_Config.HydrogenId, (float)CH_Settings.Current.ValveMaxLitersPerSecond);

            if (m_sink != null)
            {
                m_sink.SetRequiredInputFuncByType(CH_Config.HydrogenId, NoGasInput);
                m_sink.Update();
            }
        }

        static float NoGasInput()
        {
            return 0f;
        }

        public override void UpdateAfterSimulation10()
        {
            if (m_block.Closed)
                return;

            if (m_step++ % CH_Config.RescanEvery == 0)
            {
                CH_Tanks.Collect(m_block, CH_Config.HighPressureId, m_hpTanks);
                ApplyResourceLimits();
                m_block.RefreshCustomInfo();
            }

            if (!MyAPIGateway.Multiplayer.IsServer)
            {
                m_hpAvailable = CH_Tanks.Available(m_hpTanks);
                m_hpCapacity = CH_Tanks.Capacity(m_hpTanks);
                return;
            }

            double dt = CH_Config.StepSeconds;
            double capacity = m_block.Capacity;
            if (capacity <= 0)
                return;

            // 1. How much did thrusters/engines draw since the last step?
            double current = m_block.FilledRatio * capacity;
            double consumed = m_lastSetLiters >= 0 ? Math.Max(0, m_lastSetLiters - current) : 0;
            m_lastFlow = consumed / dt;

            // 2. Take that amount from the HP tanks.
            m_debt += consumed / CH_Settings.Current.HydrogenPerHP;
            m_debt -= CH_Tanks.Drain(m_hpTanks, m_debt);

            // 3. Sync the valve's fill level to the HP tanks.
            m_hpAvailable = Math.Max(0, CH_Tanks.Available(m_hpTanks) - m_debt);
            m_hpCapacity = CH_Tanks.Capacity(m_hpTanks);

            double target = 0;
            if (m_block.IsFunctional && m_hpCapacity > 0)
            {
                target = m_hpAvailable / m_hpCapacity * capacity;
                // Never offer more than the HP tanks actually hold.
                target = Math.Min(target, m_hpAvailable * CH_Settings.Current.HydrogenPerHP);
            }

            if (Math.Abs(target - current) > 0.5)
                m_block.ChangeFilledRatio(Math.Min(1.0, target / capacity), true);
            m_lastSetLiters = target;
        }

        void AppendInfo(IMyTerminalBlock block, StringBuilder sb)
        {
            sb.AppendLine();
            sb.AppendLine("-- Compressed Hydrogen --");
            sb.Append("High pressure tanks: ").Append(m_hpTanks.Count).Append(" (")
              .Append((m_hpAvailable / 1000).ToString("0.0")).Append(" / ")
              .Append((m_hpCapacity / 1000).ToString("0.0")).AppendLine(" kL)");
            sb.Append("Max. throughput: ").Append(CH_Settings.Current.ValveMaxLitersPerSecond.ToString("0")).AppendLine(" L/s");
            if (MyAPIGateway.Multiplayer.IsServer)
                sb.Append("Current flow: ").Append(m_lastFlow.ToString("0")).AppendLine(" L/s");
            sb.AppendLine("Fill level shows the connected high pressure tanks.");
        }

        public override void Close()
        {
            if (m_block != null)
                m_block.AppendingCustomInfo -= AppendInfo;
        }
    }
}
