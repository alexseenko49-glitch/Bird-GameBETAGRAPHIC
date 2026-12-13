using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.RegularExpressions;
using BirdEngine.Assets;
using BirdEngine.Audio;
using BirdGame.Common;
using Xunit;

namespace BirdGame.Tests
{
    /// <summary>Audio engine tests: everything runs through the offline mixer (no sound card, deterministic).</summary>
    public class AudioTests
    {
        const int Rate = 44100;

        // ---------------------------------------------------------------- helpers

        sealed class Fixture : IDisposable
        {
            public readonly string Root;      // fake assets/ folder
            public readonly AudioEngine Audio;
            public readonly AudioSettings Settings;

            public Fixture(Action<string> populate)
            {
                Root = Path.Combine(Path.GetTempPath(), "birdgame-audio-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path.Combine(Root, "audio"));
                populate(Path.Combine(Root, "audio"));
                Settings = new AudioSettings { Master = 1f, Music = 1f, Effects = 1f, Environment = 1f };
                Audio = new AudioEngine(new AssetManager(Root), Settings, AudioOutputMode.Offline);
            }

            public void Dispose()
            {
                Audio.Dispose();
                try { Directory.Delete(Root, true); } catch (Exception) { }
            }
        }

        static void WriteSine(string audioRoot, string id, float seconds, float freq, float amp, int channels = 1, int rate = Rate)
        {
            string path = Path.Combine(audioRoot, id.Replace('/', Path.DirectorySeparatorChar) + ".wav");
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            int frames = (int)(seconds * rate);
            var d = new float[frames * channels];
            for (int i = 0; i < frames; i++)
                for (int c = 0; c < channels; c++)
                    d[i * channels + c] = amp * (float)Math.Sin(2 * Math.PI * freq * i / rate);
            AudioDecoder.WriteWav16(path, d, channels, rate);
        }

        static double Rms(float[] stereo, int channel, int fromFrame, int toFrame)
        {
            double s = 0; int n = 0;
            for (int i = fromFrame; i < toFrame && i * 2 + channel < stereo.Length; i++) { double v = stereo[i * 2 + channel]; s += v * v; n++; }
            return n == 0 ? 0 : Math.Sqrt(s / n);
        }

        static float Peak(float[] x) { float p = 0; foreach (var v in x) p = Math.Max(p, Math.Abs(v)); return p; }

        static string RepoRoot()
        {
            string dir = AppContext.BaseDirectory;
            for (int i = 0; i < 10 && dir != null; i++)
            {
                if (File.Exists(Path.Combine(dir, "docs", "TEAM.md")) && Directory.Exists(Path.Combine(dir, "assets"))) return dir;
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
            }
            return null;
        }

        // ---------------------------------------------------------------- tests

        [Fact]
        public void MissingSoundReturnsInvalidHandleAndNeverThrows()
        {
            using (var f = new Fixture(r => { }))
            {
                var h = f.Audio.Play("sfx/does_not_exist");
                Assert.False(h.IsValid);
                Assert.False(f.Audio.IsPlaying(h));
                f.Audio.Stop(h, 1f); f.Audio.SetVolume(h, 0.5f); f.Audio.SetPitch(h, 2f); f.Audio.SetPosition(h, Vector3.One);
                f.Audio.PlayMusic("music/nothing");
                Assert.Null(f.Audio.CurrentMusic);
                Assert.False(f.Audio.PlayAt(null, Vector3.Zero).IsValid);
                var o = f.Audio.RenderOffline(0.1f);
                Assert.Equal(0f, Peak(o));
            }
        }

        [Fact]
        public void PlaysAtUnityGainCentredAndFinishes()
        {
            using (var f = new Fixture(r => WriteSine(r, "sfx/tone", 0.5f, 440f, 0.5f)))
            {
                var h = f.Audio.Play("sfx/tone");
                Assert.True(h.IsValid);
                var o = f.Audio.RenderOffline(0.4f);
                double l = Rms(o, 0, 2000, 15000), r = Rms(o, 1, 2000, 15000);
                Assert.InRange(l, 0.5 * 0.707 * 0.95, 0.5 * 0.707 * 1.05); // mono source, centre pan = unity in both channels
                Assert.InRange(r / l, 0.98, 1.02);
                Assert.True(f.Audio.IsPlaying(h));
                f.Audio.RenderOffline(0.3f);
                Assert.False(f.Audio.IsPlaying(h));
                Assert.Equal(0, f.Audio.ActiveVoiceCount);
            }
        }

