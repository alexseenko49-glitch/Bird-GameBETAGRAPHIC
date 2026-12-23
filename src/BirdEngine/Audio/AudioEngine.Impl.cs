using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Threading;
using BirdGame.Common;

namespace BirdEngine.Audio
{
    // Game-thread side of the audio engine. Every public call only touches game-thread state and lock-free voice fields;
    // new voices reach the mixer thread through a ConcurrentQueue. Nothing here waits on the mixer or the disk decoder.
    public sealed partial class AudioEngine
    {
        readonly AudioOutputMode _mode;
        readonly object _gate = new object();
        AudioMixer _mixer;
        SoundLibrary _lib;
        StreamPump _pump;
        IAudioOutput _output;
        readonly Dictionary<int, Voice> _live = new Dictionary<int, Voice>();
        readonly List<int> _deadScratch = new List<int>();
        readonly Dictionary<string, double> _lastPlayed = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, float> _cooldowns = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        double _offlineTime;
        int _nextId;
        bool _disposed;

        // output fallback / retry
        float _retryTimer;
        int _retrying;
        volatile IAudioOutput _pendingOutput;

        // music
        Voice _music;
        List<string> _playlist = new List<string>();
        int _playlistIndex;
        float _musicCrossfade = 2f;
        float _musicVolume = 1f;
        bool _musicLoop = true;
        readonly Random _rng = new Random();

        public const float DefaultCooldown = 0.05f;

        void InitBackend()
        {
            string root;
            if (_assets != null) root = _assets.FullPath("audio");
            else
            {
                try { root = Path.Combine(GamePaths.FindAssetsDirectory(), "audio"); }
                catch (Exception) { root = Path.Combine("assets", "audio"); }
            }
            _lib = new SoundLibrary(root);
            _mixer = new AudioMixer();
            if (_mode == AudioOutputMode.Offline)
            {
                _lib.SyncLoad = true;
                _mixer.SyncStreams = true;
                OutputAvailable = false;
            }
            else
            {
                _pump = new StreamPump();
                _mixer.Pump = _pump;
#if ANDROID
                if (_mode == AudioOutputMode.Auto) _output = AndroidAudioOutput.TryCreate(_mixer);
#else
                if (_mode == AudioOutputMode.Auto) _output = WaveOutAudioOutput.TryCreate(_mixer, false);
#endif
                if (_output == null) _output = new NullAudioOutput(_mixer);
                OutputAvailable = _output.IsRealDevice;
                Log.Info("Audio output: " + _output.Name + ", mixer " + AudioMixer.SampleRate + " Hz stereo, " + _mixer.MaxVoices + " voices, sounds in " + root);
            }
            ApplyBusGains();
        }

        double Now { get { return _mode == AudioOutputMode.Offline ? _offlineTime : _clock.Elapsed.TotalSeconds; } }

        void ApplyBusGains()
        {
            if (_mixer == null) return;
            var s = _settings ?? new AudioSettings();
            // UI sounds follow the Effects slider (there is no separate UI slider in AudioSettings).
            _mixer.SetBusGains(s.Master, s.Music, s.Effects, s.Environment, s.Effects);
        }

        static readonly string[] CombatPrefixes = { "sfx/hit_", "sfx/attack_", "sfx/knockout", "sfx/stun", "sfx/dodge", "sfx/charge_up", "sfx/ability_" };

        static int PriorityFor(AudioBus bus, bool loop, string id)
        {
            if (bus == AudioBus.Effects && id != null)
                foreach (var pre in CombatPrefixes)
                    if (id.StartsWith(pre, StringComparison.Ordinal)) return loop ? 4 : 3; // combat feedback is never stolen by ambient chatter
            return PriorityFor(bus, loop);
        }

        static int PriorityFor(AudioBus bus, bool loop)
        {
            int p;
            switch (bus)
            {
                case AudioBus.Music: p = 10; break;
                case AudioBus.UI: p = 4; break;
                case AudioBus.Environment: p = 3; break;
                default: p = 1; break;
            }
            return loop ? p + 1 : p;
        }

