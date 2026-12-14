using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Audio;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.World;

namespace BirdGame.Scenes
{
    /// <summary>Gameplay audio: region ambience crossfades, lake water, wind rush, music playlist, listener.</summary>
    public sealed partial class GameScene
    {
        sealed class Loop { public SoundHandle Handle; public float Volume; public float Target; }
        readonly Dictionary<string, Loop> _loops = new Dictionary<string, Loop>();
        SoundHandle _wind;
        float _windVol;
        float _musicTimer = 8f;
        int _musicTrack;
        static readonly string[] Ambiences = { "ambience/forest_day", "ambience/forest_night", "ambience/winter_wind", "ambience/plains_day", "ambience/lake_water",
            "ambience/snowy_forest_day", "ambience/snowy_forest_night", "ambience/blizzard", "ambience/deep_forest_day", "ambience/deep_forest_night" };
        SoundHandle _lowHealth, _slideLoop;
        bool _combatMusic;
        /// <summary>Seconds since the local player was last in a fight (hit, attacked, or targeted by a hostile NPC).</summary>
        float _sinceCombat = 99f;

        void InitAudio()
        {
            foreach (var id in Ambiences) _loops[id] = new Loop();
            _musicTrack = new Random().Next(3);
        }

        void StopAudio()
        {
            foreach (var l in _loops.Values) if (l.Handle.IsValid) Engine.Audio.Stop(l.Handle, 0.8f);
            if (_wind.IsValid) Engine.Audio.Stop(_wind, 0.5f);
            if (_lowHealth.IsValid) Engine.Audio.Stop(_lowHealth, 0.3f);
            if (_combatMusic) { Engine.Audio.SetCombatMusic(false, 0.5f); _combatMusic = false; }
            if (_slideLoop.IsValid) Engine.Audio.Stop(_slideLoop, 0.2f);
            Engine.Audio.StopMusic(1f);
        }

        void UpdateAudioPaused()
        {
            if (_wind.IsValid) { Engine.Audio.Stop(_wind, 0.3f); _wind = default(SoundHandle); _windVol = 0; }
        }

