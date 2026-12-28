using System;
using System.Collections.Generic;
using System.Text;
using Sandbox.Common.ObjectBuilders;
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI;
using VRage;
using VRage.Game;
using VRage.Game.GUI.TextPanel;
using VRage.Game.Components;
using VRage.Game.Entity;
using VRage.ModAPI;
using VRage.ObjectBuilders;
using VRageMath;

namespace CompressedHydrogen
{
    /// <summary>
    /// Compressor logic. The block is a gas generator that turns ice + power into HP gas.
    /// This script makes sure it only produces while hydrogen and the additive gas (Caisirium or oxygen, see CH_Variant.cs) are available,
    /// and draws both in proportion to the amount actually produced.
    /// </summary>
    [MyEntityComponentDescriptor(typeof(MyObjectBuilder_OxygenGenerator), false, CH_Config.CompressorSubtype)]
    public class CH_Compressor : MyGameLogicComponent
    {
        IMyGasGenerator m_block;
        MyResourceSourceComponent m_source;
        MyResourceSinkComponent m_sink;
        bool m_powerOk = true;
        static readonly MyDefinitionId ElectricityId = MyDefinitionId.Parse("MyObjectBuilder_GasProperties/Electricity");
        float m_definedOutput;

        readonly List<IMyGasTank> m_h2Tanks = new List<IMyGasTank>();
        readonly List<IMyGasTank> m_addTanks = new List<IMyGasTank>();
        readonly List<IMyGasTank> m_hpTanks = new List<IMyGasTank>();
        static readonly MyDefinitionId IceId = MyDefinitionId.Parse("MyObjectBuilder_Ore/Ice");
        int m_step;

        // Already produced but not yet drawn from the tanks (e.g. a source tank ran dry mid-step).
        double m_h2Debt, m_addDebt;

        // HP gas produced since the last Update10 step, added up every frame (server only).
        double m_producedSinceStep;

        double m_h2Available, m_addAvailable;
        float m_allowedOutput;

        // Spinning radiator fan (model subpart "Fan"), visual only, not on dedicated servers.
        const float FanMaxSpeed = MathHelper.TwoPi * 2.5f; // rad/s at full output
        const float FanAcceleration = 0.6f;                // spin-up/down rate (1/s), about 2 s to full speed
        MyEntitySubpart m_fan;
        Matrix m_fanRest;
        float m_fanAngle, m_fanSpeed;

        // Read by the console screen script (CH_StatusScreen).
        public string StatusText { get { return Status(); } }
        public bool IsReady { get { return m_block != null && m_source != null; } }  // false while the block is still loading
        public float CurrentOutput { get { return m_source != null ? m_source.CurrentOutputByType(CH_Config.HighPressureId) : 0f; } }
        public float DefinedOutput { get { return m_definedOutput; } }
        public double H2Available { get { return m_h2Available; } }
        public double AdditiveAvailable { get { return m_addAvailable; } }
        public int H2TankCount { get { return m_h2Tanks.Count; } }
        public int AdditiveTankCount { get { return m_addTanks.Count; } }
        /// <summary>False when the admin set AdditivePerHP to 0: the extra gas is then not needed at all.</summary>
        public bool NeedsAdditive { get { return CH_Settings.Current.AdditivePerHP > 0; } }
        public int HpTankCount { get { return m_hpTanks.Count; } }
        public double HpStored { get; private set; }
        public double HpCapacity { get; private set; }
        public double IceKg { get; private set; }

        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            m_block = (IMyGasGenerator)Entity;
            NeedsUpdate |= MyEntityUpdateEnum.BEFORE_NEXT_FRAME;
        }

