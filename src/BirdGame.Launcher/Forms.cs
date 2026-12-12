using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using BirdGame.Common;

namespace BirdGame.Launcher
{
    /// <summary>Base window: fixed size, dark theme, banner on top, version bottom-left.</summary>
    class LauncherWindow : Form
    {
        protected readonly string InstallDir;
        protected readonly GameSettings Settings;
        protected readonly Panel Body;
        protected readonly Label Footer;

        public LauncherWindow(string installDir, GameSettings settings)
        {
            InstallDir = installDir; Settings = settings;
            Text = Localization.T("launcher.title");
            ClientSize = new Size(900, 640);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Background;
            ForeColor = Theme.Text;
            Font = Theme.Font(9.5f);
            string ico = Path.Combine(installDir, "assets", "icons", "birdgame.ico");
            try { if (File.Exists(ico)) Icon = new Icon(ico); } catch (Exception) { }
            var banner = new Banner(installDir) { Location = new Point(0, 0), Size = new Size(900, 190) };
            Body = new Panel { Location = new Point(24, 196), Size = new Size(852, 390), BackColor = Theme.Background };
            Footer = new Label { Text = GameInfo.VersionLabel, AutoSize = true, Location = new Point(12, 612), ForeColor = Theme.TextDim, BackColor = Color.Transparent };
            Controls.Add(Body);
            Controls.Add(banner);
            Controls.Add(Footer);
        }
    }

    /// <summary>First-run setup: language → system check → graphics → audio → file verification.</summary>
    sealed class SetupWizardForm : LauncherWindow
    {
        int _step;
        const int Steps = 5;
        readonly Label _title, _stepLabel;
        readonly Panel _page;
        readonly BlueButton _back, _next;
        SystemCheckPage _check;
        GraphicsPreset? _recommended;

        public SetupWizardForm(string installDir, GameSettings settings) : base(installDir, settings)
        {
            _title = new Label { Font = Theme.Font(15f, FontStyle.Bold), AutoSize = true, Location = new Point(0, 0), BackColor = Color.Transparent };
            _stepLabel = new Label { AutoSize = true, Location = new Point(0, 30), ForeColor = Theme.TextDim, BackColor = Color.Transparent };
            _page = new Panel { Location = new Point(0, 56), Size = new Size(852, 300), BackColor = Theme.Background };
            _back = new BlueButton { Size = new Size(150, 42), Location = new Point(530, 586) };
            _next = new BlueButton { Size = new Size(190, 42), Location = new Point(690, 586), Big = true };
            _back.Click += (s, e) => { if (_step > 0) { _step--; ShowStep(); } };
            _next.Click += (s, e) => Next();
            Body.Controls.AddRange(new Control[] { _title, _stepLabel, _page });
            Controls.Add(_back); Controls.Add(_next);
            _back.BringToFront(); _next.BringToFront();
            ShowStep();
        }

        public void GoToStep(int step) { _step = Math.Max(0, Math.Min(Steps - 1, step)); ShowStep(); }

        void Relabel()
        {
            Text = Localization.T("launcher.title");
            _title.Text = Localization.T("launcher.welcome") + " — " + Localization.T("launcher.setup");
            _stepLabel.Text = Localization.Format("launcher.step", _step + 1, Steps);
            _back.Text = Localization.T("launcher.prev");
            _next.Text = _step == Steps - 1 ? Localization.T("launcher.finish") : Localization.T("launcher.next");
            _back.Visible = _step > 0;
        }

        void ShowStep()
        {
            foreach (Control c in _page.Controls) c.Dispose();
            _page.Controls.Clear();
            Control page;
            switch (_step)
            {
                case 0:
                    var lp = new LanguagePage(Settings);
                    lp.LanguageChanged += Relabel;
                    page = lp; break;
                case 1:
                    _check = new SystemCheckPage(InstallDir, true);
                    _check.Completed += () => { _recommended = SystemCheck.RecommendPreset(); _next.Enabled = true; };
                    _next.Enabled = false;
                    page = _check; break;
                case 2:
                    if (_recommended.HasValue && Settings.Graphics.Preset == GraphicsPreset.Medium) Settings.Graphics.ApplyPreset(_recommended.Value);
                    page = new GraphicsPage(Settings, _recommended); break;
                case 3:
                    page = new AudioPage(Settings); break;
                default:
                    var vp = new VerifyPage(InstallDir);
                    page = vp;
                    _page.Controls.Add(vp); vp.Dock = DockStyle.Fill;
                    vp.Start();
                    Relabel();
                    return;
            }
            page.Dock = DockStyle.Fill;
            _page.Controls.Add(page);
            if (_check != null && page == _check) _check.Start();
            Relabel();
        }

