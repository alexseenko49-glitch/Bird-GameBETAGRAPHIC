using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;
using BirdEngine.MathUtil;
using BirdGame.Content.Environment;

namespace BirdGame.World
{
    /// <summary>
    /// RUBY AUTUMN: a long still lake between maple and birch slopes that climb to granite crags; an island, two bays, a brook, meadows on the west shore
    /// and a wooden pier. Mist lies on the water.
    /// </summary>
    public sealed class RubyAutumn : SceneryWorld
    {
        public const string Id = "ruby_autumn"; public const float HalfX = 600f, HalfZ = 440f; const float Lake0 = 20f;

        public RubyAutumn(int seed = 9110) : base(Id, seed, HalfX, HalfZ, 200f)
        {
            Home = new Vector2(-365, 60); MainRegion = Region.Autumn; PondScatter = new Vector3(0.012f, 0.028f, 0.022f); PondAbsorb = 1.4f; Generate(); AddPier();
        }

        static float Sin(float a) { return (float)Math.Sin(a); }
        /// <summary>Metres from the lake shore, negative on the water: an elongated bent basin with bays.</summary>
        float ShoreD(float x, float z)
        {
            float bx = x - 40f, cz = 18f + 34f * Sin(bx / 150f), e = Math.Abs(bx) / 285f; float half = 112f * (float)Math.Sqrt(Math.Max(0f, 1f - e * e)) * (0.86f + 0.16f * Sin(bx / 52f + 1f));
            float d = e < 1f ? Math.Abs(z - cz) - half : (float)Math.Sqrt((Math.Abs(bx) - 285f) * (Math.Abs(bx) - 285f) + (z - cz) * (z - cz)); d += 11f * _nWarp.Fbm(x / 46f, z / 46f, 3);
            return d;
        }
        float IslandD(float x, float z) { return Shapes.Dist(x, z, 118f, 34f) + 6f * _nWarp.Fbm(x / 21f, z / 21f, 2); }

        protected override float BaseHeight(float x, float z)
        {
            float d = ShoreD(x, z), rough = _nB.Fbm(x / 26f, z / 26f, 3);
            if (d < 0) { float bed = Lake0 - Math.Min(9f, 0.5f + 0.16f * -d) + 0.3f * rough, i = IslandD(x, z); return Math.Max(bed, Lake0 + 6.5f - i * 0.21f + 0.8f * rough); }
            // terraced hill sides: gentle shore, wooded slope, crags near the top
            float hills = 0.5f + 0.5f * _nA.Fbm(x / 230f + 3f, z / 230f, 3), west = S(-250f, -330f, x), rise = S(6f, 330f, d);
            float h = Lake0 + 0.35f + 0.06f * Math.Min(d, 26f) + rise * (34f + 74f * hills) * (1f - 0.78f * west * S(210f, 120f, Math.Abs(z - 60f))) + 7f * _nA.Fbm(x / 82f, z / 82f, 3) * S(10f, 90f, d) + 1.3f * rough * S(4f, 30f, d);
            float crag = S(0.10f, 0.42f, _nC.Fbm(x / 88f + 9f, z / 88f, 3)) * S(Lake0 + 44f, Lake0 + 66f, h); h += 15f * Shapes.Terrace(crag, 2, 0.3f, 0.2f);
            float o = Math.Max(Math.Abs(x) - HalfX + 60f, Math.Abs(z) - HalfZ + 60f); if (o > 0) h += (float)Math.Pow(Math.Min(1.4f, o / 260f), 1.5f) * (70f + 80f * _nC.Ridged(x / 210f, z / 210f, 4));
            return h;
        }

        protected override void PlaceLakes(Rng rng)
        {
            _padY = BaseHeight(Home.X, Home.Y);
            AddStream(false, ZEnd(), HalfZ + 180f, z => 205f + 34f * Sin(z / 58f + 1f) + 12f * Sin(z / 23f), 3.0f, 1.0f, false);
        }
        float ZEnd() { for (float z = 60f; z < 300f; z += 4f) if (ShoreD(205f + 34f * Sin(z / 58f + 1f) + 12f * Sin(z / 23f), z) > 4f) return z; return 140f; }
        float _padY;
        protected override float ExtraCarve(float x, float z, float h) { h = Pad(h, _padY, x, z, Home, 86f, 40f, 0.3f); return base.ExtraCarve(x, z, h); }

