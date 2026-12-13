using System;
using BirdEngine.Core;
using BirdGame.Common;
using BirdGame.Gameplay;
using BirdGame.Scenes;

namespace BirdGame.Core
{
    /// <summary>Top-level game: owns shared game services and creates scenes. Lives for the whole process.</summary>
    public sealed class GameApp
    {
        public static GameApp Instance { get; private set; }
        public Engine Engine { get; private set; }
        public GameArgs Args { get; private set; }
        /// <summary>Local player profile (diamonds, cosmetics, achievements). Saved on every change that matters.</summary>
        public PlayerProfile Profile { get; private set; }
        public GameSettings Settings { get { return Engine.Settings; } }
        /// <summary>Bird chosen on the selection screen.</summary>
        public string SelectedBird = "parrot";
        int _shotIndex;
        double _startTime;
        bool _firstScene = true;

        public GameApp(Engine engine, GameArgs args)
        {
            Instance = this; Engine = engine; Args = args;
            Profile = PlayerProfile.Load();
            SelectedBird = BirdSpecies.Exists(args.Bird) ? args.Bird.ToLowerInvariant() : (BirdSpecies.Exists(Profile.LastBird) ? Profile.LastBird : "parrot");
        }

        public void OnLoaded()
        {
            _startTime = Engine.TotalTime;
            Engine.SetScene(CreateScene(Args.Scene ?? "menu"));
        }

        /// <summary>
        /// Scene factory. Names: menu, local (LOCAL MODE), select (bird selection), game (new game with SelectedBird),
        /// continue (load save slot 1), shop, settings.
        /// </summary>
        public Scene CreateScene(string name)
        {
            bool first = _firstScene; _firstScene = false;
            switch ((name ?? "").ToLowerInvariant())
            {
                case "local": return new LocalModeScene();
                case "select": return new BirdSelectScene();
                case "game":
                    {
                        // automation: --scene game --set continue=1 loads the save slot
                        if (first && Args.Get("continue") == "1" && SaveGame.Exists(1)) return GameScene.FromSave(SaveGame.Load(1));
                        return GameScene.NewGame(SelectedBird);
                    }
                case "continue":
                    {
                        var save = SaveGame.Load(1);
                        return save != null ? GameScene.FromSave(save) : (Scene)new LocalModeScene();
                    }
                case "shop": return new ShopScene();
                case "settings": return new SettingsScene("menu");
                case "test": return new TestScene();
                default: return CreateMainMenu();
            }
        }

        /// <summary>
        /// The main menu is the Graphics agent's MainMenuScene. It is created by name so this file compiles before
        /// that scene exists. TODO(Lead): once BirdGame.Scenes.MainMenuScene is merged, replace with `new MainMenuScene()`.
        /// Until then LOCAL MODE doubles as a minimal main menu (it shows Shop / Settings / Exit buttons).
        /// </summary>
        Scene CreateMainMenu()
        {
            var t = typeof(GameApp).Assembly.GetType("BirdGame.Scenes.MainMenuScene");
            if (t != null && typeof(Scene).IsAssignableFrom(t))
            {
                try { return (Scene)Activator.CreateInstance(t); }
                catch (Exception ex) { Log.Error("MainMenuScene failed to construct", ex); }
            }
            return new LocalModeScene(true);
        }

        public static bool MainMenuAvailable { get { return typeof(GameApp).Assembly.GetType("BirdGame.Scenes.MainMenuScene") != null; } }

        /// <summary>Switch to a scene by name (see CreateScene). Usable from any scene, e.g. the main menu: GameApp.Go("local").</summary>
        public void GoTo(string name) { Engine.SetScene(CreateScene(name)); }

        /// <summary>Static helper for menus: GameApp.Go("local" | "select" | "shop" | "settings" | "menu" | "continue").</summary>
        public static void Go(string name) { if (Instance != null) Instance.GoTo(name); }

        public void SaveProfile()
        {
            try { Profile.Save(); } catch (Exception ex) { Log.Error("Profile save failed", ex); }
        }

        public void SaveSettings()
        {
            try { Settings.Save(); } catch (Exception ex) { Log.Error("Settings save failed", ex); }
        }

        public void OnPostFrame(float dt)
        {
            if (_shotIndex < Args.Shots.Count && Engine.TotalTime - _startTime >= Args.Shots[_shotIndex].Key)
            {
                try { Engine.SaveScreenshot(Args.Shots[_shotIndex].Value); } catch (Exception ex) { Log.Error("Screenshot failed", ex); }
                _shotIndex++;
                if (_shotIndex >= Args.Shots.Count && Args.QuitAfterShots) Engine.Quit();
            }
        }
    }
}
