using System.Numerics;
using BirdEngine.Core;
using BirdEngine.UI;
using BirdGame.Core;
using BirdGame.Rendering;
using BirdGame.UI;

namespace BirdGame.Scenes
{
    /// <summary>Full-screen SETTINGS (from the main menu). In gameplay the same SettingsPanel opens from the pause menu.</summary>
    public sealed class SettingsScene : Scene
    {
        readonly string _returnTo;
        MenuStage _stage;
        Gui _gui;
        SettingsPanel _panel;
        string _code = "", _codeMsg; float _codeMsgTime;
        // secret code (only its salted SHA-256 is stored here, not the digits)
        const string CodeHash = "e3a7443a4fc8d5ba14c3db8eb5c3c845142d377606c7ace2dcd6d8dcbafa491d";
        const int CodeReward = 10000;

        public override void OnTextInput(char c)
        {
            if (_gui.FocusedTextField == "cheat" && char.IsDigit(c)) _code = Gui.AppendChar(_code, c, 8);
        }

        void TryCode()
        {
            string h;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                h = System.BitConverter.ToString(sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes("birdgame1:" + _code))).Replace("-", "").ToLowerInvariant();
            var p = GameApp.Instance.Profile;
            if (h == CodeHash) { p.Diamonds += CodeReward; GameApp.Instance.SaveProfile(); _codeMsg = "+" + CodeReward + " ◆"; Engine.Audio.PlayUI("ui/purchase"); }
            else { _codeMsg = BirdGame.Common.Localization.T("settings.code_wrong"); Engine.Audio.PlayUI("ui/error"); }
            _code = ""; _codeMsgTime = 3f;
        }

        public SettingsScene(string returnTo) { _returnTo = returnTo ?? "menu"; }

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _panel = new SettingsPanel(Engine, _gui);
            string tab = GameApp.Instance.Args.Get("tab");
            if (tab == "audio") _panel.Current = SettingsPanel.Tab.Audio;
            else if (tab == "controls") _panel.Current = SettingsPanel.Tab.Controls;
            else if (tab == "language") _panel.Current = SettingsPanel.Tab.Language;
            _stage = new MenuStage(Engine);
            _stage.SetBird(GameApp.Instance.SelectedBird, Gameplay.ShopService.AppearanceFor(GameApp.Instance.Profile, GameApp.Instance.SelectedBird));
            _stage.ScreenOffset = 0.85f; _stage.Still = true;
            Engine.Input.CursorLocked = false;
        }

        public override void Exit() { if (_stage != null) _stage.Dispose(); }

        public override void Update(float dt)
        {
            _stage.Update(dt);
            if (Engine.Input.ActionPressed("Pause") && !_panel.CapturingKey) { _panel.Close(); GameApp.Go(_returnTo); }
        }

        public override void Render(float dt)
        {
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _stage.Draw(ui);
            _gui.Begin(dt);
            UiKit.Dim(ui, W, H, 0.25f);
            if (_panel.Draw(RectF.Centered(new Vector2(W / 2, H / 2 + 10 * s), 1000 * s, 640 * s), dt)) GameApp.Go(_returnTo);
            // secret code box (bottom left of the panel)
            float cx = W / 2 - 476 * s, cy = H / 2 + 10 * s + 320 * s - 58 * s;
            ui.DrawTextShadow(BirdGame.Common.Localization.T("settings.code"), new Vector2(cx, cy - 20 * s), 12 * s, Theme.Faint, TextAlign.Left, false, 1f);
            _gui.TextField(new RectF(cx, cy, 110 * s, 32 * s), "cheat", ref _code, "");
            if (_gui.Button(new RectF(cx + 118 * s, cy, 56 * s, 32 * s), "OK", ButtonStyle.Blue, _code.Length > 0, 13)) TryCode();
            if (_codeMsgTime > 0) { _codeMsgTime -= dt; ui.DrawTextShadow(_codeMsg, new Vector2(cx + 186 * s, cy + 6 * s), 16 * s, new Vector4(0.55f, 0.9f, 1f, 1), TextAlign.Left, true, 1f); }
            _gui.End();
            ui.End();
        }
    }
}
