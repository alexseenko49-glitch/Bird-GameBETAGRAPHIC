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
            _stage.ScreenOffset = 0.9f;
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

            UiKit.Title(ui, _asMainMenu ? GameInfo.ReleaseTitle : T("menu.local_mode"), W, s);
            var panel = new RectF(70 * s, 110 * s, 440 * s, (_asMainMenu ? 600 : 480) * s);
            _gui.Panel(panel, _asMainMenu ? T("menu.local_mode") : T("hud.forest_valley"));
            float x = panel.X + 30 * s, bw = panel.W - 60 * s, y = panel.Y + 66 * s;

            // CONTINUE
            if (_save != null)
            {
                if (_gui.Button(new RectF(x, y, bw, 58 * s), T("menu.continue"), ButtonStyle.Green)) GameApp.Go("continue");
                y += 64 * s;
                string info = Localization.Format("local.save_info", T(BirdSpecies.Get(_save.Bird).NameKey), _save.Day, _save.SavedAt ?? "");
                ui.DrawTextShadow(info, new Vector2(x + bw / 2, y), 14 * s, Gui.TextDim, TextAlign.Center, false, 1f);
                y += 30 * s;
            }
            else
            {
                _gui.Button(new RectF(x, y, bw, 58 * s), T("menu.continue"), ButtonStyle.Grey, false);
                y += 64 * s;
                ui.DrawTextShadow(T("local.no_save"), new Vector2(x + bw / 2, y), 14 * s, Gui.TextDim, TextAlign.Center, false, 1f);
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
            else
            {
                if (_gui.Button(new RectF(x, y, bw, 50 * s), T("menu.back"), ButtonStyle.Grey)) GameApp.Go("menu");
                y += 58 * s;
            }
            UiKit.Paragraph(ui, T("local.offline_note"), new Vector2(x, panel.Bottom - 70 * s), 13 * s, bw, Gui.TextDim);

            if (_confirmNew)
            {
                _gui.Interactive = true;
                UiKit.Dim(ui, W, H);
                var d = RectF.Centered(new Vector2(W / 2, H / 2), 520 * s, 220 * s);
                _gui.Panel(d, T("menu.new_game"));
                UiKit.Paragraph(ui, T("local.overwrite_warning"), new Vector2(d.X + 26 * s, d.Y + 62 * s), 17 * s, d.W - 52 * s, Vector4.One);
                if (_gui.Button(new RectF(d.X + 26 * s, d.Bottom - 70 * s, 220 * s, 50 * s), T("menu.ok"), ButtonStyle.Green)) { _confirmNew = false; GameApp.Go("mapselect"); }
                if (_gui.Button(new RectF(d.Right - 246 * s, d.Bottom - 70 * s, 220 * s, 50 * s), T("menu.cancel"), ButtonStyle.Grey)) _confirmNew = false;
            }
            UiKit.Footer(ui, W, H, s);
            _gui.End();
            ui.End();
        }

        static string T(string k) { return Localization.T(k); }
    }
}
