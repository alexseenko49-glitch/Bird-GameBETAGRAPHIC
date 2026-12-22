using System;
using System.Collections.Generic;
using System.Numerics;
using BirdGame.World;

namespace BirdGame.Gameplay
{
    /// <summary>Survival, sound and colour of one biome. Every <see cref="Region"/> value must have an entry (unit-tested).</summary>
    public sealed class RegionRules
    {
        /// <summary>Added to the ambient warmth target by day / deep at night (deserts swing a lot).</summary>
        public float WarmthDay, WarmthNight;
        /// <summary>Multiplier of the thirst rate (hot, dry air).</summary>
        public float Thirst = 1f;
        /// <summary>Tree cover: +6 warmth on the ground.</summary>
        public bool Sheltered;
        /// <summary>Ambience loops under assets/audio.</summary>
        public string DayLoop = "ambience/plains_day", NightLoop = "ambience/forest_night";
        public float DayVolume = 1f, NightVolume = 0.8f;
        /// <summary>A constant wind bed (0 = none).</summary>
        public float Wind;
        public string Footstep = "sfx/footstep_grass", FootstepAlt;
        /// <summary>Ground colour on the minimap (sRGB 0..1).</summary>
        public Vector3 Minimap;
        /// <summary>Items that belong here, most common first (for the map generators).</summary>
        public ResourceKind[] Resources = { ResourceKind.Seeds, ResourceKind.Berries, ResourceKind.Water, ResourceKind.Feathers };

        static Vector3 V(float r, float g, float b) { return new Vector3(r, g, b); }

