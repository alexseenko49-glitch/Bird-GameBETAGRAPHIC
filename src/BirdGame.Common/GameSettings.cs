using System;
using System.Collections.Generic;

namespace BirdGame.Common
{
    public enum GraphicsPreset { Low, Medium, High, Ultra, Custom }

    public sealed class GraphicsSettings
    {
        public GraphicsPreset Preset { get; set; } = GraphicsPreset.Medium;
        public int ResolutionWidth { get; set; } = 1280;
        public int ResolutionHeight { get; set; } = 720;
        public bool Fullscreen { get; set; } = false;
        public bool VSync { get; set; } = true;
        /// <summary>0 = off, 1 = low (1024), 2 = medium (2048), 3 = high (4096 + PCF).</summary>
        public int ShadowQuality { get; set; } = 2;
        /// <summary>0 = low (half-res textures), 1 = medium, 2 = high (full res + anisotropic).</summary>
        public int TextureQuality { get; set; } = 1;
        /// <summary>Far view distance in metres.</summary>
        public float ViewDistance { get; set; } = 450f;
        /// <summary>0 = off, 1 = FXAA, 2 = MSAA 2x, 4 = MSAA 4x.</summary>
        public int AntiAliasing { get; set; } = 1;
        /// <summary>0 = low, 1 = medium, 2 = high (grass density, particles, post-processing).</summary>
        public int EffectsQuality { get; set; } = 1;
        public float FieldOfView { get; set; } = 70f;

        public void ApplyPreset(GraphicsPreset preset)
        {
            Preset = preset;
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
            }
        }

        public void Clamp()
        {
            ResolutionWidth = Math.Max(640, Math.Min(7680, ResolutionWidth));
            ResolutionHeight = Math.Max(480, Math.Min(4320, ResolutionHeight));
            ShadowQuality = Math.Max(0, Math.Min(3, ShadowQuality));
            TextureQuality = Math.Max(0, Math.Min(2, TextureQuality));
            ViewDistance = Math.Max(150f, Math.Min(1200f, ViewDistance));
            if (AntiAliasing != 0 && AntiAliasing != 1 && AntiAliasing != 2 && AntiAliasing != 4) AntiAliasing = 1;
            EffectsQuality = Math.Max(0, Math.Min(2, EffectsQuality));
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
            };
        }

        public void FillMissingBindings()
        {
            if (KeyBindings == null) KeyBindings = new Dictionary<string, string>();
            foreach (var kv in DefaultBindings())
                if (!KeyBindings.ContainsKey(kv.Key)) KeyBindings[kv.Key] = kv.Value;
        }
    }

    /// <summary>
    /// All user settings. Stored as JSON in GamePaths.SettingsFile and shared by launcher and game,
    /// so a change made in either one is picked up by the other.
    /// </summary>
    public sealed class GameSettings
    {
        public int SchemaVersion { get; set; } = 1;
        public string Language { get; set; } = "en";
        public bool FirstRunCompleted { get; set; } = false;
        public GraphicsSettings Graphics { get; set; } = new GraphicsSettings();
        public AudioSettings Audio { get; set; } = new AudioSettings();
        public ControlSettings Controls { get; set; } = new ControlSettings();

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
            if (!Localization.IsSupported(Language)) Language = "en";
            Graphics.Clamp();
            Audio.Clamp();
            Controls.FillMissingBindings();
            if (Controls.MouseSensitivity <= 0.05f || Controls.MouseSensitivity > 5f) Controls.MouseSensitivity = 1f;
        }
    }
}
