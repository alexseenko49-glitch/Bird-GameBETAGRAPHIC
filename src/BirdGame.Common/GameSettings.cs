using System;
using System.Collections.Generic;

namespace BirdGame.Common
{
    /// <summary>Stored as a string in settings.json. Super (BETA FULL) is above Ultra; Extreme (0.2.1) is above Super and ignores performance.</summary>
    public enum GraphicsPreset { Low, Medium, High, Ultra, Super, Extreme, Custom }

    public sealed class GraphicsSettings
    {
        public GraphicsPreset Preset { get; set; } = GraphicsPreset.Medium;
        public int ResolutionWidth { get; set; } = 1280;
        public int ResolutionHeight { get; set; } = 720;
        public bool Fullscreen { get; set; } = false;
        public bool VSync { get; set; } = true;
        /// <summary>0 = off, 1 = low, 2 = medium, 3 = high, 4 = super, 5 = extreme (renderer decides resolution/cascades/filtering per level).</summary>
        public int ShadowQuality { get; set; } = 2;
        /// <summary>0 = low (half-res textures), 1 = medium, 2 = high (full res + anisotropic), 3 = extreme (extra hi-res texture set where it exists).</summary>
        public int TextureQuality { get; set; } = 1;
        /// <summary>Far view distance in metres.</summary>
        public float ViewDistance { get; set; } = 450f;
        /// <summary>0 = off, 1 = FXAA, 2 = MSAA 2x, 4 = MSAA 4x, 8 = MSAA 8x (clamped to the GPU maximum).</summary>
        public int AntiAliasing { get; set; } = 1;
        /// <summary>0 = low, 1 = medium, 2 = high, 3 = super, 4 = extreme (grass density, particles, post-processing, SSAO, light shafts...).</summary>
        public int EffectsQuality { get; set; } = 1;
        public float FieldOfView { get; set; } = 70f;
        /// <summary>Phones: resolution of the 3D picture as a share of the screen (the interface is always sharp); lowered further while the phone is too slow.</summary>
        public float RenderScale { get; set; } = 1f;
        /// <summary>Phones: 30 or 60 pictures per second.</summary>
        public int FpsLimit { get; set; } = 60;

        public void ApplyPreset(GraphicsPreset preset)
        {
            Preset = preset;
            if (Platform.Mobile) { ApplyPhonePreset(preset); return; }
            switch (preset)
            {
                case GraphicsPreset.Low:
                    ShadowQuality = 0; TextureQuality = 0; ViewDistance = 250f; AntiAliasing = 0; EffectsQuality = 0; break;
                case GraphicsPreset.Medium:
                    ShadowQuality = 1; TextureQuality = 1; ViewDistance = 400f; AntiAliasing = 1; EffectsQuality = 1; break;
                case GraphicsPreset.High:
                    ShadowQuality = 2; TextureQuality = 2; ViewDistance = 600f; AntiAliasing = 1; EffectsQuality = 2; break;
                case GraphicsPreset.Ultra:
                    ShadowQuality = 3; TextureQuality = 2; ViewDistance = 900f; AntiAliasing = 4; EffectsQuality = 2; break;
                case GraphicsPreset.Super:
                    ShadowQuality = 4; TextureQuality = 2; ViewDistance = 1400f; AntiAliasing = 4; EffectsQuality = 3; break;
                case GraphicsPreset.Extreme:
                    ShadowQuality = 5; TextureQuality = 3; ViewDistance = 2400f; AntiAliasing = 8; EffectsQuality = 4; break;
            }
        }

        /// <summary>Phones have three presets. Low and Medium look like Low and Medium on a PC with shorter grass and tree distances.</summary>
        void ApplyPhonePreset(GraphicsPreset preset)
        {
            switch (preset)
            {
                case GraphicsPreset.Low:
                    ShadowQuality = 0; TextureQuality = 0; ViewDistance = 220f; AntiAliasing = 0; EffectsQuality = 0; RenderScale = 0.7f; break;
                case GraphicsPreset.Medium:
                    ShadowQuality = 1; TextureQuality = 1; ViewDistance = 320f; AntiAliasing = 1; EffectsQuality = 1; RenderScale = 0.75f; break;
                case GraphicsPreset.Custom: break;
                default:
                    Preset = GraphicsPreset.High;
                    ShadowQuality = 2; TextureQuality = 1; ViewDistance = 450f; AntiAliasing = 1; EffectsQuality = 2; RenderScale = 0.9f; break;
            }
        }