        static readonly Dictionary<Region, RegionRules> Table = new Dictionary<Region, RegionRules>
        {
            { Region.Forest, new RegionRules { Sheltered = true, DayLoop = "ambience/forest_day", NightVolume = 1f, FootstepAlt = "sfx/footstep_leaves", Minimap = V(0.30f, 0.50f, 0.24f),
                Resources = new[] { ResourceKind.Berries, ResourceKind.Acorns, ResourceKind.Water, ResourceKind.Feathers } } },
            { Region.Winter, new RegionRules { DayLoop = "ambience/winter_wind", DayVolume = 0.9f, NightVolume = 0.3f, Wind = 0.9f, Minimap = V(0.85f, 0.88f, 0.92f),
                Resources = new[] { ResourceKind.IceCrystals, ResourceKind.Berries, ResourceKind.Seeds, ResourceKind.Feathers } } },
            { Region.Plains, new RegionRules { FootstepAlt = "sfx/footstep_dirt", Minimap = V(0.62f, 0.68f, 0.34f) } },
            // snowy, but the trees block the wind: chilly by day, cold at night
            { Region.SnowyForest, new RegionRules { WarmthDay = 14f, WarmthNight = 14f, Sheltered = true, DayLoop = "ambience/snowy_forest_day", NightLoop = "ambience/snowy_forest_night", NightVolume = 1f, Minimap = V(0.85f, 0.88f, 0.92f),
                Resources = new[] { ResourceKind.Berries, ResourceKind.IceCrystals, ResourceKind.Acorns, ResourceKind.Feathers } } },
            // open, windy snowfields: cold, find warmth (berries/acorns) or shelter
            { Region.SnowyPlains, new RegionRules { WarmthDay = 4f, WarmthNight = 4f, DayLoop = "ambience/blizzard", DayVolume = 0.85f, NightLoop = "ambience/blizzard", NightVolume = 0.85f, Minimap = V(0.85f, 0.88f, 0.92f),
                Resources = new[] { ResourceKind.IceCrystals, ResourceKind.Seeds, ResourceKind.Berries, ResourceKind.Feathers } } },
            { Region.DeepForest, new RegionRules { WarmthDay = -3f, WarmthNight = -3f, Sheltered = true, DayLoop = "ambience/deep_forest_day", NightLoop = "ambience/deep_forest_night", NightVolume = 1f, Footstep = "sfx/footstep_leaves", Minimap = V(0.20f, 0.38f, 0.18f),
                Resources = new[] { ResourceKind.Acorns, ResourceKind.Berries, ResourceKind.Water, ResourceKind.Feathers } } },
            // ---- 0.5 maps ----
            // dry heat by day, cold clear nights, little water
            { Region.Canyon, new RegionRules { WarmthDay = 12f, WarmthNight = -22f, Thirst = 1.4f, DayVolume = 0.45f, NightVolume = 0.35f, Wind = 0.35f, Footstep = "sfx/footstep_dirt", Minimap = V(0.74f, 0.45f, 0.28f),
                Resources = new[] { ResourceKind.Seeds, ResourceKind.Water, ResourceKind.Berries, ResourceKind.Feathers } } },
            // sea wind: always a little chilly
            { Region.Coast, new RegionRules { WarmthDay = -8f, WarmthNight = -12f, DayLoop = "ambience/lake_water", DayVolume = 0.9f, NightLoop = "ambience/lake_water", NightVolume = 0.9f, Wind = 0.45f, FootstepAlt = "sfx/footstep_dirt", Minimap = V(0.66f, 0.68f, 0.50f),
                Resources = new[] { ResourceKind.Seeds, ResourceKind.Water, ResourceKind.Berries, ResourceKind.Feathers } } },
            // the ground is warm day and night; hot dry air
            { Region.Volcanic, new RegionRules { WarmthDay = 16f, WarmthNight = 16f, Thirst = 1.35f, DayLoop = "ambience/winter_wind", DayVolume = 0.5f, NightLoop = "ambience/winter_wind", NightVolume = 0.5f, Footstep = "sfx/footstep_dirt", Minimap = V(0.27f, 0.25f, 0.25f),
                Resources = new[] { ResourceKind.Seeds, ResourceKind.Feathers, ResourceKind.Water, ResourceKind.Berries } } },
            { Region.Lavender, new RegionRules { WarmthDay = 4f, WarmthNight = 2f, FootstepAlt = "sfx/footstep_dirt", Minimap = V(0.56f, 0.46f, 0.68f),
                Resources = new[] { ResourceKind.Seeds, ResourceKind.Berries, ResourceKind.Water, ResourceKind.Feathers } } },
            { Region.Tropics, new RegionRules { WarmthDay = 12f, WarmthNight = 8f, Thirst = 1.15f, Sheltered = true, DayLoop = "ambience/deep_forest_day", DayVolume = 0.8f, NightLoop = "ambience/deep_forest_night", NightVolume = 0.9f, FootstepAlt = "sfx/footstep_leaves", Minimap = V(0.28f, 0.56f, 0.30f),
                Resources = new[] { ResourceKind.Berries, ResourceKind.Water, ResourceKind.Seeds, ResourceKind.Feathers } } },
            { Region.Autumn, new RegionRules { WarmthDay = -6f, WarmthNight = -10f, Sheltered = true, DayLoop = "ambience/forest_day", DayVolume = 0.8f, NightVolume = 0.8f, Footstep = "sfx/footstep_leaves", Minimap = V(0.72f, 0.36f, 0.18f),
                Resources = new[] { ResourceKind.Acorns, ResourceKind.Berries, ResourceKind.Water, ResourceKind.Feathers } } },
            { Region.Savanna, new RegionRules { WarmthDay = 10f, WarmthNight = -6f, Thirst = 1.3f, FootstepAlt = "sfx/footstep_dirt", Minimap = V(0.80f, 0.67f, 0.34f),
                Resources = new[] { ResourceKind.Seeds, ResourceKind.Berries, ResourceKind.Water, ResourceKind.Feathers } } },
        };

        public static bool Has(Region r) { return Table.ContainsKey(r); }

        public static RegionRules Get(Region r)
        {
            RegionRules t;
            return Table.TryGetValue(r, out t) ? t : Table[Region.Plains];
        }
    }

    /// <summary>
    /// Gameplay side of a map (looked up by id; geometry and menu data live in World.MapCatalog): which birds live there and how many,
    /// time of day of a new game and music. Counts are before the density factor of <see cref="NpcManager"/>.
    /// </summary>
    public sealed class MapRules
    {
        public float StartTime = 0.35f;
        public string[] Music = { "music/forest_valley_1", "music/forest_valley_2", "music/forest_valley_3" };
        /// <summary>Species id -> number of birds.</summary>
        public Dictionary<string, int> Birds;

        static Dictionary<string, int> B(string list)
        {
            var d = new Dictionary<string, int>();
            foreach (var e in list.Split(' ')) { var kv = e.Split(':'); d[kv[0]] = int.Parse(kv[1], System.Globalization.CultureInfo.InvariantCulture); }
            return d;
        }

