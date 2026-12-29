using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using ArrowQuest.Data;
using ArrowQuest.Gameplay;
using ArrowQuest.Visuals;
using UnityEngine;

namespace ArrowQuest.Core
{
    /// <summary>
    /// QA/art helper: with <c>-backdropShowcase &lt;folder&gt;</c> it renders several real 3D scenes
    /// (lit, shadowed, fogged) from a low horizon camera and saves each as a phone-sized PNG.
    /// Those PNGs can then be used as the pre-rendered game backdrop (<c>-backdropImage file.png</c>).
    /// </summary>
    public sealed class BackdropShowcase : MonoBehaviour
    {
        public static string RequestedFolder()
        {
            string[] a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-backdropShowcase") return a[i + 1];
            return null;
        }

        private struct Preset
        {
            public string Name;
            public Action<WorldData> Theme;
            public Vector3 SunEuler;
            public Color SunDisc;
            public float Fov;
        }

        private EnvironmentBuilder _env;
        private MaterialLibrary _mat;
        private Camera _cam;
        private string _dir;

        public void Begin(EnvironmentBuilder env, MaterialLibrary mat, Camera cam, string dir)
        {
            _env = env; _mat = mat; _cam = cam; _dir = dir;
            Directory.CreateDirectory(dir);
            StartCoroutine(Run());
        }

        private static Color C(float r, float g, float b) => new Color(r, g, b);