        public override void UpdateOnceBeforeFrame()
        {
            if (m_block.CubeGrid?.Physics == null) // ignore projections
                return;

            m_source = m_block.Components.Get<MyResourceSourceComponent>();
            m_sink = m_block.Components.Get<MyResourceSinkComponent>();
            if (m_source == null)
                return;

            m_definedOutput = m_source.DefinedOutputByType(CH_Config.HighPressureId);
            m_source.SetMaxOutputByType(CH_Config.HighPressureId, 0f);
            m_block.AppendingCustomInfo += AppendInfo;
            SetupScreen();
            // Every frame: on the server to add up what was produced (the game produces every frame), on clients for the fan.
            NeedsUpdate |= MyEntityUpdateEnum.EACH_10TH_FRAME | MyEntityUpdateEnum.EACH_FRAME;
        }

        public override void UpdateAfterSimulation()
        {
            if (m_source == null || m_block.Closed)
                return;

            if (MyAPIGateway.Multiplayer.IsServer)
                m_producedSinceStep += m_source.CurrentOutputByType(CH_Config.HighPressureId) / 60.0;

            if (MyAPIGateway.Utilities.IsDedicated)
                return;

            // The subpart is recreated whenever the model changes (build stages, damage), so look it up again.
            if (m_fan == null || m_fan.Closed)
            {
                m_fan = null;
                MyEntitySubpart fan;
                if (!((MyEntity)Entity).Subparts.TryGetValue("Fan", out fan))
                    return;
                m_fan = fan;
                m_fanRest = fan.PositionComp.LocalMatrixRef;
            }

            float dt = 1f / 60f;
            float output = m_source.CurrentOutputByType(CH_Config.HighPressureId);
            float target = m_block.IsWorking && output > 0 && m_definedOutput > 0
                ? FanMaxSpeed * Math.Min(1f, output / m_definedOutput)
                : 0f;
            m_fanSpeed += (target - m_fanSpeed) * Math.Min(1f, FanAcceleration * dt);
            if (m_fanSpeed < 0.01f && target == 0f)
                return;

            m_fanAngle = (m_fanAngle + m_fanSpeed * dt) % MathHelper.TwoPi;
            Matrix m = Matrix.CreateRotationY(m_fanAngle) * m_fanRest;
            m_fan.PositionComp.SetLocalMatrix(ref m, null, true);
        }

        public override void UpdateAfterSimulation10()
        {
            if (m_source == null || m_block.Closed)
                return;

            if (m_step++ % CH_Config.RescanEvery == 0)
            {
                CH_Tanks.Collect(m_block, CH_Config.HydrogenId, m_h2Tanks, excludeValves: true);
                CH_Tanks.Collect(m_block, CH_Config.AdditiveId, m_addTanks);
                CH_Tanks.Collect(m_block, CH_Config.HighPressureId, m_hpTanks);
                m_block.RefreshCustomInfo();
            }

            double dt = CH_Config.StepSeconds;

            if (MyAPIGateway.Multiplayer.IsServer)
            {
                // Charge what was actually produced, frame by frame, since the last step (not a 10th-frame sample).
                double produced = m_producedSinceStep;
                m_producedSinceStep = 0;
                m_h2Debt += produced * CH_Settings.Current.HydrogenPerHP;
                m_addDebt += produced * CH_Settings.Current.AdditivePerHP;

                m_h2Debt -= CH_Tanks.Drain(m_h2Tanks, m_h2Debt);
                m_addDebt -= CH_Tanks.Drain(m_addTanks, m_addDebt);
            }

            m_h2Available = CH_Tanks.Available(m_h2Tanks) - m_h2Debt;
            m_addAvailable = CH_Tanks.Available(m_addTanks) - m_addDebt;

            // Produce no more than the next step can safely cover.
            double limit = m_definedOutput;
            limit = Math.Min(limit, m_h2Available / (CH_Settings.Current.HydrogenPerHP * dt));
            if (NeedsAdditive)
                limit = Math.Min(limit, m_addAvailable / (CH_Settings.Current.AdditivePerHP * dt));
            // While idle the generator only asks for standby power, so it counts as powered on a grid that can't
            // supply the full draw, starts, loses power and produces in bursts. Only allow output when the grid can
            // cover the full operating power.
            m_powerOk = HasFullPower();
            if (!m_powerOk)
                limit = 0;

            m_allowedOutput = limit < 1 ? 0f : (float)limit;

            m_source.SetMaxOutputByType(CH_Config.HighPressureId, m_allowedOutput);

            HpStored = CH_Tanks.Available(m_hpTanks);
            HpCapacity = CH_Tanks.Capacity(m_hpTanks);
            var inv = m_block.GetInventory();
            IceKg = inv != null ? (double)inv.GetItemAmount(IceId) : 0;
        }