        SoundHandle PlayInternal(string id, AudioBus bus, float volume, float pitch, float pan, bool loop, bool positional, Vector3 pos, float minD, float maxD)
        {
            return PlayInternal(id, bus, volume, pitch, pan, loop, positional, pos, minD, maxD, 0f);
        }

        SoundHandle PlayInternal(string id, AudioBus bus, float volume, float pitch, float pan, bool loop, bool positional, Vector3 pos, float minD, float maxD, float fadeIn)
        {
            try
            {
                lock (_gate)
                {
                    if (_disposed || string.IsNullOrEmpty(id)) return default(SoundHandle);
                    // cooldown against machine-gun repeats (looping sounds are exempt)
                    if (!loop)
                    {
                        float cd;
                        if (!_cooldowns.TryGetValue(id, out cd)) cd = bus == AudioBus.UI ? 0.03f : DefaultCooldown;
                        double now = Now, last;
                        if (cd > 0 && _lastPlayed.TryGetValue(id, out last) && now - last < cd) return default(SoundHandle);
                        _lastPlayed[id] = now;
                    }
                    string file = _lib.PickFile(id);
                    if (file == null) return default(SoundHandle);
                    var v = new Voice
                    {
                        Id = NewId(),
                        SoundId = id,
                        Bus = bus,
                        Priority = PriorityFor(bus, loop, id),
                        Loop = loop,
                        Positional = positional,
                        MinDistance = minD > 0 ? minD : 2f,
                        MaxDistance = maxD > minD ? maxD : Math.Max(minD + 1f, 60f),
                        FadeInSeconds = Math.Max(0f, fadeIn),
                    };
                    v.TargetVolume = Sane(volume, 1f);
                    v.TargetPitch = Sane(pitch, 1f);
                    v.Pan = Math.Max(-1f, Math.Min(1f, Sane(pan, 0f)));
                    v.PosX = pos.X; v.PosY = pos.Y; v.PosZ = pos.Z;
                    if (_lib.ShouldStream(file)) AttachStream(v, file, loop);
                    else v.Clip = _lib.GetClip(file);
                    _live[v.Id] = v;
                    _mixer.Enqueue(v);
                    return new SoundHandle { Id = v.Id };
                }
            }
            catch (Exception ex)
            {
                Log.Warn("Audio: Play('" + id + "') failed: " + ex.Message);
                return default(SoundHandle);
            }
        }

        void AttachStream(Voice v, string file, bool loop)
        {
            v.Stream = new AudioStream(file, loop);
            if (_pump != null) _pump.Add(v.Stream);
        }

        int NewId()
        {
            _nextId++;
            if (_nextId <= 0) _nextId = 1;
            return _nextId;
        }

        static float Sane(float v, float fallback) { return float.IsNaN(v) || float.IsInfinity(v) ? fallback : v; }

        Voice Find(SoundHandle h)
        {
            if (!h.IsValid) return null;
            Voice v;
            lock (_gate) return _live.TryGetValue(h.Id, out v) ? v : null;
        }

        void StopInternal(SoundHandle h, float fade)
        {
            var v = Find(h);
            if (v == null) return;
            v.StopFadeSeconds = Math.Max(0.004f, fade); // a few ms minimum => never clicks
            v.StopRequested = true;
        }

        void SetVolumeInternal(SoundHandle h, float vol)
        {
            var v = Find(h);
            if (v == null) return;
            v.VolumeRampSeconds = 0.02f;
            v.TargetVolume = Math.Max(0f, Sane(vol, 1f));
        }

        void FadeToInternal(SoundHandle h, float vol, float seconds)
        {
            var v = Find(h);
            if (v == null) return;
            v.VolumeRampSeconds = Math.Max(0.005f, seconds);
            v.TargetVolume = Math.Max(0f, Sane(vol, 1f));
        }

        void SetPitchInternal(SoundHandle h, float p)
        {
            var v = Find(h);
            if (v != null) v.TargetPitch = Sane(p, 1f);
        }

        void SetPositionInternal(SoundHandle h, Vector3 p)
        {
            var v = Find(h);
            if (v == null) return;
            v.PosX = p.X; v.PosY = p.Y; v.PosZ = p.Z;
        }

