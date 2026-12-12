using System;
using System.Diagnostics;
using BirdEngine.Assets;
using BirdEngine.Audio;
using BirdEngine.Graphics;
using BirdEngine.Input;
using BirdEngine.UI;
using BirdGame.Common;
using Silk.NET.Maths;
using Silk.NET.OpenGL;
using Silk.NET.Windowing;

namespace BirdEngine.Core
{
    public sealed class EngineOptions
    {
        public string Title = GameInfo.ReleaseTitle;
        public int Width = 1280;
        public int Height = 720;
        public bool Fullscreen;
        public bool VSync = true;
        /// <summary>MSAA samples for the default framebuffer (0 = off).</summary>
        public int Samples;
        /// <summary>If set, the engine runs with a fixed timestep of this many seconds (deterministic screenshots / tests).</summary>
        public float FixedTimestep;
        /// <summary>Hide the window (offscreen tests). Rendering still happens.</summary>
        public bool Hidden;
    }

    /// <summary>
    /// BIRD ENGINE host. Owns the window, the OpenGL context, input, audio, assets, renderers and the active scene.
    /// One instance per process (Engine.Instance).
    /// </summary>
    public sealed class Engine : IDisposable
    {
        public static Engine Instance { get; private set; }

        public IWindow Window { get; private set; }
        public GL GL { get; private set; }
        public InputManager Input { get; private set; }
        public AudioEngine Audio { get; private set; }
        public AssetManager Assets { get; private set; }
        public UIRenderer UI { get; private set; }
        public SceneRenderer Renderer { get; private set; }
        public GameSettings Settings { get; private set; }
        public EngineOptions Options { get; private set; }

        /// <summary>Framebuffer size in pixels.</summary>
        public int Width { get; private set; }
        public int Height { get; private set; }
        public double TotalTime { get; private set; }
        public float DeltaTime { get; private set; }
        public long FrameCount { get; private set; }
        public float Fps { get; private set; }
        public string GpuRenderer { get; private set; }
        public string GlVersion { get; private set; }

        /// <summary>Called once after the GL context and all subsystems are ready. Set the first scene here.</summary>
        public event Action Loaded;
        /// <summary>Called every frame after the scene rendered (screenshots, automation).</summary>
        public event Action<float> PostFrame;

        Scene _scene;
        Scene _pendingScene;
        bool _quitRequested;
        float _fpsAccum; int _fpsFrames;
        readonly Stopwatch _clock = new Stopwatch();
        double _lastTime;

        public Scene CurrentScene { get { return _scene; } }

        public Engine(EngineOptions options, GameSettings settings)
        {
            if (Instance != null) throw new InvalidOperationException("Only one Engine may exist.");
            Instance = this;
            Options = options;
            Settings = settings;
        }

        public void Run()
        {
            var o = WindowOptions.Default;
            o.Title = Options.Title;
            o.Size = new Vector2D<int>(Options.Width, Options.Height);
            o.WindowState = Options.Fullscreen ? WindowState.Fullscreen : WindowState.Normal;
            o.WindowBorder = Options.Fullscreen ? WindowBorder.Hidden : WindowBorder.Resizable;
            o.VSync = Options.VSync;
            o.Samples = Options.Samples;
            o.IsVisible = !Options.Hidden;
            o.API = new GraphicsAPI(ContextAPI.OpenGL, ContextProfile.Core, ContextFlags.ForwardCompatible, new APIVersion(3, 3));
            o.PreferredDepthBufferBits = 24;
            o.PreferredStencilBufferBits = 8;
            o.FramesPerSecond = 0;
            o.UpdatesPerSecond = 0;
            o.ShouldSwapAutomatically = true;

            Silk.NET.Windowing.Glfw.GlfwWindowing.RegisterPlatform();
            Silk.NET.Input.Glfw.GlfwInput.RegisterPlatform();
            Window = Silk.NET.Windowing.Window.Create(o);
            Window.Load += OnLoad;
            Window.Render += OnRender;
            Window.FramebufferResize += OnResize;
            Window.Closing += OnClosing;
            Window.Run();
            Dispose();
        }