        [Fact]
        public void BusAndMasterVolumesScaleSmoothly()
        {
            using (var f = new Fixture(r => WriteSine(r, "amb/hum", 1f, 220f, 0.5f)))
            {
                var h = f.Audio.Play("amb/hum", AudioBus.Environment, 1f, 1f, 0f, true);
                var o = f.Audio.RenderOffline(0.3f);
                double full = Rms(o, 0, 4410, 13230);
                f.Settings.Environment = 0.5f;
                f.Audio.ApplySettings(f.Settings);
                o = f.Audio.RenderOffline(0.6f);
                double half = Rms(o, 0, 17640, 26460);
                Assert.InRange(half / full, 0.47, 0.53);
                // the change must be a ramp, not a step: no sample-to-sample jump larger than the sine itself allows
                float maxJump = 0;
                for (int i = 2; i < 4000; i += 2) maxJump = Math.Max(maxJump, Math.Abs(o[i] - o[i - 2]));
                Assert.True(maxJump < 0.5f * 2 * Math.PI * 220 / Rate * 1.2 + 0.002, "volume change clicked: " + maxJump);
                f.Settings.Master = 0f;
                f.Audio.ApplySettings(f.Settings);
                o = f.Audio.RenderOffline(0.6f);
                Assert.True(Rms(o, 0, 17640, 26460) < 1e-4);
                Assert.True(f.Audio.IsPlaying(h)); // muted, not stopped
            }
        }

        [Fact]
        public void VariationsResolveAndAvoidImmediateRepeat()
        {
            using (var f = new Fixture(r =>
            {
                WriteSine(r, "sfx/step_01", 0.05f, 300f, 0.3f);
                WriteSine(r, "sfx/step_02", 0.05f, 600f, 0.3f);
            }))
            {
                Assert.True(f.Audio.Exists("sfx/step"));
                Assert.False(f.Audio.Exists("sfx/step_03"));
                f.Audio.SetCooldown("sfx/step", 0f);
                for (int i = 0; i < 6; i++) { Assert.True(f.Audio.Play("sfx/step").IsValid); f.Audio.RenderOffline(0.06f); }
            }
        }

        [Fact]
        public void CooldownSuppressesMachineGunRepeats()
        {
            using (var f = new Fixture(r => WriteSine(r, "sfx/flap", 0.2f, 300f, 0.3f)))
            {
                Assert.True(f.Audio.Play("sfx/flap").IsValid);
                Assert.False(f.Audio.Play("sfx/flap").IsValid);
                f.Audio.RenderOffline(0.06f);
                Assert.True(f.Audio.Play("sfx/flap").IsValid);
            }
        }

        [Fact]
        public void PitchResamplesAndChangesDuration()
        {
            using (var f = new Fixture(r => WriteSine(r, "sfx/beep", 0.4f, 1000f, 0.5f)))
            {
                var h = f.Audio.Play("sfx/beep", AudioBus.Effects, 1f, 2f);
                var o = f.Audio.RenderOffline(0.15f);
                // count zero crossings in the left channel => ~2000 Hz
                int zc = 0;
                for (int i = 1000; i < 5410; i++) if ((o[(i - 1) * 2] < 0) != (o[i * 2] < 0)) zc++;
                double freq = zc / 2.0 / (4410.0 / Rate);
                Assert.InRange(freq, 1900, 2100);
                f.Audio.RenderOffline(0.1f); // total 0.25 s > 0.4 s / 2
                Assert.False(f.Audio.IsPlaying(h));
            }
        }

        [Fact]
        public void LoopKeepsPlayingAndStopFadesOut()
        {
            using (var f = new Fixture(r => WriteSine(r, "sfx/loop", 0.1f, 441f, 0.5f)))
            {
                var h = f.Audio.Play("sfx/loop", AudioBus.Effects, 1f, 1f, 0f, true);
                var o = f.Audio.RenderOffline(1f);
                Assert.True(f.Audio.IsPlaying(h));
                Assert.True(Rms(o, 0, 40000, 44000) > 0.3);
                f.Audio.Stop(h, 0.2f);
                o = f.Audio.RenderOffline(0.4f);
                Assert.True(Rms(o, 0, 0, 2000) > 0.1);              // still audible at the start of the fade
                Assert.True(Rms(o, 0, 10000, 17000) < 1e-4);        // gone after it
                Assert.False(f.Audio.IsPlaying(h));
            }
        }