        void Next()
        {
            if (_step < Steps - 1) { _step++; ShowStep(); return; }
            Settings.FirstRunCompleted = true;
            try { Settings.Save(); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, GameInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error); return; }
            DialogResult = DialogResult.OK;
            Close();
        }
    }

    /// <summary>Settings dialog after first run: tabs Language / Graphics / Audio. Same settings.json as the game.</summary>
    sealed class SettingsForm : Form
    {
        readonly GameSettings _working;
        readonly TabControl _tabs;

        public SettingsForm(GameSettings current)
        {
            _working = Json.Deserialize<GameSettings>(Json.Serialize(current));
            Text = Localization.T("launcher.settings");
            ClientSize = new Size(660, 560);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Background; ForeColor = Theme.Text; Font = Theme.Font(9.5f);
            _tabs = new TabControl { Location = new Point(10, 10), Size = new Size(640, 480) };
            AddTab(Localization.T("set.language"), new LanguagePage(_working));
            AddTab(Localization.T("set.graphics"), new GraphicsPage(_working));
            AddTab(Localization.T("set.audio"), new AudioPage(_working));
            var save = new BlueButton { Text = Localization.T("launcher.save"), Location = new Point(400, 500), Size = new Size(120, 42) };
            var cancel = new BlueButton { Text = Localization.T("menu.cancel"), Location = new Point(530, 500), Size = new Size(120, 42), TopColor = Color.FromArgb(138, 150, 166), BottomColor = Color.FromArgb(74, 85, 102) };
            save.Click += (s, e) => { _working.Save(); DialogResult = DialogResult.OK; Close(); };
            cancel.Click += (s, e) => { Localization.Current = current.Language; DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(_tabs); Controls.Add(save); Controls.Add(cancel);
        }

        public GameSettings Result { get { return _working; } }

        void AddTab(string title, Control page)
        {
            var tp = new TabPage(title) { BackColor = Theme.Background, ForeColor = Theme.Text };
            page.Dock = DockStyle.Fill;
            tp.Controls.Add(page);
            _tabs.TabPages.Add(tp);
        }
    }

    /// <summary>Main launcher screen: PLAY, settings, verify/repair, system check, data folder, version + offline info.</summary>
    sealed class MainForm : LauncherWindow
    {
        GameSettings _settings;
        readonly BlueButton _play, _settingsBtn, _verifyBtn, _checkBtn, _folderBtn;
        readonly Label _status, _info;
        readonly Panel _side;
        Process _game;

        public MainForm(string installDir, GameSettings settings) : base(installDir, settings)
        {
            _settings = settings;
            var card = new CardPanel { Location = new Point(0, 0), Size = new Size(540, 380) };
            _info = new Label { Location = new Point(18, 16), Size = new Size(505, 340), BackColor = Color.Transparent, ForeColor = Theme.Text, Font = Theme.Font(10f) };
            card.Controls.Add(_info);
            _side = new Panel { Location = new Point(560, 0), Size = new Size(292, 390), BackColor = Theme.Background };
            _play = new BlueButton { Size = new Size(290, 78), Location = new Point(0, 0), Big = true, Font = Theme.Font(20f, FontStyle.Bold) };
            _status = new Label { Location = new Point(0, 84), Size = new Size(290, 40), TextAlign = ContentAlignment.TopCenter, ForeColor = Theme.Ok, BackColor = Color.Transparent };
            _settingsBtn = new BlueButton { Size = new Size(290, 44), Location = new Point(0, 130) };
            _verifyBtn = new BlueButton { Size = new Size(290, 44), Location = new Point(0, 182) };
            _checkBtn = new BlueButton { Size = new Size(290, 44), Location = new Point(0, 234) };
            _folderBtn = new BlueButton { Size = new Size(290, 44), Location = new Point(0, 286), TopColor = Color.FromArgb(138, 150, 166), BottomColor = Color.FromArgb(74, 85, 102) };
            _side.Controls.AddRange(new Control[] { _play, _status, _settingsBtn, _verifyBtn, _checkBtn, _folderBtn });
            Body.Controls.Add(card);
            Body.Controls.Add(_side);

            _play.Click += (s, e) => Play();
            _settingsBtn.Click += (s, e) => OpenSettings();
            _verifyBtn.Click += (s, e) => ShowToolDialog(new VerifyPage(InstallDir), true);
            _checkBtn.Click += (s, e) => ShowToolDialog(new SystemCheckPage(InstallDir, true), false);
            _folderBtn.Click += (s, e) => { try { Process.Start(new ProcessStartInfo(GamePaths.DataDirectory) { UseShellExecute = true }); } catch (Exception ex) { MessageBox.Show(this, ex.Message); } };
            Relabel();
        }

        void Relabel()
        {
            Text = Localization.T("launcher.title");
            _play.Text = Localization.T("launcher.play");
            _settingsBtn.Text = Localization.T("launcher.settings");
            _verifyBtn.Text = Localization.T("launcher.verify");
            _checkBtn.Text = Localization.T("launcher.syscheck");
            _folderBtn.Text = Localization.T("launcher.open_logs");
            bool exists = File.Exists(Path.Combine(InstallDir, GameInfo.GameExecutable));
            _status.Text = exists ? Localization.T("launcher.status_ready") : Localization.Format("launcher.game_missing", GameInfo.GameExecutable);
            _status.ForeColor = exists ? Theme.Ok : Theme.Bad;
            var g = _settings.Graphics;
            _info.Text =
                GameInfo.ReleaseTitle + "\n" + Localization.T("launcher.version") + ": " + GameInfo.VersionLabel + "\n\n" +
                Localization.T("launcher.no_account") + "\n\n" +
                Localization.T("launcher.offline") + "\n\n" +
                Localization.T("set.language") + ": " + Localization.LanguageNames[Array.IndexOf(Localization.Languages, _settings.Language) < 0 ? 0 : Array.IndexOf(Localization.Languages, _settings.Language)] + "\n" +
                Localization.T("set.graphics") + ": " + g.Preset + ", " + g.ResolutionWidth + "×" + g.ResolutionHeight + ", " + (g.Fullscreen ? Localization.T("set.fullscreen") : Localization.T("set.windowed")) + "\n" +
                Localization.T("set.master") + ": " + (int)(_settings.Audio.Master * 100) + "%   " + Localization.T("set.music") + ": " + (int)(_settings.Audio.Music * 100) + "%\n\n" +
                Localization.T("menu.multiplayer_closed");
        }

        void OpenSettings()
        {
            using (var f = new SettingsForm(_settings))
            {
                if (f.ShowDialog(this) == DialogResult.OK) { _settings = f.Result; Localization.Current = _settings.Language; }
                else _settings = GameSettings.Load();
            }
            Relabel();
        }

        void ShowToolDialog(UserControl page, bool verify)
        {
            using (var dlg = new Form
            {
                Text = verify ? Localization.T("launcher.verify") : Localization.T("launcher.syscheck"),
                ClientSize = new Size(640, 470), FormBorderStyle = FormBorderStyle.FixedDialog, MaximizeBox = false, MinimizeBox = false,
                StartPosition = FormStartPosition.CenterParent, BackColor = Theme.Background, ForeColor = Theme.Text, Font = Theme.Font(9.5f),
            })
            {
                page.Location = new Point(14, 10); page.Size = new Size(612, 450);
                dlg.Controls.Add(page);
                dlg.Shown += (s, e) =>
                {
                    var v = page as VerifyPage; if (v != null) v.Start();
                    var c = page as SystemCheckPage; if (c != null) c.Start();
                };
                dlg.ShowDialog(this);
            }
        }

        void Play()
        {
            string exe = Path.Combine(InstallDir, GameInfo.GameExecutable);
            if (!File.Exists(exe))
            {
                MessageBox.Show(this, Localization.Format("launcher.game_missing", exe), GameInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            if (_game != null && !_game.HasExited) return;
            try
            {
                _settings.Save(); // the game reads the same settings.json
                _game = Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = InstallDir, UseShellExecute = false });
                _game.EnableRaisingEvents = true;
                _game.Exited += (s, e) => BeginInvoke((Action)GameExited);
                _play.Enabled = false;
                _status.Text = Localization.T("launcher.running"); _status.ForeColor = Theme.Warn;
                WindowState = FormWindowState.Minimized;
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, GameInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        void GameExited()
        {
            int code = 0;
            try { code = _game.ExitCode; } catch (Exception) { }
            _play.Enabled = true;
            WindowState = FormWindowState.Normal;
            Activate();
            _settings = GameSettings.Load(); // pick up changes made in the game's settings menu
            Localization.Current = _settings.Language;
            Relabel();
            if (code != 0)
                MessageBox.Show(this, Localization.Format("launcher.exit_code", code, GamePaths.LogFile), GameInfo.Title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
