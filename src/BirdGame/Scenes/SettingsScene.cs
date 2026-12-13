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
            _stage.ScreenOffset = 1.6f;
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
            _gui.Begin(dt);
            UiKit.Dim(ui, W, H, 0.25f);
            if (_panel.Draw(RectF.Centered(new Vector2(W / 2, H / 2 + 10 * s), 1000 * s, 640 * s), dt)) GameApp.Go(_returnTo);
            _gui.End();
            ui.End();
        }
    }
}