        bool IsPlayingInternal(SoundHandle h)
        {
            var v = Find(h);
            return v != null && !v.Finished && !v.StopRequested;
        }

        void StopAllInternal(float fade)
        {
            lock (_gate)
            {
                foreach (var v in _live.Values) { v.StopFadeSeconds = Math.Max(0.004f, fade); v.StopRequested = true; }
                _music = null; _playlist.Clear(); CurrentMusic = null; CurrentMusicTrack = null;
                _combat = null; _combatActive = false;
            }
        }

        bool ExistsInternal(string id) { lock (_gate) return _lib.Exists(id); }

        void PreloadInternal(string[] ids)
        {
            if (ids == null) return;
            lock (_gate) foreach (var id in ids) if (!string.IsNullOrEmpty(id)) _lib.Preload(id);
        }

        void SetCooldownInternal(string id, float seconds)
        {
            if (string.IsNullOrEmpty(id)) return;
            lock (_gate) _cooldowns[id] = Math.Max(0f, seconds);
        }

        int ActiveVoiceCountInternal() { return _mixer == null ? 0 : _mixer.ActiveVoices; }

        string OutputNameInternal()
        {
            if (_mode == AudioOutputMode.Offline) return "offline";
            var o = _output;
            return o == null ? "none" : o.Name;
        }

        // ------------------------------------------------------------------ music

        void PlayMusicInternal(string id, float fade, bool loop, float volume)
        {
            lock (_gate)
            {
                if (_disposed) return;
                if (string.IsNullOrEmpty(id)) { StopMusicLocked(fade); return; }
                if (id == CurrentMusic && _music != null && !_music.Finished && !_music.StopRequested)
                {
                    if (Math.Abs(volume - _musicVolume) > 1e-3f) { _musicVolume = volume; _music.VolumeRampSeconds = 0.5f; _music.TargetVolume = volume; }
                    return;
                }
                var tracks = _lib.ResolveTrackIds(id);
                if (tracks.Count == 0)
                {
                    _lib.PickFile(id); // logs the one-time warning
                    StopMusicLocked(fade);
                    return;
                }
                StartPlaylistLocked(id, tracks, fade, loop, volume, 0);
            }
        }

        void PlayPlaylistInternal(string[] ids, float fade, bool shuffle, float volume)
        {
            lock (_gate)
            {
                if (_disposed || ids == null || ids.Length == 0) return;
                string key = string.Join("|", ids);
                if (key == CurrentMusic && _music != null && !_music.Finished && !_music.StopRequested) return;
                var tracks = new List<string>();
                foreach (var t in ids) if (_lib.Exists(t)) tracks.Add(t); else _lib.PickFile(t);
                if (tracks.Count == 0) { StopMusicLocked(fade); return; }
                int start = shuffle ? _rng.Next(tracks.Count) : 0;
                StartPlaylistLocked(key, tracks, fade, true, volume, start);
            }
        }

        void StartPlaylistLocked(string key, List<string> tracks, float fade, bool loop, float volume, int start)
        {
            _playlist = tracks;
            _playlistIndex = start % tracks.Count;
            _musicCrossfade = Math.Max(0.05f, fade);
            _musicLoop = loop;
            _musicVolume = Sane(volume, 1f);
            CurrentMusic = key;
            StartTrackLocked(tracks[_playlistIndex], fade);
        }

        void StartTrackLocked(string trackId, float fade)
        {
            if (_music != null) { _music.StopFadeSeconds = Math.Max(0.05f, fade); _music.StopRequested = true; }
            string file = _lib.PickFile(trackId);
            if (file == null) { _music = null; CurrentMusicTrack = null; return; }
            bool singleLoop = _playlist.Count == 1 && _musicLoop;
            var v = new Voice
            {
                Id = NewId(), SoundId = trackId, Bus = AudioBus.Music, Priority = PriorityFor(AudioBus.Music, true),
                Loop = singleLoop, FadeInSeconds = Math.Max(0.05f, fade),
            };
            v.TargetVolume = _combatActive ? _musicVolume * _combatMapLevel : _musicVolume;
            AttachStream(v, file, singleLoop); // music always streams from disk
            _live[v.Id] = v;
            _mixer.Enqueue(v);
            _music = v;
            CurrentMusicTrack = trackId;
        }