        public override bool GetWater(float x, float z, out float waterHeight, out bool frozen)
        {
            if (base.GetWater(x, z, out waterHeight, out frozen)) return true;
            if (GetHeight(x, z) < Lake0 && ShoreD(x, z) < 6f) { waterHeight = Lake0; return true; }
            return false;
        }
        bool OnLake(float x, float z) { return GetHeight(x, z) < Lake0 + 0.35f && ShoreD(x, z) < 6f; }
        protected override bool Calm(float x, float z) { return !OnLake(x, z); }

        void AddPier()
        {
            // from the meadow shore into the lake
            float z = 64f, x = -230f; while (x > -330f && GetHeight(x, z) < Lake0 + 0.6f) x -= 1f; float x0 = x - 3f; const float len = 34f; _pier = new Vector3(x0, Lake0 + 0.95f, z);
            Vector4 wood = new Vector4(0.62f, 0.57f, 0.50f, 1), dark = new Vector4(0.40f, 0.36f, 0.31f, 1);
            Landmarks.Add(new Landmark { Look = "bark/pine", Rough = 0.9f, Build = () =>
            {
                var m = new MeshData();
                for (float s = 0; s < len; s += 0.24f) { float j = Shapes.H((int)(s * 100), 3); Shapes.Box(m, new Vector3(x0 + s, _pier.Y + 0.02f * j, z + 0.05f * (j - 0.5f)), new Vector3(0.108f, 0.035f, 1.05f), 0.02f * (j - 0.5f), 0.5f, wood * (0.8f + 0.3f * j)); }
                for (float s = 1; s < len; s += 3.3f) foreach (var side in new[] { -0.95f, 0.95f }) Shapes.Box(m, new Vector3(x0 + s, Lake0 - 1.2f, z + side), new Vector3(0.10f, 2.35f + (s > len - 4 ? 0.5f : 0), 0.10f), 0.2f, 0.5f, dark);
                foreach (var side in new[] { -0.7f, 0.7f }) Shapes.Box(m, new Vector3(x0 + len / 2, _pier.Y - 0.16f, z + side), new Vector3(len / 2, 0.10f, 0.07f), 0, 0.5f, dark);
                // end platform and an upturned rowing boat on the shore
                for (float s = 0; s < 4.4f; s += 0.24f) { float j = Shapes.H((int)(s * 100), 5); Shapes.Box(m, new Vector3(x0 + len + s, _pier.Y, z), new Vector3(0.108f, 0.035f, 2.6f), 0.01f * (j - 0.5f), 0.5f, wood * (0.8f + 0.3f * j)); }
                return m;
            } });
            for (float s = 2; s < len + 4; s += 3.3f) ExtraPerches.Add(new Perch { Position = new Vector3(x0 + s, _pier.Y + 0.04f, z + 0.9f), Yaw = 1.57f });
        }
        Vector3 _pier;
        /// <summary>Birds can walk on the pier.</summary>
        public override float GetGroundHeight(float x, float z)
        {
            float h = base.GetGroundHeight(x, z); if (_pier.Y > 0 && x > _pier.X && x < _pier.X + 38.5f && Math.Abs(z - _pier.Z) < (x > _pier.X + 34f ? 2.6f : 1.05f)) h = Math.Max(h, _pier.Y + 0.04f); return h;
        }

        public override Region GetRegion(float x, float z) { return Region.Autumn; }
        protected override string[] Layers { get { return new[] { "autumn_leaves", "kit:undergrowth", "rock:granite_cliff", "kit:canopy_autumn", "dry_grass", "gravel" }; } }
        protected override void TuneTerrain(Material m) { m.LayerUVScale[3] = 0.20f; m.LayerUVScale[4] = 0.24f; m.LayerUVScale[2] = 0.12f; }
        protected override Vector4 Splat(float x, float z, float h, Vector3 n) { return new Vector4(1, 0, 0, 0); }

        /// <summary>Share of closed wood: broken by glades, none on the west meadow.</summary>
        float Wood(float x, float z) { return C01(0.62f + 0.8f * _nTree.Fbm(x / 75f, z / 75f, 3)) * S(92f, 125f, Shapes.Dist(x, z, Home.X, Home.Y)) * (1f - 0.65f * S(-255f, -320f, x) * S(190f, 110f, Math.Abs(z - 60f))); }