        void OnLoad()
        {
            GL = GL.GetApi(Window);
            GLDevice.Init(GL);
            GpuRenderer = GL.GetStringS(StringName.Renderer);
            GlVersion = GL.GetStringS(StringName.Version);
            Log.Info("OpenGL: " + GlVersion + " on " + GpuRenderer + " (" + GL.GetStringS(StringName.Vendor) + ")");

            var fb = Window.FramebufferSize;
            Width = Math.Max(1, fb.X); Height = Math.Max(1, fb.Y);

            Assets = new AssetManager(GamePaths.FindAssetsDirectory());
            Log.Info("Assets: " + Assets.Root);
            Input = new InputManager(Window, Settings);
            Audio = new AudioEngine(Assets, Settings.Audio);
            UI = new UIRenderer(GL, Assets);
            Renderer = new SceneRenderer(GL, Assets, Settings.Graphics);
            Renderer.Resize(Width, Height);

            _clock.Start();
            _lastTime = 0;
            if (Loaded != null) Loaded();
        }

        void OnResize(Vector2D<int> size)
        {
            Width = Math.Max(1, size.X); Height = Math.Max(1, size.Y);
            GL.Viewport(0, 0, (uint)Width, (uint)Height);
            if (Renderer != null) Renderer.Resize(Width, Height);
            if (_scene != null) _scene.Resize(Width, Height);
        }

        void OnRender(double _)
        {
            double now = _clock.Elapsed.TotalSeconds;
            float dt = Options.FixedTimestep > 0 ? Options.FixedTimestep : (float)(now - _lastTime);
            _lastTime = now;
            if (dt > 0.1f) dt = 0.1f;
            if (dt < 0f) dt = 0f;
            DeltaTime = dt;
            TotalTime += dt;
            FrameCount++;

            _fpsAccum += (float)Math.Max(1e-4, Options.FixedTimestep > 0 ? dt : dt); _fpsFrames++;
            if (_fpsAccum >= 0.5f) { Fps = _fpsFrames / _fpsAccum; _fpsAccum = 0; _fpsFrames = 0; }

            if (_pendingScene != null)
            {
                var next = _pendingScene; _pendingScene = null;
                if (_scene != null) { try { _scene.Exit(); } catch (Exception ex) { Log.Error("Scene exit failed", ex); } }
                _scene = next;
                _scene.Engine = this;
                _scene.Enter();
                _scene.Resize(Width, Height);
            }

            Input.BeginFrame();
            foreach (char c in Input.TakeTypedChars()) if (_scene != null) _scene.OnTextInput(c);

            if (_scene != null) _scene.Update(dt);
            Audio.Update(dt);

            GL.Viewport(0, 0, (uint)Width, (uint)Height);
            GL.ClearColor(0.05f, 0.07f, 0.1f, 1f);
            GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit | ClearBufferMask.StencilBufferBit);
            if (_scene != null) _scene.Render(dt);

            if (PostFrame != null) PostFrame(dt);
            Input.EndFrame();

            if (_quitRequested) Window.Close();
        }

        void OnClosing()
        {
            if (_scene != null) { try { _scene.Exit(); } catch (Exception ex) { Log.Error("Scene exit failed", ex); } _scene = null; }
        }

        /// <summary>Switch scene at the start of the next frame.</summary>
        public void SetScene(Scene scene) { _pendingScene = scene; }

        public void Quit() { _quitRequested = true; }

        /// <summary>Saves the current back buffer as PNG. Call after rendering (e.g. from PostFrame).</summary>
        public void SaveScreenshot(string path)
        {
            byte[] pixels = GLDevice.ReadBackBuffer(Width, Height);
            ImageIO.SavePng(path, pixels, Width, Height, true);
            Log.Info("Screenshot saved: " + path);
        }

        public void Dispose()
        {
            if (Audio != null) { Audio.Dispose(); Audio = null; }
            if (Instance == this) Instance = null;
        }
    }
}