        void StopMusicInternal(float fade) { lock (_gate) { StopMusicLocked(fade); SetCombatLocked(false, fade, null, 0f); } }

        // ------------------------------------------------------------------ combat music layer + ducking

        Voice _combat;
        bool _combatActive;
        float _combatMapLevel;
        float _duckHold;

        void SetCombatLocked(bool active, float fade, string id, float mapLevel)
        {
            fade = Math.Max(0.05f, fade);
            if (active)
            {
                _combatMapLevel = Math.Max(0f, Math.Min(1f, mapLevel));
                if (_combat == null || _combat.Finished || _combat.StopRequested)
                {
                    string file = _lib.PickFile(string.IsNullOrEmpty(id) ? "music/combat" : id);
                    if (file == null) return;
                    var v = new Voice { Id = NewId(), SoundId = id ?? "music/combat", Bus = AudioBus.Music, Priority = PriorityFor(AudioBus.Music, true), Loop = true, FadeInSeconds = fade };
                    v.TargetVolume = _musicVolume;
                    AttachStream(v, file, true);
                    _live[v.Id] = v;
                    _mixer.Enqueue(v);
                    _combat = v;
                }
                _combatActive = true;
                if (_music != null) { _music.VolumeRampSeconds = fade; _music.TargetVolume = _musicVolume * _combatMapLevel; }
            }
            else
            {
                if (_combat != null) { _combat.StopFadeSeconds = fade; _combat.StopRequested = true; _combat = null; }
                if (_combatActive && _music != null) { _music.VolumeRampSeconds = fade; _music.TargetVolume = _musicVolume; }
                _combatActive = false;
            }
        }

        void SetCombatMusicInternal(bool active, float fade, string id, float mapLevel) { lock (_gate) { if (!_disposed) SetCombatLocked(active, fade, id, mapLevel); } }

        bool CombatMusicActiveInternal() { lock (_gate) return _combatActive; }

        void DuckMusicInternal(float amount, float hold)
        {
            if (_mixer == null) return;
            amount = Math.Max(0f, Math.Min(1f, amount));
            lock (_gate) _duckHold = Math.Max(_duckHold, Math.Max(0.02f, hold));
            _mixer.SetDuck(1f - amount);
        }

        void StopMusicLocked(float fade)
        {
            if (_music != null) { _music.StopFadeSeconds = Math.Max(0.01f, fade); _music.StopRequested = true; }
            _music = null;
            _playlist = new List<string>();
            CurrentMusic = null;
            CurrentMusicTrack = null;
        }

        void UpdateMusicLocked()
        {
            if (_music == null) return;
            if (_music.Finished && !_music.StopRequested)
            {
                // track ended (non-looping single track, or stream failure)
                if (_playlist.Count > 1 || (_musicLoop && _playlist.Count == 1 && !_music.Loop)) AdvancePlaylistLocked(0.05f);
                else { _music = null; CurrentMusic = null; CurrentMusicTrack = null; }
                return;
            }
            if (_playlist.Count > 1 && !_music.StopRequested)
            {
                float rem = _music.RemainingSeconds;
                if (rem >= 0f && rem <= _musicCrossfade) AdvancePlaylistLocked(Math.Max(0.5f, rem));
            }
        }

        void AdvancePlaylistLocked(float fade)
        {
            if (_playlist.Count == 0) return;
            _playlistIndex = (_playlistIndex + 1) % _playlist.Count;
            if (!_musicLoop && _playlistIndex == 0) { StopMusicLocked(fade); return; }
            StartTrackLocked(_playlist[_playlistIndex], fade);
        }

        // ------------------------------------------------------------------ frame update

        void UpdateInternal(float dt)
        {
            if (_disposed || _mixer == null) return;
            var lp = ListenerPosition; var lf = ListenerForward;
            _mixer.SetListener(lp.X, lp.Y, lp.Z, lf.X, lf.Y, lf.Z);
            ApplyBusGains();
            lock (_gate)
            {
                _deadScratch.Clear();
                foreach (var kv in _live) if (kv.Value.Finished) _deadScratch.Add(kv.Key);
                foreach (var id in _deadScratch) _live.Remove(id);
                UpdateMusicLocked();
                if (_lastPlayed.Count > 512) _lastPlayed.Clear();
                if (_duckHold > 0f) { _duckHold -= dt; if (_duckHold <= 0f) _mixer.SetDuck(1f); }
            }
            UpdateOutputHealth(dt);
        }

