using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using BirdGame.Common;

namespace BirdGame.Launcher
{
    /// <summary>Runs SystemCheck on a background thread and shows coloured result rows.</summary>
    sealed class SystemCheckPage : UserControl
    {
        List<CheckResult> _results;
        readonly string _installDir;
        readonly bool _probeGl;
        public event Action Completed;
        public List<CheckResult> Results { get { return _results; } }

        public SystemCheckPage(string installDir, bool probeGl)
        {
            _installDir = installDir; _probeGl = probeGl;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Theme.Background;
            Font = Theme.Font(9.5f);
        }

        public void Start()
        {
            _results = null; Invalidate();
            var t = new Thread(() =>
            {
                List<CheckResult> r;
                try { r = SystemCheck.Run(_installDir, _probeGl); }
                catch (Exception ex) { r = new List<CheckResult> { new CheckResult { NameKey = "launcher.syscheck", Value = ex.Message, Status = CheckStatus.Problem } }; }
                try { BeginInvoke((Action)(() => { _results = r; Invalidate(); if (Completed != null) Completed(); })); } catch (InvalidOperationException) { }
            }) { IsBackground = true };
            t.Start();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var title = Theme.Font(12f, FontStyle.Bold))
            using (var tb = new SolidBrush(Theme.Text))
                g.DrawString(Localization.T("launcher.syscheck"), title, tb, 4, 4);
            if (_results == null)
            {
                using (var b = new SolidBrush(Theme.TextDim)) g.DrawString("…", Font, b, 8, 44);
                return;
            }
            int y = 40;
            int notes = 0; foreach (var r0 in _results) if (r0.Note != null) notes++;
            int rowH = Math.Max(22, Math.Min(34, (Height - y - notes * 18 - _results.Count * 4) / Math.Max(1, _results.Count)));
            using (var bold = Theme.Font(9.5f, FontStyle.Bold))
            using (var small = Theme.Font(8.5f))
                foreach (var r in _results)
                {
                    var rowRect = new Rectangle(0, y, Width - 8, r.Note != null ? rowH + 18 : rowH);
                    int ty = y + (rowH - 18) / 2;
                    Theme.PaintPanel(g, rowRect);
                    Color c = r.Status == CheckStatus.Ok ? Theme.Ok : r.Status == CheckStatus.Warning ? Theme.Warn : Theme.Bad;
                    using (var cb = new SolidBrush(c)) g.FillEllipse(cb, 12, ty + 3, 12, 12);
                    using (var tb = new SolidBrush(Theme.Text)) g.DrawString(Localization.T(r.NameKey), bold, tb, 34, ty);
                    using (var vb = new SolidBrush(Theme.TextDim))
                    {
                        g.DrawString(r.Value ?? "", Font, vb, new RectangleF(230, ty, Width - 250, 20), new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                        if (r.Note != null) using (var nb = new SolidBrush(c)) g.DrawString(r.Note, small, nb, new RectangleF(34, ty + rowH - 6, Width - 60, 20), new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap });
                    }
                    y += rowRect.Height + 4;
                }
        }
    }

    /// <summary>Verify game files against files.manifest; offers repair from the original ZIP.</summary>
    sealed class VerifyPage : UserControl
    {
        readonly string _installDir;
        readonly ProgressBar _bar;
        readonly Label _status;
        readonly TextBox _details;
        readonly BlueButton _verify, _repair;
        FileVerifier.Result _last;
        public event Action Completed;
        public bool LastOk { get { return _last != null && (!_last.ManifestFound || _last.Problems.Count == 0); } }

        public VerifyPage(string installDir)
        {
            _installDir = installDir;
            BackColor = Theme.Background; ForeColor = Theme.Text; Font = Theme.Font(9.5f);
            Controls.Add(new Label { Text = Localization.T("launcher.verify"), Font = Theme.Font(12f, FontStyle.Bold), AutoSize = true, Location = new Point(4, 4), BackColor = Color.Transparent });
            _bar = new ProgressBar { Location = new Point(6, 44), Size = new Size(560, 18), Style = ProgressBarStyle.Continuous };
            _status = new Label { Location = new Point(6, 70), Size = new Size(580, 40), ForeColor = Theme.TextDim, BackColor = Color.Transparent };
            _details = new TextBox { Location = new Point(6, 112), Size = new Size(580, 120), Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, BackColor = Color.FromArgb(10, 18, 30), ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Visible = false };
            _verify = new BlueButton { Text = Localization.T("launcher.verify"), Location = new Point(6, 244), Size = new Size(270, 42) };
            _repair = new BlueButton { Text = Localization.T("launcher.repair_from_zip"), Location = new Point(290, 244), Size = new Size(230, 42), Visible = false };
            _verify.Click += (s, e) => Start();
            _repair.Click += (s, e) => Repair();
            Controls.AddRange(new Control[] { _bar, _status, _details, _verify, _repair });
        }

        public void Start()
        {
            _verify.Enabled = false; _repair.Visible = false; _details.Visible = false;
            _status.Text = "…"; _bar.Value = 0;
            var t = new Thread(() =>
            {
                FileVerifier.Result r;
                try { r = FileVerifier.Verify(_installDir, (i, n) => { try { BeginInvoke((Action)(() => { _bar.Maximum = Math.Max(1, n); _bar.Value = Math.Min(i, _bar.Maximum); })); } catch (InvalidOperationException) { } }); }
                catch (Exception ex) { r = new FileVerifier.Result { ManifestFound = true, Problems = new List<string> { ex.Message } }; }
                try { BeginInvoke((Action)(() => Show(r))); } catch (InvalidOperationException) { }
            }) { IsBackground = true };
            t.Start();
        }

        void Show(FileVerifier.Result r)
        {
            _last = r;
            _verify.Enabled = true;
            if (!r.ManifestFound) { _status.Text = Localization.T("launcher.no_manifest"); _status.ForeColor = Theme.Warn; }
            else if (r.Problems.Count == 0) { _status.Text = Localization.Format("launcher.verify_ok", r.Total); _status.ForeColor = Theme.Ok; _bar.Value = _bar.Maximum; }
            else
            {
                _status.Text = Localization.Format("launcher.verify_bad", r.Problems.Count) + "\n" + Localization.T("launcher.verify_repair_hint");
                _status.ForeColor = Theme.Bad;
                _details.Text = string.Join(Environment.NewLine, r.Problems.ToArray());
                _details.Visible = true;
                _repair.Visible = true;
            }
            if (Completed != null) Completed();
        }

        void Repair()
        {
            if (_last == null || _last.Problems.Count == 0) return;
            using (var dlg = new OpenFileDialog { Filter = "ZIP (*.zip)|*.zip", Title = Localization.T("launcher.repair_from_zip") })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    int n = FileVerifier.RepairFromZip(dlg.FileName, _installDir, _last.Problems);
                    MessageBox.Show(this, Localization.Format("launcher.repaired", n), GameInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, GameInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error); }
                Start();
            }
        }
    }

    /// <summary>Header banner: assets/textures/ui/launcher_banner.png if present, otherwise a painted gradient with the title.</summary>
    sealed class Banner : Control
    {
        readonly Image _image;
        public Banner(string installDir)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            string p = Path.Combine(installDir, "assets", "textures", "ui", "launcher_banner.png");
            try { if (File.Exists(p)) _image = Image.FromFile(p); } catch (Exception) { _image = null; }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            if (_image != null)
            {
                float scale = Math.Max((float)Width / _image.Width, (float)Height / _image.Height);
                float w = _image.Width * scale, h = _image.Height * scale;
                g.DrawImage(_image, (Width - w) / 2, (Height - h) / 2, w, h);
            }
            else
            {
                using (var b = new LinearGradientBrush(ClientRectangle, Color.FromArgb(40, 110, 190), Color.FromArgb(12, 30, 60), LinearGradientMode.Vertical)) g.FillRectangle(b, ClientRectangle);
                using (var f = Theme.Font(30f, FontStyle.Bold))
                using (var small = Theme.Font(12f, FontStyle.Bold))
                using (var sh = new SolidBrush(Color.FromArgb(120, 0, 0, 0)))
                using (var wb = new SolidBrush(Color.White))
                {
                    var sf = new StringFormat { Alignment = StringAlignment.Center };
                    g.DrawString(GameInfo.Title, f, sh, new RectangleF(2, 30, Width, 60), sf);
                    g.DrawString(GameInfo.Title, f, wb, new RectangleF(0, 28, Width, 60), sf);
                    g.DrawString(GameInfo.Subtitle, small, wb, new RectangleF(0, 84, Width, 30), sf);
                }
            }
            using (var fade = new LinearGradientBrush(new Rectangle(0, Height - 30, Width, 31), Color.FromArgb(0, Theme.Background), Theme.Background, LinearGradientMode.Vertical))
                g.FillRectangle(fade, 0, Height - 30, Width, 31);
        }

        protected override void Dispose(bool disposing) { if (disposing && _image != null) _image.Dispose(); base.Dispose(disposing); }
    }
}
