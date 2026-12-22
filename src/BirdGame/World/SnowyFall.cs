using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;
using BirdEngine.Graphics;

namespace BirdGame.World
{
    /// <summary>
    /// SNOWY FALL (map id "snowy_fall"): ~90 % dense snowy forest (snow-laden spruces, snowy and frosted pines, dead trees,
    /// snow logs, snow mounds) and ~10 % open snowy plains (dry grass through the snow, lone pines, rocks) in the south-east.
    /// Three frozen lakes, one small open spring pond, two frozen streams, mountain ring.
    /// </summary>
    public sealed class SnowyFall : ProceduralWorld
    {
        public const string Id = "snowy_fall";
        public const float HalfX = 560f, HalfZ = 440f, MarginM = 200f;

        float _pcx, _pcz; // centre of the snowy plains

        public SnowyFall(int seed = 2024) : base(Id, seed, HalfX, HalfZ, MarginM)
        {
            var r = new Rng(seed * 3 + 11);
            _pcx = r.Range(220f, 320f); _pcz = r.Range(-220f, -120f);
            Generate();
        }

        // ---------------------------------------------------------------- regions / height
        /// <summary>&gt; 0 inside the snowy plains (noise-warped disc, ~10 % of the map).</summary>
        float PlainsField(float x, float z)
        {
            float dx = x - _pcx, dz = z - _pcz;
            float d = (float)Math.Sqrt(dx * dx * 0.8f + dz * dz * 1.25f);
            return 1f - d / 185f + 0.28f * _nWarp.Fbm(x / 150f, z / 150f, 3);
        }

        float PlainsW(float x, float z) { return S(-0.12f, 0.12f, PlainsField(x, z)); }

        float MountainT(float x, float z)
        {
            float dx = Math.Abs(x) - (HalfX - 100f), dz = Math.Abs(z) - (HalfZ - 100f);
            float ox = Math.Max(dx, 0), oz = Math.Max(dz, 0);
            float e = (float)Math.Sqrt(ox * ox + oz * oz) + Math.Min(Math.Max(dx, dz), 0f);
            e += 30f * _nC.Fbm(x / 200f, z / 200f, 3);
            return Math.Max(0f, Math.Min(1.5f, e / 230f));
        }

        protected override float BaseHeight(float x, float z)
        {
            float h = 10f + 14f * _nA.Fbm(x / 170f, z / 170f, 4) + 8f * _nB.Ridged(x / 115f + 3f, z / 115f, 3) + 1.8f * _nB.Fbm(x / 32f, z / 32f, 2);
            float wp = PlainsW(x, z);
            if (wp > 0) h = MathX.Lerp(h, 6f + 3f * _nA.Fbm(x / 220f + 9f, z / 220f, 3), wp * 0.85f);
            float t = MountainT(x, z);
            if (t > 0) h += (float)Math.Pow(t, 1.7f) * (120f + 120f * _nC.Ridged(x / 150f + 11f, z / 150f, 4));
            return h;
        }

        protected override void PlaceLakes(Rng rng)
        {
            for (int i = 0, tries = 0; i < 3 && tries < 500; tries++)
            {
                float x = rng.Range(-HalfX + 150f, HalfX - 150f), z = rng.Range(-HalfZ + 140f, HalfZ - 140f);
                if (Math.Abs(x + 320f) < 80f && Math.Abs(z - 40f) < 90f) continue;
                bool ok = true;
                foreach (var o in _lakes) if (Vector2.Distance(new Vector2(o.Cx, o.Cz), new Vector2(x, z)) < 220f) ok = false;
                if (!ok) continue;
                AddLake(x, z, i == 0 ? rng.Range(40f, 50f) : rng.Range(24f, 36f), 3.5f, true, rng);
                i++;
            }
            // warm spring (open water to drink)
            for (int tries = 0; tries < 200; tries++)
            {
                float x = rng.Range(-HalfX + 120f, 0f), z = rng.Range(-HalfZ + 120f, HalfZ - 120f);
                bool ok = true;
                foreach (var o in _lakes) if (Vector2.Distance(new Vector2(o.Cx, o.Cz), new Vector2(x, z)) < 120f) ok = false;
                if (!ok || (Math.Abs(x + 320f) < 40f && Math.Abs(z - 40f) < 40f)) continue;
                AddLake(x, z, 13f, 1.6f, false, rng);
                break;
            }
            float a = rng.Range(0f, 6.28f), b = rng.Range(0f, 6.28f), z0 = rng.Range(60f, 160f);
            AddStream(true, -HalfX - MarginM + 20f, HalfX + MarginM - 20f, x => z0 + 55f * (float)Math.Sin(x / 140f + a) + 22f * (float)Math.Sin(x / 57f + b), 4.2f, 1.3f, true);
            float c = rng.Range(0f, 6.28f), x0 = rng.Range(-200f, -120f);
            AddStream(false, -HalfZ - MarginM + 20f, z0 - 5f, z => x0 + 40f * (float)Math.Sin(z / 90f + c) + 15f * (float)Math.Sin(z / 37f + a), 3f, 1.0f, true);
        }

