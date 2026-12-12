using System;
using BirdEngine.Core;
using BirdGame.Common;
using BirdGame.Scenes;

namespace BirdGame.Core
{
    /// <summary>Top-level game: owns shared game services and creates scenes. Lives for the whole process.</summary>
    public sealed class GameApp
    {
        public static GameApp Instance { get; private set; }
        public Engine Engine { get; private set; }
        public GameArgs Args { get; private set; }
        int _shotIndex;
        double _startTime;

        public GameApp(Engine engine, GameArgs args) { Instance = this; Engine = engine; Args = args; }

        public void OnLoaded()
        {
            _startTime = Engine.TotalTime;
            Engine.SetScene(CreateScene(Args.Scene ?? "menu"));
        }

        /// <summary>Scene factory. Names: menu, select, game, shop, settings (see GameArgs).</summary>
        public Scene CreateScene(string name)
        {
            switch ((name ?? "").ToLowerInvariant())
            {
                default: return new TestScene();
            }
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