        [Fact]
        public void PositionalSoundPansAndAttenuates()
        {
            using (var f = new Fixture(r => WriteSine(r, "birds/test", 1f, 500f, 0.5f)))
            {
                f.Audio.SetListener(Vector3.Zero, new Vector3(0, 0, -1)); // looking down -Z => +X is to the right
                var h = f.Audio.PlayAt("birds/test", new Vector3(10, 0, 0), AudioBus.Effects, 1f, 1f, 2f, 50f, true);
                var o = f.Audio.RenderOffline(0.3f);
                double l = Rms(o, 0, 4410, 13000), r = Rms(o, 1, 4410, 13000);
                Assert.True(r > l * 3, "expected right-panned: L=" + l + " R=" + r);
                double nearR = r;
                f.Audio.SetPosition(h, new Vector3(30, 0, 0));
                o = f.Audio.RenderOffline(0.3f);
                Assert.True(Rms(o, 1, 4410, 13000) < nearR * 0.5);
                f.Audio.SetPosition(h, new Vector3(-10, 0, 0));
                o = f.Audio.RenderOffline(0.3f);
                Assert.True(Rms(o, 0, 4410, 13000) > Rms(o, 1, 4410, 13000) * 3);
                f.Audio.SetPosition(h, new Vector3(0, 0, 80)); // beyond max distance
                o = f.Audio.RenderOffline(0.3f);
                Assert.True(Rms(o, 0, 4410, 13000) < 1e-4);
                Assert.True(f.Audio.IsPlaying(h)); // virtual, still alive
                Assert.Equal(1f, AudioEngineTestAccess.DistanceGain(1f, 2f, 50f));
                Assert.Equal(0f, AudioEngineTestAccess.DistanceGain(60f, 2f, 50f));
            }
        }

        [Fact]
        public void VoiceLimitStealsAndMasterNeverClips()
        {
            using (var f = new Fixture(r => { for (int i = 0; i < 70; i++) WriteSine(r, "sfx/v" + i, 1f, 200f + i * 7, 0.9f); }))
            {
                for (int i = 0; i < 70; i++) f.Audio.Play("sfx/v" + i, AudioBus.Effects, 1f, 1f, 0f, true);
                var o = f.Audio.RenderOffline(0.2f);
                Assert.InRange(f.Audio.ActiveVoiceCount, 1, 48);
                Assert.True(Peak(o) <= 1f);
                Assert.True(Peak(o) > 0.5f);
            }
        }

        [Fact]
        public void MusicStreamsCrossfadesAndRotatesPlaylist()
        {
            using (var f = new Fixture(r =>
            {
                WriteSine(r, "music/menu", 6f, 330f, 0.4f, 2);
                WriteSine(r, "music/valley_1", 3f, 220f, 0.4f, 2);
                WriteSine(r, "music/valley_2", 3f, 440f, 0.4f, 2);
            }))
            {
                f.Audio.PlayMusic("music/menu", 0.5f);
                Assert.Equal("music/menu", f.Audio.CurrentMusic);
                var o = f.Audio.RenderOffline(1f);
                Assert.True(Rms(o, 0, 30000, 44000) > 0.2);
                Assert.True(Rms(o, 0, 0, 500) < Rms(o, 0, 30000, 44000)); // faded in
                f.Audio.PlayMusic("music/menu"); // same track: no restart
                f.Audio.PlayMusic("music/valley", 1f); // numbered tracks => playlist
                Assert.Equal("music/valley", f.Audio.CurrentMusic);
                Assert.Equal("music/valley_1", f.Audio.CurrentMusicTrack);
                // valley_1 (3 s) starts at t=1 and hands over when 1 s (the crossfade) is left => valley_2 from t=3, valley_1 again from t=5
                f.Audio.RenderOffline(2.5f);
                Assert.Equal("music/valley_2", f.Audio.CurrentMusicTrack);
                f.Audio.RenderOffline(2f);
                Assert.Equal("music/valley_1", f.Audio.CurrentMusicTrack);
                f.Audio.StopMusic(0.3f);
                Assert.Null(f.Audio.CurrentMusic);
                f.Audio.RenderOffline(0.5f);
                o = f.Audio.RenderOffline(0.2f);
                Assert.True(Peak(o) < 1e-4);
            }
        }

        [Fact]
        public void WavDecoderHandles24BitAndFloat()
        {
            // 24-bit: value 0x400000 = 0.5
            byte[] w24 = MakeWav(1, 24, 3, new byte[] { 0x00, 0x00, 0x40, 0x00, 0x00, 0xC0 });
            int ch, rate;
            var d = AudioDecoder.DecodeWav(w24, out ch, out rate);
            Assert.Equal(new[] { 0.5f, -0.5f }, d);
            byte[] f32 = new byte[8];
            BitConverter.GetBytes(0.25f).CopyTo(f32, 0); BitConverter.GetBytes(-1f).CopyTo(f32, 4);
            d = AudioDecoder.DecodeWav(MakeWav(3, 32, 4, f32), out ch, out rate);
            Assert.Equal(new[] { 0.25f, -1f }, d);
            Assert.Equal(1, ch);
            Assert.Equal(Rate, rate);
        }