        public void Clamp()
        {
            if (!(RenderScale >= 0.5f && RenderScale <= 1f)) RenderScale = 1f;
            FpsLimit = FpsLimit == 30 ? 30 : 60;
            if (Platform.Mobile)
            {
                ShadowQuality = Math.Min(2, ShadowQuality); TextureQuality = Math.Min(1, TextureQuality); EffectsQuality = Math.Min(2, EffectsQuality);
                ViewDistance = Math.Min(600f, ViewDistance); if (AntiAliasing > 1) AntiAliasing = 1;
                if (Preset > GraphicsPreset.High && Preset != GraphicsPreset.Custom) Preset = GraphicsPreset.High;
            }
            ResolutionWidth = Math.Max(640, Math.Min(7680, ResolutionWidth));
            ResolutionHeight = Math.Max(480, Math.Min(4320, ResolutionHeight));
            ShadowQuality = Math.Max(0, Math.Min(5, ShadowQuality));
            TextureQuality = Math.Max(0, Math.Min(3, TextureQuality));
            ViewDistance = Math.Max(150f, Math.Min(3000f, ViewDistance));
            if (AntiAliasing != 0 && AntiAliasing != 1 && AntiAliasing != 2 && AntiAliasing != 4 && AntiAliasing != 8) AntiAliasing = 1;
            EffectsQuality = Math.Max(0, Math.Min(4, EffectsQuality));
            FieldOfView = Math.Max(50f, Math.Min(100f, FieldOfView));
        }
    }

    public sealed class AudioSettings
    {
        public float Master { get; set; } = 0.9f;
        public float Music { get; set; } = 0.7f;
        public float Effects { get; set; } = 0.8f;
        public float Environment { get; set; } = 0.8f;
        /// <summary>Microphone use is opt-in. Audio never leaves the computer in Local Mode.</summary>
        public bool MicrophoneEnabled { get; set; } = false;
        /// <summary>WinMM device number (-1 = system default).</summary>
        public int MicrophoneDevice { get; set; } = -1;
        public float MicrophoneSensitivity { get; set; } = 0.5f;

        public void Clamp()
        {
            Master = Clamp01(Master); Music = Clamp01(Music); Effects = Clamp01(Effects); Environment = Clamp01(Environment);
            MicrophoneSensitivity = Clamp01(MicrophoneSensitivity);
        }

        static float Clamp01(float v) { return float.IsNaN(v) ? 0.5f : Math.Max(0f, Math.Min(1f, v)); }
    }

    public sealed class ControlSettings
    {
        public float MouseSensitivity { get; set; } = 1.0f;
        public bool InvertY { get; set; } = false;
        /// <summary>Action name -> key name (Silk.NET Key enum names, plus MouseLeft/MouseRight).</summary>
        public Dictionary<string, string> KeyBindings { get; set; } = DefaultBindings();

        public static Dictionary<string, string> DefaultBindings()
        {
            return new Dictionary<string, string>
            {
                { "MoveForward", "W" },
                { "MoveBack", "S" },
                { "MoveLeft", "A" },
                { "MoveRight", "D" },
                { "Fly", "Space" },
                { "Descend", "ControlLeft" },
                { "Sprint", "ShiftLeft" },
                { "Chat", "T" },
                { "Voice", "V" },
                { "Ability", "Q" },
                { "Inventory", "Tab" },
                { "Interact", "E" },
                { "Call", "F" },
                { "Pause", "Escape" },
                // BETA FULL
                { "Attack", "MouseLeft" },
                { "Dodge", "MouseRight" },
                { "Minimap", "M" },
                { "PlayerList", "P" },
            };
        }

        public void FillMissingBindings()
        {
            if (KeyBindings == null) KeyBindings = new Dictionary<string, string>();
            foreach (var kv in DefaultBindings())
                if (!KeyBindings.ContainsKey(kv.Key)) KeyBindings[kv.Key] = kv.Value;
        }
    }

