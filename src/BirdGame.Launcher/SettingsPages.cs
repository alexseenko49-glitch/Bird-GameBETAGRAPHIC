using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using BirdGame.Common;

namespace BirdGame.Launcher
{
    /// <summary>Base for settings pages: a vertical list of labelled rows bound to a GameSettings instance.</summary>
    abstract class SettingsPage : UserControl
    {
        protected readonly GameSettings S;
        int _y = 6;
        protected const int LabelW = 230;

        protected SettingsPage(GameSettings settings)
        {
            S = settings;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            AutoScroll = true;
            Font = Theme.Font(9.5f);
        }

        protected Label Heading(string text)
        {
            var l = new Label { Text = text, Font = Theme.Font(12f, FontStyle.Bold), ForeColor = Theme.Text, AutoSize = true, Location = new Point(4, _y), BackColor = Color.Transparent };
            Controls.Add(l); _y += 34; return l;
        }

        protected Label Note(string text, Color? color = null)
        {
            var l = new Label { Text = text, ForeColor = color ?? Theme.TextDim, AutoSize = false, Size = new Size(560, 40), Location = new Point(6, _y), BackColor = Color.Transparent };
            Controls.Add(l); _y += 44; return l;
        }

        protected T Row<T>(string label, T control, int width = 260) where T : Control
        {
            var l = new Label { Text = label, AutoSize = false, Size = new Size(LabelW, 26), TextAlign = ContentAlignment.MiddleLeft, Location = new Point(6, _y), ForeColor = Theme.Text, BackColor = Color.Transparent };
            control.Location = new Point(LabelW + 14, _y);
            control.Width = width;
            Controls.Add(l); Controls.Add(control);
            _y += Math.Max(32, control.Height + 6);
            return control;
        }

        protected ComboBox Combo(string[] items, int selected)
        {
            var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Color.FromArgb(10, 18, 30), ForeColor = Theme.Text };
            c.Items.AddRange(items);
            c.SelectedIndex = Math.Max(0, Math.Min(items.Length - 1, selected));
            return c;
        }

        protected TrackBar Slider(int min, int max, int value, int tick = 10)
        {
            return new TrackBar { Minimum = min, Maximum = max, Value = Math.Max(min, Math.Min(max, value)), TickFrequency = tick, Height = 30, BackColor = Theme.Background };
        }

        protected CheckBox Check(bool value)
        {
            return new CheckBox { Checked = value, ForeColor = Theme.Text, BackColor = Color.Transparent, Height = 26 };
        }

