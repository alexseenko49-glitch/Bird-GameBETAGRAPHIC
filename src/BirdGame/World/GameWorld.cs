using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;

namespace BirdGame.World
{
    /// <summary>Biome of a point. Append-only (values are stored in saves / sent over the network).</summary>
    public enum Region { Forest, Winter, Plains, SnowyForest, SnowyPlains, DeepForest, Canyon, Coast, Volcanic, Lavender, Tropics, Autumn, Savanna }

    public enum ResourceKind { Berries, Water, Seeds, Acorns, IceCrystals, Feathers }

    /// <summary>A point where a collectible item can spawn (gameplay decides when/if it is present).</summary>
    public struct ResourceSpawn
    {
        public ResourceKind Kind;
        public Vector3 Position;
        public Region Region;
    }

    /// <summary>A spot where a bird can sit (tree branch, rock top, fence...).</summary>
    public struct Perch
    {
        public Vector3 Position;
        /// <summary>Facing direction yaw in radians.</summary>
        public float Yaw;
        /// <summary>True if high in a tree (owls, woodpeckers prefer these).</summary>
        public bool High;
    }

    public struct Nest
    {
        public Vector3 Position;
        public Region Region;
        /// <summary>NPC species that owns this nest (e.g. "robin"), or null.</summary>
        public string Species;
    }

    public struct Lake
    {
        public Vector3 Center;
        public float Radius;
        public float WaterHeight;
        public bool Frozen;
    }

    /// <summary>
    /// Top-down colour image of a map for the minimap widget. Rgba is Size*Size*4 bytes, row-major.
    /// Row 0 = MinZ, column 0 = MinX (pixel (col,row) covers world x = MinX + (col+0.5)/Size*(MaxX-MinX), z likewise).
    /// North is +Z (the HUD compass uses 0 deg = +Z), so draw row Size-1 at the TOP of the screen for a north-up map.
    /// The covered area is square and contains the whole playable rectangle (plus some surrounding mountains).
    /// </summary>
    public sealed class MinimapImage
    {
        public byte[] Rgba;
        public int Size;
        public float MinX, MinZ, MaxX, MaxZ;

        /// <summary>World (x,z) to normalized image coords (u along X, v along Z), 0..1.</summary>
        public Vector2 WorldToUV(float x, float z) { return new Vector2((x - MinX) / (MaxX - MinX), (z - MinZ) / (MaxZ - MinZ)); }
    }

    /// <summary>
    /// CONTRACT (owned by the 3D Model agent). A playable map. World units are metres, +Y up; the playable area is
    /// [-HalfSizeX, HalfSizeX] x [-HalfSizeZ, HalfSizeZ]. Generation is deterministic for a given seed.
    /// Implementations: ForestValley (forest_valley), SnowyFall (snowy_fall), EndlessForest (endless_forest). Create via MapCatalog.Create.
    /// </summary>
    public abstract class GameWorld : IDisposable
    {
        readonly float _hx, _hz;

        protected GameWorld(string mapId, int seed, float halfSizeX, float halfSizeZ)
        {
            MapId = mapId; Seed = seed; _hx = halfSizeX; _hz = halfSizeZ;
        }

        /// <summary>Map id (see MapCatalog), e.g. "forest_valley".</summary>
        public string MapId { get; private set; }
        public int Seed { get; private set; }
        /// <summary>Half extent of the playable rectangle along X (m).</summary>
        public float HalfSizeX { get { return _hx; } }
        /// <summary>Half extent of the playable rectangle along Z (m).</summary>
        public float HalfSizeZ { get { return _hz; } }

        public readonly List<ResourceSpawn> ResourceSpawns = new List<ResourceSpawn>();
        public readonly List<Perch> Perches = new List<Perch>();
        public readonly List<Nest> Nests = new List<Nest>();
        public readonly List<Lake> Lakes = new List<Lake>();

        /// <summary>Where a new player starts (on the ground, near a free nest).</summary>
        public Vector3 PlayerSpawn { get; protected set; }

        /// <summary>Altitude ceiling for flight (m above sea level).</summary>
        public virtual float FlightCeiling { get { return 220f; } }

        // ---- stats (debug HUD / logs)
        /// <summary>CPU generation time of the constructor (ms).</summary>
        public float GenerationMs { get; protected set; }
        public float LoadGraphicsMs { get; protected set; }
        /// <summary>Main-pass triangles / draw calls submitted by the last Render (excluding shadow passes).</summary>
        public int LastTriangles { get; protected set; }
        public int LastDraws { get; protected set; }
        public int LastPropInstances { get; protected set; }

        /// <summary>Builds GPU resources (meshes, textures). Call once on the GL thread before Render.</summary>
        public abstract void LoadGraphics(BirdEngine.Core.Engine engine);

        /// <summary>True on ground that burns (lava): birds take damage and NPCs avoid it. y = height of the glowing surface.</summary>
        public virtual bool GetHazard(float x, float z, out float y) { y = 0; return false; }

        /// <summary>True where the water is the sea: birds can swim in it but not drink it.</summary>
        public virtual bool IsSaltWater(float x, float z) { return false; }

        /// <summary>Air of this map (haze colour, fog, clouds); called every frame after the time of day was applied.</summary>
        public virtual void SetupAir(Lighting light) { }

        /// <summary>Draws terrain, vegetation, water. time drives wind/water animation.</summary>
        public abstract void Render(SceneRenderer renderer, Camera camera, float time);

