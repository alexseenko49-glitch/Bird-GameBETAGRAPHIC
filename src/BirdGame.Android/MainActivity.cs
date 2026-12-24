using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Threading;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Graphics;
using Android.Net.Wifi;
using Android.Opengl;
using Android.OS;
using Android.Runtime;
using Android.Views;
using Android.Views.InputMethods;
using Android.Widget;
using BirdEngine.Audio;
using BirdEngine.Core;
using BirdGame.Common;
using BirdGame.Core;
using Key = Silk.NET.Input.Key;

namespace BirdGame.Droid
{
    /// <summary>
    /// The phone window. First start: unpacks the assets (progress bar). Then the GL thread of the GLSurfaceView runs the engine;
    /// touches, the soft keyboard and the back button are handed to the InputManager.
    /// </summary>
    [Activity(Label = "Bird Game 1", MainLauncher = true, Exported = true, Theme = "@android:style/Theme.Material.NoActionBar.Fullscreen",
        ScreenOrientation = ScreenOrientation.SensorLandscape, ResizeableActivity = false, LaunchMode = LaunchMode.SingleTask, WindowSoftInputMode = SoftInput.AdjustResize,
        ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize | ConfigChanges.ScreenLayout | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden | ConfigChanges.Navigation | ConfigChanges.UiMode | ConfigChanges.Density)]
    public sealed class MainActivity : Activity, ViewTreeObserver.IOnGlobalLayoutListener
    {
        GameView _view;
        LinearLayout _splash;
        ProgressBar _bar;
        TextView _text;
        WifiManager.MulticastLock _lan;
        Handler _ui;
        internal volatile bool AssetsReady;
        internal static bool EngineStarted;
        string _files;

        protected override void OnCreate(Bundle state)
        {
            base.OnCreate(state);
            _ui = new Handler(Looper.MainLooper);
            Window.AddFlags(WindowManagerFlags.KeepScreenOn | WindowManagerFlags.Fullscreen);
            if (Build.VERSION.SdkInt >= BuildVersionCodes.P) { var a = Window.Attributes; a.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges; Window.Attributes = a; }
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R) Window.SetDecorFitsSystemWindows(false);

            _files = FilesDir.AbsolutePath;
            Platform.Mobile = true; Platform.Gles = true;
            Platform.CopyText = text => _ui.Post(() => ((ClipboardManager)GetSystemService(ClipboardService)).PrimaryClip = ClipData.NewPlainText("report", text));
            Platform.Keyboard = on => _ui.Post(() => ShowKeyboard(on));
            GamePaths.OverrideDataDirectory(System.IO.Path.Combine(_files, "data"));
            Log.Init();
            BirdEngine.Core.FrameTimes.Device = GameInfo.ReleaseTitle + " " + GameInfo.VersionLabel + " build 2, " + Build.Manufacturer + " " + Build.Model + ", Android " + Build.VERSION.Release;
            Log.Info(GameInfo.ReleaseTitle + " " + GameInfo.VersionLabel + " on " + Build.Manufacturer + " " + Build.Model + ", Android " + Build.VERSION.Release + " (API " + (int)Build.VERSION.SdkInt + ")");
            AndroidEnvironment.UnhandledExceptionRaiser += (s, e) => { Log.Error("Unhandled", e.Exception); };

            var root = new FrameLayout(this);
            _view = new GameView(this);
            root.AddView(_view, new FrameLayout.LayoutParams(-1, -1));
            BuildSplash(root);
            SetContentView(root);
            root.ViewTreeObserver.AddOnGlobalLayoutListener(this);
            Immersive();
            new Thread(PrepareAssets) { IsBackground = true, Name = "Assets" }.Start();
        }

        // ---------------- start screen ----------------
        static string Pick(string en, string ru, string uk) { string l = Java.Util.Locale.Default.Language; return l == "ru" ? ru : l == "uk" ? uk : en; }

