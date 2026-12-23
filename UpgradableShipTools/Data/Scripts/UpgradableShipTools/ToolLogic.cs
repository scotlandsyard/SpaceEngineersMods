using System;
using System.Text;
using Sandbox.Game.EntityComponents;
using Sandbox.ModAPI;
using VRage.Game.Components;
using VRage.Game.ModAPI;
using VRage.ModAPI;
using VRage.ObjectBuilders;

namespace UpgradableShipTools
{
    /// <summary>
    /// Shared part of the three tools: registers the upgrade names so vanilla modules attach, turns module values
    /// into steps when they change, and sets power. Nothing here runs per frame; the server-side work in the
    /// subclasses only runs while the tool has a bonus that needs it.
    /// </summary>
    public abstract class ToolLogic : MyGameLogicComponent
    {
        protected IMyFunctionalBlock Block;
        protected MyResourceSinkComponent Sink;
        protected float Speed, Yield, Power;   // steps, 0..2
        float basePower = -1f;
        bool ready;
        string lastCustomData;

        const string TestTag = "UST-Test:";

        public override void Init(MyObjectBuilder_EntityBase objectBuilder)
        {
            Block = (IMyFunctionalBlock)Entity;
            Block.AddUpgradeValue(Rules.Productivity, 0f);
            Block.AddUpgradeValue(Rules.Effectiveness, 1f);
            Block.AddUpgradeValue(Rules.PowerEfficiency, 1f);
            NeedsUpdate |= MyEntityUpdateEnum.BEFORE_NEXT_FRAME;
        }

        public override void UpdateOnceBeforeFrame()
        {
            if (Block.CubeGrid == null || Block.CubeGrid.Physics == null)
                return; // projection or not in the world: nothing to do
            Sink = Block.Components.Get<MyResourceSinkComponent>();
            OnReady();
            Block.OnUpgradeValuesChanged += Recompute;
            Block.AppendingCustomInfo += AppendInfo;
            // Offline only: watch Custom Data for the test line. The game doesn't raise CustomDataChanged offline
            // when the value is set locally (its server event sees no change), so look every 100 frames.
            if (MyAPIGateway.Session.OnlineMode == VRage.Game.MyOnlineModeEnum.OFFLINE)
            {
                lastCustomData = Block.CustomData;
                NeedsUpdate |= MyEntityUpdateEnum.EACH_100TH_FRAME;
            }
            ready = true;
            Recompute();
        }

        public override void Close()
        {
            if (!ready) return;
            Block.OnUpgradeValuesChanged -= Recompute;
            Block.AppendingCustomInfo -= AppendInfo;
        }

        public override void UpdateAfterSimulation100()
        {
            if (!ready) return;
            string data = Block.CustomData;
            if (data == lastCustomData) return;
            lastCustomData = data;
            Recompute();
        }

        void Recompute()
        {
            float value;
            Speed = Rules.SpeedSteps(Block.UpgradeValues.TryGetValue(Rules.Productivity, out value) ? value : 0f);
            Yield = Rules.YieldSteps(Block.UpgradeValues.TryGetValue(Rules.Effectiveness, out value) ? value : 1f);
            Power = Rules.PowerSteps(Block.UpgradeValues.TryGetValue(Rules.PowerEfficiency, out value) ? value : 1f);
            ReadTestOverride();

            ApplyPower(Rules.PowerMultiplier(Speed, Yield, Power));
            ApplyEffects();

            bool serverWork = MyAPIGateway.Session.IsServer && NeedsServerWork();
            if (serverWork)
                NeedsUpdate |= MyEntityUpdateEnum.EACH_10TH_FRAME;
            else
                NeedsUpdate &= ~MyEntityUpdateEnum.EACH_10TH_FRAME;

            Block.RefreshCustomInfo();
        }

        /// <summary>Single player only: "UST-Test: speed=2 yield=2 power=2" in Custom Data stands in for modules (until the models have ports).</summary>
        void ReadTestOverride()
        {
            if (MyAPIGateway.Session.OnlineMode != VRage.Game.MyOnlineModeEnum.OFFLINE) return;
            string data = Block.CustomData;
            if (string.IsNullOrEmpty(data)) return;
            int start = data.IndexOf(TestTag, StringComparison.OrdinalIgnoreCase);
            if (start < 0) return;
            int end = data.IndexOf('\n', start);
            string line = (end < 0 ? data.Substring(start) : data.Substring(start, end - start)).Substring(TestTag.Length);
            foreach (string part in line.Split(new[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string[] kv = part.Split('=');
                float steps;
                if (kv.Length != 2 || !float.TryParse(kv[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out steps))
                    continue;
                steps = Math.Max(0f, Math.Min(Rules.MaxSteps, steps));
                switch (kv[0].Trim().ToLowerInvariant())
                {
                    case "speed": Speed = steps; break;
                    case "yield": Yield = steps; break;
                    case "power": Power = steps; break;
                }
            }
        }

        protected virtual void ApplyPower(float multiplier)
        {
            if (Sink == null) return;
            if (basePower < 0f)
                basePower = Sink.MaxRequiredInputByType(MyResourceDistributorComponent.ElectricityId);
            Sink.SetMaxRequiredInputByType(MyResourceDistributorComponent.ElectricityId, basePower * multiplier);
            Sink.Update();
        }

        protected bool Powered
        {
            get { return Sink != null && Sink.IsPoweredByType(MyResourceDistributorComponent.ElectricityId); }
        }

        protected virtual void OnReady() { }

        protected abstract void ApplyEffects();

        protected abstract bool NeedsServerWork();

        protected abstract string YieldText();

        void AppendInfo(IMyTerminalBlock block, StringBuilder info)
        {
            info.Append("\nUpgrades (2 ports)\n");
            info.Append("Speed: +").Append(Pct(Rules.SpeedPerStep * Speed)).Append('\n');
            info.Append(YieldText()).Append('\n');
            info.Append("Power use: x").Append(Rules.PowerMultiplier(Speed, Yield, Power).ToString("0.00")).Append('\n');
        }

        protected static string Pct(float fraction)
        {
            return Math.Round(fraction * 100f).ToString("0") + "%";
        }
    }
}