        /// <summary>Terrain height at (x, z) in metres.</summary>
        public abstract float GetHeight(float x, float z);

        public virtual Vector3 GetNormal(float x, float z)
        {
            const float e = 2f;
            float hl = GetHeight(x - e, z), hr = GetHeight(x + e, z), hd = GetHeight(x, z - e), hu = GetHeight(x, z + e);
            return Vector3.Normalize(new Vector3(hl - hr, 2f * e, hd - hu));
        }

        public abstract Region GetRegion(float x, float z);

        /// <summary>0..1 snow coverage at a point (drives temperature and footstep sounds).</summary>
        public abstract float GetSnowAmount(float x, float z);

        /// <summary>True if (x, z) is over water. waterHeight = surface Y; frozen = ice you can stand on.</summary>
        public abstract bool GetWater(float x, float z, out float waterHeight, out bool frozen);

        /// <summary>Height a walking bird stands on: max(terrain, ice surface).</summary>
        public virtual float GetGroundHeight(float x, float z)
        {
            float wh; bool frozen;
            float h = GetHeight(x, z);
            if (GetWater(x, z, out wh, out frozen) && frozen) h = Math.Max(h, wh);
            return h;
        }

        /// <summary>Pushes a sphere (bird) out of solid objects (tree trunks, rocks) and keeps it inside the map. Returns true if a collision happened.</summary>
        public abstract bool ResolveCollision(ref Vector3 position, float radius);

        /// <summary>
        /// How far a sphere can move from `from` along the unit vector dir before it touches a solid object (same data as ResolveCollision, without
        /// thin trunks and without the ground); maxDist when the way is free. thick = the object is a rock or a huge trunk, not something one passes by.
        /// </summary>
        public virtual float SphereCast(Vector3 from, Vector3 dir, float maxDist, float radius, out bool thick) { thick = false; return maxDist; }

        /// <summary>Square top-down colour map (see MinimapImage). CPU only; safe to call before LoadGraphics. Typical size 256-512.</summary>
        public virtual MinimapImage BuildMinimap(int size)
        {
            size = Math.Max(16, Math.Min(2048, size));
            float half = Math.Max(HalfSizeX, HalfSizeZ) + 40f;
            var img = new MinimapImage { Size = size, Rgba = new byte[size * size * 4], MinX = -half, MaxX = half, MinZ = -half, MaxZ = half };
            float step = 2f * half / size;
            for (int row = 0; row < size; row++)
            {
                float z = -half + (row + 0.5f) * step;
                for (int col = 0; col < size; col++)
                {
                    float x = -half + (col + 0.5f) * step;
                    Vector3 c = MinimapColor(x, z, step);
                    int k = (row * size + col) * 4;
                    img.Rgba[k] = ToByte(c.X); img.Rgba[k + 1] = ToByte(c.Y); img.Rgba[k + 2] = ToByte(c.Z); img.Rgba[k + 3] = 255;
                }
            }
            DecorateMinimap(img);
            return img;
        }

        static byte ToByte(float v) { v = v < 0 ? 0 : v > 1 ? 1 : v; return (byte)(v * 255f + 0.5f); }

        /// <summary>Linear-ish sRGB colour (0..1) of the ground at (x,z) for the minimap; pixel = footprint size in metres.</summary>
        protected virtual Vector3 MinimapColor(float x, float z, float pixel)
        {
            float wh; bool frozen;
            Vector3 n = GetNormal(x, z);
            float shade = 0.78f + 0.5f * Vector3.Dot(n, Vector3.Normalize(new Vector3(-0.5f, 0.75f, 0.45f))) - 0.28f;
            // water (streams) is only drawn inside the play area: outside it the stream beds are not rendered either
            if (Math.Abs(x) <= HalfSizeX && Math.Abs(z) <= HalfSizeZ && GetWater(x, z, out wh, out frozen))
            {
                float depth = Math.Max(0f, Math.Min(1f, (wh - GetHeight(x, z)) / 3f));
                return frozen ? Vector3.Lerp(new Vector3(0.80f, 0.90f, 0.96f), new Vector3(0.62f, 0.80f, 0.92f), depth)
                              : Vector3.Lerp(new Vector3(0.36f, 0.62f, 0.72f), new Vector3(0.16f, 0.38f, 0.58f), depth);
            }
            Vector3 c;
            switch (GetRegion(x, z))
            {
                case Region.Forest: c = new Vector3(0.30f, 0.50f, 0.24f); break;
                case Region.DeepForest: c = new Vector3(0.20f, 0.38f, 0.18f); break;
                case Region.Plains: c = new Vector3(0.62f, 0.68f, 0.34f); break;
                default: c = new Vector3(0.85f, 0.88f, 0.92f); break;
            }
            float snow = GetSnowAmount(x, z);
            c = Vector3.Lerp(c, new Vector3(0.93f, 0.95f, 0.98f), snow);
            if (n.Y < 0.8f) c = Vector3.Lerp(c, new Vector3(0.52f, 0.50f, 0.48f) * (snow > 0.5f ? 1.5f : 1f), Math.Min(1f, (0.8f - n.Y) * 3f));
            if (Math.Abs(x) > HalfSizeX || Math.Abs(z) > HalfSizeZ) c *= 0.7f;
            return c * shade;
        }

        /// <summary>Hook to draw trees / paths / borders over the base minimap.</summary>
        protected virtual void DecorateMinimap(MinimapImage img) { }

        public abstract void Dispose();
    }
}
