using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.World;

namespace BirdGame.Gameplay
{
    public sealed class ResourcePoint
    {
        public ResourceSpawn Spawn;
        public bool Active = true;
        public float RespawnTimer;
        /// <summary>Random phase for bob/spin animation.</summary>
        public float Phase;
    }

    /// <summary>Collectible items at ForestValley.ResourceSpawns with respawn timers. Pure logic.</summary>
    public sealed class ResourceField
    {
        public readonly List<ResourcePoint> Points = new List<ResourcePoint>();
        public const float PickupRadius = 1.6f;

        public ResourceField(IEnumerable<ResourceSpawn> spawns)
        {
            int i = 0;
            foreach (var s in spawns) Points.Add(new ResourcePoint { Spawn = s, Phase = (i++ * 0.618f) % 1f * 6.283f });
        }

        public void Update(float dt)
        {
            foreach (var p in Points)
            {
                if (p.Active) continue;
                p.RespawnTimer -= dt;
                if (p.RespawnTimer <= 0) p.Active = true;
            }
        }

        /// <summary>Nearest active item within radius (horizontal + vertical), or -1.</summary>
        public int FindNearest(Vector3 pos, float radius)
        {
            int best = -1; float bd = radius * radius;
            for (int i = 0; i < Points.Count; i++)
            {
                var p = Points[i];
                if (!p.Active) continue;
                float d = Vector3.DistanceSquared(p.Spawn.Position, pos);
                if (d < bd) { bd = d; best = i; }
            }
            return best;
        }

        public void Take(int index)
        {
            var p = Points[index];
            p.Active = false;
            p.RespawnTimer = ItemDef.Get(p.Spawn.Kind).Respawn;
        }

        /// <summary>Saves which points are depleted (index -> seconds left).</summary>
        public Dictionary<string, float> CaptureTimers()
        {
            var d = new Dictionary<string, float>();
            for (int i = 0; i < Points.Count; i++) if (!Points[i].Active) d["r" + i] = Points[i].RespawnTimer;
            return d;
        }
    }
}
