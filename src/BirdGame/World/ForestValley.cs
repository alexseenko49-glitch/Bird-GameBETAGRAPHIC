using System;
using System.Collections.Generic;
using System.Numerics;
using BirdEngine.Graphics;

namespace BirdGame.World
{
    public enum Region { Forest, Winter, Plains }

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
    /// CONTRACT (owned by the 3D Model agent). The FOREST VALLEY map: terrain, vegetation, lakes, nests,
    /// perches, resource spawns and collision. Layout along X: LEFT (X &lt; -Size/6) forest, CENTER winter, RIGHT plains.
    /// World units are metres, +Y up. The map is a rectangle [-HalfSizeX, HalfSizeX] x [-HalfSizeZ, HalfSizeZ].
    /// Generation is deterministic for a given seed.
    /// TEMPORARY STUB: flat ground and a few placeholder points until the Model agent implements the real map.
    /// </summary>
    public sealed class ForestValley : IDisposable
    {
        public const float HalfSizeX = 600f;
        public const float HalfSizeZ = 400f;
        public int Seed { get; private set; }

        public readonly List<ResourceSpawn> ResourceSpawns = new List<ResourceSpawn>();
        public readonly List<Perch> Perches = new List<Perch>();
        public readonly List<Nest> Nests = new List<Nest>();
        public readonly List<Lake> Lakes = new List<Lake>();

        /// <summary>Where a new player starts (on the ground in the forest, near a nest).</summary>
        public Vector3 PlayerSpawn { get; private set; }

        /// <summary>Altitude ceiling for flight (m above sea level).</summary>
        public float FlightCeiling { get { return 220f; } }

        public ForestValley(int seed = 1337)
        {
            Seed = seed;
            PlayerSpawn = new Vector3(-400, 0, 0);
            Nests.Add(new Nest { Position = new Vector3(-395, 0, 5), Region = Region.Forest, Species = null });
            Lakes.Add(new Lake { Center = new Vector3(-350, 0, 60), Radius = 25, WaterHeight = -0.3f, Frozen = false });
            Lakes.Add(new Lake { Center = new Vector3(0, 0, 0), Radius = 45, WaterHeight = -0.3f, Frozen = true });
            for (int i = 0; i < 20; i++)
                ResourceSpawns.Add(new ResourceSpawn { Kind = (ResourceKind)(i % 6), Position = new Vector3(-420 + i * 4, 0, 10), Region = Region.Forest });
            for (int i = 0; i < 10; i++) Perches.Add(new Perch { Position = new Vector3(-380 + i * 6, 4, -10), Yaw = 0, High = i % 2 == 0 });
        }

        /// <summary>Builds GPU resources (meshes, textures). Call once on the GL thread before Render.</summary>
        public void LoadGraphics(BirdEngine.Core.Engine engine) { }

        /// <summary>Terrain height at (x, z) in metres.</summary>
        public float GetHeight(float x, float z) { return 0f; }

        public Vector3 GetNormal(float x, float z) { return Vector3.UnitY; }

        public Region GetRegion(float x, float z) { return x < -HalfSizeX / 3f ? Region.Forest : x > HalfSizeX / 3f ? Region.Plains : Region.Winter; }

        /// <summary>0..1 snow coverage at a point (drives temperature and footstep sounds).</summary>
        public float GetSnowAmount(float x, float z) { return GetRegion(x, z) == Region.Winter ? 1f : 0f; }

        /// <summary>True if (x, z) is over a lake. waterHeight = surface Y; frozen = ice you can stand on.</summary>
        public bool GetWater(float x, float z, out float waterHeight, out bool frozen)
        {
            foreach (var l in Lakes)
            {
                float dx = x - l.Center.X, dz = z - l.Center.Z;
                if (dx * dx + dz * dz < l.Radius * l.Radius) { waterHeight = l.WaterHeight; frozen = l.Frozen; return true; }
            }
            waterHeight = 0; frozen = false; return false;
        }

        /// <summary>Height a walking bird stands on: max(terrain, ice surface).</summary>
        public float GetGroundHeight(float x, float z)
        {
            float wh; bool frozen;
            float h = GetHeight(x, z);
            if (GetWater(x, z, out wh, out frozen) && frozen) h = Math.Max(h, wh);
            return h;
        }

        /// <summary>Pushes a sphere (bird) out of solid objects (tree trunks, rocks) and keeps it inside the map. Returns true if a collision happened.</summary>
        public bool ResolveCollision(ref Vector3 position, float radius)
        {
            bool hit = false;
            if (position.X < -HalfSizeX + 5) { position.X = -HalfSizeX + 5; hit = true; }
            if (position.X > HalfSizeX - 5) { position.X = HalfSizeX - 5; hit = true; }
            if (position.Z < -HalfSizeZ + 5) { position.Z = -HalfSizeZ + 5; hit = true; }
            if (position.Z > HalfSizeZ - 5) { position.Z = HalfSizeZ - 5; hit = true; }
            return hit;
        }

        /// <summary>Draws terrain, vegetation, water. time drives wind/water animation.</summary>
        public void Render(SceneRenderer renderer, Camera camera, float time) { }

        public void Dispose() { }
    }
}