        protected override Vector2 SplatExtra(float x, float z, float h, Vector3 n, ref Vector4 w)
        {
            float patch = _nB.Fbm(x / 14f, z / 14f, 2), outer = S(0f, 120f, Math.Max(Math.Abs(x) - HalfX, Math.Abs(z) - HalfZ)), rock = S(0.80f, 0.62f, n.Y + 0.05f * patch) * (1f - 0.35f * outer), wood = Wood(x, z), shore = Math.Max(S(0.55f, 0.1f, h - Lake0) * S(10f, 5f, ShoreD(x, z)), S(1.5f, 0f, StreamDist(x, z)));
            float leaves = C01(wood * (1.05f + 0.6f * patch) + 0.12f + 0.25f * patch), moss = S(0.0f, 0.5f, _nG.Fbm(x / 30f, z / 30f, 2) + 0.3f * patch) * 0.6f, dry = 0.6f * (1 - wood) * S(-0.3f, 0.4f, _nG.Fbm(x / 60f + 4f, z / 60f, 2));
            float far = Beyond(x, z) * S(-0.35f, -0.1f, _nTree.Fbm(x / 160f, z / 160f, 2)) * (1 - rock), rest = 1 - rock - far; float g = rest * shore; rest -= g; float d = rest * dry * (1 - leaves); rest -= d; float a = rest * leaves; rest -= a; float tr = TrailAt(x, z, 1.7f) * (1 - rock - far); w = new Vector4(a, rest, rock, far) * (1 - tr); return new Vector2(d * (1 - tr) + 0.45f * tr, g * (1 - tr) + 0.55f * tr);
        }

        protected override void Populate()
        {
            Scatter(PT.Pine, 8f, 12, 2.4f, 0.8f, 1.2f, 0.12f, 0.70f, (x, z) => Wood(x, z) * (0.05f + 0.6f * S(75f, 125f, GetHeight(x, z)) + 0.30f * S(0.05f, 0.4f, _nA.Sample(x / 62f + 9f, z / 62f))), 14f);
            Scatter(PT.Oak, 6.6f, 1, 2.2f, 0.75f, 1.25f, 0.12f, 0.76f, (x, z) => { float hh = GetHeight(x, z); return Wood(x, z) * (1f - S(110f, 150f, hh)) * (0.70f - 0.45f * S(0.0f, 0.35f, _nG.Sample(x / 85f, z / 85f))); }, 14f);    // maples
            Scatter(PT.Birch, 6.6f, 11, 2.2f, 0.8f, 1.2f, 0.10f, 0.76f, (x, z) => Wood(x, z) * 0.62f * S(-0.1f, 0.4f, _nG.Sample(x / 85f, z / 85f)) + 0.03f * S(0.1f, 0.5f, 1 - Wood(x, z)), 14f);
            Scatter(PT.Dead, 48f, 13, 2.5f, 0.7f, 1.1f, 0.1f, 0.8f, (x, z) => 0.3f * Wood(x, z));
            Scatter(PT.SnowRock, 22f, 21, 7f, 0.5f, 1.3f, 1.6f, 0.04f, (x, z) => 0.85f * CliffFoot(x, z), 40f); Scatter(PT.Boulder, 34f, 2, 3.5f, 0.7f, 1.4f, 0.2f, 0.5f, (x, z) => 0.10f + 0.5f * S(0.88f, 0.7f, GetNormal(x, z).Y));
            Scatter(PT.MossyRock, 12f, 3, 1.2f, 0.6f, 1.5f, 0.15f, 0.55f, (x, z) => 0.08f + 0.25f * S(8f, 1f, ShoreD(x, z)) + 0.2f * S(5f, 0f, StreamDist(x, z)));
            Scatter(PT.Log, 26f, 4, 2.5f, 0.8f, 1.2f, 0.08f, 0.85f, (x, z) => 0.28f * Wood(x, z)); Scatter(PT.Stump, 30f, 14, 1.5f, 0.8f, 1.2f, 0.05f, 0.85f, (x, z) => 0.25f * Wood(x, z));
            Scatter(PT.Bush, 9f, 5, 0f, 0.6f, 1.15f, 0.06f, 0.8f, (x, z) => 0.22f * Wood(x, z)); Scatter(PT.Berry, 19f, 6, 1f, 0.8f, 1.1f, 0.05f, 0.85f, (x, z) => 0.26f);
            for (int k = 0; k < 900; k++) { uint h = Hash(k, 9, 555 + Seed); float x = 40f + (U(h, 0) - 0.5f) * 620f, z = 18f + (U(h, 1) - 0.5f) * 320f, d = ShoreD(x, z), y = GetHeight(x, z) - Lake0; if (d > 6f || y > 0.2f || y < -0.9f || _nG.Sample(x / 34f, z / 34f) < 0.05f) continue; Add(PT.Reeds, x, z, h, 0.8f, 1.3f, 0.05f); }
        }

