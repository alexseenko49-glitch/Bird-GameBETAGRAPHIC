using System;
using BirdEngine.Core;
using BirdEngine.Graphics;
using BirdGame.Common;
using BirdGame.Gameplay;
using BirdGame.Net;
using BirdGame.Scenes;
using BirdGame.World;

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
        /// <summary>Map chosen on the map selection screen (MapCatalog id).</summary>
        public string SelectedMap = "forest_valley";
        /// <summary>Multiplayer plan for the next GameScene (null = Local Mode). Set by the host screen / server browser / --set mp=...</summary>
        public NetLaunch Net;
        /// <summary>Local Mode game mode for the next GameScene: free roam, or a 5x5 Ranked / Duel match against NPC fighters.</summary>
        public MatchMode LocalMatch = MatchMode.FreeRoam;
        int _shotIndex;
        double _startTime;
        bool _firstScene = true;

        public GameApp(Engine engine, GameArgs args)
        {
            Instance = this; Engine = engine; Args = args;
            Profile = PlayerProfile.Load();
            BirdEconomy.Migrate(Profile);
            // --bird X (automation / screenshots) may pick any bird; otherwise only birds the player owns
            SelectedBird = BirdSpecies.Exists(args.Bird) ? args.Bird.ToLowerInvariant()
                : (BirdSpecies.Exists(Profile.LastBird) && BirdEconomy.Owns(Profile, Profile.LastBird) ? Profile.LastBird : "crow");
            string map = args.Get("map");
            if (map != null && MapCatalog.Exists(map)) SelectedMap = map;
            Net = NetLaunch.FromArgs(args, engine.Settings.Multiplayer, SelectedMap);
            if (Net == null) LocalMatch = NetLaunch.ParseMode(args.Get("mode"));
            int elo;
            if (int.TryParse(args.Get("elo", ""), out elo)) { Profile.Elo = Math.Max(0, elo); Profile.BestElo = Math.Max(Profile.BestElo, Profile.Elo); } // screenshots/tests (saved with the profile)
        }

        /// <summary>Local player name for multiplayer (settings → profile-free fallback).</summary>
        public string PlayerName
        {
            get
            {
                string n = Args.Get("mpname");
                if (string.IsNullOrEmpty(n)) n = Settings.Multiplayer.PlayerName;
                return NetProtocol.CleanName(n, NetProtocol.MaxNameLength, "Bird" + (Environment.TickCount % 900 + 100));
            }
        }

        public void OnLoaded()
        {
            _startTime = Engine.TotalTime;
            Engine.SetScene(CreateScene(Args.Scene ?? "menu"));
        }

        /// <summary>
        /// Scene factory. Names: menu, local (LOCAL MODE), mapselect (map selection → bird selection), select (bird selection),
        /// game (new game with SelectedBird / SelectedMap, or the multiplayer plan in Net), continue (load save slot 1), shop, settings,
        /// servers (server browser), host (create-server settings; reached from MapSelectScene("host")).
        /// </summary>
        public Scene CreateScene(string name)
        {
            bool first = _firstScene; _firstScene = false;
            switch ((name ?? "").ToLowerInvariant())
            {
                case "local": Net = null; return new LocalModeScene();
                case "select": return new BirdSelectScene();
                case "mapselect": Net = null; LocalMatch = MatchMode.FreeRoam; return CreateMapSelect("select");
                case "ranked": Net = null; return new RankedScene();
                case "servers": Net = null; return new ServerBrowserScene();
                case "host": return new HostSetupScene();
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
                case "cases": return new CasesScene();
                case "settings": return new SettingsScene("menu");
                case "test": return new TestScene();
                case "models": return new BirdGame.Content.ModelViewerScene();
                case "casemodels": return new BirdGame.Content.Cases.CaseViewerScene();
                case "valley": return new BirdGame.Content.ForestValleyPreviewScene();
                case "trailer": return new BirdGame.Content.TrailerScene();
                default: return CreateMainMenu();
            }
        }

        /// <summary>Main menu (Graphics agent's MainMenuScene). Falls back to LOCAL MODE as a minimal menu if it fails to construct.</summary>
        Scene CreateMainMenu()
        {
            try { return new MainMenuScene(); }
            catch (Exception ex) { Log.Error("MainMenuScene failed to construct", ex); }
            return new LocalModeScene(true);
        }

        public static bool MainMenuAvailable { get { return true; } }

        /// <summary>Graphics agent's MapSelectScene(nextScene) (created by reflection so the build does not depend on it).
        /// Falls back to the next scene with the current SelectedMap.</summary>
        public Scene CreateMapSelect(string next)
        {
            return new MapSelectScene(next);
        }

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

        System.IO.Stream _rec;

        /// <summary>--set record=FILE: every frame between recfrom and recto seconds as raw RGB, bottom row first (tools/trailer reads it through a pipe); quits at recto.</summary>
        void Record()
        {
            float t = (float)(Engine.TotalTime - _startTime), dt = Args.FixedDt > 0 ? Args.FixedDt : 1f / 30f;
            if (t < Args.GetFloat("recfrom", 0f) - dt * 0.5f) return;
            if (_rec == null) _rec = new System.IO.FileStream(Args.Get("record"), System.IO.FileMode.Create, System.IO.FileAccess.Write);
            byte[] px = GLDevice.ReadBackBuffer(Engine.Width, Engine.Height);
            _rec.Write(px, 0, px.Length);
            if (t < Args.GetFloat("recto", 1f) - dt * 1.5f) return;
            _rec.Dispose(); _rec = null; Args.Values.Remove("record"); Engine.Quit();
        }

        public void OnPostFrame(float dt)
        {
            if (Args.Has("record")) Record();
            if (_shotIndex < Args.Shots.Count && Engine.TotalTime - _startTime >= Args.Shots[_shotIndex].Key)
            {
                try { Engine.SaveScreenshot(Args.Shots[_shotIndex].Value); } catch (Exception ex) { Log.Error("Screenshot failed", ex); }
                _shotIndex++;
                if (_shotIndex >= Args.Shots.Count && Args.QuitAfterShots) Engine.Quit();
            }
        }
    }
}