        protected static string T(string key) { return Localization.T(key); }
    }

    // ------------------------------------------------------------------ Language
    sealed class LanguagePage : SettingsPage
    {
        public event Action LanguageChanged;

        public LanguagePage(GameSettings s) : base(s)
        {
            Heading(T("launcher.choose_language"));
            int y = 50;
            for (int i = 0; i < Localization.Languages.Length; i++)
            {
                string code = Localization.Languages[i];
                var rb = new RadioButton
                {
                    Text = Localization.LanguageNames[i], Checked = S.Language == code, Location = new Point(20, y), AutoSize = true,
                    Font = Theme.Font(13f), ForeColor = Theme.Text, BackColor = Color.Transparent, Tag = code,
                };
                rb.CheckedChanged += (o, e) =>
                {
                    var r = (RadioButton)o;
                    if (!r.Checked) return;
                    S.Language = (string)r.Tag;
                    Localization.Current = S.Language;
                    if (LanguageChanged != null) LanguageChanged();
                };
                Controls.Add(rb);
                y += 40;
            }
        }
    }

    // ------------------------------------------------------------------ Graphics
    sealed class GraphicsPage : SettingsPage
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
            public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
            public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels;
            public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
            public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
        }

        [DllImport("user32.dll", CharSet = CharSet.Ansi)]
        static extern bool EnumDisplaySettings(string deviceName, int modeNum, ref DEVMODE devMode);

        readonly ComboBox _preset, _res, _mode, _shadows, _textures, _aa, _effects;
        readonly CheckBox _vsync;
        readonly TrackBar _view;
        readonly Label _viewLabel;
        readonly List<Size> _resolutions;
        bool _updating;

        public GraphicsPage(GameSettings s, GraphicsPreset? recommended = null) : base(s)
        {
            var g = S.Graphics;
            Heading(T("set.graphics"));
            if (recommended.HasValue) Note(Localization.Format("launcher.recommended", PresetName(recommended.Value)), Theme.Warn);
            _preset = Row(T("set.preset"), Combo(new[] { T("set.low"), T("set.medium"), T("set.high"), T("set.ultra"), T("set.super"), T("set.extreme"), T("set.custom") }, (int)g.Preset));
            _resolutions = EnumerateResolutions();
            var resNames = new List<string>();
            int resSel = 0;
            for (int i = 0; i < _resolutions.Count; i++)
            {
                resNames.Add(_resolutions[i].Width + " × " + _resolutions[i].Height);
                if (_resolutions[i].Width == g.ResolutionWidth && _resolutions[i].Height == g.ResolutionHeight) resSel = i;
            }
            _res = Row(T("set.resolution"), Combo(resNames.ToArray(), resSel));
            _mode = Row(T("set.fullscreen") + " / " + T("set.windowed"), Combo(new[] { T("set.fullscreen"), T("set.windowed") }, g.Fullscreen ? 0 : 1));
            _vsync = Row(T("set.vsync"), Check(g.VSync));
            _shadows = Row(T("set.shadows"), Combo(new[] { T("set.off"), T("set.low"), T("set.medium"), T("set.high"), T("set.super"), T("set.extreme") }, g.ShadowQuality));
            _textures = Row(T("set.textures"), Combo(new[] { T("set.low"), T("set.medium"), T("set.high"), T("set.extreme") }, g.TextureQuality));
            _view = Row(T("set.view_distance"), Slider(150, 3000, (int)g.ViewDistance, 150));
            _viewLabel = new Label { AutoSize = true, Location = new Point(_view.Right + 8, _view.Top + 4), ForeColor = Theme.TextDim, BackColor = Color.Transparent };
            Controls.Add(_viewLabel);
            _aa = Row(T("set.antialiasing"), Combo(new[] { T("set.off"), "FXAA", "MSAA 2×", "MSAA 4×", "MSAA 8×" }, AaIndex(g.AntiAliasing)));
            _effects = Row(T("set.effects"), Combo(new[] { T("set.low"), T("set.medium"), T("set.high"), T("set.super"), T("set.extreme") }, g.EffectsQuality));
            Note(T("set.restart_needed"));

            _preset.SelectedIndexChanged += (o, e) =>
            {
                if (_updating || _preset.SelectedIndex == (int)GraphicsPreset.Custom) return;
                g.ApplyPreset((GraphicsPreset)_preset.SelectedIndex);
                LoadDetails();
            };
            EventHandler detail = (o, e) => { if (!_updating) { Store(); _updating = true; _preset.SelectedIndex = (int)GraphicsPreset.Custom; g.Preset = GraphicsPreset.Custom; _updating = false; } };
            _shadows.SelectedIndexChanged += detail; _textures.SelectedIndexChanged += detail; _aa.SelectedIndexChanged += detail; _effects.SelectedIndexChanged += detail;
            _view.ValueChanged += (o, e) => { _viewLabel.Text = _view.Value + " m"; detail(o, e); };
            _res.SelectedIndexChanged += (o, e) => Store();
            _mode.SelectedIndexChanged += (o, e) => Store();
            _vsync.CheckedChanged += (o, e) => Store();
            _viewLabel.Text = _view.Value + " m";
        }

        static string PresetName(GraphicsPreset p) { return T(p == GraphicsPreset.Low ? "set.low" : p == GraphicsPreset.Medium ? "set.medium" : p == GraphicsPreset.High ? "set.high" : p == GraphicsPreset.Ultra ? "set.ultra" : p == GraphicsPreset.Super ? "set.super" : p == GraphicsPreset.Extreme ? "set.extreme" : "set.custom"); }

        static int AaIndex(int aa) { return aa == 0 ? 0 : aa == 1 ? 1 : aa == 2 ? 2 : aa == 4 ? 3 : 4; }

        void LoadDetails()
        {
            _updating = true;
            var g = S.Graphics;
            _shadows.SelectedIndex = g.ShadowQuality;
            _textures.SelectedIndex = g.TextureQuality;
            _view.Value = Math.Max(_view.Minimum, Math.Min(_view.Maximum, (int)g.ViewDistance));
            _viewLabel.Text = _view.Value + " m";
            _aa.SelectedIndex = AaIndex(g.AntiAliasing);
            _effects.SelectedIndex = g.EffectsQuality;
            _updating = false;
        }

        void Store()
        {
            var g = S.Graphics;
            if (_res.SelectedIndex >= 0 && _res.SelectedIndex < _resolutions.Count) { g.ResolutionWidth = _resolutions[_res.SelectedIndex].Width; g.ResolutionHeight = _resolutions[_res.SelectedIndex].Height; }
            g.Fullscreen = _mode.SelectedIndex == 0;
            g.VSync = _vsync.Checked;
            g.ShadowQuality = _shadows.SelectedIndex;
            g.TextureQuality = _textures.SelectedIndex;
            g.ViewDistance = _view.Value;
            g.AntiAliasing = new[] { 0, 1, 2, 4, 8 }[Math.Max(0, _aa.SelectedIndex)];
            g.EffectsQuality = _effects.SelectedIndex;
        }

        /// <summary>Real display modes reported by Windows (EnumDisplaySettings), plus the current setting.</summary>
        List<Size> EnumerateResolutions()
        {
            var set = new SortedSet<long>();
            var list = new List<Size>();
            Action<int, int> add = (w, h) =>
            {
                if (w < 800 || h < 600) return;
                long key = (long)w * 100000 + h;
                if (set.Add(key)) list.Add(new Size(w, h));
            };
            try
            {
                var dm = new DEVMODE { dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)) };
                for (int i = 0; EnumDisplaySettings(null, i, ref dm); i++) add(dm.dmPelsWidth, dm.dmPelsHeight);
            }
            catch (Exception) { }
            if (list.Count == 0) foreach (var s in new[] { new Size(1024, 768), new Size(1280, 720), new Size(1366, 768), new Size(1600, 900), new Size(1920, 1080), new Size(2560, 1440) }) add(s.Width, s.Height);
            add(S.Graphics.ResolutionWidth, S.Graphics.ResolutionHeight);
            list.Sort((a, b) => a.Width != b.Width ? a.Width.CompareTo(b.Width) : a.Height.CompareTo(b.Height));
            return list;
        }
    }

    // ------------------------------------------------------------------ Audio
    sealed class AudioPage : SettingsPage
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        struct WAVEINCAPS
        {
            public short wMid, wPid;
            public int vDriverVersion;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szPname;
            public int dwFormats;
            public short wChannels, wReserved1;
        }

        [DllImport("winmm.dll")] static extern int waveInGetNumDevs();
        [DllImport("winmm.dll", CharSet = CharSet.Auto)] static extern int waveInGetDevCaps(IntPtr uDeviceID, ref WAVEINCAPS caps, int size);

        public AudioPage(GameSettings s) : base(s)
        {
            var a = S.Audio;
            Heading(T("set.audio"));
            Bind(Row(T("set.master"), Slider(0, 100, (int)(a.Master * 100))), v => a.Master = v / 100f);
            Bind(Row(T("set.music"), Slider(0, 100, (int)(a.Music * 100))), v => a.Music = v / 100f);
            Bind(Row(T("set.sfx"), Slider(0, 100, (int)(a.Effects * 100))), v => a.Effects = v / 100f);
            Bind(Row(T("set.environment"), Slider(0, 100, (int)(a.Environment * 100))), v => a.Environment = v / 100f);
            var mic = Row(T("set.microphone"), Check(a.MicrophoneEnabled));
            mic.CheckedChanged += (o, e) => a.MicrophoneEnabled = mic.Checked;
            var devices = new List<string> { "Default" };
            try
            {
                int n = waveInGetNumDevs();
                for (int i = 0; i < n; i++)
                {
                    var caps = new WAVEINCAPS();
                    if (waveInGetDevCaps((IntPtr)i, ref caps, Marshal.SizeOf(typeof(WAVEINCAPS))) == 0) devices.Add(caps.szPname);
                }
            }
            catch (Exception) { }
            var dev = Row(T("set.mic_device"), Combo(devices.ToArray(), a.MicrophoneDevice + 1), 320);
            dev.SelectedIndexChanged += (o, e) => a.MicrophoneDevice = dev.SelectedIndex - 1;
            Bind(Row(T("set.mic_sensitivity"), Slider(0, 100, (int)(a.MicrophoneSensitivity * 100))), v => a.MicrophoneSensitivity = v / 100f);
            Note(T("set.mic_privacy"));
        }

        static void Bind(TrackBar t, Action<int> set) { t.ValueChanged += (o, e) => set(t.Value); }
    }
}