        void BuildSplash(FrameLayout root)
        {
            float d = Resources.DisplayMetrics.Density;
            _splash = new LinearLayout(this) { Orientation = Orientation.Vertical };
            _splash.SetGravity(GravityFlags.Center);
            _splash.SetBackgroundColor(Color.Rgb(11, 13, 16));
            var title = new TextView(this) { Text = "BIRD GAME 1", TextSize = 40 };
            title.SetTextColor(Color.White); title.SetTypeface(null, TypefaceStyle.Bold); title.Gravity = GravityFlags.Center;
            _bar = new ProgressBar(this, null, global::Android.Resource.Attribute.ProgressBarStyleHorizontal) { Max = 1000 };
            _text = new TextView(this) { Text = "", TextSize = 15 };
            _text.SetTextColor(Color.Rgb(170, 178, 188)); _text.Gravity = GravityFlags.Center;
            _splash.AddView(title);
            _splash.AddView(_bar, new LinearLayout.LayoutParams((int)(320 * d), -2) { TopMargin = (int)(24 * d) });
            _splash.AddView(_text, new LinearLayout.LayoutParams(-2, -2) { TopMargin = (int)(8 * d) });
            root.AddView(_splash, new FrameLayout.LayoutParams(-1, -1));
        }

        void Progress(float f, string text) { _ui.Post(() => { if (_splash == null) return; _bar.Progress = (int)(f * 1000); _text.Text = text; }); }
        internal void HideSplash() { _ui.Post(() => { if (_splash != null) { ((ViewGroup)_splash.Parent).RemoveView(_splash); _splash = null; } }); }

