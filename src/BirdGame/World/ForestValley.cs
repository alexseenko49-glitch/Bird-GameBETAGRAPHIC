using BirdGame.Content.Environment;
using BirdEngine.Graphics;
using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.MathUtil;

namespace BirdGame.World
{
    /// <summary>
    /// FOREST VALLEY (map id "forest_valley", unchanged since 0.1 — same seed gives the identical world).
    /// Layout along X: LEFT (X &lt; -Size/6) forest, CENTER winter, RIGHT plains; warped borders; mountain ring;
    /// 3 forest lakes, a big frozen lake in the centre, a plains pond.
    /// </summary>
    public sealed class ForestValley : ProceduralWorld
    {
        /// <summary>Compile-time half sizes (kept for 0.1 code; prefer the GameWorld instance properties).</summary>
        public new const float HalfSizeX = 600f;
        public new const float HalfSizeZ = 400f;
        /// <summary>Mountain margin (m) modelled outside the playable rectangle.</summary>
        public const float Margin = 200f;
        public const string Id = "forest_valley";

        public ForestValley(int seed = 1337) : base(Id, seed, HalfSizeX, HalfSizeZ, Margin)
        {
            Generate();
        }

        // ---------------------------------------------------------------- height model
        float WarpX(float x, float z)
        {
            return x + 48f * _nWarp.Fbm(z * 0.0045f + 3.7f, x * 0.002f, 3) + 14f * _nWarp.Sample(x * 0.021f + 7.1f, z * 0.021f);
        }

        void RegionWeights(float x, float z, out float wf, out float ww, out float wp)
        {
            float xw = WarpX(x, z);
            wf = 1f - S(-232f, -168f, xw);
            wp = S(168f, 232f, xw);
            ww = Math.Max(0f, 1f - wf - wp);
        }

        /// <summary>0 inside the playable valley, grows to ~1.5 in the outer mountains.</summary>
        float MountainT(float x, float z)
        {
            float dx = Math.Abs(x) - (HalfSizeX - 110f), dz = Math.Abs(z) - (HalfSizeZ - 110f);
            float ox = Math.Max(dx, 0), oz = Math.Max(dz, 0);
            float e = (float)Math.Sqrt(ox * ox + oz * oz) + Math.Min(Math.Max(dx, dz), 0f);
            e += 28f * _nC.Fbm(x / 210f, z / 210f, 3);
            return Math.Max(0f, Math.Min(1.5f, e / 240f));
        }

        protected override float BaseHeight(float x, float z)
        {
            float wf, ww, wp;
            RegionWeights(x, z, out wf, out ww, out wp);
            float h = 0;
            if (wf > 0) h += wf * (6f + 8f * _nA.Fbm(x / 150f, z / 150f, 4) + 2.5f * _nB.Fbm(x / 40f, z / 40f, 3));
            if (ww > 0) h += ww * (10f + 12f * _nA.Fbm(x / 180f + 3.1f, z / 180f, 4) + 9f * _nB.Ridged(x / 120f + 5f, z / 120f, 3));
            if (wp > 0) h += wp * (4f + 4.5f * _nA.Fbm(x / 240f + 7f, z / 240f, 3) + 1.2f * _nB.Fbm(x / 70f, z / 70f, 2));
            float t = MountainT(x, z);
            if (t > 0)
            {
                float ridge = _nC.Ridged(x / 150f + 11f, z / 150f, 4);
                h += (float)Math.Pow(t, 1.7f) * (110f + 110f * ridge);
            }
            return h;
        }

