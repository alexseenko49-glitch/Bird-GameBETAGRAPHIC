using System;
using System.Numerics;

namespace BirdGame.Gameplay
{
    /// <summary>Finds the place of the 5x5 / Duel arena on any map: dry, fairly flat, fully inside the playable area and not too far from the spawn.</summary>
    public static class ArenaSite
    {
        const float Cell = 8f;

        public struct Report
        {
            /// <summary>Share of the disc that is open water.</summary>
            public float Wet;
            /// <summary>RMS height difference from the mean (m).</summary>
            public float Relief;
            /// <summary>Share of the disc that is steeper than 45 degrees.</summary>
            public float Steep;
            /// <summary>High perches (= trees) per 1000 m2.</summary>
            public float Trees;
        }

        /// <summary>Terrain quality of a disc.</summary>
        public static Report Inspect(INpcWorld w, Vector3 center, float radius)
        {
            var r = new Grid(w).Inspect(center.X, center.Z, radius);
            r.Trees = Trees(w, center.X, center.Z, radius);
            return r;
        }

        public static Vector3 Find(INpcWorld w, Vector3 spawn, float radius)
        {
            var g = new Grid(w);
            float hx = Math.Max(0f, w.HalfSizeX - radius - 10f), hz = Math.Max(0f, w.HalfSizeZ - radius - 10f);
            float bx = 0, bz = 0, best = float.MaxValue;
            const float step = 24f;
            int nx = (int)(hx / step), nz = (int)(hz / step);
            for (int pass = 0; pass < 2; pass++)
            {
                // pass 0: coarse over the whole map; pass 1: fine around the winner
                float cx0 = pass == 0 ? 0 : bx, cz0 = pass == 0 ? 0 : bz, s = pass == 0 ? step : 8f;
                int ix = pass == 0 ? nx : 2, iz = pass == 0 ? nz : 2;
                for (int j = -iz; j <= iz; j++)
                    for (int i = -ix; i <= ix; i++)
                    {
                        float x = cx0 + i * s, z = cz0 + j * s;
                        if (Math.Abs(x) > hx || Math.Abs(z) > hz) continue;
                        var r = g.Inspect(x, z, radius);
                        // the inner half, where most of the fight happens, counts again
                        var c = g.Inspect(x, z, radius * 0.5f);
                        float dx = x - spawn.X, dz = z - spawn.Z;
                        // open ground is better than dense wood: long sight lines, room to fly
                        float score = Ice(w, x, z, radius) * 5f + Trees(w, x, z, radius) * 0.45f + r.Wet * 60f + c.Wet * 90f + r.Relief + c.Relief * 2f + r.Steep * 50f + c.Steep * 50f + (float)Math.Sqrt(dx * dx + dz * dz) * 0.0015f;
                        if (score < best) { best = score; bx = x; bz = z; }
                    }
            }
            return new Vector3(bx, w.GroundHeight(bx, bz), bz);
        }

        /// <summary>1 if the middle of the disc lies on a frozen lake: flat, but a bare white sheet.</summary>
        static float Ice(INpcWorld w, float x, float z, float radius)
        {
            foreach (var l in w.Lakes)
            {
                float dx = l.Center.X - x, dz = l.Center.Z - z, r = l.Radius + radius * 0.5f;
                if (l.Frozen && dx * dx + dz * dz < r * r) return 1f;
            }
            return 0f;
        }

        static float Trees(INpcWorld w, float x, float z, float radius)
        {
            int n = 0;
            foreach (var p in w.Perches)
            {
                float dx = p.Position.X - x, dz = p.Position.Z - z;
                if (p.High && dx * dx + dz * dz < radius * radius) n++;
            }
            return n * 1000f / ((float)Math.PI * radius * radius);
        }

        /// <summary>Heights and water of the playable area sampled once.</summary>
        sealed class Grid
        {
            readonly float _x0, _z0;
            readonly int _nx, _nz;
            readonly float[] _h;
            readonly bool[] _wet, _steep;

            public Grid(INpcWorld w)
            {
                _x0 = -w.HalfSizeX; _z0 = -w.HalfSizeZ;
                _nx = (int)(w.HalfSizeX * 2f / Cell) + 1; _nz = (int)(w.HalfSizeZ * 2f / Cell) + 1;
                _h = new float[_nx * _nz]; _wet = new bool[_h.Length]; _steep = new bool[_h.Length];
                for (int j = 0; j < _nz; j++)
                    for (int i = 0; i < _nx; i++)
                    {
                        float x = _x0 + i * Cell, z = _z0 + j * Cell;
                        _h[j * _nx + i] = w.GroundHeight(x, z);
                        _wet[j * _nx + i] = w.IsWater(x, z) || w.IsHazard(x, z);
                    }
                for (int j = 0; j + 1 < _nz; j++)
                    for (int i = 0; i + 1 < _nx; i++)
                    {
                        int k = j * _nx + i;
                        float dx = _h[k + 1] - _h[k], dz = _h[k + _nx] - _h[k];
                        _steep[k] = dx * dx + dz * dz > Cell * Cell;
                    }
            }

            public Report Inspect(float cx, float cz, float radius)
            {
                int i0 = Math.Max(0, (int)Math.Ceiling((cx - radius - _x0) / Cell)), i1 = Math.Min(_nx - 1, (int)((cx + radius - _x0) / Cell));
                int j0 = Math.Max(0, (int)Math.Ceiling((cz - radius - _z0) / Cell)), j1 = Math.Min(_nz - 1, (int)((cz + radius - _z0) / Cell));
                int n = 0, wet = 0, steep = 0; double sum = 0, sq = 0;
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        float dx = _x0 + i * Cell - cx, dz = _z0 + j * Cell - cz;
                        if (dx * dx + dz * dz > radius * radius) continue;
                        int k = j * _nx + i;
                        n++; sum += _h[k]; sq += (double)_h[k] * _h[k];
                        if (_wet[k]) wet++;
                        if (_steep[k]) steep++;
                    }
                if (n == 0) return new Report { Wet = 1f, Relief = 99f, Steep = 1f };
                double mean = sum / n;
                return new Report { Wet = (float)wet / n, Steep = (float)steep / n, Relief = (float)Math.Sqrt(Math.Max(0, sq / n - mean * mean)) };
            }
        }
    }
}