        void UpdateAudio(float dt)
        {
            var audio = Engine.Audio;
            var p = _player.Position;
            audio.SetListener(_cam.Position, _cam.Forward);

            float night = _clock.NightFactor;
            float alt = p.Y - _valley.GetHeight(p.X, p.Z);
            float highWind = MathX.Clamp01((alt - 40f) / 80f);
            foreach (var l in _loops.Values) l.Target = 0;
            switch (_region)
            {
                case Region.Forest: _loops["ambience/forest_day"].Target = 1f - night; _loops["ambience/forest_night"].Target = night; break;
                case Region.Winter: _loops["ambience/winter_wind"].Target = 0.9f; _loops["ambience/forest_night"].Target = night * 0.3f; break;
                case Region.SnowyForest: _loops["ambience/snowy_forest_day"].Target = 1f - night; _loops["ambience/snowy_forest_night"].Target = night; break;
                case Region.SnowyPlains: _loops["ambience/blizzard"].Target = 0.85f; _loops["ambience/snowy_forest_night"].Target = night * 0.4f; break;
                case Region.DeepForest: _loops["ambience/deep_forest_day"].Target = 1f - night; _loops["ambience/deep_forest_night"].Target = night; break;
                default: _loops["ambience/plains_day"].Target = 1f - night; _loops["ambience/forest_night"].Target = night * 0.8f; break;
            }
            _loops["ambience/winter_wind"].Target = Math.Max(_loops["ambience/winter_wind"].Target, highWind * 0.8f);
            // lake proximity
            float lake = 0;
            foreach (var lk in _valley.Lakes)
            {
                if (lk.Frozen) continue;
                float d = Vector2.Distance(new Vector2(p.X, p.Z), new Vector2(lk.Center.X, lk.Center.Z)) - lk.Radius;
                lake = Math.Max(lake, 1f - MathX.Clamp01(d / 35f));
            }
            _loops["ambience/lake_water"].Target = lake * 0.8f;

            foreach (var kv in _loops)
            {
                var l = kv.Value;
                l.Volume = MathX.Damp(l.Volume, l.Target, 0.8f, dt);
                if (l.Target > 0.01f && !l.Handle.IsValid) l.Handle = audio.Play(kv.Key, AudioBus.Environment, 0f, 1f, 0f, true);
                if (l.Handle.IsValid)
                {
                    if (l.Target <= 0.001f && l.Volume < 0.01f) { audio.Stop(l.Handle, 0.2f); l.Handle = default(SoundHandle); }
                    else audio.SetVolume(l.Handle, l.Volume * 0.7f);
                }
            }

            // wind rush with speed
            float speed = _player.Airborne ? _player.Velocity.Length() : _player.HorizontalSpeed;
            float target = MathX.Clamp01((speed - 7f) / 22f) * 0.85f;
            _windVol = MathX.Damp(_windVol, target, 3f, dt);
            if (_windVol > 0.02f && !_wind.IsValid) _wind = audio.Play("sfx/wind_rush", AudioBus.Effects, 0f, 1f, 0f, true);
            if (_wind.IsValid)
            {
                if (_windVol < 0.01f && target <= 0) { audio.Stop(_wind, 0.3f); _wind = default(SoundHandle); }
                else { audio.SetVolume(_wind, _windVol); audio.SetPitch(_wind, 0.8f + Math.Min(speed, 45f) / 60f); }
            }

            // low health heartbeat loop
            bool low = !_player.Stats.IsDead && _player.Stats.Hp < _player.Stats.MaxHp * 0.25f;
            if (low && !_lowHealth.IsValid) _lowHealth = audio.Play("sfx/low_health", AudioBus.Effects, 0.5f, 1f, 0f, true);
            if (!low && _lowHealth.IsValid) { audio.Stop(_lowHealth, 0.6f); _lowHealth = default(SoundHandle); }
            // penguin belly slide loop
            bool sliding = _player.Sliding;
            if (sliding && !_slideLoop.IsValid) _slideLoop = audio.Play("sfx/slide_loop", AudioBus.Effects, 0.6f, 1f, 0f, true);
            if (!sliding && _slideLoop.IsValid) { audio.Stop(_slideLoop, 0.25f); _slideLoop = default(SoundHandle); }

            // combat music crossfades in during fights, the map playlist resumes afterwards
            _sinceCombat += dt;
            bool fighting = _sinceCombat < 7f;
            if (fighting && !_combatMusic) { _combatMusic = true; audio.SetCombatMusic(true, 1.5f); }
            else if (!fighting && _combatMusic) { _combatMusic = false; audio.SetCombatMusic(false, 4f); }

            // map music: tracks with quiet gaps in between
            if (!_combatMusic)
            {
                _musicTimer -= dt;
                if (_musicTimer <= 0)
                {
                    string prefix = _mapInfo != null && _mapInfo.MusicPrefix != null ? _mapInfo.MusicPrefix : "music/forest_valley_";
                    int tracks = prefix.Contains("forest_valley") ? 3 : 2;
                    _musicTrack = _musicTrack % tracks + 1;
                    audio.PlayMusic(prefix + _musicTrack, 4f, false, 0.8f);
                    _musicTimer = 240f + (float)new Random().NextDouble() * 120f;
                }
            }
        }

        void UpdateAmbientParticles()
        {
            var parts = Engine.Renderer.Particles;
            var c = _cam.Position;
            float night = _clock.NightFactor;
            if (_region == Region.Winter || _region == Region.SnowyForest) parts.SetAmbient(AmbientEffect.Snowfall, _region == Region.SnowyForest ? 0.6f : 0.8f, c);
            else if (_region == Region.SnowyPlains) parts.SetAmbient(AmbientEffect.Snowfall, 1f, c);
            else if (_region == Region.Forest || _region == Region.DeepForest) parts.SetAmbient(night > 0.6f ? AmbientEffect.Fireflies : AmbientEffect.FallingLeaves, night > 0.6f ? 0.7f : 0.5f, c);
            else parts.SetAmbient(night > 0.6f ? AmbientEffect.Fireflies : AmbientEffect.Pollen, 0.4f, c);
        }
    }
}
