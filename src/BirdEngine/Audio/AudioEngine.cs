using System;
using System.Numerics;
using BirdEngine.Assets;
using BirdGame.Common;

namespace BirdEngine.Audio
{
    public enum AudioBus { Music, Effects, Environment, UI }

    /// <summary>Handle to a playing voice. Default (Id 0) = invalid / nothing playing.</summary>
    public struct SoundHandle
    {
        public int Id;
        public bool IsValid { get { return Id != 0; } }
    }

    /// <summary>
    /// BIRD ENGINE audio. Sound ids are paths under assets/audio without extension, e.g. "sfx/wing_flap".
    /// If "sfx/wing_flap" does not exist but "sfx/wing_flap_01", "_02"... do, a random variation is chosen.
    /// Files may be .ogg (preferred) or .wav. All playback goes through a software mixer with buses
    /// Music / Effects / Environment / UI, scaled by AudioSettings (Master * bus volume).
    /// Output: NAudio WaveOutEvent (WinMM) on Windows (works on Windows 7-11); silent null output elsewhere
    /// (the mixer still runs so behaviour is testable). Never throws if audio hardware is missing.
    /// </summary>
    public sealed partial class AudioEngine : IDisposable
    {
        readonly AssetManager _assets;
        AudioSettings _settings;

        public AudioEngine(AssetManager assets, AudioSettings settings)
        {
            _assets = assets;
            _settings = settings;
            Microphone = new Microphone(settings);
            InitBackend();
        }

        public AudioSettings Settings { get { return _settings; } }
        public Microphone Microphone { get; private set; }

        public void ApplySettings(AudioSettings settings) { _settings = settings; Microphone.ApplySettings(settings); }

        /// <summary>Play a non-positional sound.</summary>
        public SoundHandle Play(string id, AudioBus bus = AudioBus.Effects, float volume = 1f, float pitch = 1f, float pan = 0f, bool loop = false)
        {
            return PlayInternal(id, bus, volume, pitch, pan, loop, false, Vector3.Zero, 0, 0);
        }

        /// <summary>Play a 3D-positioned sound (distance attenuation + stereo panning relative to the listener).</summary>
        public SoundHandle PlayAt(string id, Vector3 position, AudioBus bus = AudioBus.Effects, float volume = 1f, float pitch = 1f, float minDistance = 2f, float maxDistance = 60f, bool loop = false)
        {
            return PlayInternal(id, bus, volume, pitch, 0f, loop, true, position, minDistance, maxDistance);
        }

        public void PlayUI(string id) { Play(id, AudioBus.UI, 0.8f); }

        /// <summary>Crossfade to a music track (streamed). Playing the current track again does nothing.</summary>
        public void PlayMusic(string id, float crossfadeSeconds = 2f, bool loop = true, float volume = 1f) { PlayMusicInternal(id, crossfadeSeconds, loop, volume); }
        public void StopMusic(float fadeSeconds = 1.5f) { StopMusicInternal(fadeSeconds); }
        public string CurrentMusic { get; private set; }

        public void Stop(SoundHandle h, float fadeOutSeconds = 0f) { StopInternal(h, fadeOutSeconds); }
        public void SetVolume(SoundHandle h, float volume) { SetVolumeInternal(h, volume); }
        public void SetPitch(SoundHandle h, float pitch) { SetPitchInternal(h, pitch); }
        public void SetPosition(SoundHandle h, Vector3 position) { SetPositionInternal(h, position); }
        public bool IsPlaying(SoundHandle h) { return IsPlayingInternal(h); }

        public void SetListener(Vector3 position, Vector3 forward) { ListenerPosition = position; ListenerForward = forward; }
        public Vector3 ListenerPosition { get; private set; }
        public Vector3 ListenerForward { get; private set; } = Vector3.UnitZ;

        /// <summary>True if real audio output is running (false = silent fallback).</summary>
        public bool OutputAvailable { get; private set; }

        /// <summary>Called by Engine every frame.</summary>
        public void Update(float dt) { UpdateInternal(dt); }

        public void Dispose() { DisposeInternal(); Microphone.Dispose(); }
    }
}
