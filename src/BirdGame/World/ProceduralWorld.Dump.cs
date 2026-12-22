using System;
using System.Numerics;

namespace BirdGame.World
{
    public abstract partial class ProceduralWorld
    {
        /// <summary>Everything gameplay depends on, for <see cref="WorldFingerprint"/> (is this world the same on another PC?).</summary>
        internal virtual void DumpTo(WorldFingerprint f)
        {
            foreach (var i in _inst) f.Instances.Add(new WorldFingerprint.Item { Kind = i.Type * 16 + i.Var, X = i.X, Y = i.Y, Z = i.Z, A = i.Yaw, B = i.S });
            foreach (var c in _cols) f.Colliders.Add(new WorldFingerprint.Item { X = c.X, Y = c.Y0, Z = c.Z, A = c.R, B = c.H });
        }

        /// <summary>Trunks thinner than this do not stop the camera.</summary>
        const float CastMinTrunk = 0.25f;
        /// <summary>From this radius on an object hides the bird for long: the camera reacts at once.</summary>
        protected const float CastThick = 0.9f;

        public override float SphereCast(Vector3 from, Vector3 dir, float maxDist, float radius, out bool thick)
        {
            thick = false;
            float best = maxDist;
            if (_colStart == null) return best;
            Vector3 to = from + dir * maxDist;
            float reach = radius + _maxColR;
            int i0 = Math.Max(0, (int)((Math.Min(from.X, to.X) - reach - GX0) / ColCell)), i1 = Math.Min(_cgx - 1, (int)((Math.Max(from.X, to.X) + reach - GX0) / ColCell));
            int j0 = Math.Max(0, (int)((Math.Min(from.Z, to.Z) - reach - GZ0) / ColCell)), j1 = Math.Min(_cgz - 1, (int)((Math.Max(from.Z, to.Z) + reach - GZ0) / ColCell));
            float a = dir.X * dir.X + dir.Z * dir.Z;
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                    for (int k = _colStart[j * _cgx + i]; k < _colStart[j * _cgx + i + 1]; k++)
                    {
                        var c = _cols[_colIdx[k]];
                        if (c.R < CastMinTrunk) continue;
                        // upright cylinder, grown by the radius: overlap of the way with the circle and with the height range
                        float ox = from.X - c.X, oz = from.Z - c.Z, r = c.R + radius, cc = ox * ox + oz * oz - r * r, t0 = -1e9f, t1 = 1e9f;
                        if (a > 1e-6f)
                        {
                            float b = ox * dir.X + oz * dir.Z, q = b * b - a * cc;
                            if (q <= 0) continue;
                            q = (float)Math.Sqrt(q); t0 = (-b - q) / a; t1 = (-b + q) / a;
                        }
                        else if (cc > 0) continue;
                        float lo = c.Y0 - radius - from.Y, hi = c.Y0 + c.H + radius - from.Y;
                        if (Math.Abs(dir.Y) > 1e-5f) { float y0 = lo / dir.Y, y1 = hi / dir.Y; t0 = Math.Max(t0, Math.Min(y0, y1)); t1 = Math.Min(t1, Math.Max(y0, y1)); }
                        else if (lo > 0 || hi < 0) continue;
                        if (t0 > t1 || t0 < 0 || t0 >= best) continue; // missed, or the bird itself touches it
                        best = t0; thick = c.R >= CastThick;
                    }
            return best;
        }
    }
}