        static readonly Dictionary<string, MapRules> Table = new Dictionary<string, MapRules>
        {
            { "forest_valley", new MapRules { Birds = B("blue_jay:4 woodpecker:4 owl:2 robin:6 wild_goose:4 magpie:4 hawk:3 crow:5 snow_bunting:4 golden_eagle:1 great_horned_owl:1 barn_owl:1 jay:3 blackbird:4 cardinal:4 goldfinch:4 blue_tit:6 kingfisher:2 grey_heron:2 mute_swan:2 puffin:4 peafowl:2 mallard:4 cormorant:1 pheasant:3") } },
            { "snowy_fall", new MapRules { Music = new[] { "music/snowy_fall_1", "music/snowy_fall_2" }, Birds = B("snow_bunting:16 owl:4 magpie:8 crow:10 hawk:3 woodpecker:6 cardinal:10 blue_tit:9 great_horned_owl:3 golden_eagle:2 puffin:4") } },
            { "endless_forest", new MapRules { Music = new[] { "music/endless_forest_1", "music/endless_forest_2" }, Birds = B("blue_jay:8 woodpecker:7 owl:4 robin:9 magpie:5 crow:5 hawk:3 great_horned_owl:3 barn_owl:1 jay:6 blackbird:7 cardinal:4 goldfinch:4 blue_tit:9 kingfisher:3 grey_heron:2 mallard:4 peafowl:2 pheasant:2") } },
            { "amber_canyon", new MapRules { StartTime = 0.33f, Music = new[] { "music/forest_valley_3", "music/endless_forest_2" }, Birds = B("golden_eagle:5 hawk:7 crow:10 barn_owl:3 great_horned_owl:3 cardinal:8 goldfinch:12 pheasant:6 magpie:6") } },
            { "gull_coast", new MapRules { StartTime = 0.32f, Music = new[] { "music/snowy_fall_2", "music/forest_valley_1" }, Birds = B("puffin:24 cormorant:12 wild_goose:8 mallard:6 grey_heron:4 mute_swan:2 crow:5 magpie:3 golden_eagle:2 kingfisher:2 goldfinch:4") } },
            { "ashen_peak", new MapRules { StartTime = 0.29f, Music = new[] { "music/endless_forest_2", "music/snowy_fall_1" }, Birds = B("crow:15 hawk:5 golden_eagle:4 magpie:7 great_horned_owl:3 blackbird:7 blue_tit:6 robin:6 woodpecker:4") } },
            { "lavender_hills", new MapRules { StartTime = 0.35f, Music = new[] { "music/forest_valley_2", "music/forest_valley_1" }, Birds = B("goldfinch:20 blackbird:8 robin:8 blue_tit:9 peafowl:4 pheasant:7 barn_owl:3 hawk:3 magpie:5 mallard:4 jay:3") } },
            { "coral_crown", new MapRules { StartTime = 0.36f, Music = new[] { "music/endless_forest_1", "music/forest_valley_2" }, Birds = B("peafowl:8 kingfisher:10 cormorant:8 grey_heron:6 cardinal:12 goldfinch:12 mallard:6 blackbird:5 magpie:4") } },
            { "ruby_autumn", new MapRules { StartTime = 0.28f, Music = new[] { "music/endless_forest_1", "music/endless_forest_2" }, Birds = B("jay:9 blue_jay:5 woodpecker:7 robin:9 blue_tit:9 blackbird:6 mallard:8 mute_swan:4 grey_heron:3 owl:4 pheasant:5 hawk:3 kingfisher:2 cardinal:4") } },
            { "sunfire_savanna", new MapRules { StartTime = 0.285f, Music = new[] { "music/forest_valley_3", "music/forest_valley_1" }, Birds = B("golden_eagle:4 hawk:6 crow:10 peafowl:6 pheasant:9 goldfinch:16 grey_heron:6 mallard:6 barn_owl:3 magpie:6") } },
        };

        static readonly MapRules Fallback = new MapRules();
        public static IEnumerable<string> Ids { get { return Table.Keys; } }

        /// <summary>Rules by map id; a map without an entry gets every species that fits its regions.</summary>
        public static MapRules Get(string mapId)
        {
            MapRules r;
            return mapId != null && Table.TryGetValue(mapId, out r) ? r : Fallback;
        }
    }
}
