using UnityEngine;

namespace ArrowQuest.Data
{
    public enum TreeStyle
    {
        SnowyPine,
        GreenPine,
        RoundAndPine,
        Cactus,
        DeadTree,
        None,
        Round,
        Mushroom,
        Palm
    }

    /// <summary>
    /// One adventure world (biome): name, level range and the environment theme used by the
    /// reusable scenery builder (sky, fog, ground, mountains, props). The ten biome assets live
    /// in Resources/ArrowQuest/Worlds; if they are missing the built-in defaults are used.
    /// Each block of 10 levels ("area") gets its own variant of its world's biome, made by
    /// <see cref="EnvironmentCatalog"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "World", menuName = "Arrow Quest/World Data")]
    public sealed class WorldData : ScriptableObject
    {
        public int WorldIndex;
        public string Title = "Snow Valley";
        [TextArea] public string Tagline = "";

        [Header("Sky and atmosphere")]
        public Color SkyTop = new Color(0.25f, 0.55f, 0.95f);
        public Color SkyHorizon = new Color(0.78f, 0.9f, 1f);
        public Color FogColor = new Color(0.8f, 0.9f, 1f);
        public float FogStart = 35f;
        public float FogEnd = 140f;
        public Color SunColor = new Color(1f, 0.97f, 0.9f);
        public float SunIntensity = 1.1f;
        public Color AmbientSky = new Color(0.72f, 0.82f, 1f);
        public Color AmbientGround = new Color(0.45f, 0.5f, 0.62f);

        [Header("Terrain")]
        public Color Ground = new Color(0.93f, 0.96f, 1f);
        public Color MountainRock = new Color(0.42f, 0.5f, 0.66f);
        public Color MountainCap = Color.white;
        public float SnowLine = 0.55f;
        public float MountainScale = 1f;
        public bool LowMountains;
        public bool GlowingCaps;
        public bool FloatingIslands;
        public bool HasRiver = true;

        [Header("Props")]
        public TreeStyle Trees = TreeStyle.SnowyPine;
        public int TreeDensity = 70;
        public Color Foliage = new Color(0.16f, 0.48f, 0.36f);
        public Color FoliageCap = Color.white;
        public Color Trunk = new Color(0.45f, 0.3f, 0.2f);
        public bool Crystals = true;
        public Color CrystalColor = new Color(0.6f, 0.9f, 1f);
        public bool GlowingCrystals;
        public bool Huts = true;
        public bool Ruins;
        public Color Water = new Color(0.62f, 0.85f, 0.98f);
        public bool WaterGlows;
        public bool Flowers;
        public bool Clouds;
        public bool Snowfall = true;

        [Header("Board and trail")]
        public Color BoardTop = new Color(0.86f, 0.94f, 1f);
        public Color BoardSide = new Color(0.55f, 0.72f, 0.92f);
        public Color CellDark = new Color(0.76f, 0.87f, 0.98f);
        public Color Trail = new Color(0.98f, 0.99f, 1f);
        public Color UiAccent = new Color(0.3f, 0.7f, 1f);

        /// <summary>Scenery seed; areas of the same biome use different seeds for different layouts.</summary>
        [HideInInspector] public int SceneSeed;