        protected override void BuildResources(Rng rng)
        {
            base.BuildResources(rng);
            for (int k = 0; k < 40; k++) { float a = k * 0.157f; for (float r = 330f; r > 20f; r -= 3f) { float x = 40f + (float)Math.Cos(a) * r, z = 18f + (float)Math.Sin(a) * r * 0.6f; if (GetHeight(x, z) < Lake0 && ShoreD(x, z) < 6f) { if (k % 2 == 0) ResourceSpawns.Add(new ResourceSpawn { Kind = ResourceKind.Water, Position = new Vector3(x, Lake0, z), Region = Region.Autumn }); break; } } }
        }

        static readonly Vector4 Russet = new Vector4(2.1f, 0.78f, 0.50f, 1);
        protected override void SetupKit(NatureKit kit, List<CoverLayer> cover)
        {
            var maple = Any(kit, new[] { "maple_autumn_a", "maple_autumn_b", "maple_autumn_c" }); var red = Tinted(maple, new Vector4(0.80f, 0.36f, 0.40f, 1)); var all = new List<Prefab>(maple); all.RemoveAt(2); all.Add(red[2]); all.Add(red[1]); all.Add(Tinted(maple, new Vector4(0.98f, 0.62f, 0.55f, 1))[0]); all.Add(Tinted(maple, new Vector4(1.05f, 1.45f, 0.9f, 1))[0]); KitSets[(int)PT.Oak] = all.ToArray(); SlopeSet = new[] { maple[0], red[1], kit.Get("birch_autumn_a"), kit.Get("spruce_a") }; TreeLine = 190f; KitSets[(int)PT.Birch] = Any(kit, new[] { "birch_autumn_a", "birch_autumn_b", "birch_autumn_c" }, new[] { "birch_a", "birch_b" });
            KitSets[(int)PT.SnowRock] = Any(kit, new[] { "granite_cliff_a", "granite_cliff_b" }); KitSets[(int)PT.Pine] = Any(kit, new[] { "spruce_a", "spruce_b" }); KitSets[(int)PT.Dead] = Any(kit, new[] { "dead_a" }); KitSets[(int)PT.Boulder] = Any(kit, new[] { "boulder_a", "boulder_b" }); KitSets[(int)PT.MossyRock] = Any(kit, new[] { "rock_moss_a", "rock_moss_c" });
            KitSets[(int)PT.Log] = Any(kit, new[] { "log_a" }); KitSets[(int)PT.Stump] = Any(kit, new[] { "stump_a" }); KitSets[(int)PT.Bush] = Tinted(kit.Set("bush_a"), Russet); KitSets[(int)PT.Berry] = Any(kit, new[] { "berry_a" }); KitSets[(int)PT.Reeds] = Any(kit, new[] { "reeds_a" });
            Func<float, float, float> open = (x, z) => OnLake(x, z) || StreamDist(x, z) < 0.3f || GetNormal(x, z).Y < 0.76f ? 0f : 1f - TrailAt(x, z, 1.0f); Func<float, float, float, float> patch = (x, z, s) => _nB.Sample(x / s + s, z / s);
            // grass in the glades, russet thickets along the edge of the wood, leaves drifted against the trunks
            Turf(kit, cover, false, new Vector4(1.25f, 1.0f, 0.75f, 1), 1f, .72f, (x, z) => open(x, z) * C01(1.15f - 1.0f * Wood(x, z) + .6f * patch(x, z, 6f)));
            Turf(kit, cover, true, Vector4.One, 1f, 1.1f, (x, z) => open(x, z) * C01(.55f - .4f * Wood(x, z) + .8f * patch(x, z, 11f)));
            Thicket(kit, cover, "bush_a", "bramble_a", "sapling_a", Russet, 1f, open, Wood);
            cover.Add(new CoverLayer { Prefabs = kit.Set("leaf_drift_a"), Spacing = 1.2f, Distance = 26f, ScaleMin = .7f, ScaleMax = 1.5f, KeepClear = false, Density = (x, z) => open(x, z) * C01(.85f * Foot(x, z, 1.5f) + .5f * S(.2f, .6f, patch(x, z, 5.5f)) * Wood(x, z)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "litter_autumn_a", "litter_autumn_b" }, new[] { "litter_a" }), Spacing = 0.95f, Distance = 24f, KeepClear = false, Density = (x, z) => open(x, z) * (0.15f + 0.85f * S(.15f, .6f, Wood(x, z))) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_golden_short_a" }), Spacing = 1.0f, Distance = 48f, Density = (x, z) => open(x, z) * C01(1.0f - 1.0f * Wood(x, z) + .4f * patch(x, z, 7f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_golden_tall_a" }), Spacing = 1.5f, Distance = 60f, Density = (x, z) => open(x, z) * C01(.6f - 1.1f * Wood(x, z) + .8f * patch(x, z, 12f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "grass_green_short_a" }), Spacing = 1.3f, Distance = 40f, Density = (x, z) => open(x, z) * C01(.45f - .4f * Wood(x, z) + .5f * patch(x, z, 9f)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "fern_a", "fern_b" }), Spacing = 1.9f, Distance = 48f, ScaleMin = .6f, ScaleMax = 1.2f, Align = .4f, Density = (x, z) => open(x, z) * .7f * S(.0f, .4f, patch(x, z, 14f)) * S(.2f, .6f, Wood(x, z)) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "branch_a" }), Spacing = 2.8f, Distance = 32f, KeepClear = false, Density = (x, z) => open(x, z) * .4f * Wood(x, z) });
            cover.Add(new CoverLayer { Prefabs = Any(kit, new[] { "stone_a" }), Spacing = 2.0f, Distance = 38f, KeepClear = false, Thin = false, ScaleMin = .35f, ScaleMax = 1.3f, Density = (x, z) => { float d = ShoreD(x, z); return d < -8f ? 0f : .08f + .55f * S(9f, 3f, d); } });
        }

        Mesh _lakeMesh; Material _lakeMat;
        public override void LoadGraphics(BirdEngine.Core.Engine engine)
        {
            if (_lakeMesh != null) return; base.LoadGraphics(engine);
            var m = new MeshData(); const int nx = 74, nz = 38; const float st = 9f; var id = new int[(nx + 1) * (nz + 1)];
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++) { float x = 40f + (i - nx / 2) * st, z = 18f + (j - nz / 2) * st; id[j * (nx + 1) + i] = m.AddVertex(new Vector3(x, Lake0, z), Vector3.UnitY, new Vector2(x, z) * 0.05f, Vector4.One); }
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
            {
                bool any = false; for (int k = 0; k < 16 && !any; k++) { float x = 40f + (i - nx / 2 + (k % 4) / 3f) * st, z = 18f + (j - nz / 2 + (k / 4) / 3f) * st; any = GetHeight(x, z) < Lake0 && ShoreD(x, z) < 6f; }
                if (!any) continue; int a = id[j * (nx + 1) + i], b = a + nx + 1; m.AddTriangle(a, b, b + 1); m.AddTriangle(a, b + 1, a + 1);
            }
            _lakeMesh = new Mesh(engine.GL, m); _lakeMat = LakeWater.Clone(); _lakeMat.WaterScatter = new Vector3(0.010f, 0.030f, 0.030f); _lakeMat.WaterAbsorb = 1.3f;
        }
        public override void Render(SceneRenderer r, Camera camera, float time) { base.Render(r, camera, time); if (_lakeMesh != null && r != null && camera != null) r.Draw(_lakeMesh, _lakeMat, Matrix4x4.Identity); }
        public override void Dispose() { if (_lakeMesh != null) { _lakeMesh.Dispose(); _lakeMesh = null; } base.Dispose(); }

        public override void SetupAir(Lighting l) { l.HazeTint = new Vector3(1.03f, 0.97f, 0.90f); l.FogBaseHeight = Lake0; l.FogHeightDensity = 0.006f; l.FogHeightFalloff = 0.16f; l.FogDensity *= 0.6f; l.CloudCoverage = 0.42f; }
    }
}
