using System.IO;
using BirdGame.Common;
using Xunit;

namespace BirdGame.Tests
{
    public class SettingsTests
    {
        static string TempDir()
        {
            string d = Path.Combine(Path.GetTempPath(), "birdgame-tests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            GamePaths.OverrideDataDirectory(d);
            return d;
        }

        [Fact]
        public void SettingsRoundTripAndLanguageIsRemembered()
        {
            TempDir();
            var s = new GameSettings { Language = "uk", FirstRunCompleted = true };
            s.Graphics.ApplyPreset(GraphicsPreset.Ultra);
            s.Audio.Music = 0.25f;
            s.Save();
            var l = GameSettings.Load();
            Assert.Equal("uk", l.Language);
            Assert.True(l.FirstRunCompleted);
            Assert.Equal(GraphicsPreset.Ultra, l.Graphics.Preset);
            Assert.Equal(4, l.Graphics.AntiAliasing);
            Assert.Equal(0.25f, l.Audio.Music, 3);
        }

        [Fact]
        public void CorruptSettingsFallBackToDefaults()
        {
            TempDir();
            File.WriteAllText(GamePaths.SettingsFile, "{ this is not json");
            var l = GameSettings.Load();
            Assert.Equal("en", l.Language);
            Assert.Equal("Q", l.Controls.KeyBindings["Ability"]);
        }

        [Fact]
        public void InvalidValuesAreClamped()
        {
            var s = new GameSettings { Language = "xx" };
            s.Audio.Master = 7f;
            s.Graphics.ShadowQuality = 99;
            s.Sanitize();
            Assert.Equal("en", s.Language);
            Assert.Equal(1f, s.Audio.Master);
            Assert.Equal(5, s.Graphics.ShadowQuality); // 5 = Extreme (0.2.1)
        }

        [Fact]
        public void AllLocalizationKeysHaveThreeLanguages()
        {
            foreach (string key in Localization.Keys)
                foreach (string lang in Localization.Languages)
                    Assert.False(string.IsNullOrWhiteSpace(Localization.Get(key, lang)), key + " missing in " + lang);
            Assert.Equal("ИГРАТЬ", Localization.Get("menu.play", "ru"));
            Assert.Equal("ГРАТИ", Localization.Get("menu.play", "uk"));
        }

        [Fact]
        public void DefaultControlsMatchDesign()
        {
            var b = ControlSettings.DefaultBindings();
            Assert.Equal("W", b["MoveForward"]); Assert.Equal("Space", b["Fly"]); Assert.Equal("ShiftLeft", b["Sprint"]);
            Assert.Equal("T", b["Chat"]); Assert.Equal("V", b["Voice"]); Assert.Equal("Q", b["Ability"]); Assert.Equal("Tab", b["Inventory"]);
        }

        [Fact]
        public void LocalizationKeysAreUniqueAcrossOwnerTablesAndFullyTranslated()
        {
            var seen = new System.Collections.Generic.Dictionary<string, string>();
            foreach (var part in BirdGame.Common.Localization.AllTables())
                foreach (var kv in part.Value)
                {
                    string other;
                    Assert.False(seen.TryGetValue(kv.Key, out other), "key '" + kv.Key + "' is in table '" + part.Key + "' and '" + other + "'");
                    seen[kv.Key] = part.Key;
                    Assert.True(kv.Value.Length == 3, kv.Key + ": needs en, ru, uk");
                    foreach (var v in kv.Value) Assert.False(string.IsNullOrWhiteSpace(v), kv.Key + ": empty translation");
                }
        }

        [Fact]
        public void SuperPresetAndBetaFullSettingsSanitize()
        {
            var g = new BirdGame.Common.GraphicsSettings();
            g.ApplyPreset(BirdGame.Common.GraphicsPreset.Super);
            g.Clamp();
            Assert.Equal(4, g.ShadowQuality);
            Assert.Equal(3, g.EffectsQuality);
            var s = new BirdGame.Common.GameSettings { Interface = null, Multiplayer = null };
            s.Sanitize();
            Assert.NotNull(s.Interface);
            Assert.Equal(BirdGame.Common.MinimapPosition.Right, s.Interface.MinimapPosition);
            Assert.Equal(47777, s.Multiplayer.Port);
            Assert.Equal("MouseLeft", s.Controls.KeyBindings["Attack"]);
        }

        [Fact]
        public void ExtremePresetIsAboveSuperAndSurvivesSanitize()
        {
            var g = new BirdGame.Common.GraphicsSettings();
            g.ApplyPreset(BirdGame.Common.GraphicsPreset.Extreme);
            g.Clamp();
            Assert.Equal(BirdGame.Common.GraphicsPreset.Extreme, g.Preset);
            Assert.Equal(5, g.ShadowQuality);
            Assert.Equal(3, g.TextureQuality);
            Assert.Equal(4, g.EffectsQuality);
            Assert.Equal(8, g.AntiAliasing);
            Assert.Equal(2400f, g.ViewDistance);
            var json = BirdGame.Common.Json.Serialize(new BirdGame.Common.GameSettings { Graphics = g });
            Assert.Contains("\"Extreme\"", json); // stored by name, so the enum insert before Custom is safe
            g.ShadowQuality = 9; g.EffectsQuality = 9; g.TextureQuality = 9; g.ViewDistance = 99999f;
            g.Clamp();
            Assert.Equal(5, g.ShadowQuality); Assert.Equal(4, g.EffectsQuality); Assert.Equal(3, g.TextureQuality); Assert.Equal(3000f, g.ViewDistance);
        }
    }
}