        void UpdateOutputHealth(float dt)
        {
            if (_mode != AudioOutputMode.Auto || !AudioPlatform.IsWindows) return;
            var pending = _pendingOutput;
            if (pending != null)
            {
                // a retry found a working device: swap from null output to it
                _pendingOutput = null;
                var old = _output;
                _output = pending;
                OutputAvailable = true;
                Log.Info("Audio output restored: " + pending.Name);
                if (old != null) ThreadPool.QueueUserWorkItem(_ => { try { old.Dispose(); } catch (Exception) { } });
                return;
            }
            var o = _output;
            if (o != null && o.IsRealDevice && o.Failed)
            {
                Log.Warn("Audio device lost; switching to silent output and retrying every 5 s.");
                _output = new NullAudioOutput(_mixer);
                OutputAvailable = false;
                ThreadPool.QueueUserWorkItem(_ => { try { o.Dispose(); } catch (Exception) { } });
                _retryTimer = 5f;
                return;
            }
            if (o != null && !o.IsRealDevice)
            {
                _retryTimer -= dt;
                if (_retryTimer <= 0f && Interlocked.CompareExchange(ref _retrying, 1, 0) == 0)
                {
                    _retryTimer = 5f;
                    var mixer = _mixer;
                    ThreadPool.QueueUserWorkItem(_ =>
                    {
                        try
                        {
#if ANDROID
                            var dev = AndroidAudioOutput.TryCreate(mixer);
#else
                            var dev = WaveOutAudioOutput.TryCreate(mixer, true);
#endif
                            if (dev != null)
                            {
                                if (_disposed) dev.Dispose();
                                else
                                {
                                    // stop the null output first so only one thread pulls the mixer
                                    var nul = _output;
                                    if (nul != null && !nul.IsRealDevice) { try { nul.Dispose(); } catch (Exception) { } }
                                    _pendingOutput = dev;
                                }
                            }
                        }
                        finally { Interlocked.Exchange(ref _retrying, 0); }
                    });
                }
            }
        }

        // ------------------------------------------------------------------ offline rendering (tests/tools)

        float[] RenderOfflineInternal(float seconds)
        {
            if (_mode != AudioOutputMode.Offline) throw new InvalidOperationException("RenderOffline requires AudioOutputMode.Offline");
            int total = Math.Max(0, (int)Math.Round(seconds * AudioMixer.SampleRate));
            var outBuf = new float[total * 2];
            int step = AudioMixer.SampleRate / 100; // 10 ms "frames"
            int done = 0;
            while (done < total)
            {
                int n = Math.Min(step, total - done);
                UpdateInternal(n / (float)AudioMixer.SampleRate);
                _mixer.Render(outBuf, done * 2, n);
                done += n;
                _offlineTime += n / (double)AudioMixer.SampleRate;
            }
            UpdateInternal(0f);
            return outBuf;
        }

        /// <summary>The 3D distance curve used by the mixer (1 inside minDistance, 0 beyond maxDistance).</summary>
        public static float DistanceGain(float distance, float minDistance, float maxDistance) { return AudioMixer.DistanceGain(distance, minDistance, maxDistance); }

        /// <summary>Peak absolute sample produced since the previous call (diagnostics).</summary>
        public float OutputPeakAndReset() { return _mixer == null ? 0f : _mixer.PeakAndReset(); }

        void DisposeInternal()
        {
            lock (_gate)
            {
                if (_disposed) return;
                _disposed = true;
            }
            var o = _output; _output = null;
            if (o != null) { try { o.Dispose(); } catch (Exception) { } }
            var p = _pendingOutput; _pendingOutput = null;
            if (p != null) { try { p.Dispose(); } catch (Exception) { } }
            if (_pump != null) { _pump.Dispose(); _pump = null; }
            OutputAvailable = false;
        }
    }
}