    public enum MinimapPosition { Right, Left, Off }

    /// <summary>HUD options (BETA FULL).</summary>
    public sealed class InterfaceSettings
    {
        /// <summary>Minimap corner: top-right (default), top-left, or hidden.</summary>
        public MinimapPosition MinimapPosition { get; set; } = MinimapPosition.Right;
        /// <summary>1 = default zoom; 0.5 .. 3.</summary>
        public float MinimapZoom { get; set; } = 1f;
        /// <summary>true = map turns with the player (player arrow points up); false = north up.</summary>
        public bool MinimapRotate { get; set; } = true;
        public bool ShowDamageNumbers { get; set; } = true;
        /// <summary>0..1 camera shake strength on hits.</summary>
        public float CameraShake { get; set; } = 0.7f;

        public void Clamp()
        {
            if (float.IsNaN(MinimapZoom)) MinimapZoom = 1f;
            MinimapZoom = Math.Max(0.5f, Math.Min(3f, MinimapZoom));
            if (float.IsNaN(CameraShake)) CameraShake = 0.7f;
            CameraShake = Math.Max(0f, Math.Min(1f, CameraShake));
        }
    }

    /// <summary>Multiplayer options (BETA FULL). Servers run inside the host's game; see docs/MULTIPLAYER.md.</summary>
    public sealed class MultiplayerSettings
    {
        public const int DefaultPort = 47777;          // TCP game traffic
        public const int DefaultDiscoveryPort = 47778; // UDP LAN discovery
        public string PlayerName { get; set; } = "";
        public string ServerName { get; set; } = "";
        public int Port { get; set; } = DefaultPort;
        public int MaxPlayers { get; set; } = 8;
        /// <summary>Last address typed in "Direct connect" (host or host:port).</summary>
        public string LastDirectAddress { get; set; } = "";

        public void Clamp()
        {
            if (PlayerName == null) PlayerName = "";
            PlayerName = PlayerName.Trim();
            if (PlayerName.Length > 16) PlayerName = PlayerName.Substring(0, 16);
            if (ServerName == null) ServerName = "";
            if (ServerName.Length > 32) ServerName = ServerName.Substring(0, 32);
            if (Port < 1024 || Port > 65535) Port = DefaultPort;
            MaxPlayers = Math.Max(2, Math.Min(16, MaxPlayers));
            if (LastDirectAddress == null) LastDirectAddress = "";
        }
    }

    /// <summary>
    /// All user settings. Stored as JSON in GamePaths.SettingsFile and shared by launcher and game,
    /// so a change made in either one is picked up by the other.
    /// </summary>
    public sealed class GameSettings
    {
        public int SchemaVersion { get; set; } = 2;
        public string Language { get; set; } = "en";
        public bool FirstRunCompleted { get; set; } = false;
        public GraphicsSettings Graphics { get; set; } = new GraphicsSettings();
        public AudioSettings Audio { get; set; } = new AudioSettings();
        public ControlSettings Controls { get; set; } = new ControlSettings();
        public InterfaceSettings Interface { get; set; } = new InterfaceSettings();
        public MultiplayerSettings Multiplayer { get; set; } = new MultiplayerSettings();

        public static GameSettings Load()
        {
            var s = Json.ReadFileOrDefault(GamePaths.SettingsFile, () => new GameSettings());
            s.Sanitize();
            return s;
        }

        public void Save()
        {
            Sanitize();
            Json.WriteFileAtomic(GamePaths.SettingsFile, this);
        }

        public void Sanitize()
        {
            if (Graphics == null) Graphics = new GraphicsSettings();
            if (Audio == null) Audio = new AudioSettings();
            if (Controls == null) Controls = new ControlSettings();
            if (Interface == null) Interface = new InterfaceSettings();
            if (Multiplayer == null) Multiplayer = new MultiplayerSettings();
            Interface.Clamp();
            Multiplayer.Clamp();
            if (!Localization.IsSupported(Language)) Language = "en";
            Graphics.Clamp();
            Audio.Clamp();
            Controls.FillMissingBindings();
            if (Controls.MouseSensitivity <= 0.05f || Controls.MouseSensitivity > 5f) Controls.MouseSensitivity = 1f;
        }
    }
}