        /// <summary>Built-in themes so the game works even without the assets.</summary>
        public static WorldData CreateDefault(int index)
        {
            var w = CreateInstance<WorldData>();
            w.WorldIndex = index;
            switch (index)
            {
                case 0:
                    w.name = w.Title = "Snow Valley";
                    w.Tagline = "Frozen rivers, snowy pines and a sleepy winter village.";
                    break;
                case 1:
                    w.name = w.Title = "Green Forest";
                    w.Tagline = "Wooden bridges, rivers and fields of flowers.";
                    w.SkyTop = new Color(0.3f, 0.62f, 0.95f); w.SkyHorizon = new Color(0.82f, 0.95f, 0.88f); w.FogColor = new Color(0.78f, 0.92f, 0.85f);
                    w.Ground = new Color(0.45f, 0.75f, 0.35f); w.MountainRock = new Color(0.32f, 0.55f, 0.35f); w.MountainCap = new Color(0.55f, 0.78f, 0.45f); w.SnowLine = 0.75f;
                    w.Trees = TreeStyle.RoundAndPine; w.Foliage = new Color(0.22f, 0.6f, 0.25f); w.Crystals = false; w.Huts = true; w.Flowers = true; w.Snowfall = false;
                    w.Water = new Color(0.35f, 0.7f, 0.95f);
                    w.BoardTop = new Color(0.95f, 0.88f, 0.7f); w.BoardSide = new Color(0.6f, 0.42f, 0.25f); w.CellDark = new Color(0.88f, 0.78f, 0.58f);
                    w.Trail = new Color(0.82f, 0.66f, 0.45f); w.UiAccent = new Color(0.35f, 0.8f, 0.35f);
                    w.AmbientSky = new Color(0.75f, 0.9f, 0.8f); w.AmbientGround = new Color(0.35f, 0.45f, 0.3f);
                    break;
                case 2:
                    w.name = w.Title = "Desert Land";
                    w.Tagline = "Golden dunes and the ruins of an ancient city.";
                    w.SkyTop = new Color(0.32f, 0.6f, 0.92f); w.SkyHorizon = new Color(1f, 0.9f, 0.7f); w.FogColor = new Color(1f, 0.88f, 0.7f);
                    w.Ground = new Color(0.96f, 0.82f, 0.55f); w.MountainRock = new Color(0.88f, 0.66f, 0.4f); w.MountainCap = new Color(0.98f, 0.86f, 0.6f); w.SnowLine = 0.5f;
                    w.LowMountains = true;
                    w.Trees = TreeStyle.Cactus; w.Foliage = new Color(0.35f, 0.65f, 0.35f); w.Crystals = false; w.Huts = false; w.Ruins = true; w.Snowfall = false;
                    w.Water = new Color(0.3f, 0.75f, 0.85f);
                    w.BoardTop = new Color(1f, 0.92f, 0.75f); w.BoardSide = new Color(0.8f, 0.6f, 0.35f); w.CellDark = new Color(0.95f, 0.84f, 0.62f);
                    w.Trail = new Color(1f, 0.95f, 0.82f); w.UiAccent = new Color(1f, 0.65f, 0.2f);
                    w.SunColor = new Color(1f, 0.92f, 0.78f); w.AmbientSky = new Color(1f, 0.9f, 0.75f); w.AmbientGround = new Color(0.6f, 0.45f, 0.3f);
                    break;
                case 3:
                    w.name = w.Title = "Lava Mountain";
                    w.Tagline = "Volcanic rocks and glowing rivers of lava.";
                    w.SkyTop = new Color(0.2f, 0.08f, 0.18f); w.SkyHorizon = new Color(0.85f, 0.35f, 0.2f); w.FogColor = new Color(0.55f, 0.2f, 0.15f);
                    w.FogStart = 25f; w.FogEnd = 110f;
                    w.Ground = new Color(0.25f, 0.2f, 0.22f); w.MountainRock = new Color(0.2f, 0.16f, 0.18f); w.MountainCap = new Color(1f, 0.45f, 0.1f); w.SnowLine = 0.82f;
                    w.GlowingCaps = true;
                    w.Trees = TreeStyle.DeadTree; w.Foliage = new Color(0.15f, 0.12f, 0.12f); w.Trunk = new Color(0.12f, 0.1f, 0.1f); w.Crystals = true; w.CrystalColor = new Color(1f, 0.45f, 0.15f);
                    w.Huts = false; w.Water = new Color(1f, 0.42f, 0.08f); w.WaterGlows = true; w.Snowfall = false;
                    w.BoardTop = new Color(0.42f, 0.36f, 0.4f); w.BoardSide = new Color(0.22f, 0.18f, 0.2f); w.CellDark = new Color(0.36f, 0.3f, 0.34f);
                    w.Trail = new Color(1f, 0.55f, 0.2f); w.UiAccent = new Color(1f, 0.4f, 0.15f);
                    w.SunColor = new Color(1f, 0.7f, 0.5f); w.AmbientSky = new Color(0.7f, 0.4f, 0.35f); w.AmbientGround = new Color(0.3f, 0.12f, 0.08f);
                    break;
                case 4:
                    w.name = w.Title = "Sky Island";
                    w.Tagline = "Floating islands high above the clouds.";
                    w.SkyTop = new Color(0.42f, 0.45f, 0.95f); w.SkyHorizon = new Color(0.95f, 0.8f, 0.95f); w.FogColor = new Color(0.9f, 0.85f, 1f);
                    w.Ground = new Color(0.98f, 0.98f, 1f); w.MountainRock = new Color(0.55f, 0.5f, 0.75f); w.MountainCap = new Color(0.5f, 0.85f, 0.5f); w.SnowLine = 0.7f;
                    w.FloatingIslands = true; w.Clouds = true; w.Trees = TreeStyle.RoundAndPine; w.Foliage = new Color(0.4f, 0.75f, 0.45f);
                    w.Crystals = true; w.CrystalColor = new Color(0.85f, 0.6f, 1f); w.Huts = false; w.Flowers = true; w.Snowfall = false;
                    w.Water = new Color(0.7f, 0.8f, 1f);
                    w.BoardTop = new Color(0.95f, 0.92f, 1f); w.BoardSide = new Color(0.65f, 0.55f, 0.9f); w.CellDark = new Color(0.88f, 0.84f, 0.98f);
                    w.Trail = new Color(1f, 0.95f, 0.75f); w.UiAccent = new Color(0.65f, 0.45f, 1f);
                    w.AmbientSky = new Color(0.85f, 0.8f, 1f); w.AmbientGround = new Color(0.6f, 0.55f, 0.75f);
                    break;
                case 5:
                    w.name = w.Title = "Autumn Woods";
                    w.Tagline = "Orange leaves, red maples and cosy cabins.";
                    w.SkyTop = new Color(0.36f, 0.56f, 0.86f); w.SkyHorizon = new Color(1f, 0.86f, 0.7f); w.FogColor = new Color(0.98f, 0.84f, 0.7f);
                    w.Ground = new Color(0.78f, 0.55f, 0.3f); w.MountainRock = new Color(0.55f, 0.38f, 0.3f); w.MountainCap = new Color(0.85f, 0.45f, 0.2f); w.SnowLine = 0.7f;
                    w.Trees = TreeStyle.RoundAndPine; w.Foliage = new Color(0.95f, 0.45f, 0.12f); w.Trunk = new Color(0.4f, 0.25f, 0.15f);
                    w.Crystals = false; w.Huts = true; w.Flowers = false; w.Snowfall = false;
                    w.Water = new Color(0.35f, 0.6f, 0.8f);
                    w.BoardTop = new Color(1f, 0.9f, 0.75f); w.BoardSide = new Color(0.7f, 0.38f, 0.2f); w.CellDark = new Color(0.94f, 0.8f, 0.62f);
                    w.Trail = new Color(0.98f, 0.82f, 0.55f); w.UiAccent = new Color(0.95f, 0.45f, 0.15f);
                    w.SunColor = new Color(1f, 0.88f, 0.7f); w.AmbientSky = new Color(0.95f, 0.82f, 0.7f); w.AmbientGround = new Color(0.5f, 0.32f, 0.2f);
                    break;
                case 6:
                    w.name = w.Title = "Blossom Gardens";
                    w.Tagline = "Pink cherry trees, ponds and soft spring light.";
                    w.SkyTop = new Color(0.45f, 0.62f, 0.98f); w.SkyHorizon = new Color(1f, 0.88f, 0.94f); w.FogColor = new Color(1f, 0.9f, 0.95f);
                    w.Ground = new Color(0.6f, 0.82f, 0.5f); w.MountainRock = new Color(0.5f, 0.55f, 0.7f); w.MountainCap = new Color(1f, 0.85f, 0.92f); w.SnowLine = 0.62f;
                    w.Trees = TreeStyle.Round; w.Foliage = new Color(1f, 0.62f, 0.78f); w.Trunk = new Color(0.42f, 0.28f, 0.25f);
                    w.Crystals = false; w.Huts = true; w.Flowers = true; w.Snowfall = false;
                    w.Water = new Color(0.45f, 0.78f, 0.95f);
                    w.BoardTop = new Color(1f, 0.94f, 0.96f); w.BoardSide = new Color(0.85f, 0.5f, 0.65f); w.CellDark = new Color(0.98f, 0.84f, 0.9f);
                    w.Trail = new Color(1f, 0.92f, 0.95f); w.UiAccent = new Color(1f, 0.45f, 0.65f);
                    w.AmbientSky = new Color(1f, 0.88f, 0.94f); w.AmbientGround = new Color(0.45f, 0.5f, 0.4f);
                    break;
                case 7:
                    w.name = w.Title = "Tropical Coast";
                    w.Tagline = "Palm trees, white sand and turquoise lagoons.";
                    w.SkyTop = new Color(0.15f, 0.55f, 0.95f); w.SkyHorizon = new Color(0.75f, 0.95f, 1f); w.FogColor = new Color(0.75f, 0.94f, 0.98f);
                    w.Ground = new Color(0.98f, 0.92f, 0.72f); w.MountainRock = new Color(0.3f, 0.55f, 0.35f); w.MountainCap = new Color(0.45f, 0.75f, 0.4f); w.SnowLine = 0.45f;
                    w.Trees = TreeStyle.Palm; w.Foliage = new Color(0.2f, 0.7f, 0.3f); w.Trunk = new Color(0.6f, 0.45f, 0.3f); w.TreeDensity = 50;
                    w.Crystals = false; w.Huts = true; w.Flowers = true; w.Snowfall = false;
                    w.Water = new Color(0.2f, 0.85f, 0.85f);
                    w.BoardTop = new Color(1f, 0.97f, 0.85f); w.BoardSide = new Color(0.2f, 0.65f, 0.7f); w.CellDark = new Color(0.96f, 0.9f, 0.72f);
                    w.Trail = new Color(1f, 0.98f, 0.9f); w.UiAccent = new Color(0.1f, 0.75f, 0.8f);
                    w.SunColor = new Color(1f, 0.97f, 0.88f); w.AmbientSky = new Color(0.8f, 0.95f, 1f); w.AmbientGround = new Color(0.55f, 0.5f, 0.38f);
                    break;
                case 8:
                    w.name = w.Title = "Mushroom Marsh";
                    w.Tagline = "Giant glowing mushrooms in a misty swamp.";
                    w.SkyTop = new Color(0.25f, 0.3f, 0.55f); w.SkyHorizon = new Color(0.6f, 0.75f, 0.7f); w.FogColor = new Color(0.55f, 0.7f, 0.65f);
                    w.FogStart = 28f; w.FogEnd = 120f;
                    w.Ground = new Color(0.32f, 0.48f, 0.35f); w.MountainRock = new Color(0.3f, 0.35f, 0.4f); w.MountainCap = new Color(0.45f, 0.65f, 0.5f); w.SnowLine = 0.7f;
                    w.Trees = TreeStyle.Mushroom; w.Foliage = new Color(0.85f, 0.3f, 0.6f); w.Trunk = new Color(0.92f, 0.88f, 0.78f);
                    w.Crystals = true; w.CrystalColor = new Color(0.4f, 1f, 0.8f); w.GlowingCrystals = true; w.Huts = false; w.Flowers = false; w.Snowfall = false;
                    w.Water = new Color(0.3f, 0.5f, 0.4f);
                    w.BoardTop = new Color(0.88f, 0.95f, 0.88f); w.BoardSide = new Color(0.4f, 0.32f, 0.5f); w.CellDark = new Color(0.78f, 0.88f, 0.8f);
                    w.Trail = new Color(0.85f, 0.95f, 0.82f); w.UiAccent = new Color(0.75f, 0.35f, 0.95f);
                    w.SunColor = new Color(0.9f, 0.95f, 1f); w.SunIntensity = 0.95f; w.AmbientSky = new Color(0.65f, 0.75f, 0.85f); w.AmbientGround = new Color(0.3f, 0.38f, 0.32f);
                    break;
                default:
                    w.name = w.Title = "Crystal Night";
                    w.Tagline = "A starlit valley of shining crystals.";
                    w.SkyTop = new Color(0.05f, 0.07f, 0.22f); w.SkyHorizon = new Color(0.3f, 0.35f, 0.65f); w.FogColor = new Color(0.22f, 0.26f, 0.5f);
                    w.FogStart = 30f; w.FogEnd = 130f;
                    w.Ground = new Color(0.55f, 0.6f, 0.8f); w.MountainRock = new Color(0.2f, 0.22f, 0.4f); w.MountainCap = new Color(0.7f, 0.8f, 1f); w.SnowLine = 0.6f;
                    w.Trees = TreeStyle.SnowyPine; w.Foliage = new Color(0.15f, 0.3f, 0.4f); w.FoliageCap = new Color(0.8f, 0.88f, 1f); w.TreeDensity = 40;
                    w.Crystals = true; w.CrystalColor = new Color(0.5f, 0.85f, 1f); w.GlowingCrystals = true; w.Huts = false; w.Snowfall = true;
                    w.Water = new Color(0.35f, 0.6f, 1f); w.WaterGlows = true;
                    w.BoardTop = new Color(0.85f, 0.9f, 1f); w.BoardSide = new Color(0.35f, 0.4f, 0.75f); w.CellDark = new Color(0.74f, 0.8f, 0.96f);
                    w.Trail = new Color(0.7f, 0.85f, 1f); w.UiAccent = new Color(0.4f, 0.6f, 1f);
                    w.SunColor = new Color(0.7f, 0.78f, 1f); w.SunIntensity = 0.8f; w.AmbientSky = new Color(0.55f, 0.6f, 0.9f); w.AmbientGround = new Color(0.25f, 0.27f, 0.45f);
                    break;
            }
            return w;
        }

        public const string ResourceFolder = "ArrowQuest/Worlds";

        public static WorldData[] LoadAll()
        {
            var worlds = new WorldData[Progression.LevelCatalog.WorldCount];
            for (int i = 0; i < worlds.Length; i++)
            {
                WorldData w = Resources.Load<WorldData>($"{ResourceFolder}/World{i + 1}");
                worlds[i] = w != null ? w : CreateDefault(i);
            }
            return worlds;
        }
    }
}
