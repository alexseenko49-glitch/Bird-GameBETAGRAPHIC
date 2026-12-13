using System;
using System.Collections.Generic;

namespace BirdGame.World
{
    /// <summary>Static description of a map for menus (names are localization keys from Localization.World.cs).</summary>
    public sealed class MapInfo
    {
        public string Id;
        /// <summary>Localization keys: name, one-line description.</summary>
        public string NameKey, DescKey;
        /// <summary>Asset path of the preview image (rendered by the Lead), e.g. "textures/ui/maps/forest_valley.jpg".</summary>
        public string PreviewTexture;
        public int DefaultSeed = 1337;
        /// <summary>Localization keys of biome tags shown on the map card (e.g. "map.tag.forest").</summary>
        public string[] TagKeys;
        /// <summary>Regions that occur on this map.</summary>
        public Region[] Regions;
        /// <summary>NPC species that fit this map (suggestion for the NPC spawner; nests reference these ids).</summary>
        public string[] NpcSpecies;
        /// <summary>Playable half extents (m).</summary>
        public float HalfSizeX, HalfSizeZ;
        /// <summary>Music id prefix suggestion, e.g. "music/snowy_fall_" (+1, +2).</summary>
        public string MusicPrefix;
    }

    /// <summary>All playable maps. Create worlds with MapCatalog.Create(id, seed).</summary>
    public static class MapCatalog
    {
        public const string DefaultMapId = ForestValley.Id;

        public static readonly MapInfo[] All =
        {
            new MapInfo
            {
                Id = ForestValley.Id, NameKey = "map.forest_valley", DescKey = "map.forest_valley.desc",
                PreviewTexture = "textures/ui/maps/forest_valley.jpg", DefaultSeed = 1337,
                TagKeys = new[] { "map.tag.forest", "map.tag.winter", "map.tag.plains", "map.tag.lakes" },
                Regions = new[] { Region.Forest, Region.Winter, Region.Plains },
                NpcSpecies = new[] { "blue_jay", "woodpecker", "owl", "robin", "wild_goose", "magpie", "hawk", "crow" },
                HalfSizeX = ForestValley.HalfSizeX, HalfSizeZ = ForestValley.HalfSizeZ, MusicPrefix = "music/forest_valley_",
            },
            new MapInfo
            {
                Id = SnowyFall.Id, NameKey = "map.snowy_fall", DescKey = "map.snowy_fall.desc",
                PreviewTexture = "textures/ui/maps/snowy_fall.jpg", DefaultSeed = 2024,
                TagKeys = new[] { "map.tag.snowy_forest", "map.tag.snowy_plains", "map.tag.frozen_lakes" },
                Regions = new[] { Region.SnowyForest, Region.SnowyPlains },
                NpcSpecies = new[] { "snow_bunting", "owl", "magpie", "crow", "hawk", "woodpecker" },
                HalfSizeX = SnowyFall.HalfX, HalfSizeZ = SnowyFall.HalfZ, MusicPrefix = "music/snowy_fall_",
            },
            new MapInfo
            {
                Id = EndlessForest.Id, NameKey = "map.endless_forest", DescKey = "map.endless_forest.desc",
                PreviewTexture = "textures/ui/maps/endless_forest.jpg", DefaultSeed = 4242,
                TagKeys = new[] { "map.tag.deep_forest", "map.tag.ancient_trees", "map.tag.streams" },
                Regions = new[] { Region.Forest, Region.DeepForest, Region.Plains },
                NpcSpecies = new[] { "blue_jay", "woodpecker", "owl", "robin", "magpie", "crow", "hawk", "wild_goose" },
                HalfSizeX = EndlessForest.HalfX, HalfSizeZ = EndlessForest.HalfZ, MusicPrefix = "music/endless_forest_",
            },
        };

        /// <summary>Map info by id (null if unknown).</summary>
        public static MapInfo Get(string id)
        {
            foreach (var m in All) if (m.Id == id) return m;
            return null;
        }

        public static bool Exists(string id) { return Get(id) != null; }

        /// <summary>Creates (generates, CPU only) a world. Unknown ids fall back to Forest Valley. seed &lt; 0 = the map's default seed.
        /// Call LoadGraphics(engine) afterwards on the GL thread.</summary>
        public static GameWorld Create(string mapId, int seed = -1)
        {
            var info = Get(mapId) ?? All[0];
            if (seed < 0) seed = info.DefaultSeed;
            switch (info.Id)
            {
                case SnowyFall.Id: return new SnowyFall(seed);
                case EndlessForest.Id: return new EndlessForest(seed);
                default: return new ForestValley(seed);
            }
        }
    }
}
