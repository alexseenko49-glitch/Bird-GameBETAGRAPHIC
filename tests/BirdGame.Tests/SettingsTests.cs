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
            Assert.Equal(3, s.Graphics.ShadowQuality);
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
    }
}
