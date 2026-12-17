#nullable enable
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using NickAc.ModernUIDoneRight.Objects;

namespace NickAc.LightPOS.Frontend.Controls
{
    /// <summary>
    /// A left arrow drawn on the app bar of a window. The windows are full-screen without a title
    /// bar, so this is the visible way back to the previous screen.
    /// </summary>
    public sealed class BackButton : Button
    {
        public BackButton()
        {
            Name = "backButton";
            Text = string.Empty;
            AccessibleName = "Back";
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        /// <summary>Takes the colours of the app bar, which change when the window loads.</summary>
        public void ApplyColors(ColorScheme scheme)
        {
            if (BackColor == scheme.PrimaryColor && ForeColor == scheme.ForegroundColor) return;
            BackColor = scheme.PrimaryColor;
            ForeColor = scheme.ForegroundColor;
            FlatAppearance.MouseOverBackColor = scheme.MouseHoverColor;
            FlatAppearance.MouseDownBackColor = scheme.MouseDownColor;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs pevent)
        {
            base.OnPaint(pevent);
            var g = pevent.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float size = System.Math.Min(Width, Height) * 0.5f;
            float left = (Width - size) / 2f, top = (Height - size) / 2f, middle = top + size / 2f;
            using var pen = new Pen(ForeColor, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLine(pen, left, middle, left + size, middle);
            g.DrawLines(pen, new[] { new PointF(left + size / 2f, top), new PointF(left, middle), new PointF(left + size / 2f, top + size) });
        }
    }
}