        /// <summary>
        /// True when the compressor's electrical group can supply its full operating power: the group's maximum
        /// output, minus what is in use, plus what this block already gets (it is part of "in use" while running).
        /// Not the sink's IsPowerAvailable: for electricity the distributor's spare callback always returns 0.
        /// </summary>
        bool HasFullPower()
        {
            if (m_sink == null)
                return true;
            var grid = m_block.CubeGrid;
            var dist = grid != null ? grid.ResourceDistributor : null;
            if (dist == null)
                return true;
            float spare = dist.MaxAvailableResourceByType(ElectricityId, grid)
                        - dist.TotalRequiredInputByType(ElectricityId, grid)
                        + m_sink.CurrentInputByType(ElectricityId);
            return spare >= CH_Settings.Current.CompressorPowerMW * 0.999f;
        }

        /// <summary>
        /// The console screen shows the status script unless the player set it up otherwise.
        /// An unused screen (content "None", no text) is switched to the status script on load.
        /// </summary>
        void SetupScreen()
        {
            var provider = m_block as Sandbox.ModAPI.IMyTextSurfaceProvider;
            if (provider == null || provider.SurfaceCount == 0 || !MyAPIGateway.Multiplayer.IsServer)
                return;
            var surface = provider.GetSurface(0);
            if (surface.ContentType != ContentType.NONE || !string.IsNullOrEmpty(surface.GetText()))
                return;
            surface.ContentType = ContentType.SCRIPT;
            surface.Script = CH_StatusScreen.Id;
        }

        void AppendInfo(IMyTerminalBlock block, StringBuilder sb)
        {
            sb.AppendLine();
            sb.AppendLine("-- Compressed Hydrogen --");
            sb.Append("Status: ").AppendLine(Status());
            sb.Append("Hydrogen tanks: ").Append(m_h2Tanks.Count).Append(" (").Append(Liters(m_h2Available)).AppendLine(")");
            sb.Append(CH_Config.AdditiveName).Append(" tanks: ").Append(m_addTanks.Count).Append(" (").Append(Liters(m_addAvailable)).AppendLine(")");
            sb.Append("Max. output: ").Append(Liters(m_allowedOutput)).AppendLine("/s");
            sb.Append("Per L High Pressure: ").Append(CH_Settings.Current.HydrogenPerHP.ToString("0.##")).Append(" L H2, ")
              .Append(CH_Settings.Current.AdditivePerHP.ToString("0.###")).Append(" L ").AppendLine(CH_Config.AdditiveName);
        }

        string Status()
        {
            if (!IsReady) return "Starting";
            if (!m_block.IsFunctional) return "Damaged";
            if (!m_block.Enabled) return "Off";
            if (m_h2Available <= 0) return "No hydrogen";
            if (NeedsAdditive && m_addAvailable <= 0) return "No " + CH_Config.AdditiveName;
            if (!m_powerOk) return "No power";
            if (!m_block.IsWorking) return "No power / no ice";
            if (CurrentOutput > 0) return "Compressing";
            return m_allowedOutput > 0 ? "Ready" : "Waiting";
        }

        static string Liters(double l)
        {
            if (l < 0) l = 0;
            return l >= 10000 ? (l / 1000).ToString("0.0") + " kL" : l.ToString("0") + " L";
        }

        public override void Close()
        {
            if (m_block != null)
                m_block.AppendingCustomInfo -= AppendInfo;
        }
    }
}
