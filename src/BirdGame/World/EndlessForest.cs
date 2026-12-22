using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.MathUtil;
using BirdEngine.Graphics;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>
    /// ENDLESS FOREST (map id "endless_forest"): mostly forest. Mixed forest (pines, oaks, birches, ivy-covered oaks) with ferns,
    /// mushrooms and mossy logs; ancient deep-forest groves with giant oaks / giant pines, moss mounds and huge fallen logs;
    /// a few sunny meadows (Plains region), two streams, five ponds and one lake; forested mountain ring.
    /// </summary>
    public sealed class EndlessForest : ProceduralWorld
    {
        public const string Id = "endless_forest";
        public const float HalfX = 620f, HalfZ = 460f, MarginM = 200f;

        public EndlessForest(int seed = 4242) : base(Id, seed, HalfX, HalfZ, MarginM) { Generate(); }

        // ---------------------------------------------------------------- regions / height
        float DeepField(float x, float z) { return _nG.Fbm(x / 260f + 13f, z / 260f, 3); }
        float MeadowField(float x, float z) { return _nA.Fbm(x / 170f + 40f, z / 170f - 7f, 3); }
        float DeepW(float x, float z) { return S(0.02f, 0.18f, DeepField(x, z)); }
        float MeadowW(float x, float z) { return S(0.30f, 0.42f, MeadowField(x, z)) * (1f - DeepW(x, z)); }

        float MountainT(float x, float z)
        {
            float dx = Math.Abs(x) - (HalfX - 100f), dz = Math.Abs(z) - (HalfZ - 100f);
            float ox = Math.Max(dx, 0), oz = Math.Max(dz, 0);
            float e = (float)Math.Sqrt(ox * ox + oz * oz) + Math.Min(Math.Max(dx, dz), 0f);
            e += 30f * _nC.Fbm(x / 200f, z / 200f, 3);
            return Math.Max(0f, Math.Min(1.5f, e / 240f));
        }

        protected override float BaseHeight(float x, float z)
        {
            float h = 8f + 12f * _nA.Fbm(x / 210f, z / 210f, 4) + 4f * _nB.Fbm(x / 60f, z / 60f, 3) + 3f * _nB.Ridged(x / 140f + 7f, z / 140f, 2);
            float mw = MeadowW(x, z);
            if (mw > 0) h = MathX.Lerp(h, h * 0.7f + 2f, mw * 0.6f);
            float t = MountainT(x, z);
            if (t > 0) h += (float)Math.Pow(t, 1.7f) * (100f + 100f * _nC.Ridged(x / 150f + 11f, z / 150f, 4));
            return h;
        }

        protected override void PlaceLakes(Rng rng)
        {
            for (int i = 0, tries = 0; i < 6 && tries < 800; tries++)
            {
                float x = rng.Range(-HalfX + 130f, HalfX - 130f), z = rng.Range(-HalfZ + 120f, HalfZ - 120f);
                if (Math.Abs(x + 360f) < 60f && Math.Abs(z + 20f) < 70f) continue;
                bool ok = true;
                foreach (var o in _lakes) if (Vector2.Distance(new Vector2(o.Cx, o.Cz), new Vector2(x, z)) < 170f) ok = false;
                if (!ok) continue;
                AddLake(x, z, i == 0 ? rng.Range(42f, 52f) : rng.Range(12f, 26f), i == 0 ? 3.5f : 2f, false, rng);
                i++;
            }
            float a = rng.Range(0f, 6.28f), b = rng.Range(0f, 6.28f), z0 = rng.Range(-160f, -60f);
            AddStream(true, -HalfX - MarginM + 20f, HalfX + MarginM - 20f, x => z0 + 70f * (float)Math.Sin(x / 160f + a) + 25f * (float)Math.Sin(x / 61f + b), 3.6f, 1.2f, false);
            float c = rng.Range(0f, 6.28f), x0 = rng.Range(120f, 260f);
            AddStream(false, z0 + 5f, HalfZ + MarginM - 20f, z => x0 + 45f * (float)Math.Sin(z / 100f + c) + 18f * (float)Math.Sin(z / 41f + a), 2.8f, 1.0f, false);
        }

        public override Region GetRegion(float x, float z)
        {
            if (MeadowW(x, z) > 0.5f) return Region.Plains;
            return DeepField(x, z) > 0.1f ? Region.DeepForest : Region.Forest;
        }

        public override float GetSnowAmount(float x, float z) { return S(235f, 275f, GetHeight(x, z) + 15f * _nG.Sample(x / 60f, z / 60f)); }

        // ---------------------------------------------------------------- props
        protected override void ChooseSpawn()
        {
            Vector3 best = new Vector3(-360, 0, -20);
            float bestScore = float.MaxValue;
            for (int k = 0; k < 144; k++)
            {
                float x = -400f + (k % 12) * 7f, z = -70f + (k / 12) * 10f;
                int li;
                if (LakeQ(x, z, out li) < 2.0f || StreamDist(x, z) < 15f) continue;
                float ny = GetNormal(x, z).Y;
                float score = (1f - ny) * 100f + Math.Abs(z + 20f) * 0.02f + Math.Abs(x + 360f) * 0.02f + (GetRegion(x, z) == Region.Plains ? 5f : 0f);
                if (score < bestScore) { bestScore = score; best = new Vector3(x, 0, z); }
            }
            best.Y = GetHeight(best.X, best.Z);
            PlayerSpawn = best;
        }

        protected override void Populate()
        {
            float ax0 = GX0 + 8, ax1 = GX1 - 8, az0 = GZ0 + 8, az1 = GZ1 - 8;
            float px0 = -HalfX - 30, px1 = HalfX + 30, pz0 = -HalfZ - 30, pz1 = HalfZ + 30;

            // giants first (they claim space)
            Jitter(30f, 21, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.6f || StreamDist(x, z) < 6f) return;
                if (GetNormal(x, z).Y < 0.85f) return;
                float dw = DeepW(x, z), mw = MeadowW(x, z);
                if (U(h, 2) > 0.5f * dw + 0.05f * (1f - dw) + 0.08f * mw || Occupied(x, z, 7f)) return;
                MarkOcc(x, z, 6.5f);
                Add(U(h, 3) < 0.62f ? PT.GiantOak : PT.GiantPine, x, z, h, 0.85f, 1.2f, 0.3f);
            });

            // regular trees
            Jitter(6.2f, 1, ax0, ax1, az0, az1, (x, z, h) =>
            {
                int li; float q = LakeQ(x, z, out li);
                if (q < 1.3f || StreamDist(x, z) < 2.5f) return;
                float hh = GetHeight(x, z);
                if (hh > 150f) return;
                Vector3 n = GetNormal(x, z);
                if (n.Y < 0.74f) return;
                float clump = _nTree.Fbm(x / 60f, z / 60f, 3);
                float dw = DeepW(x, z), mw = MeadowW(x, z);
                float dens = C01(0.55f + 0.6f * clump) * (1f - mw) + 0.25f * dw + mw * (clump > 0.5f ? 0.1f : 0.015f);
                dens *= 1f - S(115f, 150f, hh);
                if (q < 1.8f) dens *= 0.55f;
                if (U(h, 2) > dens || Occupied(x, z, 2f)) return;
                float r = U(h, 3);
                PT t;
                if (dw > 0.5f) t = r < 0.38f ? PT.Pine : r < 0.6f ? PT.Oak : r < 0.78f ? PT.IvyTree : r < 0.86f ? PT.GiantPine : r < 0.94f ? PT.Birch : PT.Dead;
                else
                {
                    float pB = 0.1f + 0.4f * S(0.15f, 0.5f, _nG.Sample(x / 95f + 3f, z / 95f));
                    t = r < 0.04f ? PT.Dead : r < 0.04f + pB ? PT.Birch : r < 0.34f + pB ? PT.Oak : r < 0.42f + pB ? PT.IvyTree : PT.Pine;
                }
                if (hh > 95f) t = PT.Pine;
                MarkOcc(x, z, 2.2f);
                float s0 = t == PT.GiantPine ? 0.55f : 0.8f, s1 = t == PT.GiantPine ? 0.75f : 1.25f;
                Add(t, x, z, h, s0, s1, 0.12f);
            });

            // big fallen logs, mossy logs, stumps
            Jitter(30f, 4, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.4f || StreamDist(x, z) < 4f) return;
                float dw = DeepW(x, z);
                if (U(h, 2) > 0.35f * dw + 0.12f || Occupied(x, z, 5f)) return;
                MarkOcc(x, z, 5f);
                Add(PT.BigLog, x, z, h, 0.85f, 1.15f, 0.12f);
            });
            Jitter(18f, 14, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.3f || StreamDist(x, z) < 2f) return;
                if (U(h, 2) > 0.18f * (1f - MeadowW(x, z)) || Occupied(x, z, 2.5f)) return;
                MarkOcc(x, z, 2.5f);
                Add(U(h, 5) < 0.6f ? PT.MossyLog : PT.Stump, x, z, h, 0.85f, 1.2f, 0.05f);
            });

            // rocks
            Jitter(11f, 3, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.05f || StreamDist(x, z) < 0.5f) return;
                float dens = 0.07f + 0.3f * S(0.1f, 0.5f, MountainT(x, z)) + 0.08f * S(2f, 0f, Math.Abs(StreamDist(x, z) - 1f));
                if (U(h, 2) > dens || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                Add(U(h, 4) < 0.75f ? PT.MossyRock : PT.Rock, x, z, h, 0.6f, 1.5f, 0.15f);
            });
            Jitter(40f, 2, ax0, ax1, az0, az1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.2f || StreamDist(x, z) < 3f) return;
                if (U(h, 2) > 0.12f + 0.4f * S(0.1f, 0.5f, MountainT(x, z)) || Occupied(x, z, 3f)) return;
                MarkOcc(x, z, 3f);
                Add(PT.Boulder, x, z, h, 0.8f, 1.4f, 0.12f);
            });

            // understorey: bushes, berry bushes
            Jitter(8f, 5, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.2f || StreamDist(x, z) < 1.5f) return;
                if (GetNormal(x, z).Y < 0.8f) return;
                float clump = _nTree.Fbm(x / 60f, z / 60f, 3);
                if (U(h, 2) > 0.25f * C01(0.6f + clump) + 0.08f * MeadowW(x, z) || Occupied(x, z, 0.8f)) return;
                Add(PT.Bush, x, z, h, 0.75f, 1.35f, 0.08f);
            });
            Jitter(18f, 6, px0, px1, pz0, pz1, (x, z, h) =>
            {
                if (!InPlay(x, z, 20f)) return;
                int li; if (LakeQ(x, z, out li) < 1.25f || StreamDist(x, z) < 2f) return;
                if (U(h, 2) > 0.22f + 0.2f * MeadowW(x, z) || Occupied(x, z, 1f)) return;
                MarkOcc(x, z, 1f);
                Add(PT.Berry, x, z, h, 0.85f, 1.15f, 0.05f);
            });

            // ferns, moss, mushrooms (detail)
            Jitter(2.3f, 15, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.1f || StreamDist(x, z) < 0.3f) return;
                if (GetNormal(x, z).Y < 0.78f) return;
                float dw = DeepW(x, z), mw = MeadowW(x, z);
                float sd = StreamDist(x, z);
                float dens = (0.22f + 0.33f * dw) * (1f - mw) + 0.35f * S(8f, 1f, sd);
                dens *= S(-0.6f, 0.1f, _nTree.Fbm(x / 60f, z / 60f, 3)) * 0.6f + 0.4f;
                if (U(h, 2) > dens) return;
                Add(PT.Fern, x, z, h, 0.8f, 1.5f, 0.03f);
            });
            Jitter(5.5f, 16, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.15f || StreamDist(x, z) < 0.5f) return;
                if (U(h, 2) > 0.28f * DeepW(x, z) + 0.06f) return;
                Add(PT.MossMound, x, z, h, 0.7f, 1.6f, 0.05f);
            });
            Jitter(6f, 10, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.2f) return;
                if (U(h, 2) > 0.1f + 0.15f * DeepW(x, z)) return;
                Add(PT.Mushrooms, x, z, h, 0.8f, 1.4f, 0.01f);
            });

            // meadows & clearings: grass, tall grass, flowers
            Jitter(1.6f, 7, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.08f || StreamDist(x, z) < 0.5f) return;
                if (GetNormal(x, z).Y < 0.8f) return;
                float mw = MeadowW(x, z);
                float clearing = C01(-_nTree.Fbm(x / 60f, z / 60f, 3) * 1.4f + 0.05f) * (1f - DeepW(x, z));
                float dens = mw * 0.55f + 0.35f * clearing;
                if (U(h, 2) > dens) return;
                Add(U(h, 6) < 0.55f ? PT.Grass : PT.TallGrass, x, z, h, 0.85f, 1.4f, 0.03f);
            });
            Jitter(5f, 9, px0, px1, pz0, pz1, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.1f || StreamDist(x, z) < 0.5f) return;
                float clearing = C01(-_nTree.Fbm(x / 60f, z / 60f, 3) * 1.4f) * (1f - DeepW(x, z));
                if (U(h, 2) > MeadowW(x, z) * 0.4f + 0.2f * clearing) return;
                Add(PT.Flowers, x, z, h, 0.8f, 1.2f, 0.02f);
            });

            // reeds: pond shores + stream banks
            for (int li = 0; li < _lakes.Count; li++)
            {
                var l = _lakes[li];
                int n = (int)(6.2831853f * l.R / 1.5f);
                for (int k = 0; k < n; k++)
                {
                    uint h = Hash(k, li, 555 + Seed);
                    float a = (k + U(h, 0) * 0.8f) / n * 6.2831853f;
                    if (_nG.Sample(a * 2.3f + li * 10f, 0.5f) < -0.35f) continue;
                    float rr = l.RadiusAt(a) * (0.9f + 0.22f * U(h, 1));
                    float x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr;
                    _inst.Add(new Inst { Type = (byte)PT.Reeds, Var = (byte)(Mix(h) % 2u), X = x, Z = z, Y = Math.Max(GetHeight(x, z), l.W - 0.6f) - 0.05f, Yaw = U(h, 4) * 6.283f, S = 0.8f + 0.5f * U(h, 5), Hash = h });
                }
            }
            Jitter(3.5f, 12, px0, px1, pz0, pz1, (x, z, h) =>
            {
                float sd = StreamDist(x, z);
                if (sd < -0.8f || sd > 1.8f || U(h, 2) > 0.45f) return;
                Add(PT.Reeds, x, z, h, 0.6f, 1.1f, 0.05f);
            });
        }

        protected override void PlanNests(Rng rng)
        {
            var sp = PlayerSpawn;
            _nestPlan.Add(new NestPlan { Inst = -1, Ground = new Vector3(sp.X + 2.4f, 0, sp.Z + 1.3f), Region = GetRegion(sp.X, sp.Z), Species = null });
            AddGroundNest(rng, Region.Forest, null, -HalfX + 80f, -150f, HalfZ - 80f);
            AddGroundNest(rng, Region.Forest, null, 100f, HalfX - 80f, HalfZ - 80f);
            AddGroundNest(rng, Region.DeepForest, null, -HalfX + 80f, HalfX - 80f, HalfZ - 80f);
            Pick(rng, Region.Forest, "blue_jay", 3, PT.Pine, PT.Oak);
            Pick(rng, Region.Forest, "robin", 3, PT.Oak, PT.Birch);
            Pick(rng, Region.Forest, "woodpecker", 2, PT.Dead, PT.Birch);
            Pick(rng, Region.DeepForest, "woodpecker", 1, PT.Dead, PT.GiantPine);
            Pick(rng, Region.DeepForest, "owl", 3, PT.GiantOak, PT.IvyTree);
            Pick(rng, Region.Forest, "magpie", 2, PT.Birch, PT.Oak);
            Pick(rng, Region.DeepForest, "crow", 2, PT.GiantPine, PT.Pine);
            Pick(rng, Region.DeepForest, "hawk", 1, PT.GiantPine, PT.GiantOak);
            var lake = _lakes[0];
            for (int k = 0; k < 2; k++)
            {
                float a = rng.Range(0f, 6.283f);
                float rr = lake.RadiusAt(a) * 1.3f;
                _nestPlan.Add(new NestPlan { Inst = -1, Ground = new Vector3(lake.Cx + (float)Math.Cos(a) * rr, 0, lake.Cz + (float)Math.Sin(a) * rr), Region = GetRegion(lake.Cx, lake.Cz), Species = "wild_goose" });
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
                else if ((t == PT.Oak || t == PT.IvyTree) && U(it.Hash, 20) < 0.12f)
                    AddRes(ResourceKind.Acorns, it.X + (float)Math.Cos(it.Yaw) * 2.4f, it.Z + (float)Math.Sin(it.Yaw) * 2.4f);
                else if (t == PT.GiantOak && U(it.Hash, 20) < 0.6f)
                    AddRes(ResourceKind.Acorns, it.X + (float)Math.Cos(it.Yaw) * 6f, it.Z + (float)Math.Sin(it.Yaw) * 6f);
            }
            Jitter(28f, 40, -HalfX + 15, HalfX - 15, -HalfZ + 15, HalfZ - 15, (x, z, h) =>
            {
                int li; if (LakeQ(x, z, out li) < 1.15f || StreamDist(x, z) < 1f) return;
                if (U(h, 2) < MeadowW(x, z) * 0.5f + 0.07f) AddRes(ResourceKind.Seeds, x, z);
                else if (U(h, 3) < 0.04f) AddRes(ResourceKind.Feathers, x, z);
            });
            for (int li = 0; li < _lakes.Count; li++)
            {
                var l = _lakes[li];
                int n = l.R > 35f ? 10 : 5;
                for (int k = 0; k < n; k++)
                {
                    float a = (k + rng.Range(0f, 0.6f)) / n * 6.2831853f;
                    float rr = l.RadiusAt(a);
                    float x = l.Cx + (float)Math.Cos(a) * rr, z = l.Cz + (float)Math.Sin(a) * rr;
                    ResourceSpawns.Add(new ResourceSpawn { Kind = ResourceKind.Water, Position = new Vector3(x, Math.Max(GetHeight(x, z), l.W), z), Region = GetRegion(x, z) });
                }
            }
            foreach (var st in _streams)
                for (int i = 20; i < st.C.Length - 20; i += 40)
                {
                    float t = st.T0 + i * st.Step;
                    float x = st.AlongX ? t : st.C[i], z = st.AlongX ? st.C[i] : t;
                    if (!InPlay(x, z, 15f)) continue;
                    ResourceSpawns.Add(new ResourceSpawn { Kind = ResourceKind.Water, Position = new Vector3(x, st.W[i], z), Region = GetRegion(x, z) });
                }
            var s = PlayerSpawn;
            AddRes(ResourceKind.Seeds, s.X + 3f, s.Z - 2f);
            AddRes(ResourceKind.Berries, s.X - 3f, s.Z + 2.5f);
            AddRes(ResourceKind.Acorns, s.X + 1f, s.Z + 4f);
        }

        // ---------------------------------------------------------------- graphics
        protected override Material CreateTerrainMaterial(EnvironmentModels env) { return ExtraLayers ? NatureTerrain.Create(_engineRef, 1, "kit:undergrowth", "kit:snow", "rock:mossy_rock", "kit:litter", "kit:moss_floor", "kit:meadow") : env.Mat.TerrainWith("moss", "snow", "rock", "leaf_litter"); }

        /// <summary>Distant ring: green/mossy lower slopes, rock above, snow only on the highest peaks.</summary>
        protected override Vector4 RingSplat(float x, float z, float h, Vector3 nn)
        {
            float snow = S(260f, 340f, h + 40f * _nG.Sample(x / 300f, z / 300f));
            float rock = Math.Min(1f - snow, S(0.8f, 0.55f, nn.Y) * 0.7f + S(150f, 260f, h) * 0.5f);
            return new Vector4(Math.Max(0, 1 - snow - rock), snow, rock, 0);
        }

        protected override Vector4 Splat(float x, float z, float h, Vector3 n)
        {
            float dw = DeepW(x, z), mw = MeadowW(x, z);
            float rock = S(0.84f, 0.66f, n.Y);
            rock = Math.Max(rock, S(0.3f, 0.9f, MountainT(x, z)) * S(0.0f, 0.4f, _nA.Sample(x / 35f, z / 35f) + 0.2f) * 0.7f);
            float snow = S(235f, 275f, h + 15f * _nG.Sample(x / 60f, z / 60f));
            float litter = (1f - mw) * (0.12f + 0.55f * S(-0.1f, 0.5f, _nB.Sample(x / 26f + 4f, z / 26f))) * (1f - dw * 0.5f);
            int li;
            float q = LakeQ(x, z, out li);
            if (li >= 0) litter = Math.Max(litter, S(1.25f, 1.0f, q));
            float sd = StreamDist(x, z);
            if (sd < 2.5f) litter = Math.Max(litter, S(2.5f, 0f, sd));
            snow *= 1f - rock * 0.5f;
            float ground = Math.Max(0f, 1f - snow - rock - litter);
            var w = new Vector4(ground, snow, rock, litter);
            float sum = w.X + w.Y + w.Z + w.W;
            return sum > 1e-4f ? w / sum : new Vector4(1, 0, 0, 0);
        }

        // ---------------------------------------------------------------- scanned nature
        BirdEngine.Core.Engine _engineRef;
        public override void LoadGraphics(BirdEngine.Core.Engine engine) { _engineRef = engine; ExtraLayers = NatureTerrain.Available(engine); base.LoadGraphics(engine); }

        /// <summary>Layers 4 / 5: deep moss of the ancient groves, meadow grass.</summary>
        protected override Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w)
        {
            float g = w.X, mw = MeadowW(x, z), moss = (1f - mw) * S(0.05f, 0.75f, DeepW(x, z) * 0.8f + 0.5f * _nB.Sample(x / 9f, z / 9f));
            w.X = g * (1f - mw - moss * (1f - mw));
            float under = w.X; // slot 0 is the undergrowth here
            SlopeGreen(x, z, h, n, ref w, ref under);
            float trail = TrailAt(x, z, 1.7f) * (1f - w.Y), keep = 1f - trail;
            w.X = under * keep; w.Y *= keep; w.Z *= keep; w.W = w.W * keep + trail;
            return new Vector2(g * moss * (1f - mw), g * mw) * keep;
        }

        protected override int KitVariant(Inst it, int count)
        {
            uint r = Mix(it.Hash ^ 0x5bd1e995u);
            if ((PT)it.Type != PT.Pine || count != 2) return (int)(r % (uint)count);
            float u = (r >> 8 & 0xFFFF) / 65535f; // 0 tall beeches that close the canopy, 1 spruce
            return u < 0.36f ? 1 : 0;
        }

        protected override void SetupKit(NatureKit kit, List<CoverLayer> cover)
        {
            SlopeTrees = new[] { "spruce_a" };
            var all = new List<string> { "giant_oak_a", "giant_beech_a", "giant_spruce_a", "spruce_a", "oak_a", "beech_forest_a", "birch_a", "dead_a", "berry_a", "giant_log_a", "log_a", "stump_a", "rock_moss_a", "rock_moss_c", "boulder_b", "reeds_a" };
            all.AddRange(TemperateCoverModels);
            kit.Preload(all);
            KitSets[(int)PT.GiantOak] = kit.Set("giant_oak_a", "giant_beech_a"); KitSets[(int)PT.GiantPine] = kit.Set("giant_spruce_a"); KitSets[(int)PT.IvyTree] = kit.Set("oak_a");
            KitSets[(int)PT.Pine] = kit.Set("beech_forest_a", "spruce_a"); KitSets[(int)PT.Oak] = kit.Set("oak_a", "beech_forest_a"); KitSets[(int)PT.Birch] = kit.Set("birch_a"); KitSets[(int)PT.Dead] = kit.Set("dead_a");
            KitSets[(int)PT.BigLog] = kit.Set("giant_log_a"); KitSets[(int)PT.MossyLog] = kit.Set("log_a"); KitSets[(int)PT.Stump] = kit.Set("stump_a");
            KitSets[(int)PT.MossyRock] = kit.Set("rock_moss_a", "rock_moss_c"); KitSets[(int)PT.Rock] = kit.Set("rock_moss_c"); KitSets[(int)PT.Boulder] = kit.Set("boulder_b");
            KitSets[(int)PT.Bush] = kit.Set("bush_a"); KitSets[(int)PT.Berry] = kit.Set("berry_a"); KitSets[(int)PT.Reeds] = kit.Set("reeds_a");
            foreach (var t in new[] { PT.Grass, PT.TallGrass, PT.Flowers, PT.Mushrooms, PT.Fern, PT.MossMound }) KitSets[(int)t] = new Prefab[0]; // replaced by the ground cover
            Func<float, float, float> open = (x, z) => { int li; if (LakeQ(x, z, out li) < 1.07f || StreamDist(x, z) < 0.5f || GetNormal(x, z).Y < 0.76f) return 0f; return 1f - GetSnowAmount(x, z); };
            TemperateCover(kit, cover, (x, z) => { float mw = MeadowW(x, z); return new Vector2(1f - mw, mw); }, (x, z) => C01(.62f + .3f * DeepW(x, z) + .45f * _nTree.Fbm(x / 60f, z / 60f, 3)), open, 1.7f, 1.6f);
        }
    }
}