        public override Region GetRegion(float x, float z) { return PlainsField(x, z) > 0 ? Region.SnowyPlains : Region.SnowyForest; }

        public override float GetSnowAmount(float x, float z)
        {
            float patch = S(0.45f, 0.85f, _nB.Sample(x / 18f + 4f, z / 18f)) * (1f - PlainsW(x, z));
            return 1f - 0.3f * patch;
        }

        public override float FlightCeiling { get { return 230f; } }

        // ---------------------------------------------------------------- props
        protected override void ChooseSpawn()
        {
            Vector3 best = new Vector3(-320, 0, 40);
            float bestScore = float.MaxValue;
            for (int k = 0; k < 144; k++)
            {
                float x = -360f + (k % 12) * 7f, z = -20f + (k / 12) * 10f;
                int li;
                if (LakeQ(x, z, out li) < 2.0f || StreamDist(x, z) < 15f) continue;
                float ny = GetNormal(x, z).Y;
                float score = (1f - ny) * 100f + Math.Abs(z - 40f) * 0.02f + Math.Abs(x + 320f) * 0.02f;
                if (score < bestScore) { bestScore = score; best = new Vector3(x, 0, z); }
            }
            best.Y = GetHeight(best.X, best.Z);
            PlayerSpawn = best;
        }

