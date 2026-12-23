namespace BirdEngine.Core
{
    /// <summary>
    /// A screen of the game (main menu, bird select, gameplay...). The Engine owns exactly one active scene.
    /// Lifecycle: Enter() once -> Update/Render every frame -> Exit() when replaced.
    /// </summary>
    public abstract class Scene
    {
        public Engine Engine { get; internal set; }

        public virtual void Enter() { }
        public virtual void Exit() { }
        /// <summary>Game logic. dt is clamped to at most 0.1 s.</summary>
        public abstract void Update(float dt);
        /// <summary>Draw 3D world and then UI. The back buffer has already been cleared.</summary>
        public abstract void Render(float dt);
        /// <summary>Called when the framebuffer size changes.</summary>
        public virtual void Resize(int width, int height) { }
        /// <summary>Phones: the app goes to the background; save now.</summary>
        public virtual void Suspend() { }
        /// <summary>Unicode text typed by the user (for chat / text fields).</summary>
        public virtual void OnTextInput(char c) { }
    }
}
