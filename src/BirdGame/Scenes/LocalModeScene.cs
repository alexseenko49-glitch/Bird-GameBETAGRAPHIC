using System.Numerics;
using BirdEngine.Core;
using BirdEngine.UI;
using BirdGame.Common;
using BirdGame.Core;
using BirdGame.Gameplay;
using BirdGame.Rendering;
using BirdGame.UI;

namespace BirdGame.Scenes
{
    /// <summary>
    /// LOCAL MODE screen: Continue (if a save exists) / New Game / Back.
    /// When the Graphics agent's MainMenuScene is not present yet, it also acts as a minimal main menu (asMainMenu).
    /// </summary>
    public sealed class LocalModeScene : Scene
    {
        readonly bool _asMainMenu;
        MenuStage _stage;
        Gui _gui;
        SaveGame _save;
        bool _confirmNew;

        public LocalModeScene(bool asMainMenu = false) { _asMainMenu = asMainMenu; }

        public override void Enter()
        {
            _gui = new Gui(Engine.UI, Engine.Input, Engine.Audio);
            _stage = new MenuStage(Engine);
            var app = GameApp.Instance;
            _stage.SetBird(app.SelectedBird, ShopService.AppearanceFor(app.Profile, app.SelectedBird));
            _stage.ScreenOffset = 0.42f; _stage.ScreenRise = 0.02f; _stage.Zoom = 0.9f;
            _save = SaveGame.Exists(1) ? SaveGame.Load(1) : null;
            Engine.Input.CursorLocked = false;
            Engine.Audio.PlayMusic("music/main_menu", 2f);
        }

        public override void Exit() { if (_stage != null) _stage.Dispose(); }

        public override void Update(float dt)
        {
            _stage.Update(dt);
            if (Engine.Input.ActionPressed("Pause"))
            {
                if (_confirmNew) _confirmNew = false;
                else if (!_asMainMenu) { Engine.Audio.PlayUI("ui/back"); GameApp.Go("menu"); }
            }
        }

        public override void Render(float dt)
        {
            _stage.Render();
            var ui = Engine.UI;
            float s = ui.Scale, W = Engine.Width, H = Engine.Height;
            ui.Begin(Engine.Width, Engine.Height);
            _stage.Draw(ui);
            _gui.Begin(dt);
            _gui.Interactive = !_confirmNew;

            UiKit.Title(ui, _asMainMenu ? GameInfo.ReleaseTitle : T("menu.play"), W, s);
            var panel = new RectF(40 * s, 100 * s, 440 * s, (_asMainMenu ? 590 : 400) * s);
            _gui.Panel(panel, _asMainMenu ? T("menu.local_mode") : T("menu.local_mode"));
            float x = panel.X + 24 * s, bw = panel.W - 48 * s, y = panel.Y + 62 * s;

            // CONTINUE
            if (_save != null)
            {
                if (_gui.Button(new RectF(x, y, bw, 58 * s), T("menu.continue"), ButtonStyle.Green)) GameApp.Go("continue");
                y += 64 * s;
                string info = Localization.Format("local.save_info", T(BirdSpecies.Get(_save.Bird).NameKey), _save.Day, _save.SavedAt ?? "");
                ui.DrawTextShadow(info, new Vector2(x, y), 13.5f * s, Gui.TextDim, TextAlign.Left, false, 1f);
                y += 30 * s;
            }
            else
            {
                _gui.Button(new RectF(x, y, bw, 58 * s), T("menu.continue"), ButtonStyle.Grey, false);
                y += 64 * s;
                ui.DrawTextShadow(T("local.no_save"), new Vector2(x, y), 13.5f * s, Gui.TextDim, TextAlign.Left, false, 1f);
                y += 30 * s;
            }
            // NEW GAME
            if (_gui.Button(new RectF(x, y, bw, 58 * s), T("menu.new_game")))
            {
                if (_save != null) _confirmNew = true; else GameApp.Go("mapselect");
            }
            y += 64 * s;
            // 5x5 RANKED / DUEL against NPCs
            if (_gui.Button(new RectF(x, y, bw, 50 * s), T("menu.ranked"), ButtonStyle.Blue)) GameApp.Go("ranked");
            y += 66 * s;
            if (_asMainMenu)
            {
                if (_gui.Button(new RectF(x, y, bw, 50 * s), T("menu.shop"))) GameApp.Go("shop");
                y += 58 * s;
                if (_gui.Button(new RectF(x, y, bw, 50 * s), T("menu.settings"))) GameApp.Go("settings");
                y += 58 * s;
                if (_gui.Button(new RectF(x, y, bw, 50 * s), T("menu.exit"), ButtonStyle.Red)) Engine.Quit();
                y += 58 * s;
            }
            else if (!_confirmNew && UiKit.Back(_gui, H, s)) GameApp.Go("menu");
            UiKit.Paragraph(ui, T("local.offline_note"), new Vector2(x, panel.Bottom - 58 * s), 13 * s, bw, Gui.TextDim);

            if (_confirmNew)
            {
                _gui.Interactive = true;
                var res = _gui.Dialog(T("menu.new_game"), T("local.overwrite_warning"), T("menu.ok"), T("menu.cancel"));
                if (res == DialogResult.Ok) { _confirmNew = false; GameApp.Go("mapselect"); }
                else if (res == DialogResult.Cancel) _confirmNew = false;
            }
            UiKit.Footer(ui, W, H, s);
            _gui.End();
            ui.End();
        }

        static string T(string k) { return Localization.T(k); }
    }
}
