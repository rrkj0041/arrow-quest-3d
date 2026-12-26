using System;
using System.Collections.Generic;
using ArrowQuest.Data;
using ArrowQuest.Util;
using UnityEngine;
using UnityEngine.Rendering;

namespace ArrowQuest.Visuals
{
    /// <summary>
    /// Reusable, theme-driven environment system. One code path builds every world:
    /// the <see cref="WorldData"/> theme decides colors and which props appear (snowy pines,
    /// round trees, cacti, ruins, crystals, huts, lava rivers, floating islands, clouds...).
    /// Everything is low-poly, unlit-cheap and statically batched after generation, so it runs
    /// on a GTX 950M and on ordinary Android phones.
    /// </summary>
    public sealed class EnvironmentBuilder
    {
        private readonly MaterialLibrary _materials;
        private readonly int _maxSnow;
        private MeshFilter _skyFilter;
        private ParticleSystem _snow;

        public Camera Camera { get; private set; }
        public Light Sun { get; private set; }

        public EnvironmentBuilder(MaterialLibrary materials, int maxSnowParticles)
        {
            _materials = materials;
            _maxSnow = maxSnowParticles;
        }

        // ------------------------------------------------------------------ Camera, light, sky
        public Camera BuildCore(Transform root, bool shadows)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.SetParent(root, false);
            Camera = camGo.AddComponent<Camera>();
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.fieldOfView = 40f;
            Camera.nearClipPlane = 0.3f;
            Camera.farClipPlane = 420f;
            Camera.allowHDR = false;
            Camera.allowMSAA = true;
            camGo.AddComponent<AudioListener>();

            var sky = new GameObject("Sky Dome");
            sky.transform.SetParent(root, false);
            sky.transform.localScale = Vector3.one * 380f;
            _skyFilter = sky.AddComponent<MeshFilter>();
            var mr = sky.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _materials.VertexColorBackground();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            sky.AddComponent<FollowPosition>().Target = camGo.transform;

            var sunGo = new GameObject("Sun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            Sun = sunGo.AddComponent<Light>();
            Sun.type = LightType.Directional;
            Sun.intensity = 1.1f;
            Sun.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            Sun.shadowStrength = 0.45f;

            BuildSnowfall(camGo.transform);
            return Camera;
        }

