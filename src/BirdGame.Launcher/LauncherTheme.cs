using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace BirdGame.Launcher
{
    /// <summary>Colors, fonts and painting helpers giving the launcher the same blue 2014-era look as the game.</summary>
    static class Theme
    {
        public static readonly Color Background = Color.FromArgb(14, 24, 40);
        public static readonly Color Panel = Color.FromArgb(22, 38, 62);
        public static readonly Color PanelBorder = Color.FromArgb(70, 130, 205);
        public static readonly Color Text = Color.FromArgb(235, 242, 252);
        public static readonly Color TextDim = Color.FromArgb(160, 182, 210);
        public static readonly Color Ok = Color.FromArgb(110, 220, 120);
        public static readonly Color Warn = Color.FromArgb(255, 200, 80);
        public static readonly Color Bad = Color.FromArgb(255, 105, 95);
        public static readonly Color BlueTop = Color.FromArgb(91, 180, 245);
        public static readonly Color BlueBottom = Color.FromArgb(29, 99, 184);
        public static readonly Color BlueBorder = Color.FromArgb(11, 57, 112);

        static string FontFamilyName
        {
            get
            {
                using (var fonts = new InstalledFontCollection())
                    foreach (var f in fonts.Families) if (f.Name == "Segoe UI") return "Segoe UI";
                return SystemFonts.MessageBoxFont.FontFamily.Name;
            }
        }

        static string _family;
        public static Font Font(float size, FontStyle style = FontStyle.Regular)
        {
            if (_family == null) _family = FontFamilyName;
            return new Font(_family, size, style, GraphicsUnit.Point);
        }

        public static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = Math.Max(1f, radius * 2);
            if (d > r.Height) d = r.Height;
            if (d > r.Width) d = r.Width;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static void PaintPanel(Graphics g, Rectangle r)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = RoundRect(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 8))
            using (var b = new LinearGradientBrush(r, Color.FromArgb(28, 48, 78), Color.FromArgb(16, 28, 48), LinearGradientMode.Vertical))
            using (var pen = new Pen(Color.FromArgb(150, PanelBorder)))
            {
                g.FillPath(b, path);
                g.DrawPath(pen, path);
            }
        }

        public static void Style(Control c)
        {
            c.BackColor = Background;
            c.ForeColor = Text;
            foreach (Control child in c.Controls) StyleChild(child);
        }

        static void StyleChild(Control c)
        {
            if (c is BlueButton || c is Panel && ((Panel)c).Tag as string == "keep") { }
            else if (c is ComboBox || c is TextBox || c is ListBox) { c.BackColor = Color.FromArgb(10, 18, 30); c.ForeColor = Text; }
            else if (c is Label || c is CheckBox || c is RadioButton || c is GroupBox || c is TrackBar || c is Panel || c is TableLayoutPanel || c is FlowLayoutPanel || c is UserControl)
            { c.BackColor = Color.Transparent == c.BackColor ? c.BackColor : c.BackColor; c.ForeColor = Text; }
            foreach (Control child in c.Controls) StyleChild(child);
        }
    }

    /// <summary>Owner-drawn glossy blue button with hover highlight and press animation.</summary>
    sealed class BlueButton : Control
    {
        bool _hover, _down;
        float _hoverAnim;
        readonly Timer _timer = new Timer { Interval = 16 };
        public bool Big { get; set; }
        public Color? TopColor { get; set; }
        public Color? BottomColor { get; set; }

        public BlueButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            ForeColor = Color.White;
            Cursor = Cursors.Hand;
            Size = new Size(200, 44);
            Font = Theme.Font(11f, FontStyle.Bold);
            _timer.Tick += (s, e) =>
            {
                float target = _hover && Enabled ? 1f : 0f;
                _hoverAnim += (target - _hoverAnim) * 0.25f;
                if (Math.Abs(target - _hoverAnim) < 0.01f) { _hoverAnim = target; _timer.Stop(); }
                Invalidate();
            };
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; _timer.Start(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; _timer.Start(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
        protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

        static Color Mix(Color a, Color b, float t)
        {
            return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            float off = _down ? 2f : 0f;
            var r = new RectangleF(2, 1 + off, Width - 5, Height - 6);
            float radius = Big ? 9 : 6;
            Color top = TopColor ?? Theme.BlueTop, bottom = BottomColor ?? Theme.BlueBottom;
            top = Mix(top, Color.FromArgb(125, 203, 255), _hoverAnim * (TopColor.HasValue ? 0.3f : 1f));
            bottom = Mix(bottom, Color.FromArgb(42, 124, 216), _hoverAnim * (BottomColor.HasValue ? 0.3f : 1f));
            if (!Enabled) { top = Color.FromArgb(110, 118, 130); bottom = Color.FromArgb(70, 76, 86); }
            if (!_down)
                using (var shadow = Theme.RoundRect(new RectangleF(r.X, r.Y + 3, r.Width, r.Height), radius))
                using (var sb = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.FillPath(sb, shadow);
            using (var outer = Theme.RoundRect(r, radius))
            using (var ob = new SolidBrush(Enabled ? Theme.BlueBorder : Color.FromArgb(40, 44, 50))) g.FillPath(ob, outer);
            var inner = RectangleF.Inflate(r, -2, -2);
            using (var ip = Theme.RoundRect(inner, radius - 1.5f))
            using (var ib = new LinearGradientBrush(inner, _down ? bottom : top, _down ? top : bottom, LinearGradientMode.Vertical)) g.FillPath(ib, ip);
            var gloss = new RectangleF(inner.X + 2, inner.Y + 1.5f, inner.Width - 4, inner.Height * 0.47f);
            using (var gp = Theme.RoundRect(gloss, radius - 2))
            using (var gb = new LinearGradientBrush(new RectangleF(gloss.X, gloss.Y - 1, gloss.Width, gloss.Height + 2), Color.FromArgb(_down ? 50 : 100, 255, 255, 255), Color.FromArgb(12, 255, 255, 255), LinearGradientMode.Vertical)) g.FillPath(gb, gp);
            using (var ip = Theme.RoundRect(inner, radius - 1.5f))
            using (var pen = new Pen(Color.FromArgb((int)(70 + 50 * _hoverAnim), 255, 255, 255))) g.DrawPath(pen, ip);
            var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            var tr = new RectangleF(r.X, r.Y, r.Width, r.Height);
            using (var shadowText = new SolidBrush(Color.FromArgb(120, 0, 20, 50))) g.DrawString(Text, Font, shadowText, new RectangleF(tr.X + 1, tr.Y + 2, tr.Width, tr.Height), sf);
            using (var tb = new SolidBrush(Enabled ? Color.White : Color.FromArgb(200, 210, 210, 210))) g.DrawString(Text, Font, tb, tr, sf);
        }

        protected override void Dispose(bool disposing) { if (disposing) _timer.Dispose(); base.Dispose(disposing); }
    }

    /// <summary>Panel painted as a rounded dark-blue card.</summary>
    sealed class CardPanel : Panel
    {
        public CardPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Padding = new Padding(16);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent != null ? Parent.BackColor : Theme.Background);
            Theme.PaintPanel(e.Graphics, ClientRectangle);
        }
    }
}