        protected override void PlaceLakes(Rng rng)
        {
            // forest lakes (2-3 small)
            int forestCount = 3;
            for (int i = 0, tries = 0; i < forestCount && tries < 400; tries++)
            {
                float x = rng.Range(-520f, -250f), z = rng.Range(-290f, 290f);
                if (Math.Abs(x + 410f) < 70f && Math.Abs(z) < 90f) continue; // keep spawn area dry
                bool ok = true;
                foreach (var o in _lakes) if (Vector2.Distance(new Vector2(o.Cx, o.Cz), new Vector2(x, z)) < 150f) ok = false;
                if (!ok) continue;
                AddLake(x, z, rng.Range(22f, 34f), 3f, false, rng);
                i++;
            }
            // big frozen lake in the centre
            AddLake(rng.Range(-25f, 25f), rng.Range(-60f, 60f), 78f, 4f, true, rng);
            // plains pond (geese)
            AddLake(rng.Range(300f, 430f), rng.Range(-200f, 200f), 30f, 2.5f, false, rng);
        }

        // ---------------------------------------------------------------- regions
        public override Region GetRegion(float x, float z)
        {
            float xw = WarpX(x, z);
            return xw < -HalfSizeX / 3f ? Region.Forest : xw > HalfSizeX / 3f ? Region.Plains : Region.Winter;
        }

        /// <summary>0..1 snow coverage at a point (drives temperature and footstep sounds).</summary>
        public override float GetSnowAmount(float x, float z)
        {
            float wf, ww, wp;
            RegionWeights(x, z, out wf, out ww, out wp);
            float s = S(0.25f, 0.75f, ww);
            float h = GetHeight(x, z);
            s = Math.Max(s, S(85f, 125f, h + 15f * _nG.Sample(x / 60f, z / 60f)));
            return s;
        }

        protected override void ChooseSpawn()
        {
            Vector3 best = new Vector3(-410, 0, 0);
            float bestScore = float.MaxValue;
            for (int k = 0; k < 120; k++)
            {
                float x = -440f + (k % 12) * 6f, z = -50f + (k / 12) * 10f;
                int li;
                float q = LakeQ(x, z, out li);
                if (q < 2.2f) continue;
                if (GetRegion(x, z) != Region.Forest) continue;
                float ny = GetNormal(x, z).Y;
                float score = (1f - ny) * 100f + Math.Abs(z) * 0.02f + Math.Abs(x + 410f) * 0.02f;
                if (score < bestScore) { bestScore = score; best = new Vector3(x, 0, z); }
            }
            best.Y = GetHeight(best.X, best.Z);
            PlayerSpawn = best;
        }

