using System;
using System.Collections.Generic;
using BirdGame.Common;

namespace BirdEngine.Audio
{
    /// <summary>
    /// Local microphone loudness meter for NPC voice reactions. Audio is analysed in memory only
    /// (RMS level) and is never recorded to disk or transmitted. Windows: NAudio WaveInEvent (WinMM, Windows 7+).
    /// Other OSes: unavailable (Level stays 0).
    /// </summary>
    public sealed partial class Microphone : IDisposable
    {
        AudioSettings _settings;
        public Microphone(AudioSettings settings) { _settings = settings; }

        public void ApplySettings(AudioSettings s) { _settings = s; }

        /// <summary>True while capturing.</summary>
        public bool IsActive { get; private set; }
        /// <summary>Smoothed loudness 0..1 after sensitivity is applied.</summary>
        public float Level { get; private set; }
        /// <summary>Peak level in the last ~0.5 s, 0..1.</summary>
        public float Peak { get; private set; }
        /// <summary>Last error message (e.g. no device / permission denied), or null.</summary>
        public string Error { get; private set; }

        /// <summary>Lists capture devices: index -> name. Index -1 = system default.</summary>
        public List<KeyValuePair<int, string>> ListDevices() { return ListDevicesInternal(); }

        public bool Start() { if (!_settings.MicrophoneEnabled) { Error = "Microphone disabled in settings"; return false; } return StartInternal(); }
        public void Stop() { StopInternal(); }
        public void Dispose() { StopInternal(); }
    }
}
