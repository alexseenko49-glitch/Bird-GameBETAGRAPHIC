namespace BirdGame.World
{
    public abstract partial class ProceduralWorld
    {
        /// <summary>Everything gameplay depends on, for <see cref="WorldFingerprint"/> (is this world the same on another PC?).</summary>
        internal void DumpTo(WorldFingerprint f)
        {
            foreach (var i in _inst) f.Instances.Add(new WorldFingerprint.Item { Kind = i.Type * 16 + i.Var, X = i.X, Y = i.Y, Z = i.Z, A = i.Yaw, B = i.S });
            foreach (var c in _cols) f.Colliders.Add(new WorldFingerprint.Item { X = c.X, Y = c.Y0, Z = c.Z, A = c.R, B = c.H });
        }
    }
}