        // ---------------------------------------------------------------- vegetation & props
        protected override void Populate()
        {
            float ax0 = GX0 + 8, ax1 = GX1 - 8, az0 = GZ0 + 8, az1 = GZ1 - 8;
            float px0 = -HalfSizeX - 30, px1 = HalfSizeX + 30, pz0 = -HalfSizeZ - 30, pz1 = HalfSizeZ + 30;

            // trees
            Jitter(6.5f, 1, ax0, ax1, az0, az1, (x, z, h) =>
            {
                int li; float q = LakeQ(x, z, out li);
                if (q < 1.3f) return;
                float hh = GetHeight(x, z);
                if (hh > 135f) return;
                Vector3 n = GetNormal(x, z);
                if (n.Y < 0.76f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                float clump = _nTree.Fbm(x / 60f, z / 60f, 3);
                float mt = MountainT(x, z);
                float dens = wf * C01(0.6f + 0.6f * clump) + ww * C01(0.12f + 0.55f * clump) + wp * (0.012f + (clump > 0.5f ? 0.12f : 0f));
                dens *= 1f - S(95f, 135f, hh);
                if (mt > 0.2f) dens = Math.Max(dens * 0.7f, 0.3f * (1f - S(95f, 135f, hh)) * (wf + ww * 0.6f + wp * 0.2f));
                if (q < 1.8f) dens *= 0.5f;
                if (U(h, 2) > dens) return;
                if (Occupied(x, z, 2f)) return;
                float r = U(h, 3);
                float snow = S(0.35f, 0.7f, ww) + S(80f, 110f, hh);
                PT t;
                if (snow > 0.5f) t = r < 0.88f ? PT.SnowPine : PT.Dead;
                else if (wf >= ww && wf >= wp)
                {
                    float pB = 0.08f + 0.5f * S(0.15f, 0.5f, _nG.Sample(x / 95f + 3f, z / 95f));
                    float pO = 0.15f + 0.35f * S(0.1f, 0.45f, _nG.Sample(x / 80f - 9f, z / 80f + 2f));
                    t = r < 0.03f ? PT.Dead : r < 0.03f + pB ? PT.Birch : r < 0.03f + pB + pO ? PT.Oak : PT.Pine;
                    if (mt > 0.3f) t = r < 0.85f ? PT.Pine : PT.Dead;
                }
                else if (wp > ww) t = r < 0.55f ? PT.Oak : r < 0.9f ? PT.Birch : PT.Dead;
                else t = r < 0.7f ? PT.SnowPine : r < 0.85f ? PT.Pine : PT.Dead;
                MarkOcc(x, z, 2.2f);
                Add(t, x, z, h, 0.78f, 1.22f, 0.12f);
            });

            // boulders & rocks
            Jitter(34f, 2, ax0, ax1, az0, az1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.15f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                float mt = MountainT(x, z);
                float dens = 0.1f * wf + 0.14f * ww + 0.2f * wp + 0.5f * S(0.1f, 0.5f, mt);
                if (U(h, 2) > dens || Occupied(x, z, 3f)) return;
                MarkOcc(x, z, 3f);
                Add(GetSnowAmount(x, z) > 0.55f ? PT.SnowRock : PT.Boulder, x, z, h, ww > 0.5f ? 1.6f : 0.8f, ww > 0.5f ? 2.4f : 1.3f, 0.12f);
            });
            Jitter(12f, 3, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.05f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                float rocky = S(0.2f, 0.6f, _nG.Sample(x / 70f + 20f, z / 70f));
                float dens = 0.1f * wf + 0.09f * ww + (0.05f + 0.25f * rocky) * wp + 0.3f * S(0.1f, 0.5f, MountainT(x, z));
                if (U(h, 2) > dens || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                PT t = GetSnowAmount(x, z) > 0.55f ? PT.SnowRock : (wf > 0.5f && U(h, 4) < 0.6f) ? PT.MossyRock : PT.Rock;
                Add(t, x, z, h, 0.6f, 1.4f, 0.15f);
            });

            // logs / stumps
            Jitter(26f, 4, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.3f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (U(h, 2) > 0.24f * wf + 0.05f * ww || Occupied(x, z, 2.5f)) return;
                MarkOcc(x, z, 2.5f);
                Add(U(h, 5) < 0.5f ? PT.Log : PT.Stump, x, z, h, 0.85f, 1.2f, 0.05f);
            });