        void PrepareAssets()
        {
            try
            {
                string dir = System.IO.Path.Combine(_files, "assets"), mark = System.IO.Path.Combine(_files, "assets.ok"), want;
                using (var r = new StreamReader(Assets.Open("pack.txt"))) want = r.ReadToEnd().Trim();
                if (!File.Exists(mark) || File.ReadAllText(mark) != want)
                {
                    string msg = Pick("First start: unpacking the game", "Первый запуск: распаковка игры", "Перший запуск: розпакування гри");
                    Progress(0f, msg);
                    if (File.Exists(mark)) File.Delete(mark);
                    if (Directory.Exists(dir)) Directory.Delete(dir, true);
                    long total = long.Parse(want.Split(' ')[2], CultureInfo.InvariantCulture), done = 0;
                    if (new StatFs(_files).AvailableBytes < total + (40L << 20))
                        throw new IOException(Pick("Not enough free space: 250 MB are needed.", "Не хватает свободного места: нужно 250 МБ.", "Не вистачає вільного місця: потрібно 250 МБ."));
                    var buf = new byte[1 << 17];
                    // the archive lies uncompressed in the APK and is read front to back
                    using (var fd = Assets.OpenFd("pack.zip"))
                    using (var raw = fd.CreateInputStream())
                    using (var zip = new Java.Util.Zip.ZipInputStream(new BufferedStream(raw, 1 << 17)))
                    {
                        Java.Util.Zip.ZipEntry e;
                        int shown = -1;
                        while ((e = zip.NextEntry) != null)
                        {
                            string path = System.IO.Path.Combine(dir, e.Name);
                            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
                            using (var o = File.Create(path)) { int n; while ((n = zip.Read(buf, 0, buf.Length)) > 0) { o.Write(buf, 0, n); done += n; } }
                            int pc = (int)(done * 100 / Math.Max(1, total));
                            if (pc != shown) { shown = pc; Progress(done / (float)total, msg + "  " + pc + "%"); }
                        }
                    }
                    if (done != total) throw new IOException("Unpacked " + done + " of " + total + " bytes");
                    File.WriteAllText(mark, want);
                }
                System.Environment.SetEnvironmentVariable("BIRDGAME_ASSETS_DIR", dir);
                // tests: am start --es worldhash 1 writes the fingerprint of all maps, to compare with a PC (multiplayer needs the same world)
                if (Intent.GetStringExtra("worldhash") != null) { World.WorldFingerprint.WriteAll(System.IO.Path.Combine(GamePaths.DataDirectory, "world.txt")); Log.Info("World hash written"); }
                Progress(1f, Pick("Loading", "Загрузка", "Завантаження"));
                AssetsReady = true;
            }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>Shows what went wrong together with the log, so that it can be copied and sent.</summary>
        internal void Fail(Exception ex)
        {
            Log.Error("Fatal error", ex);
            string log = "";
            try { using (var fs = new FileStream(Log.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (var r = new StreamReader(fs)) log = r.ReadToEnd(); } catch (Exception) { }
            if (log.Length > 12000) log = log.Substring(log.Length - 12000);
            _ui.Post(() =>
            {
                string text = ex.Message + "\n\n" + log;
                new AlertDialog.Builder(this).SetTitle("Bird Game 1").SetMessage(text).SetCancelable(false)
                    .SetPositiveButton(Pick("Copy", "Скопировать", "Скопіювати"), (s, e) => { ((ClipboardManager)GetSystemService(ClipboardService)).PrimaryClip = ClipData.NewPlainText("log", text); Quit(); })
                    .SetNegativeButton(Pick("Close", "Закрыть", "Закрити"), (s, e) => Quit()).Show();
            });
        }

        internal void Quit() { _ui.Post(() => { FinishAndRemoveTask(); Process.KillProcess(Process.MyPid()); }); }

        // ---------------- engine (GL thread) ----------------
        internal Engine StartEngine(int w, int h)
        {
            bool first = !File.Exists(GamePaths.SettingsFile);
            var settings = GameSettings.Load();
            if (first)
            {
                string l = Java.Util.Locale.Default.Language;
                settings.Language = l == "ru" || l == "uk" ? l : "en";
                var mi = new ActivityManager.MemoryInfo();
                ((ActivityManager)GetSystemService(ActivityService)).GetMemoryInfo(mi);
                bool strong = mi.TotalMem > 5L << 30 && System.Environment.ProcessorCount >= 8;
                settings.Graphics.ApplyPreset(strong ? GraphicsPreset.Medium : GraphicsPreset.Low);
                settings.FirstRunCompleted = true;
                settings.Save();
            }
            Localization.Current = settings.Language;
            GameArgs.Current = GameArgs.Parse((Intent.GetStringExtra("args") ?? "").Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)); // tests: am start --es args "--scene game"
            var engine = new Engine(new EngineOptions(), settings);
            var app = new GameApp(engine, GameArgs.Current);
            engine.Loaded += app.OnLoaded;
            engine.PostFrame += app.OnPostFrame;
            engine.HostStart(Silk.NET.OpenGL.GL.GetApi(Proc), w, h);
            Platform.DisplayChanged = g => ApplyFps(g);
            ApplyFps(settings.Graphics);
            EngineStarted = true;
            return engine;
        }

        [DllImport("libEGL.so")] static extern IntPtr eglGetProcAddress(string name);
        static IntPtr _gles;
        static IntPtr Proc(string name)
        {
            IntPtr p;
            if (_gles == IntPtr.Zero && !NativeLibrary.TryLoad("libGLESv3.so", out _gles)) _gles = new IntPtr(-1);
            if (_gles != new IntPtr(-1) && NativeLibrary.TryGetExport(_gles, name, out p)) return p;
            return eglGetProcAddress(name);
        }

        /// <summary>GL thread: 30 frames = every second refresh of a 60 Hz screen.</summary>
        void ApplyFps(GraphicsSettings g)
        {
            float hz = 60f;
            try { hz = WindowManager.DefaultDisplay.RefreshRate; } catch (Exception) { }
            EGL14.EglSwapInterval(EGL14.EglGetCurrentDisplay(), Math.Max(1, (int)Math.Round(hz / g.FpsLimit)));
        }

        internal bool IsHot()
        {
            if (Build.VERSION.SdkInt < BuildVersionCodes.Q) return false;
            try { return (int)((PowerManager)GetSystemService(PowerService)).CurrentThermalStatus >= 2; } catch (Exception) { return false; }
        }

        // ---------------- window ----------------
        void Immersive()
        {
#pragma warning disable CA1422, CS0618
            Window.DecorView.SystemUiVisibility = (StatusBarVisibility)(SystemUiFlags.ImmersiveSticky | SystemUiFlags.HideNavigation | SystemUiFlags.Fullscreen | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation | SystemUiFlags.LayoutStable);
#pragma warning restore CA1422, CS0618
        }

        public override void OnWindowFocusChanged(bool focus) { base.OnWindowFocusChanged(focus); if (focus) Immersive(); }

        void ShowKeyboard(bool on)
        {
            var imm = (InputMethodManager)GetSystemService(InputMethodService);
            if (on) { _view.RequestFocus(); imm.RestartInput(_view); imm.ShowSoftInput(_view, ShowFlags.Forced); }
            else { imm.HideSoftInputFromWindow(_view.WindowToken, 0); Platform.KeyboardHeight = 0; Immersive(); }
        }

        bool _keyboardUp;
        public void OnGlobalLayout()
        {
            var decor = Window.DecorView;
            int kb;
            var insets = decor.RootWindowInsets;
            if (Build.VERSION.SdkInt >= BuildVersionCodes.R && insets != null) kb = insets.GetInsets(WindowInsets.Type.Ime()).Bottom;
            else { var r = new Rect(); decor.GetWindowVisibleDisplayFrame(r); kb = decor.Height - r.Bottom; }
            bool up = kb > decor.Height / 6;
            Platform.KeyboardHeight = up ? (int)(kb * _view.Ratio) : 0;
            if (_keyboardUp && !up) { var e = Engine.Instance; if (e != null && e.Input != null) e.Input.HostKeyboardClosed(); Immersive(); }
            _keyboardUp = up;
            if (Build.VERSION.SdkInt >= BuildVersionCodes.P && insets != null && insets.DisplayCutout != null)
            {
                Platform.SafeLeft = insets.DisplayCutout.SafeInsetLeft * _view.Ratio;
                Platform.SafeRight = insets.DisplayCutout.SafeInsetRight * _view.Ratio;
            }
        }

#pragma warning disable CS0672, CA1422
        public override void OnBackPressed() { var e = Engine.Instance; if (e != null && e.Input != null) e.Input.HostKeyTap(Key.Escape); }
#pragma warning restore CS0672, CA1422

        protected override void OnPause()
        {
            base.OnPause();
            _paused = true;
            AndroidAudioOutput.Paused = true;
            _view.QueueEvent(() => { var e = Engine.Instance; if (EngineStarted && e != null) e.HostSuspend(); });
            _view.OnPause();
            if (_lan != null) { try { _lan.Release(); } catch (Exception) { } _lan = null; }
        }

        /// <summary>Coming back from an upright home screen Android sometimes does not turn the screen again: ask once more, a few times.</summary>
        void CheckLandscape(int tries)
        {
            _ui.PostDelayed(() =>
            {
                if (_paused || Window.DecorView.Width >= Window.DecorView.Height) return;
                Log.Info("Screen is still upright, asking again");
                RequestedOrientation = ScreenOrientation.Landscape;
                _ui.PostDelayed(() => { RequestedOrientation = ScreenOrientation.SensorLandscape; if (tries > 1) CheckLandscape(tries - 1); }, 1500);
            }, 1000);
        }
        bool _paused;

        protected override void OnResume()
        {
            base.OnResume();
            _paused = false; CheckLandscape(5);
            Immersive();
            AndroidAudioOutput.Paused = false;
            _view.OnResume();
            _view.QueueEvent(() => { var e = Engine.Instance; if (EngineStarted && e != null) e.HostResumed(); });
            // broadcasts of servers in the home network only reach apps that ask for them
            try { _lan = ((WifiManager)ApplicationContext.GetSystemService(WifiService)).CreateMulticastLock("birdgame"); _lan.Acquire(); } catch (Exception) { _lan = null; }
        }

        /// <summary>The GL context (all textures) was lost in the background: start again, the game was saved when it went there.</summary>
        internal void Restart()
        {
            var i = PackageManager.GetLaunchIntentForPackage(PackageName);
            i.AddFlags(ActivityFlags.NewTask | ActivityFlags.ClearTask);
            StartActivity(i);
            Java.Lang.JavaSystem.Exit(0);
        }
    }

    sealed class GameView : GLSurfaceView, GLSurfaceView.IRenderer
    {
        const int MaxHeight = 1080; // sharper is not visible at this size, but costs time and battery
        readonly MainActivity _a;
        Engine _engine;
        int _w, _h, _frames, _upright;
        bool _failed;
        /// <summary>Picture pixels per screen pixel.</summary>
        public volatile float Ratio = 1f;

        public GameView(MainActivity a) : base(a)
        {
            _a = a;
            SetEGLContextClientVersion(3);
            SetEGLConfigChooser(8, 8, 8, 0, 16, 0);
            PreserveEGLContextOnPause = true;
            Focusable = true; FocusableInTouchMode = true;
            SetRenderer(this);
            RenderMode = Rendermode.Continuously;
        }

        protected override void OnSizeChanged(int w, int h, int ow, int oh)
        {
            base.OnSizeChanged(w, h, ow, oh);
            if (w <= 0 || h <= 0) return;
            Ratio = Math.Min(1f, MaxHeight / (float)Math.Min(w, h));
            if (Ratio < 1f) Holder.SetFixedSize((int)(w * Ratio), (int)(h * Ratio)); else Holder.SetSizeFromLayout();
        }

        public void OnSurfaceCreated(Javax.Microedition.Khronos.Opengles.IGL10 gl, Javax.Microedition.Khronos.Egl.EGLConfig config)
        {
            if (MainActivity.EngineStarted) _a.Restart();
        }

        public void OnSurfaceChanged(Javax.Microedition.Khronos.Opengles.IGL10 gl, int w, int h)
        {
            _w = w; _h = h;
            if (_engine != null) _engine.HostResize(w, h);
        }

        public void OnDrawFrame(Javax.Microedition.Khronos.Opengles.IGL10 gl)
        {
            // upright for a moment while the screen turns: wait, but never for good
            if (_w >= _h) _upright = 0; else if (_a.AssetsReady && _upright < 400) _upright++;
            if (_failed || !_a.AssetsReady || (_w < _h && _upright < 400)) { GLES20.GlClearColor(0.043f, 0.05f, 0.063f, 1f); GLES20.GlClear(GLES20.GlColorBufferBit); Thread.Sleep(15); return; }
            try
            {
                if (_engine == null) { _engine = _a.StartEngine(_w, _h); return; }
                if (!_engine.HostFrame()) { _failed = true; _engine.HostStop(); _a.Quit(); return; }
                if (++_frames == 2) _a.HideSplash();
                if (_frames % 300 == 0) Platform.Hot = _a.IsHot();
            }
            catch (Exception ex) { _failed = true; _a.Fail(ex); }
        }

        public override bool OnTouchEvent(MotionEvent e)
        {
            var eng = Engine.Instance;
            if (eng == null || eng.Input == null) return true;
            var input = eng.Input; float k = Ratio; int i = e.ActionIndex;
            switch (e.ActionMasked)
            {
                case MotionEventActions.Down: case MotionEventActions.PointerDown: input.HostTouch(0, e.GetPointerId(i), e.GetX(i) * k, e.GetY(i) * k); break;
                case MotionEventActions.Move: for (int p = 0; p < e.PointerCount; p++) input.HostTouch(1, e.GetPointerId(p), e.GetX(p) * k, e.GetY(p) * k); break;
                case MotionEventActions.Up: case MotionEventActions.PointerUp: input.HostTouch(2, e.GetPointerId(i), e.GetX(i) * k, e.GetY(i) * k); break;
                case MotionEventActions.Cancel: input.HostTouch(3, 0, 0, 0); break;
            }
            return true;
        }

        // ---------------- soft keyboard ----------------
        public override bool OnCheckIsTextEditor() { return true; }
        public override IInputConnection OnCreateInputConnection(EditorInfo info)
        {
            // "visible password": the keyboard sends finished letters one by one instead of suggestions
            info.InputType = global::Android.Text.InputTypes.ClassText | global::Android.Text.InputTypes.TextVariationVisiblePassword | global::Android.Text.InputTypes.TextFlagNoSuggestions;
            info.ImeOptions = (ImeFlags)((int)ImeAction.Done | (int)ImeFlags.NoExtractUi | (int)ImeFlags.NoFullscreen);
            return new Typing(this);
        }

        sealed class Typing : BaseInputConnection
        {
            string _composing = "";
            public Typing(View v) : base(v, false) { }
            static void Tap(Key k) { var e = Engine.Instance; if (e != null && e.Input != null) e.Input.HostKeyTap(k); }
            static void Send(string s) { var e = Engine.Instance; if (e == null || e.Input == null) return; foreach (char c in s) if (c == '\n') e.Input.HostKeyTap(Key.Enter); else e.Input.HostChar(c); }
            // keyboards that compose anyway: type the difference
            void Change(string now)
            {
                int same = 0; while (same < now.Length && same < _composing.Length && now[same] == _composing[same]) same++;
                for (int i = same; i < _composing.Length; i++) Tap(Key.Backspace);
                Send(now.Substring(same));
            }
            public override bool SetComposingText(Java.Lang.ICharSequence text, int pos) { string t = text == null ? "" : text.ToString(); Change(t); _composing = t; return true; }
            public override bool CommitText(Java.Lang.ICharSequence text, int pos) { Change(text == null ? "" : text.ToString()); _composing = ""; return true; }
            public override bool FinishComposingText() { _composing = ""; return true; }
            public override bool DeleteSurroundingText(int before, int after) { for (int i = 0; i < before; i++) Tap(Key.Backspace); return true; }
            public override bool PerformEditorAction(ImeAction a) { Tap(Key.Enter); return true; }
            public override bool SendKeyEvent(KeyEvent e)
            {
                if (e.Action != KeyEventActions.Down) return true;
                if (e.KeyCode == Keycode.Del) Tap(Key.Backspace);
                else if (e.KeyCode == Keycode.Enter) Tap(Key.Enter);
                else if (e.UnicodeChar > 0) Send(((char)e.UnicodeChar).ToString());
                return true;
            }
        }
    }
}