        [Fact]
        public void CombatMusicLayersOverMapMusicAndDuckingRecovers()
        {
            using (var f = new Fixture(r =>
            {
                WriteSine(r, "music/map", 8f, 220f, 0.4f, 2);
                WriteSine(r, "music/combat", 4f, 660f, 0.4f, 2);
            }))
            {
                f.Audio.PlayMusic("music/map", 0.1f);
                var o = f.Audio.RenderOffline(0.5f);
                double mapOnly = Rms(o, 0, 11025, 22050);
                f.Audio.SetCombatMusic(true, 0.2f);
                Assert.True(f.Audio.CombatMusicActive);
                o = f.Audio.RenderOffline(0.6f);
                Assert.Equal("music/map", f.Audio.CurrentMusic);            // map track keeps its place underneath
                Assert.InRange(Rms(o, 0, 17640, 26460) / mapOnly, 0.85, 1.15); // combat (same level) replaced the map music
                f.Audio.SetCombatMusic(false, 0.2f);
                o = f.Audio.RenderOffline(0.6f);
                Assert.False(f.Audio.CombatMusicActive);
                Assert.InRange(Rms(o, 0, 17640, 26460) / mapOnly, 0.85, 1.15); // map music back at full level
                f.Audio.DuckMusic(0.75f, 0.3f);
                o = f.Audio.RenderOffline(0.25f);
                Assert.True(Rms(o, 0, 4410, 11025) < mapOnly * 0.4, "music not ducked");
                o = f.Audio.RenderOffline(2f);
                Assert.True(Rms(o, 0, 66150, 88200) > mapOnly * 0.9, "duck did not recover");
            }
        }

        static byte[] MakeWav(int format, int bits, int blockAlign, byte[] data)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms);
            w.Write("RIFF".ToCharArray()); w.Write(36 + data.Length); w.Write("WAVE".ToCharArray());
            w.Write("fmt ".ToCharArray()); w.Write(16); w.Write((short)format); w.Write((short)1); w.Write(Rate);
            w.Write(Rate * blockAlign); w.Write((short)blockAlign); w.Write((short)bits);
            w.Write("data".ToCharArray()); w.Write(data.Length); w.Write(data);
            return ms.ToArray();
        }

        [Fact]
        public void AllRequiredSoundIdsFromTeamDocResolveAndDecode()
        {
            string repo = RepoRoot();
            Assert.NotNull(repo);
            string team = File.ReadAllText(Path.Combine(repo, "docs", "TEAM.md"));
            int start = team.IndexOf("**Required sound ids**", StringComparison.Ordinal);
            Assert.True(start >= 0);
            int end = team.IndexOf("### Textures", start, StringComparison.Ordinal);
            var ids = new List<string>();
            const string idPattern = "`((?:ui|sfx|birds|ambience|music)/[a-z0-9_]+)`";
            foreach (Match m in Regex.Matches(team.Substring(start, end - start), idPattern)) ids.Add(m.Groups[1].Value);
            // Phase 2 (0.2 BETA FULL) additions
            int start2 = team.IndexOf("### Sound agent", end, StringComparison.Ordinal);
            Assert.True(start2 >= 0, "Phase 2 sound id list not found in TEAM.md");
            int end2 = team.IndexOf("### Texture agent", start2, StringComparison.Ordinal);
            if (end2 < 0) end2 = team.Length;
            foreach (Match m in Regex.Matches(team.Substring(start2, end2 - start2), idPattern)) ids.Add(m.Groups[1].Value);
            Assert.True(ids.Count >= 95, "parsed only " + ids.Count + " ids");
            using (var audio = new AudioEngine(new AssetManager(Path.Combine(repo, "assets")), new AudioSettings(), AudioOutputMode.Offline))
            {
                var missing = new List<string>();
                foreach (var id in ids) if (!audio.Exists(id)) missing.Add(id);
                Assert.True(missing.Count == 0, "missing sound ids: " + string.Join(", ", missing));
                // decode a few real OGG files through NVorbis (SFX memory path + music streaming path)
                var h = audio.Play("ui/click", AudioBus.UI);
                Assert.True(h.IsValid);
                audio.PlayMusic("music/main_menu", 0.1f);
                foreach (var rot in new[] { "music/forest_valley", "music/snowy_fall", "music/endless_forest" })
                {
                    var probe = new AudioEngine(new AssetManager(Path.Combine(repo, "assets")), new AudioSettings(), AudioOutputMode.Offline);
                    probe.PlayMusic(rot);
                    Assert.Equal(rot + "_1", probe.CurrentMusicTrack); // numbered tracks rotate as a playlist
                    probe.Dispose();
                }
                audio.PlayAmbience("ambience/forest_day", 1f, 0.1f);
                var o = audio.RenderOffline(1.5f);
                Assert.True(Peak(o) > 0.01f, "real assets produced silence");
                Assert.True(Peak(o) <= 1f);
            }
        }
    }

    /// <summary>Small public shim so tests can check the distance curve without exposing mixer internals.</summary>
    static class AudioEngineTestAccess
    {
        public static float DistanceGain(float d, float minD, float maxD) { return AudioEngine.DistanceGain(d, minD, maxD); }
    }
}
