using System;
using Sandbox.Game.GameSystems.TextSurfaceScripts;
using Sandbox.ModAPI;
using VRage.Game.GUI.TextPanel;
using VRage.Game.ModAPI;
using VRageMath;

namespace CompressedHydrogen
{
    /// <summary>
    /// LCD script "Compressor Status" for the compressor's console screen (selectable like any vanilla
    /// screen script). Shows status, output, supplies and the connected high pressure reserve.
    /// </summary>
    [MyTextSurfaceScript(CH_StatusScreen.Id, "Compressor Status")]
    public class CH_StatusScreen : MyTSSCommon
    {
        public const string Id = "CH_CompressorStatus";

        static readonly Color Good = new Color(90, 220, 120);
        static readonly Color Warn = new Color(255, 190, 40);
        static readonly Color Bad = new Color(255, 70, 60);

        public CH_StatusScreen(IMyTextSurface surface, IMyCubeBlock block, Vector2 size) : base(surface, block, size)
        {
        }

        public override ScriptUpdate NeedsUpdate
        {
            get { return ScriptUpdate.Update10; }
        }

        public override void Run()
        {
            // The game can run screen scripts while the block is still being created (world load).
            // A throwing script there aborts the whole load, so never let an exception out.
            try
            {
                Draw();
            }
            catch (Exception e)
            {
                VRage.Utils.MyLog.Default.WriteLine("CompressedHydrogen: status screen failed: " + e);
            }
        }

        void Draw()
        {
            base.Run();
            var logic = (m_block as VRage.ModAPI.IMyEntity)?.GameLogic?.GetAs<CH_Compressor>();

            using (var frame = m_surface.DrawFrame())
            {
                AddBackground(frame);
                var area = new RectangleF((m_surface.TextureSize - m_surface.SurfaceSize) / 2f, m_surface.SurfaceSize);
                float k = Math.Min(area.Width / 512f, area.Height / 320f);  // layout is designed for 512 x 320
                var o = area.Position + new Vector2(18, 14) * k;
                float w = area.Width - 36 * k;
                Color fg = m_foregroundColor;

                Text(frame, "HYDROGEN COMPRESSOR", o, 0.9f * k, fg);
                Rect(frame, o + new Vector2(0, 32 * k), new Vector2(w, 2 * k), fg * 0.6f);

                if (logic == null || !logic.IsReady)
                {
                    Text(frame, "Starting...", o + new Vector2(0, 50 * k), 1f * k, Warn);
                    return;
                }

                string status = logic.StatusText;
                Color sc = status == "Compressing" ? Good : status == "Ready" || status == "Waiting" || status == "Off" ? Warn : Bad;
                Rect(frame, o + new Vector2(0, 46 * k), new Vector2(14 * k, 14 * k), sc);
                Text(frame, status.ToUpperInvariant(), o + new Vector2(24 * k, 38 * k), 1.1f * k, sc);

                float y = 82 * k;
                Bar(frame, o + new Vector2(0, y), w, k, "OUTPUT",
                    Liters(logic.CurrentOutput) + "/s of " + Liters(logic.DefinedOutput) + "/s",
                    logic.DefinedOutput > 0 ? logic.CurrentOutput / logic.DefinedOutput : 0f, Good, fg);
                y += 62 * k;
                Bar(frame, o + new Vector2(0, y), w, k, "HIGH PRESSURE RESERVE",
                    Liters(logic.HpStored) + " of " + Liters(logic.HpCapacity) + " (" + logic.HpTankCount + " tanks)",
                    logic.HpCapacity > 0 ? (float)(logic.HpStored / logic.HpCapacity) : 0f, new Color(80, 190, 255), fg);
                y += 66 * k;

                Line(frame, o + new Vector2(0, y), w, k, "Hydrogen", Liters(logic.H2Available) + "  (" + logic.H2TankCount + " tanks)", logic.H2Available > 0 ? fg : Bad);
                y += 26 * k;
                if (logic.NeedsAdditive)
                    Line(frame, o + new Vector2(0, y), w, k, CH_Config.AdditiveName, Liters(logic.AdditiveAvailable) + "  (" + logic.AdditiveTankCount + " tanks)", logic.AdditiveAvailable > 0 ? fg : Bad);
                else
                    Line(frame, o + new Vector2(0, y), w, k, CH_Config.AdditiveName, "not needed", fg);
                y += 26 * k;
                Line(frame, o + new Vector2(0, y), w, k, "Ice", logic.IceKg.ToString("#,0") + " kg", logic.IceKg > 0 ? fg : Bad);
            }
        }

        void Bar(MySpriteDrawFrame frame, Vector2 pos, float w, float k, string label, string value, float ratio, Color bar, Color fg)
        {
            Text(frame, label, pos, 0.65f * k, fg * 0.8f);
            Text(frame, value, pos + new Vector2(w, 0), 0.65f * k, fg, TextAlignment.RIGHT);
            var p = pos + new Vector2(0, 24 * k);
            var size = new Vector2(w, 18 * k);
            Rect(frame, p, size, fg * 0.15f);
            Rect(frame, p, new Vector2(w * MathHelper.Clamp(ratio, 0f, 1f), size.Y), bar);
        }

        void Line(MySpriteDrawFrame frame, Vector2 pos, float w, float k, string label, string value, Color c)
        {
            Text(frame, label, pos, 0.7f * k, m_foregroundColor * 0.8f);
            Text(frame, value, pos + new Vector2(w, 0), 0.7f * k, c, TextAlignment.RIGHT);
        }

        static void Text(MySpriteDrawFrame frame, string text, Vector2 pos, float scale, Color color, TextAlignment align = TextAlignment.LEFT)
        {
            var s = MySprite.CreateText(text, "White", color, scale, align);
            s.Position = pos;
            frame.Add(s);
        }

        static void Rect(MySpriteDrawFrame frame, Vector2 topLeft, Vector2 size, Color color)
        {
            frame.Add(new MySprite(SpriteType.TEXTURE, "SquareSimple", topLeft + size / 2f, size, color));
        }

        static string Liters(double l)
        {
            if (l < 0) l = 0;
            return l >= 10000 ? (l / 1000).ToString("0.0") + " kL" : l.ToString("0") + " L";
        }
    }
}
