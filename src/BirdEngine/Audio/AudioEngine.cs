using System;
using System.Numerics;
using BirdEngine.Assets;
using BirdGame.Common;

namespace BirdEngine.Audio
{
    public enum AudioBus { Music, Effects, Environment, UI }

    /// <summary>Auto = WinMM device on Windows, silent real-time null output elsewhere. Silent = always null output.
    /// Offline = no output thread at all; audio advances only through <see cref="AudioEngine.RenderOffline"/> (tests/tools).</summary>
    public enum AudioOutputMode { Auto, Silent, Offline }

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

        public AudioEngine(AssetManager assets, AudioSettings settings) : this(assets, settings, AudioOutputMode.Auto) { }

        public AudioEngine(AssetManager assets, AudioSettings settings, AudioOutputMode mode)
        {
            _assets = assets;
            _settings = settings ?? new AudioSettings();
            _mode = mode;
            Microphone = new Microphone(_settings);
            InitBackend();
        }

        public AudioSettings Settings { get { return _settings; } }
        public Microphone Microphone { get; private set; }

        public void ApplySettings(AudioSettings settings) { if (settings == null) return; _settings = settings; Microphone.ApplySettings(settings); ApplyBusGains(); }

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

        /// <summary>Looping ambience bed on the Environment bus with a fade-in. Stop it with Stop(handle, fadeSeconds).</summary>
        public SoundHandle PlayAmbience(string id, float volume = 1f, float fadeInSeconds = 2f)
        {
            return PlayInternal(id, AudioBus.Environment, volume, 1f, 0f, true, false, Vector3.Zero, 0, 0, fadeInSeconds);
        }

        /// <summary>Looping 3D sound (stream, lake...) with a fade-in.</summary>
        public SoundHandle PlayLoopAt(string id, Vector3 position, AudioBus bus = AudioBus.Environment, float volume = 1f, float minDistance = 4f, float maxDistance = 80f, float fadeInSeconds = 1f)
        {
            return PlayInternal(id, bus, volume, 1f, 0f, true, true, position, minDistance, maxDistance, fadeInSeconds);
        }

        /// <summary>Ramps a voice's volume over 'seconds' (click-free).</summary>
        public void FadeTo(SoundHandle h, float volume, float seconds) { FadeToInternal(h, volume, seconds); }

        /// <summary>Plays several tracks in rotation with crossfades (e.g. gameplay music). PlayMusic("music/forest_valley")
        /// does the same automatically for numbered tracks music/forest_valley_1.._N.</summary>
        public void PlayMusicPlaylist(string[] ids, float crossfadeSeconds = 3f, bool shuffle = false, float volume = 1f) { PlayPlaylistInternal(ids, crossfadeSeconds, shuffle, volume); }

        /// <summary>Combat layer: crossfades a looping combat track (default "music/combat") in over the map music, which keeps
        /// playing underneath at mapMusicLevel (0 = silent) so it resumes where it was when combat ends (active = false).</summary>
        public void SetCombatMusic(bool active, float fadeSeconds = 1.5f, string id = "music/combat", float mapMusicLevel = 0f) { SetCombatMusicInternal(active, fadeSeconds, id, mapMusicLevel); }

        public bool CombatMusicActive { get { return CombatMusicActiveInternal(); } }

        /// <summary>Briefly ducks the Music bus (and Environment by half) for heavy hits / knockouts: amount 0..1, held for
        /// holdSeconds, then released smoothly (~0.4 s).</summary>
        public void DuckMusic(float amount = 0.5f, float holdSeconds = 0.25f) { DuckMusicInternal(amount, holdSeconds); }

        /// <summary>Id of the track that is actually playing (differs from CurrentMusic for playlists), or null.</summary>
        public string CurrentMusicTrack { get; private set; }

        /// <summary>Decode sounds in the background now so their first Play has no delay.</summary>
        public void Preload(params string[] ids) { PreloadInternal(ids); }

        /// <summary>True if the id resolves to at least one file.</summary>
        public bool Exists(string id) { return ExistsInternal(id); }

        /// <summary>Minimum time between two plays of the same id (default 0.05 s; UI 0.03 s). Prevents machine-gun repeats.</summary>
        public void SetCooldown(string id, float seconds) { SetCooldownInternal(id, seconds); }

        public void StopAll(float fadeOutSeconds = 0.1f) { StopAllInternal(fadeOutSeconds); }

        /// <summary>Voices currently mixed (including fading ones).</summary>
        public int ActiveVoiceCount { get { return ActiveVoiceCountInternal(); } }

        /// <summary>Name of the output backend in use.</summary>
        public string OutputName { get { return OutputNameInternal(); } }

        /// <summary>Offline mode only: advances the engine by 'seconds' (calling Update in 10 ms steps) and returns the
        /// mixed interleaved stereo output at 44.1 kHz. Useful for unit tests and tools.</summary>
        public float[] RenderOffline(float seconds) { return RenderOfflineInternal(seconds); }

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