            // bushes (+ snow mounds in winter)
            Jitter(8f, 5, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.2f) return;
                if (GetNormal(x, z).Y < 0.8f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                float clump = _nTree.Fbm(x / 60f, z / 60f, 3);
                float dens = wf * 0.3f * C01(0.6f + clump) + wp * 0.05f + ww * 0.12f;
                if (U(h, 2) > dens || Occupied(x, z, 0.8f)) return;
                Add(GetSnowAmount(x, z) > 0.5f ? PT.SnowBush : PT.Bush, x, z, h, 0.75f, 1.3f, 0.08f);
            });
            Jitter(20f, 6, px0, px1, pz0, pz1, (x, z, h) =>
            {
                if (!InPlay(x, z, 20f)) return;
                int li; if (LakeQ(x, z, out li) < 1.25f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (GetSnowAmount(x, z) > 0.4f) return;
                if (U(h, 2) > wf * 0.32f + wp * 0.09f || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                Add(PT.Berry, x, z, h, 0.85f, 1.15f, 0.05f);
            });

            // grass, tall grass, flowers, mushrooms (detail; playable area only)
            Jitter(1.5f, 7, px0, px1, pz0, pz1, (x, z, h) =>
            {
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (ww > 0.75f) return;
                int li; if (LakeQ(x, z, out li) < 1.08f) return;
                float snow = GetSnowAmount(x, z);
                if (snow > 0.45f) return;
                if (GetNormal(x, z).Y < 0.8f) return;
                float clearing = C01(-_nTree.Fbm(x / 60f, z / 60f, 3) * 1.4f + 0.15f);
                float dens = wf * (0.1f + 0.6f * clearing) + wp * 0.32f + ww * 0.25f;
                dens *= 1f - snow * 2f;
                if (U(h, 2) > dens) return;
                Add(PT.Grass, x, z, h, 1.0f, 1.7f, 0.02f);
            });
            Jitter(1.4f, 8, px0, px1, pz0, pz1, (x, z, h) =>
            {
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (wp < 0.2f && wf < 0.3f) return;
                int li; if (LakeQ(x, z, out li) < 1.1f) return;
                if (GetNormal(x, z).Y < 0.82f || GetSnowAmount(x, z) > 0.3f) return;
                float clearing = C01(-_nTree.Fbm(x / 60f, z / 60f, 3) * 1.4f + 0.1f);
                float dens = wp * C01(0.45f + 0.6f * _nG.Fbm(x / 50f, z / 50f, 2)) + wf * 0.12f * clearing;
                if (U(h, 2) > dens) return;
                Add(PT.TallGrass, x, z, h, 0.9f, 1.5f, 0.03f);
            });
            Jitter(6f, 9, px0, px1, pz0, pz1, (x, z, h) =>
            {
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                int li; if (LakeQ(x, z, out li) < 1.1f || GetSnowAmount(x, z) > 0.3f) return;
                float meadow = S(0.05f, 0.45f, _nG.Sample(x / 40f - 30f, z / 40f));
                float clearing = C01(-_nTree.Fbm(x / 60f, z / 60f, 3) * 1.4f);
                if (U(h, 2) > wp * 0.3f * meadow + wf * 0.3f * clearing) return;
                Add(PT.Flowers, x, z, h, 0.8f, 1.2f, 0.02f);
            });
            Jitter(7f, 10, px0, px1, pz0, pz1, (x, z, h) =>
            {
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (wf < 0.5f) return;
                int li; if (LakeQ(x, z, out li) < 1.2f) return;
                if (U(h, 2) > 0.12f * C01(0.4f + _nTree.Fbm(x / 60f, z / 60f, 3))) return;
                Add(PT.Mushrooms, x, z, h, 0.8f, 1.3f, 0.01f);
            });

            // ice crystals in winter
            Jitter(18f, 11, px0, px1, pz0, pz1, (x, z, h) =>
            {
                if (GetSnowAmount(x, z) < 0.7f) return;
                int li; if (LakeQ(x, z, out li) < 1.15f) return;
                if (U(h, 2) > 0.14f || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                Add(PT.Ice, x, z, h, 0.7f, 1.3f, 0.05f);
            });

            // reeds around open lakes, ice crystals on the frozen lake shore
            for (int li = 0; li < _lakes.Count; li++)
            {
                var l = _lakes[li];
                float circ = 6.2831853f * l.R;
                int n = (int)(circ / (l.Frozen ? 9f : 1.6f));
                for (int k = 0; k < n; k++)
                {
                    uint h = Hash(k, li, 555 + Seed);
                    float a = (k + U(h, 0) * 0.8f) / n * 6.2831853f;
                    float qq = l.Frozen ? 1.08f + 0.15f * U(h, 1) : 0.9f + 0.22f * U(h, 1);
                    float rr = l.RadiusAt(a) * qq;
                    float x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr;
                    if (l.Frozen) { if (U(h, 3) < 0.5f) Add(PT.Ice, x, z, h, 0.7f, 1.2f, 0.05f); continue; }
                    if (_nG.Sample(a * 2.3f + li * 10f, 0.5f) < -0.35f) continue; // gaps along the shore
                    var inst = new Inst { Type = (byte)PT.Reeds, Var = (byte)(Mix(h) % 2u), X = x, Z = z, Y = Math.Max(GetHeight(x, z), l.W - 0.6f) - 0.05f, Yaw = U(h, 4) * 6.283f, S = 0.8f + 0.5f * U(h, 5), Hash = h };
                    _inst.Add(inst);
                }
            }
        }

        protected override void PlanNests(Rng rng)
        {
            // player / free ground nests
            var sp = PlayerSpawn;
            _nestPlan.Add(new NestPlan { Inst = -1, Ground = new Vector3(sp.X + 2.4f, 0, sp.Z + 1.3f), Region = Region.Forest, Species = null });
            AddGroundNest(rng, Region.Forest, null, -470f, -300f, 180f);
            AddGroundNest(rng, Region.Winter, null, -120f, 120f, 250f);
            AddGroundNest(rng, Region.Plains, null, 260f, 480f, 250f);

            Pick(rng, Region.Forest, "robin", 3, PT.Oak, PT.Birch);
            Pick(rng, Region.Forest, "blue_jay", 2, PT.Pine, PT.Oak);
            Pick(rng, Region.Forest, "woodpecker", 2, PT.Dead, PT.Birch);
            Pick(rng, Region.Forest, "owl", 2, PT.Oak, PT.Dead);
            Pick(rng, Region.Forest, "magpie", 2, PT.Birch, PT.Oak);
            Pick(rng, Region.Winter, "owl", 1, PT.SnowPine, PT.Dead);
            Pick(rng, Region.Winter, "magpie", 1, PT.SnowPine, PT.Dead);
            Pick(rng, Region.Plains, "robin", 1, PT.Oak, PT.Birch);
            Pick(rng, Region.Plains, "magpie", 1, PT.Birch, PT.Oak);
            // geese nest on the ground near the plains pond
            var pond = _lakes[_lakes.Count - 1];
            for (int k = 0; k < 3; k++)
            {
                float a = rng.Range(0f, 6.283f);
                float rr = pond.RadiusAt(a) * 1.25f;
                _nestPlan.Add(new NestPlan { Inst = -1, Ground = new Vector3(pond.Cx + (float)Math.Cos(a) * rr, 0, pond.Cz + (float)Math.Sin(a) * rr), Region = Region.Plains, Species = "wild_goose" });
            }
        }

        protected override void BuildResources(Rng rng)
        {
            for (int i = 0; i < _inst.Count; i++)
            {
                var it = _inst[i];
                if (!InPlay(it.X, it.Z, 15f)) continue;
                PT t = (PT)it.Type;
                if (t == PT.Berry && U(it.Hash, 20) < 0.45f)
                    AddRes(ResourceKind.Berries, it.X + (float)Math.Cos(it.Yaw) * 1.1f * it.S, it.Z + (float)Math.Sin(it.Yaw) * 1.1f * it.S);
                else if (t == PT.Oak && U(it.Hash, 20) < 0.18f)
                    AddRes(ResourceKind.Acorns, it.X + (float)Math.Cos(it.Yaw) * 2.4f, it.Z + (float)Math.Sin(it.Yaw) * 2.4f);
                else if (t == PT.Ice && U(it.Hash, 20) < 0.35f)
                    AddRes(ResourceKind.IceCrystals, it.X + 0.9f, it.Z + 0.4f);
            }
            Jitter(28f, 40, -HalfSizeX + 15, HalfSizeX - 15, -HalfSizeZ + 15, HalfSizeZ - 15, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.15f) return;
                float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
                if (U(h, 2) < wp * 0.45f + wf * 0.1f + ww * 0.05f) AddRes(ResourceKind.Seeds, x, z);
                else if (U(h, 3) < 0.035f) AddRes(ResourceKind.Feathers, x, z);
            });
            for (int li = 0; li < _lakes.Count; li++)
            {
                var l = _lakes[li];
                int n = l.Frozen ? 6 : 8;
                for (int k = 0; k < n; k++)
                {
                    float a = (k + rng.Range(0f, 0.6f)) / n * 6.2831853f;
                    float rr = l.RadiusAt(a) * (l.Frozen ? 0.95f : 1.0f);
                    float x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr;
                    ResourceSpawns.Add(new ResourceSpawn { Kind = l.Frozen && k % 2 == 1 ? ResourceKind.IceCrystals : ResourceKind.Water, Position = new Vector3(x, Math.Max(GetHeight(x, z), l.W), z), Region = GetRegion(x, z) });
                }
            }
            // a few starter items right next to the spawn
            var s = PlayerSpawn;
            AddRes(ResourceKind.Seeds, s.X + 3f, s.Z - 2f);
            AddRes(ResourceKind.Berries, s.X - 3f, s.Z + 2.5f);
            AddRes(ResourceKind.Feathers, s.X + 1f, s.Z + 4f);
        }