        /// <summary>Sky, fog, ambient light and weather for a world.</summary>
        public void ApplyAtmosphere(WorldData t)
        {
            Mesh old = _skyFilter.sharedMesh;
            _skyFilter.sharedMesh = ProceduralMeshes.SkyDome(t.SkyTop, t.SkyHorizon, Color.Lerp(t.SkyHorizon, t.Ground, 0.5f));
            if (old != null) UnityEngine.Object.Destroy(old);
            Camera.backgroundColor = t.SkyHorizon;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = t.FogColor;
            RenderSettings.fogStartDistance = t.FogStart;
            RenderSettings.fogEndDistance = t.FogEnd;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = t.AmbientSky;
            RenderSettings.ambientEquatorColor = Color.Lerp(t.AmbientSky, t.AmbientGround, 0.5f);
            RenderSettings.ambientGroundColor = t.AmbientGround;
            var sh = new SphericalHarmonicsL2();
            sh.AddAmbientLight(Color.Lerp(t.AmbientSky, t.AmbientGround, 0.45f) * 0.8f);
            sh.AddDirectionalLight(Vector3.up, t.AmbientSky * 0.6f, 1f);
            sh.AddDirectionalLight(Vector3.down, t.AmbientGround * 0.35f, 1f);
            RenderSettings.ambientProbe = sh;
            Sun.color = t.SunColor;
            Sun.intensity = t.SunIntensity;

            if (_snow != null)
            {
                if (t.Snowfall) { if (!_snow.isPlaying) _snow.Play(); }
                else _snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private GameObject _backdrop;

        /// <summary>Sample look: a painted screen-filling backdrop far behind the board (the 3D ground is not built).</summary>
        public void SetBackdrop(bool on)
        {
            if (on && _backdrop == null)
            {
                _backdrop = new GameObject("SampleBackdrop");
                _backdrop.transform.SetParent(Camera.transform, false);
                const float dist = 360f;
                _backdrop.transform.localPosition = new Vector3(0f, 0f, dist);
                var mf = _backdrop.AddComponent<MeshFilter>();
                var m = new Mesh { name = "BackdropQuad" };
                m.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0), new Vector3(.5f, -.5f, 0) };
                m.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mf.sharedMesh = m;
                var mr = _backdrop.AddComponent<MeshRenderer>();
                Material mat = _materials.VertexColorBackground("backdrop");
                mat.mainTexture = SampleLook.Backdrop();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            if (_backdrop == null) return;
            _backdrop.SetActive(on);
            if (on)
            {
                float h = 2f * 360f * Mathf.Tan(Camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.04f;
                _backdrop.transform.localScale = new Vector3(h * Camera.aspect, h, 1f);
            }
        }

        private void BuildSnowfall(Transform cam)
        {
            if (_maxSnow <= 0) return;
            var go = new GameObject("Snowfall");
            go.transform.SetParent(cam, false);
            go.transform.localPosition = new Vector3(0f, 6f, 14f);
            _snow = go.AddComponent<ParticleSystem>();
            _snow.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = _snow.main;
            main.loop = true;
            main.duration = 5f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.18f);
            main.startColor = new Color(1f, 1f, 1f, 0.9f);
            main.gravityModifier = 0.05f;
            main.maxParticles = _maxSnow;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            ParticleSystem.EmissionModule em = _snow.emission;
            em.rateOverTime = _maxSnow / 6f;
            ParticleSystem.ShapeModule shape = _snow.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(26f, 1f, 22f);
            ParticleSystem.VelocityOverLifetimeModule vel = _snow.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.4f, 0.4f);
            vel.y = new ParticleSystem.MinMaxCurve(-1.4f, -0.8f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = _materials.Transparent(Color.white, TextureFactory.SoftDot, "snow");
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            _snow.Play();
        }

        // ------------------------------------------------------------------ Scenery
        /// <summary>Area description for <see cref="BuildScenery"/>.</summary>
        public struct Area
        {
            public Vector3 Center;
            public float HalfWidth;   // x
            public float HalfDepth;   // z
            /// <summary>Returns true where props must not be placed (board, camera corridor, map trail).</summary>
            public Func<Vector3, bool> KeepClear;
            public int Seed;
            /// <summary>Put most mountains behind (+z) instead of all around.</summary>
            public bool MountainsMostlyBehind;
            /// <summary>Optional river path (world space XZ points).</summary>
            public List<Vector3> River;
        }

        public Transform BuildScenery(Transform parent, WorldData t, Area a)
        {
            var root = new GameObject("Scenery_" + t.Title).transform;
            root.SetParent(parent, false);
            var rng = new DeterministicRandom(DeterministicRandom.CombineSeed(a.Seed, t.WorldIndex, t.SceneSeed, 77));

            Material ground = _materials.Lit(t.Ground, 0f, t.Snowfall ? 0.35f : 0.15f, "ground");
            Material rock = _materials.Lit(t.MountainRock, 0f, 0.1f, "rock");
            Material cap = t.GlowingCaps ? _materials.Unlit(t.MountainCap, "lavacap") : _materials.Lit(t.MountainCap, 0f, 0.3f, "cap");
            Material foliage = _materials.Lit(t.Foliage, 0f, 0.15f, "leaf");
            Material foliageCap = _materials.Lit(t.FoliageCap, 0f, 0.4f, "leafcap");
            Material trunk = _materials.Lit(t.Trunk, 0f, 0.1f, "trunk");

            // Ground (or cloud sea for floating islands).
            float groundRadius = Mathf.Max(a.HalfWidth, a.HalfDepth) + 140f;
            Spawn(root, "Ground", ProceduralMeshes.Ground(groundRadius, Mathf.Max(a.HalfWidth, a.HalfDepth) + 10f, a.Seed),
                new[] { t.FloatingIslands ? _materials.Lit(new Color(0.97f, 0.96f, 1f), 0f, 0.1f, "cloudsea") : ground },
                a.Center + Vector3.down * (t.FloatingIslands ? 6f : 0.02f), Quaternion.identity, Vector3.one, false, true);

            // River / lava flow.
            if (t.HasRiver && a.River != null && a.River.Count > 1)
            {
                Material water = t.WaterGlows ? _materials.Unlit(t.Water, "lava") : _materials.Lit(t.Water, 0f, 0.9f, "water");
                var river = Spawn(root, "River", ProceduralMeshes.Ribbon(a.River, 3.2f, 0.03f), new[] { water }, Vector3.zero, Quaternion.identity, Vector3.one, false, true);
                if (t.FloatingIslands) river.gameObject.SetActive(false);
                else if (t.Huts || t.Trees == TreeStyle.RoundAndPine || t.Trees == TreeStyle.Round || t.Trees == TreeStyle.Palm) AddBridges(root, a.River, t, rng);
            }

            // Mountain ring.
            int mountains = 26;
            for (int i = 0; i < mountains; i++)
            {
                float ang = a.MountainsMostlyBehind
                    ? Mathf.Lerp(-20f, 200f, i / (float)(mountains - 1)) * Mathf.Deg2Rad
                    : i / (float)mountains * Mathf.PI * 2f;
                ang += (float)(rng.NextDouble() - 0.5) * 0.15f;
                float dist = 1f + (float)rng.NextDouble() * 0.6f;
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                Vector3 pos = a.Center + new Vector3(dir.x * (a.HalfWidth + 30f) * dist, 0f, dir.z * (a.HalfDepth + 30f) * dist);
                float s = (14f + (float)rng.NextDouble() * 20f) * t.MountainScale;
                float h = s * (0.8f + (float)rng.NextDouble() * 0.6f);
                if (t.LowMountains) h *= 0.45f; // dunes are low
                int variant = rng.Next(0, 6);
                if (t.FloatingIslands)
                {
                    pos.y = (float)rng.NextDouble() * 10f - 2f;
                    var isl = Spawn(root, "Island", ProceduralMeshes.Mountain(variant, 2f), new[] { rock, rock }, pos, Quaternion.Euler(180f, rng.Next(0, 360), 0f), new Vector3(s * 0.5f, h * 0.35f, s * 0.5f), false, false);
                    Spawn(isl.parent, "IslandTop", ProceduralMeshes.Cylinder(1f, 0.08f, 9, false), new[] { cap }, pos, Quaternion.identity, new Vector3(s * 0.5f, s * 0.04f, s * 0.5f), false, false);
                }
                else
                {
                    Spawn(root, "Mountain", ProceduralMeshes.Mountain(variant, t.SnowLine), new[] { rock, cap }, pos, Quaternion.Euler(0f, rng.Next(0, 360), 0f), new Vector3(s, h, s), false, false);
                }
            }

            // Trees, crystals, flowers, ruins inside the area (outside KeepClear).
            int treeCount = t.Trees == TreeStyle.None ? 0 : Mathf.Clamp(t.TreeDensity, 0, 140);
            for (int i = 0; i < treeCount; i++)
            {
                if (!TryPoint(a, rng, 3f, out Vector3 p)) continue;
                int v = rng.Next(0, 4);
                float sc = 1.4f + (float)rng.NextDouble() * 1.6f;
                Quaternion rot = Quaternion.Euler(0f, rng.Next(0, 360), 0f);
                switch (t.Trees)
                {
                    case TreeStyle.SnowyPine:
                        Spawn(root, "Pine", ProceduralMeshes.PineTree(v, true), new[] { trunk, foliage, foliageCap }, p, rot, Vector3.one * sc, true, false);
                        break;
                    case TreeStyle.GreenPine:
                    case TreeStyle.DeadTree:
                        Spawn(root, "Pine", ProceduralMeshes.PineTree(v, false), new[] { trunk, foliage, foliage }, p, rot, Vector3.one * sc * (t.Trees == TreeStyle.DeadTree ? 0.8f : 1f), true, false);
                        break;
                    case TreeStyle.RoundAndPine:
                        if (rng.Next(0, 2) == 0) Spawn(root, "Tree", ProceduralMeshes.RoundTree(v), new[] { trunk, foliage }, p, rot, Vector3.one * sc * 1.2f, true, false);
                        else Spawn(root, "Pine", ProceduralMeshes.PineTree(v, false), new[] { trunk, foliage, foliage }, p, rot, Vector3.one * sc, true, false);
                        break;
                    case TreeStyle.Cactus:
                        Spawn(root, "Cactus", ProceduralMeshes.Cactus(v), new[] { foliage }, p, rot, Vector3.one * sc, true, false);
                        break;
                    case TreeStyle.Round:
                        Spawn(root, "Tree", ProceduralMeshes.RoundTree(v), new[] { trunk, foliage }, p, rot, Vector3.one * sc * 1.25f, true, false);
                        break;
                    case TreeStyle.Mushroom:
                        Spawn(root, "Mushroom", ProceduralMeshes.Mushroom(v), new[] { trunk, rng.Next(0, 3) == 0 ? _materials.Unlit(Color.Lerp(t.Foliage, Color.white, 0.25f), "shroomglow") : foliage }, p, rot, Vector3.one * sc * 1.6f, true, false);
                        break;
                    case TreeStyle.Palm:
                        Spawn(root, "Palm", ProceduralMeshes.Palm(v), new[] { trunk, foliage }, p, rot, Vector3.one * sc * 1.3f, true, false);
                        break;
                }
            }

            if (t.Crystals)
            {
                Material crystal = t.GlowingCrystals ? _materials.Unlit(t.CrystalColor, "crystalglow") : _materials.Lit(t.CrystalColor, 0.1f, 0.95f, "crystal");
                for (int i = 0; i < 16; i++)
                {
                    if (!TryPoint(a, rng, 2f, out Vector3 p)) continue;
                    Spawn(root, "Crystal", ProceduralMeshes.Crystal(rng.Next(0, 4)), new[] { crystal }, p, Quaternion.Euler(0f, rng.Next(0, 360), 0f), Vector3.one * (0.8f + (float)rng.NextDouble()), false, false);
                }
            }

            if (t.Flowers)
            {
                Color[] petals = { new Color(1f, 0.45f, 0.6f), new Color(1f, 0.85f, 0.2f), new Color(0.7f, 0.5f, 1f), Color.white };
                for (int i = 0; i < 40; i++)
                {
                    if (!TryPoint(a, rng, 0.6f, out Vector3 p)) continue;
                    Material m = _materials.Lit(petals[rng.Next(0, petals.Length)], 0f, 0.3f, "flower");
                    Spawn(root, "Flower", ProceduralMeshes.Blob(rng.Next(0, 3)), new[] { m }, p + Vector3.up * 0.12f, Quaternion.identity, Vector3.one * 0.3f, false, false);
                }
            }

            if (t.Huts)
            {
                Material wall = _materials.Lit(new Color(0.62f, 0.42f, 0.28f), 0f, 0.1f, "hutwall");
                Material roof = _materials.Lit(new Color(0.75f, 0.25f, 0.2f), 0f, 0.2f, "hutroof");
                Material snowRoof = _materials.Lit(Color.white, 0f, 0.4f, "hutsnow");
                for (int i = 0; i < 7; i++)
                {
                    if (!TryPoint(a, rng, 3.5f, out Vector3 p)) continue;
                    Spawn(root, "Hut", ProceduralMeshes.Hut(t.Snowfall), new[] { wall, roof, snowRoof }, p, Quaternion.Euler(0f, rng.Next(0, 360), 0f), Vector3.one * (2.2f + (float)rng.NextDouble()), true, false);
                }
            }

            if (t.Ruins)
            {
                Material stone = _materials.Lit(new Color(0.9f, 0.78f, 0.58f), 0f, 0.1f, "ruin");
                for (int i = 0; i < 14; i++)
                {
                    if (!TryPoint(a, rng, 2.5f, out Vector3 p)) continue;
                    float h = 1.5f + (float)rng.NextDouble() * 3f;
                    Spawn(root, "Pillar", ProceduralMeshes.Cylinder(0.35f, 1f, 8, false), new[] { stone }, p, Quaternion.identity, new Vector3(1f, h, 1f), true, false);
                }
            }

            if (t.Clouds)
            {
                Material cloud = _materials.Lit(Color.white, 0f, 0.1f, "cloud");
                for (int i = 0; i < 14; i++)
                {
                    float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
                    var p = a.Center + new Vector3(Mathf.Cos(ang) * (a.HalfWidth + 15f + (float)rng.NextDouble() * 30f), -3f + (float)rng.NextDouble() * 6f, Mathf.Sin(ang) * (a.HalfDepth + 15f + (float)rng.NextDouble() * 30f));
                    for (int b = 0; b < 4; b++)
                        Spawn(root, "Cloud", ProceduralMeshes.Blob(b), new[] { cloud }, p + new Vector3(b * 1.6f - 2.4f, (float)rng.NextDouble(), (float)rng.NextDouble()), Quaternion.identity, Vector3.one * (2.5f + (float)rng.NextDouble() * 2f), false, false);
                }
            }

            // Merge static scenery into a few batches (fewer draw calls on WebGL/mobile).
            StaticBatchingUtility.Combine(root.gameObject);
            return root;
        }

        private void AddBridges(Transform root, List<Vector3> river, WorldData t, DeterministicRandom rng)
        {
            Material wood = _materials.Lit(new Color(0.6f, 0.4f, 0.25f), 0f, 0.1f, "wood");
            int every = Mathf.Max(3, river.Count / 3);
            for (int i = every; i < river.Count - 1; i += every)
            {
                Vector3 dir = (river[i + 1] - river[i]).normalized;
                Quaternion rot = Quaternion.LookRotation(new Vector3(dir.z, 0f, -dir.x));
                Spawn(root, "Bridge", ProceduralMeshes.RoundedBox(new Vector3(1.6f, 0.15f, 4.2f), 0.05f, 1), new[] { wood }, river[i] + Vector3.up * 0.12f, rot, Vector3.one, false, false);
            }
        }

        private static bool TryPoint(Area a, DeterministicRandom rng, float margin, out Vector3 p)
        {
            for (int tries = 0; tries < 12; tries++)
            {
                p = a.Center + new Vector3((float)(rng.NextDouble() * 2 - 1) * a.HalfWidth, 0f, (float)(rng.NextDouble() * 2 - 1) * a.HalfDepth);
                if (a.KeepClear != null && (a.KeepClear(p) || a.KeepClear(p + new Vector3(margin, 0, 0)) || a.KeepClear(p - new Vector3(margin, 0, 0)))) continue;
                return true;
            }
            p = Vector3.zero;
            return false;
        }

        public static Transform Spawn(Transform parent, string name, Mesh mesh, Material[] mats, Vector3 pos, Quaternion rot, Vector3 scale, bool castShadows, bool receiveShadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            if (mats.Length < mesh.subMeshCount)
            {
                var filled = new Material[mesh.subMeshCount];
                for (int i = 0; i < filled.Length; i++) filled[i] = mats[Mathf.Min(i, mats.Length - 1)];
                mats = filled;
            }
            mr.sharedMaterials = mats;
            mr.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = receiveShadows;
            go.isStatic = true;
            return go.transform;
        }
    }

    /// <summary>Keeps a transform at another transform's position (sky dome follows the camera).</summary>
    public sealed class FollowPosition : MonoBehaviour
    {
        public Transform Target;

        private void LateUpdate()
        {
            if (Target != null) transform.position = Target.position;
        }
    }
}