        protected override void Populate()
        {
            float ax0 = GX0 + 8, ax1 = GX1 - 8, az0 = GZ0 + 8, az1 = GZ1 - 8;
            float px0 = -HalfX - 30, px1 = HalfX + 30, pz0 = -HalfZ - 30, pz1 = HalfZ + 30;

            // trees: dense snowy forest, lone trees and groves on the plains
            Jitter(6f, 1, ax0, ax1, az0, az1, (x, z, h) =>
            {
                int li; float q = LakeQ(x, z, out li);
                if (q < 1.3f || StreamDist(x, z) < 3f) return;
                float hh = GetHeight(x, z);
                if (hh > 160f) return;
                Vector3 n = GetNormal(x, z);
                if (n.Y < 0.74f) return;
                float wp = PlainsW(x, z);
                float clump = _nTree.Fbm(x / 55f, z / 55f, 3);
                float dens = (1f - wp) * C01(0.56f + 0.6f * clump) + wp * (0.02f + (clump > 0.45f ? 0.2f : 0f));
                dens *= 1f - S(120f, 160f, hh);
                if (q < 1.8f) dens *= 0.5f;
                if (U(h, 2) > dens || Occupied(x, z, 2f)) return;
                float r = U(h, 3);
                float frost = S(0.1f, 0.5f, _nG.Sample(x / 110f + 5f, z / 110f));
                PT t;
                if (wp > 0.5f) t = r < 0.65f ? PT.SnowPine : r < 0.85f ? PT.SnowSpruce : PT.Dead;
                else if (r < 0.04f) t = PT.Dead;
                else if (r < 0.04f + 0.3f * frost) t = PT.FrostPine;
                else t = U(h, 4) < 0.6f ? PT.SnowSpruce : PT.SnowPine;
                MarkOcc(x, z, 2.2f);
                Add(t, x, z, h, 0.78f, 1.25f, 0.12f);
            });

            // rocks
            Jitter(30f, 2, ax0, ax1, az0, az1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.15f || StreamDist(x, z) < 2f) return;
                float dens = 0.12f + 0.2f * PlainsW(x, z) + 0.5f * S(0.1f, 0.5f, MountainT(x, z));
                if (U(h, 2) > dens || Occupied(x, z, 3f)) return;
                MarkOcc(x, z, 3f);
                Add(PT.SnowRock, x, z, h, 1.5f, 2.5f, 0.12f);
            });
            Jitter(13f, 3, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.05f || StreamDist(x, z) < 1f) return;
                if (U(h, 2) > 0.09f + 0.12f * PlainsW(x, z) || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                Add(U(h, 4) < 0.8f ? PT.SnowRock : PT.Rock, x, z, h, 0.6f, 1.3f, 0.15f);
            });

            // snow logs, stumps
            Jitter(24f, 4, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.3f || StreamDist(x, z) < 3f) return;
                float wp = PlainsW(x, z);
                if (U(h, 2) > 0.22f * (1f - wp) + 0.03f || Occupied(x, z, 2.5f)) return;
                MarkOcc(x, z, 2.5f);
                Add(U(h, 5) < 0.7f ? PT.SnowLog : PT.Stump, x, z, h, 0.85f, 1.25f, 0.05f);
            });

            // snow mounds (buried bushes), frosty berry bushes
            Jitter(9f, 5, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.2f || StreamDist(x, z) < 2f) return;
                if (GetNormal(x, z).Y < 0.8f) return;
                float clump = _nTree.Fbm(x / 55f, z / 55f, 3);
                if (U(h, 2) > 0.2f * C01(0.6f + clump) + 0.06f || Occupied(x, z, 0.8f)) return;
                Add(PT.SnowBush, x, z, h, 0.8f, 1.5f, 0.1f);
            });
            Jitter(24f, 6, px0, px1, pz0, pz1, (x, z, h) =>
            {
                if (!InPlay(x, z, 20f)) return;
                int li; if (LakeQ(x, z, out li) < 1.25f || StreamDist(x, z) < 3f) return;
                if (U(h, 2) > 0.16f || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                Add(PT.Berry, x, z, h, 0.8f, 1.05f, 0.05f);
            });

            // dry grass poking through the snow (plains, clearings)
            Jitter(1.9f, 7, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.1f || StreamDist(x, z) < 1f) return;
                if (GetNormal(x, z).Y < 0.82f) return;
                float wp = PlainsW(x, z);
                float clearing = C01(-_nTree.Fbm(x / 55f, z / 55f, 3) * 1.4f);
                // sparse, patchy and partly buried: none on open snow near lakes/streams, mostly on the windswept plains
                if (LakeQ(x, z, out li) < 1.7f || StreamDist(x, z) < 4f) return;
                float dens = wp * 0.3f * S(0.0f, 0.6f, _nG.Fbm(x / 40f, z / 40f, 2)) + (1f - wp) * 0.05f * clearing;
                if (U(h, 2) > dens) return;
                Add(PT.SnowGrass, x, z, h, 0.55f, 0.95f, 0.14f);
            });

            // ice crystals
            Jitter(16f, 11, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.15f || StreamDist(x, z) < 1.5f) return;
                if (U(h, 2) > 0.1f || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                Add(PT.Ice, x, z, h, 0.7f, 1.4f, 0.05f);
            });

            // lake shores: frozen reeds + ice crystals; reeds at the spring
            for (int li = 0; li < _lakes.Count; li++)
            {
                var l = _lakes[li];
                int n = (int)(6.2831853f * l.R / (l.Frozen ? 2.6f : 1.4f));
                for (int k = 0; k < n; k++)
                {
                    uint h = Hash(k, li, 555 + Seed);
                    float a = (k + U(h, 0) * 0.8f) / n * 6.2831853f;
                    if (_nG.Sample(a * 2.3f + li * 10f, 0.5f) < -0.3f) continue;
                    float qq = 0.92f + 0.25f * U(h, 1);
                    float rr = l.RadiusAt(a) * qq;
                    float x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr;
                    if (l.Frozen && U(h, 3) < 0.25f) { Add(PT.Ice, x, z, h, 0.6f, 1.1f, 0.05f); continue; }
                    _inst.Add(new Inst { Type = (byte)PT.FrozenReeds, Var = (byte)(Mix(h) % 2u), X = x, Z = z, Y = Math.Max(GetHeight(x, z), l.W - 0.5f) - 0.05f, Yaw = U(h, 4) * 6.283f, S = 0.7f + 0.5f * U(h, 5), Hash = h });
                }
            }
            // frozen reeds along the streams
            Jitter(5f, 12, px0, px1, pz0, pz1, (x, z, h) =>
            {
                float sd = StreamDist(x, z);
                if (sd < -0.5f || sd > 2.5f || U(h, 2) > 0.5f) return;
                Add(PT.FrozenReeds, x, z, h, 0.6f, 1.0f, 0.05f);
            });
        }

        protected override void PlanNests(Rng rng)
        {
            var sp = PlayerSpawn;
            _nestPlan.Add(new NestPlan { Inst = -1, Ground = new Vector3(sp.X + 2.4f, 0, sp.Z + 1.3f), Region = Region.SnowyForest, Species = null });
            AddGroundNest(rng, Region.SnowyForest, null, -HalfX + 80f, -100f, HalfZ - 80f);
            AddGroundNest(rng, Region.SnowyForest, null, 0f, HalfX - 80f, HalfZ - 80f);
            AddGroundNest(rng, Region.SnowyPlains, null, _pcx - 120f, _pcx + 120f, HalfZ - 60f);
            for (int i = 0; i < 4; i++) AddGroundNest(rng, i < 3 ? Region.SnowyPlains : Region.SnowyForest, "snow_bunting", -HalfX + 60f, HalfX - 60f, HalfZ - 60f);
            Pick(rng, Region.SnowyForest, "owl", 2, PT.SnowSpruce, PT.FrostPine);
            Pick(rng, Region.SnowyForest, "magpie", 2, PT.SnowPine, PT.SnowSpruce);
            Pick(rng, Region.SnowyForest, "crow", 2, PT.SnowPine, PT.Dead);
            Pick(rng, Region.SnowyForest, "woodpecker", 2, PT.Dead, PT.FrostPine);
            Pick(rng, Region.SnowyForest, "hawk", 1, PT.FrostPine, PT.SnowSpruce);
            Pick(rng, Region.SnowyPlains, "hawk", 1, PT.SnowPine, PT.Dead);
        }

        protected override void BuildResources(Rng rng)
        {
            for (int i = 0; i < _inst.Count; i++)
            {
                var it = _inst[i];
                if (!InPlay(it.X, it.Z, 15f)) continue;
                PT t = (PT)it.Type;
                if (t == PT.Berry && U(it.Hash, 20) < 0.6f)
                    AddRes(ResourceKind.Berries, it.X + (float)Math.Cos(it.Yaw) * 1.1f * it.S, it.Z + (float)Math.Sin(it.Yaw) * 1.1f * it.S);
                else if (t == PT.Ice && U(it.Hash, 20) < 0.4f)
                    AddRes(ResourceKind.IceCrystals, it.X + 0.9f, it.Z + 0.4f);
                else if ((t == PT.SnowSpruce || t == PT.SnowPine) && U(it.Hash, 20) < 0.025f)
                    AddRes(ResourceKind.Seeds, it.X + (float)Math.Cos(it.Yaw) * 2f, it.Z + (float)Math.Sin(it.Yaw) * 2f); // pine cones
            }
            Jitter(30f, 40, -HalfX + 15, HalfX - 15, -HalfZ + 15, HalfZ - 15, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.15f || StreamDist(x, z) < 1f) return;
                float wp = PlainsW(x, z);
                if (U(h, 2) < wp * 0.4f + 0.06f) AddRes(ResourceKind.Seeds, x, z);
                else if (U(h, 3) < 0.04f) AddRes(ResourceKind.Feathers, x, z);
            });
            for (int li = 0; li < _lakes.Count; li++)
            {
                var l = _lakes[li];
                int n = l.Frozen ? 6 : 10;
                for (int k = 0; k < n; k++)
                {
                    float a = (k + rng.Range(0f, 0.6f)) / n * 6.2831853f;
                    float rr = l.RadiusAt(a) * (l.Frozen ? 0.95f : 1.0f);
                    float x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr;
                    ResourceSpawns.Add(new ResourceSpawn { Kind = l.Frozen && k % 2 == 1 ? ResourceKind.IceCrystals : ResourceKind.Water, Position = new Vector3(x, Math.Max(GetHeight(x, z), l.W), z), Region = GetRegion(x, z) });
                }
            }
            // ice holes along the frozen streams
            foreach (var st in _streams)
                for (int i = 20; i < st.C.Length - 20; i += 45)
                {
                    float t = st.T0 + i * st.Step;
                    float x = st.AlongX ? t : st.C[i], z = st.AlongX ? st.C[i] : t;
                    if (!InPlay(x, z, 15f)) continue;
                    ResourceSpawns.Add(new ResourceSpawn { Kind = ResourceKind.Water, Position = new Vector3(x, st.W[i], z), Region = GetRegion(x, z) });
                }
            var s = PlayerSpawn;
            AddRes(ResourceKind.Seeds, s.X + 3f, s.Z - 2f);
            AddRes(ResourceKind.Berries, s.X - 3f, s.Z + 2.5f);
            AddRes(ResourceKind.IceCrystals, s.X + 1f, s.Z + 4f);
        }

        // ---------------------------------------------------------------- graphics
        protected override Material CreateTerrainMaterial(EnvironmentModels env) { return ExtraLayers ? NatureTerrain.Create(_engineRef, 1, "dry_grass", "kit:snow", "rock:granite_cliff", "kit:litter", "kit:snow_wind", "kit:canopy_snow") : env.Mat.TerrainWith("grass", "snow_fresh", "rock", "frozen_dirt"); }

        /// <summary>Snowy Fall uses snow-laden pines (snowy needle cards + thin clumps) instead of Forest Valley's tiered snow pines.</summary>
        protected override string SetName(int type) { return type == (int)PT.SnowPine ? "snow_pine_laden" : base.SetName(type); }

        protected override Vector4 Splat(float x, float z, float h, Vector3 n)
        {
            float wp = PlainsW(x, z);
            float rock = S(0.82f, 0.64f, n.Y);
            float mt = MountainT(x, z);
            rock = Math.Max(rock, S(0.3f, 0.9f, mt) * S(0.1f, 0.5f, _nA.Sample(x / 35f, z / 35f) + 0.2f) * 0.6f);
            float dirt = (1f - wp) * 0.45f * S(0.45f, 0.85f, _nB.Sample(x / 18f + 4f, z / 18f));
            float grass = wp * 0.35f * S(0.2f, 0.7f, _nG.Fbm(x / 40f, z / 40f, 2));
            float sd = StreamDist(x, z);
            if (sd < 3f) dirt = Math.Max(dirt, 0.3f * S(3f, 0f, sd));
            float snow = Math.Max(0.15f, 1f - rock * 0.6f - dirt - grass);
            var w = new Vector4(grass, snow, rock, dirt);
            return w / (w.X + w.Y + w.Z + w.W);
        }

        protected override Vector4 RingSplat(float x, float z, float h, Vector3 nn)
        {
            float rock = S(0.8f, 0.55f, nn.Y) * 0.6f;
            return new Vector4(0, 1f - rock, rock, 0);
        }

        // ---------------------------------------------------------------- scanned nature
        BirdEngine.Core.Engine _engineRef;
        public override void LoadGraphics(BirdEngine.Core.Engine engine) { _engineRef = engine; ExtraLayers = NatureTerrain.Available(engine); base.LoadGraphics(engine); }

        /// <summary>Layer 4 = old wind-packed snow between the fresh drifts.</summary>
        protected override Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w)
        {
            float old = w.Y * 0.5f * S(0.05f, 0.6f, _nB.Fbm(x / 23f - 5f, z / 14f, 3) + 0.35f * PlainsW(x, z));
            w.Y -= old;
            // the mountains beyond the map: snowed-in forest up to the tree line, whatever the view distance of the trees
            float line = TreeLine + 28f * _nB.Sample(x / 70f + 3f, z / 70f), wood = S(35f, 130f, Math.Max(Math.Abs(x) - HalfSizeX, Math.Abs(z) - HalfSizeZ)) * S(line + 25f, line - 25f, h) * S(.42f, .62f, n.Y) * .9f;
            w *= 1f - wood; return new Vector2(old * (1f - wood), wood);
        }

        protected override void SetupKit(NatureKit kit, List<CoverLayer> cover)
        {
            string[] grass = { "grass_frost_short_a", "grass_frost_tall_a" }; SlopeTrees = new[] { "spruce_snow_a", "pine_snow_a" }; TreeLine = 150f;
            kit.Preload(new[] { "pine_snow_a", "pine_snow_b", "spruce_snow_a", "spruce_snow_b", "spruce_snow_c", "spruce_a", "dead_a", "rock_snow_a", "rock_snow_b", "rock_a", "log_snow_a", "stump_snow_a", "bush_snow_a", "bush_snow_b", "berry_a", "reeds_a", "reeds_b", "snow_drift_a", "snow_drift_b", "branch_a", "boulder_snow_a", "turf_dry_a", "thin_dead_a", grass[0], grass[1] });
            KitSets[(int)PT.SnowPine] = kit.Set("pine_snow_a", "pine_snow_b", "spruce_snow_c"); KitSets[(int)PT.SnowSpruce] = kit.Set("spruce_snow_a", "spruce_snow_b"); KitSets[(int)PT.FrostPine] = kit.Set("spruce_snow_c", "spruce_a");
            KitSets[(int)PT.Dead] = kit.Set("dead_a"); KitSets[(int)PT.SnowRock] = kit.Set("rock_snow_a", "rock_snow_b", "boulder_snow_a"); KitSets[(int)PT.Rock] = kit.Set("rock_a");
            KitSets[(int)PT.SnowLog] = kit.Set("log_snow_a"); KitSets[(int)PT.Stump] = kit.Set("stump_snow_a"); KitSets[(int)PT.SnowBush] = kit.Set("bush_snow_a", "bush_snow_b"); KitSets[(int)PT.Berry] = kit.Set("berry_a");
            KitSets[(int)PT.FrozenReeds] = kit.Set("reeds_a", "reeds_b"); KitSets[(int)PT.SnowGrass] = new Prefab[0];
            Func<float, float, float> open = (x, z) => { int li; if (LakeQ(x, z, out li) < 1.05f || StreamDist(x, z) < 0.6f || GetNormal(x, z).Y < 0.8f) return 0f; return 1f; };
            Func<float, float, float, float> patch = (x, z, size) => _nB.Sample(x / size + size, z / size - size);
            // drifts pile up against trunks and in the wind shadow of the clearings; frosted grass pokes through in patches
            cover.Add(new CoverLayer { Prefabs = kit.Set("snow_drift_a", "snow_drift_b"), Spacing = 3.1f, Distance = 80f, ScaleMin = .6f, ScaleMax = 1.5f, Sink = .07f, Thin = false, Density = (x, z) => open(x, z) * C01(.8f * Foot(x, z, 2.2f) + .55f * S(-.1f, .4f, patch(x, z, 21f))) });
            cover.Add(new CoverLayer { Prefabs = kit.Set(grass), Spacing = 1.15f, Distance = 55f, ScaleMin = .7f, ScaleMax = 1.25f, Sink = .06f, Density = (x, z) => open(x, z) * C01(PlainsW(x, z) * (.45f + .9f * patch(x, z, 16f)) + .55f * S(.2f, .55f, patch(x, z, 12f))) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("branch_a"), Spacing = 3f, Distance = 30f, KeepClear = false, Density = (x, z) => open(x, z) * .35f * (1f - PlainsW(x, z)) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("rock_snow_a", "rock_snow_b"), Spacing = 4.2f, Distance = 60f, ScaleMin = .12f, ScaleMax = .42f, Sink = .1f, Density = (x, z) => open(x, z) * .22f });
            // dry grass and bare saplings poke through the snow
            cover.Add(new CoverLayer { Prefabs = kit.Set("turf_dry_a"), Spacing = 1.25f, Distance = 26f, ScaleMin = .6f, ScaleMax = 1.1f, Sink = .10f, KeepClear = false, ClearScale = .6f, Lush = true, Density = (x, z) => open(x, z) * C01(PlainsW(x, z) * (.35f + .9f * patch(x, z, 9f)) + .6f * S(.1f, .5f, patch(x, z, 7f))) });
            cover.Add(new CoverLayer { Prefabs = kit.Set("thin_dead_a"), ClearRadius = 6.5f, Spacing = 5.5f, Distance = 90f, Thin = false, Align = 0f, ScaleMin = .3f, ScaleMax = .9f, Density = (x, z) => open(x, z) * (.10f + .5f * S(.05f, .4f, patch(x, z, 19f))) });
            // young spruces bent under the snow
            cover.Add(new CoverLayer { Prefabs = kit.Set("spruce_snow_b", "bush_snow_a"), Spacing = 6.2f, Distance = 170f, Thin = false, Align = 0f, ScaleMin = .14f, ScaleMax = .42f, Density = (x, z) => open(x, z) * (1f - .85f * PlainsW(x, z)) * (.12f + .6f * S(-.05f, .4f, patch(x, z, 31f))) });
        }
    }
}
