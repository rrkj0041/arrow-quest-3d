using System.Collections.Generic;
using ArrowQuest.Progression;
using UnityEngine;

namespace ArrowQuest.Data
{
    /// <summary>
    /// The 100 areas of the game: one new 3D environment every 10 levels. An area is a variant
    /// of its world's biome (<see cref="WorldData"/>): its own name, time of day / weather
    /// (day, sunset, mist, night, golden hour, dawn, storm, twilight, noon, aurora), scenery
    /// layout seed, tree density, mountain height and river. Built on demand and cached.
    /// </summary>
    public static class EnvironmentCatalog
    {
        public static readonly string[] Moods =
        {
            "Day", "Sunset", "Mist", "Night", "Golden Hour", "Dawn", "Storm", "Twilight", "Noon", "Aurora"
        };

        private static readonly string[][] PlaceNames =
        {
            new[] { "Frosty Meadow", "Pine Hollow", "Icicle Creek", "Snowdrift Pass", "Frozen Lake", "Glacier Gate", "Blizzard Ridge", "Polar Lights Camp", "Crystal Slopes", "Winter Summit" },
            new[] { "Mossy Trail", "Fern Valley", "Oakwood Bridge", "Bluebell Fields", "Willow Creek", "Hidden Glade", "Thunder Grove", "Firefly Hollow", "Sunny Clearing", "Old Forest Heart" },
            new[] { "Dusty Road", "Mirage Flats", "Oasis Springs", "Scorpion Canyon", "Sun Temple", "Dune Sea", "Sandstorm Gate", "Pharaoh's Steps", "Golden Basin", "Lost City" },
            new[] { "Ember Path", "Ash Fields", "Magma Falls", "Obsidian Bridge", "Fire Caverns", "Smoky Crater", "Eruption Ridge", "Cinder Lake", "Molten Core", "Volcano Crown" },
            new[] { "Cloud Dock", "Windy Steps", "Rainbow Isle", "Feather Falls", "Starry Garden", "Balloon Harbor", "Storm Nest", "Moon Pier", "Sunbeam Ridge", "Sky Palace" },
            new[] { "Maple Lane", "Acorn Hill", "Copper Creek", "Harvest Fields", "Pumpkin Patch", "Foggy Hollow", "Windswept Ridge", "Lantern Woods", "Amber Grove", "Red Leaf Peak" },
            new[] { "Petal Path", "Koi Pond", "Lantern Bridge", "Sakura Hill", "Moon Garden", "Bamboo Gate", "Rain Pavilion", "Twilight Shrine", "Bloom Terrace", "Blossom Crown" },
            new[] { "Shell Beach", "Coral Cove", "Lagoon Huts", "Parrot Point", "Sunset Bay", "Driftwood Shore", "Monsoon Reef", "Turtle Island", "Palm Paradise", "Volcano Atoll" },
            new[] { "Toadstool Bend", "Lily Bog", "Spore Hollow", "Glowcap Grove", "Moonlit Fen", "Frog Kingdom", "Misty Mire", "Willow Wisps", "Fungus Falls", "Elder Shroom" },
            new[] { "Starlit Gate", "Prism Path", "Sapphire Lake", "Moonstone Hill", "Shard Canyon", "Gem Gardens", "Comet Ridge", "Aurora Field", "Diamond Steps", "Crystal Throne" },
        };

        private static readonly Dictionary<int, WorldData> Cache = new Dictionary<int, WorldData>();

        public static int AreaCount => LevelCatalog.AreaCount;

        public static string AreaName(int area)
        {
            int world = WorldOfArea(area), stage = StageOfArea(area);
            return PlaceNames[Mathf.Clamp(world, 0, PlaceNames.Length - 1)][stage % 10];
        }

        public static int WorldOfArea(int area) => LevelCatalog.WorldOf(LevelCatalog.FirstLevelOfArea(area));
        public static int StageOfArea(int area) => LevelCatalog.StageOf(LevelCatalog.FirstLevelOfArea(area));

        /// <summary>The environment of an area (0-based; area = (level - 1) / 10).</summary>
        public static WorldData Get(int area, WorldData[] biomes)
        {
            area = Mathf.Clamp(area, 0, AreaCount - 1);
            if (Cache.TryGetValue(area, out WorldData cached) && cached != null) return cached;
            int world = WorldOfArea(area);
            WorldData biome = biomes != null && world < biomes.Length && biomes[world] != null ? biomes[world] : WorldData.CreateDefault(world);
            WorldData w = Object.Instantiate(biome);
            w.WorldIndex = world;
            w.name = w.Title = AreaName(area);
            w.Tagline = $"{biome.Title}  •  {Moods[StageOfArea(area) % Moods.Length]}";
            ApplyVariant(w, StageOfArea(area), area);
            Cache[area] = w;
            return w;
        }

        public static WorldData ForLevel(int level, WorldData[] biomes) => Get(LevelCatalog.AreaOf(level), biomes);

        private static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);