        // ---------------------------------------------------------------- splat
        protected override Vector4 Splat(float x, float z, float h, Vector3 n)
        {
            float wf, ww, wp;
            RegionWeights(x, z, out wf, out ww, out wp);
            float snow = S(0.25f, 0.75f, ww);
            snow = Math.Max(snow, S(85f, 125f, h + 15f * _nG.Sample(x / 60f, z / 60f)));
            float rock = S(0.84f, 0.66f, n.Y);
            float mt = MountainT(x, z);
            rock = Math.Max(rock, S(0.25f, 0.8f, mt) * S(0.0f, 0.4f, _nA.Sample(x / 35f, z / 35f) + 0.2f) * 0.8f);
            float dirt = wf * 0.55f * S(0.1f, 0.6f, _nB.Sample(x / 28f + 4f, z / 28f)) + wp * 0.3f * S(0.35f, 0.7f, _nB.Sample(x / 45f, z / 45f - 6f));
            int li;
            float q = LakeQ(x, z, out li);
            if (li >= 0)
            {
                float shore = S(1.25f, 1.0f, q);
                if (_lakes[li].Frozen) snow = Math.Max(snow, shore);
                else dirt = Math.Max(dirt, shore);
            }
            snow *= 1f - rock * 0.55f;
            float grass = Math.Max(0f, 1f - snow - rock - dirt);
            var w = new Vector4(grass, snow, rock, dirt);
            float sum = w.X + w.Y + w.Z + w.W;
            return sum > 1e-4f ? w / sum : new Vector4(1, 0, 0, 0);
        }