        /// <summary>Soft, lit cloud banks in the sky (smooth billboards that contrast the faceted scenery).</summary>
        private GameObject SkyClouds(Preset pr)
        {
            var root = new GameObject("SkyClouds");
            var rng = new System.Random(pr.Name.Length * 31);
            var q = new Mesh();
            q.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0), new Vector3(.5f, -.5f, 0) };
            q.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
            q.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            Color sunC = pr.SunDisc;
            bool night = pr.Name.Contains("night");
            for (int i = 0; i < 26; i++)
            {
                float az = ((float)rng.NextDouble() - 0.5f) * 80f, el = 6f + (float)rng.NextDouble() * 34f;
                Vector3 dir = Quaternion.Euler(-el, az, 0f) * Vector3.forward;
                float size = 60f + (float)rng.NextDouble() * 90f;
                // a clump of 4 puffs per cloud
                for (int k = 0; k < 4; k++)
                {
                    var go = new GameObject("puff");
                    go.transform.SetParent(root.transform, false);
                    go.transform.position = _cam.transform.position + dir * 260f + new Vector3((k - 1.5f) * size * 0.45f, ((float)rng.NextDouble() - 0.3f) * size * 0.18f, 0f);
                    go.transform.rotation = _cam.transform.rotation;
                    go.transform.localScale = new Vector3(size * (0.9f + (float)rng.NextDouble() * 0.5f), size * 0.42f, 1f);
                    go.AddComponent<MeshFilter>().sharedMesh = q;
                    var mr = go.AddComponent<MeshRenderer>();
                    Color tint = night ? new Color(0.35f, 0.45f, 0.75f, 0.35f) : Color.Lerp(Color.white, sunC, 0.35f);
                    if (!night) tint.a = 0.55f;
                    mr.sharedMaterial = _mat.Transparent(tint, TextureFactory.SoftDot, "skycloud" + pr.Name);
                    mr.sharedMaterial.renderQueue = 1600;
                }
            }
            return root;
        }

        private IEnumerator Run()
        {
            yield return new WaitForSecondsRealtime(2.5f);
            foreach (Canvas c in FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.enabled = false;
            var rig = _cam.GetComponent<CameraRig>(); if (rig != null) rig.enabled = false;
            foreach (Transform t in transform.root.GetComponentsInChildren<Transform>(true))
                if (t != null && (t.name == "WorldMap" || t.name == "Puzzle" || t.name.StartsWith("Scenery_") || t.name == "SampleScenery" || t.name == "SampleBackdrop")) t.gameObject.SetActive(false);

            var presets = new List<Preset>
            {
                new Preset { Name = "1_alpine_golden_morning", SunEuler = new Vector3(14f, -28f, 0f), SunDisc = C(1f, 0.82f, 0.55f), Fov = 52f, Theme = w =>
                {
                    w.SkyTop = C(0.08f, 0.30f, 0.80f); w.SkyHorizon = C(1f, 0.78f, 0.60f); w.FogColor = C(0.98f, 0.80f, 0.72f); w.FogStart = 18f; w.FogEnd = 150f;
                    w.SunColor = C(1f, 0.80f, 0.55f); w.SunIntensity = 1.5f; w.AmbientSky = C(0.55f, 0.65f, 1f); w.AmbientGround = C(0.55f, 0.42f, 0.55f);
                    w.Ground = C(0.97f, 0.93f, 0.98f); w.MountainRock = C(0.40f, 0.42f, 0.70f); w.MountainCap = Color.white; w.SnowLine = 0.38f; w.MountainScale = 0.8f;
                    w.Trees = TreeStyle.SnowyPine; w.TreeDensity = 120; w.Foliage = C(0.08f, 0.40f, 0.36f); w.Crystals = false; w.Huts = true; w.HasRiver = false; w.Clouds = true; w.Snowfall = true; w.Flowers = false; } },
                new Preset { Name = "2_candy_blossom_sunset", SunEuler = new Vector3(8f, 25f, 0f), SunDisc = C(1f, 0.55f, 0.45f), Fov = 52f, Theme = w =>
                {
                    w.SkyTop = C(0.35f, 0.18f, 0.65f); w.SkyHorizon = C(1f, 0.55f, 0.50f); w.FogColor = C(1f, 0.62f, 0.62f); w.FogStart = 16f; w.FogEnd = 130f;
                    w.SunColor = C(1f, 0.62f, 0.50f); w.SunIntensity = 1.35f; w.AmbientSky = C(0.85f, 0.60f, 0.95f); w.AmbientGround = C(0.35f, 0.30f, 0.55f);
                    w.Ground = C(0.42f, 0.85f, 0.62f); w.MountainRock = C(0.50f, 0.30f, 0.70f); w.MountainCap = C(1f, 0.70f, 0.78f); w.SnowLine = 0.55f; w.MountainScale = 0.7f;
                    w.Trees = TreeStyle.Round; w.TreeDensity = 90; w.Foliage = C(1f, 0.45f, 0.72f); w.Trunk = C(0.38f, 0.22f, 0.30f); w.Crystals = false; w.Huts = false; w.Flowers = true;
                    w.HasRiver = false; w.Water = C(0.55f, 0.75f, 1f); w.Clouds = true; w.Snowfall = false; } },
                new Preset { Name = "3_tropical_lagoon_noon", SunEuler = new Vector3(55f, -20f, 0f), SunDisc = C(1f, 1f, 0.85f), Fov = 52f, Theme = w =>
                {
                    w.SkyTop = C(0.02f, 0.50f, 1f); w.SkyHorizon = C(0.70f, 0.95f, 1f); w.FogColor = C(0.70f, 0.95f, 1f); w.FogStart = 30f; w.FogEnd = 170f;
                    w.SunColor = C(1f, 0.97f, 0.85f); w.SunIntensity = 1.4f; w.AmbientSky = C(0.65f, 0.90f, 1f); w.AmbientGround = C(0.55f, 0.50f, 0.35f);
                    w.Ground = C(1f, 0.90f, 0.62f); w.MountainRock = C(0.12f, 0.50f, 0.38f); w.MountainCap = C(0.30f, 0.70f, 0.40f); w.SnowLine = 0.80f; w.MountainScale = 0.6f;
                    w.Trees = TreeStyle.Palm; w.TreeDensity = 60; w.Foliage = C(0.10f, 0.62f, 0.25f); w.Trunk = C(0.60f, 0.40f, 0.22f); w.Crystals = false; w.Huts = true; w.Flowers = true;
                    w.HasRiver = false; w.Water = C(0.08f, 0.85f, 0.85f); w.Clouds = true; w.Snowfall = false; } },
                new Preset { Name = "4_enchanted_night_forest", SunEuler = new Vector3(40f, 150f, 0f), SunDisc = C(0.75f, 0.85f, 1f), Fov = 52f, Theme = w =>
                {
                    w.SkyTop = C(0.03f, 0.02f, 0.22f); w.SkyHorizon = C(0.10f, 0.55f, 0.65f); w.FogColor = C(0.10f, 0.28f, 0.45f); w.FogStart = 12f; w.FogEnd = 110f;
                    w.SunColor = C(0.55f, 0.65f, 1f); w.SunIntensity = 0.9f; w.AmbientSky = C(0.35f, 0.40f, 0.85f); w.AmbientGround = C(0.15f, 0.10f, 0.35f);
                    w.Ground = C(0.10f, 0.28f, 0.34f); w.MountainRock = C(0.12f, 0.12f, 0.38f); w.MountainCap = C(0.30f, 0.90f, 0.85f); w.GlowingCaps = true; w.SnowLine = 0.7f; w.MountainScale = 0.7f;
                    w.Trees = TreeStyle.Mushroom; w.TreeDensity = 70; w.Foliage = C(0.95f, 0.30f, 0.85f); w.Trunk = C(0.80f, 0.75f, 0.95f); w.Crystals = true; w.GlowingCrystals = true; w.CrystalColor = C(0.30f, 1f, 0.95f);
                    w.Huts = false; w.Flowers = false; w.HasRiver = false; w.Water = C(0.15f, 0.90f, 0.85f); w.WaterGlows = true; w.Clouds = false; w.Snowfall = false; } },
                new Preset { Name = "5_autumn_gold_hills", SunEuler = new Vector3(18f, 35f, 0f), SunDisc = C(1f, 0.70f, 0.30f), Fov = 52f, Theme = w =>
                {
                    w.SkyTop = C(0.20f, 0.35f, 0.75f); w.SkyHorizon = C(1f, 0.80f, 0.40f); w.FogColor = C(1f, 0.82f, 0.50f); w.FogStart = 18f; w.FogEnd = 140f;
                    w.SunColor = C(1f, 0.75f, 0.40f); w.SunIntensity = 1.45f; w.AmbientSky = C(0.95f, 0.75f, 0.60f); w.AmbientGround = C(0.45f, 0.30f, 0.20f);
                    w.Ground = C(0.80f, 0.60f, 0.25f); w.MountainRock = C(0.55f, 0.30f, 0.25f); w.MountainCap = C(0.95f, 0.65f, 0.25f); w.SnowLine = 0.7f; w.MountainScale = 0.7f;
                    w.Trees = TreeStyle.RoundAndPine; w.TreeDensity = 110; w.Foliage = C(0.95f, 0.38f, 0.10f); w.Trunk = C(0.35f, 0.20f, 0.12f); w.Crystals = false; w.Huts = true; w.Flowers = false;
                    w.HasRiver = false; w.Water = C(0.40f, 0.65f, 0.85f); w.Clouds = true; w.Snowfall = false; } },
                new Preset { Name = "6_pastel_sky_islands", SunEuler = new Vector3(25f, -40f, 0f), SunDisc = C(1f, 0.9f, 0.75f), Fov = 52f, Theme = w =>
                {
                    w.SkyTop = C(0.42f, 0.50f, 1f); w.SkyHorizon = C(1f, 0.82f, 0.92f); w.FogColor = C(1f, 0.85f, 0.95f); w.FogStart = 25f; w.FogEnd = 160f;
                    w.SunColor = C(1f, 0.92f, 0.82f); w.SunIntensity = 1.3f; w.AmbientSky = C(0.85f, 0.85f, 1f); w.AmbientGround = C(0.70f, 0.60f, 0.85f);
                    w.Ground = C(0.62f, 0.90f, 0.70f); w.MountainRock = C(0.70f, 0.58f, 0.92f); w.MountainCap = C(0.55f, 0.92f, 0.62f); w.MountainScale = 0.7f; w.FloatingIslands = true;
                    w.Trees = TreeStyle.Round; w.TreeDensity = 50; w.Foliage = C(0.30f, 0.85f, 0.65f); w.Trunk = C(0.60f, 0.40f, 0.50f); w.Crystals = true; w.GlowingCrystals = false; w.CrystalColor = C(1f, 0.70f, 0.95f);
                    w.Huts = false; w.Flowers = true; w.HasRiver = false; w.Clouds = true; w.Snowfall = false; } },
            };

            // Tall phone window.
            var area = new EnvironmentBuilder.Area
            {
                Center = new Vector3(0f, 0f, 24f), HalfWidth = 36f, HalfDepth = 30f, Seed = 5, MountainsMostlyBehind = true,
                KeepClear = p => (Mathf.Abs(p.x) < 4.5f + p.z * 0.07f && p.z < 30f) || p.z < -4f,
            };
            var river = new List<Vector3>();
            for (int i = 0; i <= 12; i++) river.Add(new Vector3(Mathf.Lerp(-60f, 60f, i / 12f), 0f, 9f + Mathf.Sin(i * 0.8f) * 3f));
            area.River = river;

            foreach (Preset pr in presets)
            {
                WorldData w = WorldData.CreateDefault(0);
                w.WorldIndex = 0; w.SceneSeed = 3;
                pr.Theme(w);
                _env.ApplyAtmosphere(w);
                _env.Sun.transform.rotation = Quaternion.Euler(pr.SunEuler);
                _env.Sun.shadowStrength = 0.75f;
                Transform root = _env.BuildScenery(transform, w, area);
                bool isl = pr.Name.Contains("islands");
                _cam.transform.position = new Vector3(0f, isl ? 7f : 2.4f, -12f);
                _cam.transform.rotation = Quaternion.Euler(isl ? 1f : -6f, 0f, 0f);
                _cam.fieldOfView = pr.Fov;
                _cam.clearFlags = CameraClearFlags.SolidColor;

                // sun disc + glow, where the light comes from
                Vector3 toSun = -(Quaternion.Euler(pr.SunEuler) * Vector3.forward);
                var sun = new GameObject("SunDisc");
                sun.transform.SetParent(_cam.transform, false);
                sun.transform.position = _cam.transform.position + toSun.normalized * 300f;
                sun.transform.rotation = _cam.transform.rotation;
                var mf = sun.AddComponent<MeshFilter>();
                var q = new Mesh();
                q.vertices = new[] { new Vector3(-.5f, -.5f, 0), new Vector3(-.5f, .5f, 0), new Vector3(.5f, .5f, 0), new Vector3(.5f, -.5f, 0) };
                q.uv = new[] { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
                q.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                mf.sharedMesh = q;
                var mr = sun.AddComponent<MeshRenderer>();
                Color d = pr.SunDisc; d.a = 0.55f;
                mr.sharedMaterial = _mat.Transparent(d, TextureFactory.SoftDot, "sunglow" + pr.Name);
                sun.transform.localScale = Vector3.one * 260f;
                mr.sharedMaterial.renderQueue = 1500;
                if (pr.SunEuler.x > 30f) { }

                var clouds = SkyClouds(pr);
                yield return null; yield return null;
                yield return new WaitForSecondsRealtime(0.6f);
                yield return new WaitForEndOfFrame();
                Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture(2);
                File.WriteAllBytes(Path.Combine(_dir, "bg_" + pr.Name + ".png"), tex.EncodeToPNG());
                Destroy(tex);
                Debug.Log("[BackdropShowcase] " + pr.Name);
                Destroy(sun); Destroy(clouds);
                Destroy(root.gameObject);
                yield return null;
            }
            Application.Quit();
        }
    }
}