        private static void ApplyVariant(WorldData w, int stage, int area)
        {
            var rng = new System.Random(area * 7919 + 17);
            float R(float lo, float hi) => lo + (float)rng.NextDouble() * (hi - lo);

            w.SceneSeed = area * 131 + 7;
            w.TreeDensity = Mathf.RoundToInt(w.TreeDensity * R(0.6f, 1.35f));
            w.MountainScale = R(0.75f, 1.3f);
            w.HasRiver = stage % 3 != 2;
            if (stage % 4 == 3) w.Huts = false;
            if (stage % 5 == 4 && !w.Snowfall) w.Flowers = true;

            switch (stage % 10)
            {
                case 1: // Sunset
                    w.SkyTop = Mix(w.SkyTop, new Color(0.35f, 0.25f, 0.6f), 0.6f);
                    w.SkyHorizon = Mix(w.SkyHorizon, new Color(1f, 0.55f, 0.35f), 0.7f);
                    w.FogColor = Mix(w.FogColor, new Color(1f, 0.65f, 0.5f), 0.6f);
                    w.SunColor = new Color(1f, 0.7f, 0.45f);
                    w.AmbientSky = Mix(w.AmbientSky, new Color(1f, 0.72f, 0.6f), 0.5f);
                    break;
                case 2: // Mist
                    w.FogColor = Mix(w.FogColor, new Color(0.88f, 0.9f, 0.92f), 0.6f);
                    w.SkyHorizon = Mix(w.SkyHorizon, w.FogColor, 0.7f);
                    w.SkyTop = Mix(w.SkyTop, new Color(0.65f, 0.72f, 0.8f), 0.5f);
                    w.FogStart *= 0.6f; w.FogEnd *= 0.65f;
                    w.SunIntensity *= 0.85f;
                    break;
                case 3: // Night
                    w.SkyTop = new Color(0.04f, 0.06f, 0.2f);
                    w.SkyHorizon = Mix(w.SkyHorizon, new Color(0.18f, 0.22f, 0.45f), 0.8f);
                    w.FogColor = Mix(w.FogColor, new Color(0.15f, 0.18f, 0.38f), 0.8f);
                    w.SunColor = new Color(0.65f, 0.75f, 1f);
                    w.SunIntensity = 0.75f;
                    w.AmbientSky = Mix(w.AmbientSky, new Color(0.5f, 0.56f, 0.85f), 0.6f);
                    w.AmbientGround = Mix(w.AmbientGround, new Color(0.25f, 0.27f, 0.42f), 0.5f);
                    w.GlowingCrystals = true; w.Crystals = true;
                    break;
                case 4: // Golden hour
                    w.SkyHorizon = Mix(w.SkyHorizon, new Color(1f, 0.85f, 0.5f), 0.6f);
                    w.FogColor = Mix(w.FogColor, new Color(1f, 0.85f, 0.55f), 0.5f);
                    w.SunColor = new Color(1f, 0.86f, 0.55f);
                    w.AmbientSky = Mix(w.AmbientSky, new Color(1f, 0.9f, 0.65f), 0.4f);
                    break;
                case 5: // Dawn
                    w.SkyTop = Mix(w.SkyTop, new Color(0.45f, 0.5f, 0.85f), 0.5f);
                    w.SkyHorizon = Mix(w.SkyHorizon, new Color(1f, 0.78f, 0.85f), 0.65f);
                    w.FogColor = Mix(w.FogColor, new Color(0.95f, 0.8f, 0.88f), 0.5f);
                    w.SunColor = new Color(1f, 0.85f, 0.85f);
                    break;
                case 6: // Storm
                    w.SkyTop = Mix(w.SkyTop, new Color(0.3f, 0.33f, 0.4f), 0.75f);
                    w.SkyHorizon = Mix(w.SkyHorizon, new Color(0.55f, 0.58f, 0.64f), 0.7f);
                    w.FogColor = Mix(w.FogColor, new Color(0.5f, 0.53f, 0.6f), 0.65f);
                    w.FogStart *= 0.75f; w.FogEnd *= 0.8f;
                    w.SunIntensity *= 0.8f;
                    w.Clouds = true;
                    break;
                case 7: // Twilight
                    w.SkyTop = Mix(w.SkyTop, new Color(0.2f, 0.15f, 0.45f), 0.7f);
                    w.SkyHorizon = Mix(w.SkyHorizon, new Color(0.75f, 0.5f, 0.85f), 0.65f);
                    w.FogColor = Mix(w.FogColor, new Color(0.6f, 0.45f, 0.75f), 0.6f);
                    w.SunColor = new Color(0.9f, 0.75f, 1f);
                    w.SunIntensity *= 0.9f;
                    w.AmbientSky = Mix(w.AmbientSky, new Color(0.75f, 0.65f, 0.95f), 0.5f);
                    w.GlowingCrystals = w.Crystals;
                    break;
                case 8: // Noon
                    w.SkyTop = Mix(w.SkyTop, new Color(0.1f, 0.45f, 1f), 0.5f);
                    w.SkyHorizon = Mix(w.SkyHorizon, new Color(0.85f, 0.95f, 1f), 0.3f);
                    w.SunIntensity *= 1.1f;
                    w.FogStart *= 1.2f; w.FogEnd *= 1.2f;
                    break;
                case 9: // Aurora
                    w.SkyTop = new Color(0.05f, 0.12f, 0.22f);
                    w.SkyHorizon = Mix(w.SkyHorizon, new Color(0.25f, 0.85f, 0.65f), 0.6f);
                    w.FogColor = Mix(w.FogColor, new Color(0.2f, 0.45f, 0.45f), 0.6f);
                    w.SunColor = new Color(0.7f, 1f, 0.9f);
                    w.SunIntensity = 0.85f;
                    w.AmbientSky = Mix(w.AmbientSky, new Color(0.55f, 0.85f, 0.8f), 0.5f);
                    w.GlowingCrystals = true; w.Crystals = true;
                    break;
            }
        }
    }
}