        // ---------------------------------------------------------------- scanned nature
        protected override Material CreateTerrainMaterial(EnvironmentModels env)
        {
            if (!ExtraLayers) return env.Mat.Terrain;
            return NatureTerrain.Create(_engineRef, 1, "kit:meadow", "old_snow", "rock:granite_cliff", "forest_floor", "kit:undergrowth", "dry_grass");
        }

        BirdEngine.Core.Engine _engineRef;
        public override void LoadGraphics(BirdEngine.Core.Engine engine)
        {
            _engineRef = engine;
            ExtraLayers = NatureTerrain.Available(engine);
            base.LoadGraphics(engine);
        }

        /// <summary>Forest shade 0..1: high under the closed canopy, low in clearings (same noise as the tree scatter).</summary>
        float Canopy(float x, float z) { return C01(0.55f + 0.75f * _nTree.Fbm(x / 60f, z / 60f, 3)); }

        protected override Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w)
        {
            float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp);
            // the grass share splits into litter under the trees and dry grass on the plains
            float g = w.X, d = w.W;
            float litter = C01(wf * (0.05f + 0.80f * S(0.35f, 0.75f, Canopy(x, z) + 0.22f * _nB.Sample(x / 7f, z / 7f))));
            float dry = 0.65f * C01(wp * S(-0.10f, 0.50f, _nG.Fbm(x / 50f, z / 50f, 2) + 0.18f * _nB.Sample(x / 6f, z / 6f))) * (1f - litter);
            // forest ground: moss with needle litter, leaf litter gathers in patches under the densest canopy
            float leaves = litter * S(-0.05f, 0.45f, _nC.Sample(x / 19f, z / 19f) + 0.25f * _nB.Sample(x / 4f, z / 4f)) * 0.75f;
            w.X = g * (1f - litter - dry); w.W = d + g * leaves;
            return new Vector2(g * (litter - leaves), g * dry);
        }

        protected override int KitVariant(Inst it, int count)
        {
            uint r = Mix(it.Hash ^ 0x5bd1e995u);
            if ((PT)it.Type == PT.Pine && count == 5)
            {
                // 0-1 spruce, 2-3 pine, 4 young spruce; pines gather on their own ground
                float p = S(-0.05f, 0.35f, _nG.Sample(it.X / 85f + 40f, it.Z / 85f));
                float u = (r >> 8 & 0xFFFF) / 65535f;
                return u < 0.16f ? 4 : (u < 0.16f + 0.84f * p ? 2 : 0) + (int)(r & 1);
            }
            if ((PT)it.Type == PT.Oak && count == 3)
                return _nG.Sample(it.X / 70f - 17f, it.Z / 70f) > 0.05f ? 2 : (int)(r & 1);
            return (int)(r % (uint)count);
        }

        protected override void SetupKit(NatureKit kit, List<CoverLayer> cover)
        {
            string[] trees = { "spruce_a", "spruce_b", "pine_a", "pine_b", "spruce_young_a" }, oaks = { "oak_a", "oak_b", "beech_a" }, birch = { "birch_a" };
            string[] bushes = { "bush_a", "bush_b" }, berries = { "berry_a", "berry_b" }, rocks = { "rock_a", "rock_b" }, mossy = { "rock_moss_a", "rock_moss_c" }, boulders = { "boulder_a", "boulder_b" };
            string[] gs = { "grass_green_short_a" }, gt = { "grass_green_tall_a" }, dt = { "grass_golden_tall_a" }, ds = { "grass_golden_short_a" };
            string[] litter = { "litter_a", "litter_b" }, ferns = { "fern_a", "fern_b" }, herbs = { "herb_a", "nettle_a", "dock_a", "periwinkle_a" }, flowers = { "dandelion_a", "celandine_a" }, stones = { "stone_a", "stone_b" }, sticks = { "branch_a", "branch_c" };
            var all = new List<string> { "stump_a", "stump_b", "log_a", "log_b", "dead_a", "spruce_snow_a", "spruce_snow_b", "bush_snow_a", "rock_snow_a", "rock_snow_b", "reeds_a", "reeds_b" };
            foreach (var a in new[] { trees, oaks, birch, bushes, berries, rocks, mossy, boulders, gs, gt, dt, ds, litter, ferns, herbs, flowers, stones, sticks }) all.AddRange(a);
            kit.Preload(all);
            KitSets[(int)PT.Pine] = kit.Set(trees); KitSets[(int)PT.Oak] = kit.Set(oaks); KitSets[(int)PT.Birch] = kit.Set(birch); KitSets[(int)PT.Dead] = kit.Set("dead_a");
            KitSets[(int)PT.SnowPine] = kit.Set("spruce_snow_a", "spruce_snow_b"); KitSets[(int)PT.SnowBush] = kit.Set("bush_snow_a");
            KitSets[(int)PT.Bush] = kit.Set(bushes); KitSets[(int)PT.Berry] = kit.Set(berries);
            KitSets[(int)PT.Rock] = kit.Set(rocks); KitSets[(int)PT.MossyRock] = kit.Set(mossy); KitSets[(int)PT.Boulder] = kit.Set(boulders); KitSets[(int)PT.SnowRock] = kit.Set("rock_snow_a", "rock_snow_b");
            KitSets[(int)PT.Log] = kit.Set("log_a", "log_b"); KitSets[(int)PT.Stump] = kit.Set("stump_a", "stump_b"); KitSets[(int)PT.Reeds] = kit.Set("reeds_a", "reeds_b");
            foreach (var t in new[] { PT.Grass, PT.TallGrass, PT.Flowers, PT.Mushrooms }) KitSets[(int)t] = new Prefab[0]; // replaced by the ground cover

            // ground cover: every density is region weight x canopy / clearing x patch noise, zero on snow, rock faces and water
            Func<float, float, float> open = (x, z) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.07f) return 0f;
                if (GetNormal(x, z).Y < 0.78f) return 0f;
                return 1f - S(0.15f, 0.45f, GetSnowAmount(x, z));
            };
            Func<float, float, float, float> patch = (x, z, size) => _nB.Sample(x / size + size, z / size - size);
            Func<float, float, float, float, float, float> mix = (x, z, forest, plains, o) => { float wf, ww, wp; RegionWeights(x, z, out wf, out ww, out wp); return o * (wf * forest + wp * plains + ww * 0.25f * plains); };
            cover.Add(new CoverLayer { Prefabs = kit.Set(litter), Spacing = 1.05f, Distance = 20f, ScaleMin = .9f, ScaleMax = 1.2f, KeepClear = false, Density = (x, z) => mix(x, z, S(.25f, .6f, Canopy(x, z)) * .95f, 0f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(gs), Spacing = .92f, Distance = 48f, ScaleMin = .8f, ScaleMax = 1.35f, Density = (x, z) => mix(x, z, C01(1.05f - .95f * S(.3f, .8f, Canopy(x, z)) + .7f * patch(x, z, 5f)), C01(.8f - .4f * patch(x, z, 9f)), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(gt), Spacing = 1.2f, Distance = 60f, ScaleMin = .8f, ScaleMax = 1.3f, Density = (x, z) => mix(x, z, C01(.75f - 1.2f * Canopy(x, z) + .8f * patch(x, z, 8f)), C01(.5f + .6f * patch(x, z, 14f)), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(dt), Spacing = 1.15f, Distance = 65f, ScaleMin = .8f, ScaleMax = 1.35f, Density = (x, z) => mix(x, z, .02f, C01(.35f + 1.1f * _nG.Fbm(x / 50f, z / 50f, 2)), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(ds), Spacing = 1.1f, Distance = 40f, Density = (x, z) => mix(x, z, .05f, C01(.4f + .5f * patch(x, z, 9f)), open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(ferns), Spacing = 1.5f, Distance = 48f, ScaleMin = .7f, ScaleMax = 1.35f, Align = .4f, Density = (x, z) => mix(x, z, S(-.02f, .35f, patch(x, z, 13f)) * .9f * S(.15f, .45f, Canopy(x, z)), 0f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(herbs), Spacing = 1.9f, Distance = 30f, Align = .4f, ScaleMin = .75f, ScaleMax = 1.3f, Density = (x, z) => mix(x, z, .12f + .6f * S(-.05f, .4f, patch(x, z, 6f)), .02f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(flowers), Spacing = 1.7f, Distance = 28f, Align = .6f, Density = (x, z) => mix(x, z, .45f * S(.2f, .5f, patch(x, z, 11f)) * (1f - Canopy(x, z)), .16f * S(.15f, .5f, patch(x, z, 17f)), open(x, z)) });
            // understorey: young spruces and hazel between the trunks (visual only, like the bushes of the world data nothing collides)
            cover.Add(new CoverLayer { Prefabs = kit.Set(trees[4], bushes[0], bushes[1]), Spacing = 5.2f, Distance = 170f, Thin = false, Align = 0f, ScaleMin = .3f, ScaleMax = .85f, Density = (x, z) => mix(x, z, .10f + .7f * S(-.05f, .4f, patch(x, z, 31f)), .015f, open(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(stones), Spacing = 2.4f, Distance = 38f, KeepClear = false, Thin = false, ScaleMin = .35f, ScaleMax = 1.3f, Density = (x, z) => { int li; float q = LakeQ(x, z, out li); return q < .95f ? 0f : q < 1.25f ? .55f : mix(x, z, .16f, .10f, open(x, z)); } });
            cover.Add(new CoverLayer { Prefabs = kit.Set(sticks), Spacing = 2.6f, Distance = 32f, KeepClear = false, ScaleMin = .6f, ScaleMax = 1.2f, Density = (x, z) => mix(x, z, .42f * S(.25f, .6f, Canopy(x, z)), .01f, open(x, z)) });
        }
    }
}
