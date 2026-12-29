using System;
using System.IO;
using System.Reflection;
using ArrowQuest.Audio;
using ArrowQuest.Core;
using ArrowQuest.Data;
using ArrowQuest.Monetization;
using ArrowQuest.Progression;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
#if ARROWQUEST_URP
using UnityEngine.Rendering.Universal;
#endif
using UnityEditor.Build;

namespace ArrowQuest.EditorTools
{
    /// <summary>
    /// One-click project configuration (runs automatically the first time the project is
    /// opened, and from the menu Arrow Quest > Run Project Setup):
    ///  1. Player settings: "Arrow Quest 3D", portrait, Android IL2CPP ARM64+ARMv7, min SDK 24, WebGL template/compression
    ///  2. Input handling compatible with the classic Input Manager
    ///  3. URP asset created and assigned (if the URP package is installed)
    ///  4. TextMeshPro Essential Resources imported
    ///  5. Base materials and ScriptableObjects under Assets/Resources/ArrowQuest
    ///     (GameConfig, SoundSettings, AdsConfig, LevelDatabase, Worlds/World1..5)
    ///  6. Assets/Scenes/Main.unity with the GameBootstrapper, added to Build Settings
    /// Every step is idempotent and never overwrites assets that already exist.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        private const string MarkerPath = "ProjectSettings/ArrowQuestSetup.txt";
        private const int SetupVersion = 1;
        public const string ScenePath = "Assets/Scenes/Main.unity";
        private const string ResourcesDir = "Assets/Resources/ArrowQuest";
        private const string SettingsDir = "Assets/Settings";

        // Published on Google Play as an update of Slinqo (same package and upload key).
        public const string ProductName = "Slinqo";
        public const string CompanyName = "Slinqo";
        public const string DefaultPackageId = "com.slinqo.game";

        // Store release numbers. Raise both for every Google Play upload (versionCode must always grow).
        public const string ReleaseVersion = "2.2.0";
        public const int ReleaseVersionCode = 12; // 11 was 2.1.0; web Slinqo used 1 to 4; 10 was uploaded to the 2.0.0 closed-test draft
        // Google Play requires new apps and updates to target Android 16 (API 36) since 31 Aug 2026.
        public const int AndroidTargetSdk = 36;
        public const string AppIconPath = "Assets/Art/AppIcon.png";

        static ProjectSetup()
        {
            EditorApplication.delayCall += AutoRun;
        }

        private static void AutoRun()
        {
            if (Application.isBatchMode) return; // batch jobs call Run() explicitly
            if (File.Exists(MarkerPath) && File.ReadAllText(MarkerPath).Trim() == SetupVersion.ToString()) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            Run();
        }

        [MenuItem("Arrow Quest/Run Project Setup", priority = 0)]
        public static void Run()
        {
            Debug.Log("[ArrowQuest] Running project setup...");
            ConfigurePlayer();
            EnsureInputHandling();
            EnsureRenderPipeline();
            ImportTmpEssentials();
            CreateResourceAssets();
            CreateMainScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            File.WriteAllText(MarkerPath, SetupVersion.ToString());
            Debug.Log("[ArrowQuest] Project setup complete. Open Assets/Scenes/Main.unity and press Play.");
        }

        /// <summary>Command-line entry: -executeMethod ArrowQuest.EditorTools.ProjectSetup.RunBatch</summary>
        public static void RunBatch()
        {
            Run();
            if (Application.isBatchMode) EditorApplication.Exit(0);
        }

        // ------------------------------------------------------------------ 1. Player
        public static void ConfigurePlayer()
        {
            PlayerSettings.companyName = CompanyName;
            PlayerSettings.productName = ProductName;
            PlayerSettings.bundleVersion = ReleaseVersion;

            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.colorSpace = ColorSpace.Linear;

            NamedBuildTarget android = NamedBuildTarget.Android;
            // The package id must match the Play listing forever, so it is always forced here.
            PlayerSettings.SetApplicationIdentifier(android, DefaultPackageId);
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.ARMv7;
            if ((int)PlayerSettings.Android.minSdkVersion < 24) PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)24;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)AndroidTargetSdk;
            PlayerSettings.Android.bundleVersionCode = ReleaseVersionCode;
            ApplyAppIcon();
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, true);
            PlayerSettings.runInBackground = false;

            // WebGL: small download, works on simple static hosts (gzip with decompression fallback).
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.resizableWindow = true;
            // No 'Made with Unity' splash: the game shows its own splash screen.
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.WebGL.decompressionFallback = true;
            PlayerSettings.WebGL.dataCaching = true;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.defaultWebScreenWidth = 540;
            PlayerSettings.defaultWebScreenHeight = 960;
        }

        /// <summary>Uses Assets/Art/AppIcon.png (1024 px) as the default icon for every platform.</summary>
        private static void ApplyAppIcon()
        {
            if (!File.Exists(AppIconPath)) return;
            var importer = AssetImporter.GetAtPath(AppIconPath) as TextureImporter;
            if (importer != null && (importer.textureType != TextureImporterType.Default || importer.mipmapEnabled ||
                                     importer.textureCompression != TextureImporterCompression.Uncompressed))
            {
                importer.textureType = TextureImporterType.Default;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconPath);
            if (icon == null) return;
            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
        }

        // ------------------------------------------------------------------ 2. Input
        /// <summary>
        /// The game reads mouse/touch through the classic Input Manager. If the project is set to
        /// "Input System Package (New)" only, switch to "Both" (an editor restart is needed).
        /// </summary>
        private static void EnsureInputHandling()
        {
            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            SerializedProperty prop = so.FindProperty("activeInputHandler");
            if (prop != null && prop.intValue == 1)
            {
                prop.intValue = 2; // Both
                so.ApplyModifiedProperties();
                Debug.LogWarning("[ArrowQuest] Active Input Handling set to 'Both'. Please restart the Unity editor.");
            }
        }

        // ------------------------------------------------------------------ 3. URP
        private static void EnsureRenderPipeline()
        {
#if ARROWQUEST_URP
            if (GraphicsSettings.defaultRenderPipeline != null) return;
            EnsureFolder(SettingsDir);
            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, SettingsDir + "/ArrowQuest_UniversalRenderer.asset");
            UniversalRenderPipelineAsset urp = UniversalRenderPipelineAsset.Create(rendererData);
            urp.msaaSampleCount = 2;
            urp.shadowDistance = 30f;
            urp.supportsHDR = false;
            AssetDatabase.CreateAsset(urp, SettingsDir + "/ArrowQuest_URP.asset");
            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);
            Debug.Log("[ArrowQuest] Created and assigned URP asset (Assets/Settings/ArrowQuest_URP.asset).");
#else
            Debug.Log("[ArrowQuest] URP package not installed: using the Built-in render pipeline (the game supports both).");
#endif
        }

        // ------------------------------------------------------------------ 4. TMP
        /// <summary>Imports TMP Essential Resources without the interactive dialog (via reflection, version-safe).</summary>
        private static void ImportTmpEssentials()
        {
            if (File.Exists("Assets/TextMesh Pro/Resources/TMP Settings.asset") || Resources.Load("TMP Settings") != null) return;

            // Preferred: import the essentials package directly. Non-interactive ImportPackage runs
            // synchronously, so it also finishes inside batch-mode jobs.
            foreach (string pkg in new[] { "Packages/com.unity.ugui", "Packages/com.unity.textmeshpro" })
            {
                var info = UnityEditor.PackageManager.PackageInfo.FindForAssetPath(pkg);
                if (info == null) continue;
                string file = Path.Combine(info.resolvedPath, "Package Resources", "TMP Essential Resources.unitypackage");
                if (!File.Exists(file)) continue;
                AssetDatabase.ImportPackage(file, false);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                Debug.Log("[ArrowQuest] Imported TextMeshPro Essential Resources from " + info.name);
                return;
            }

            foreach (Assembly asm in AppDomain.CurrentDomain.GetAssemblies())
            {
                Type t = asm.GetType("TMPro.TMP_PackageResourceImporter");
                if (t == null) continue;
                MethodInfo m = t.GetMethod("ImportResources", BindingFlags.Public | BindingFlags.Static);
                if (m != null && m.GetParameters().Length == 3)
                {
                    m.Invoke(null, new object[] { true, false, false });
                    Debug.Log("[ArrowQuest] Imported TextMeshPro Essential Resources.");
                    return;
                }
            }
            Debug.LogWarning("[ArrowQuest] Please import TMP Essentials: Window > TextMeshPro > Import TMP Essential Resources.");
        }

        // ------------------------------------------------------------------ 5. Assets
        private static void CreateResourceAssets()
        {
            EnsureFolder(ResourcesDir);
            bool urp = GraphicsSettings.defaultRenderPipeline != null;
            CreateMaterial(ResourcesDir + "/LitBase.mat", urp ? "Universal Render Pipeline/Lit" : "Standard");
            CreateMaterial(ResourcesDir + "/UnlitBase.mat", urp ? "Universal Render Pipeline/Unlit" : "Unlit/Color");
            CreateMaterial(ResourcesDir + "/UnlitTransparent.mat", "Sprites/Default");

            CreateAsset<GameConfig>(ResourcesDir + "/GameConfig.asset");
            CreateAsset<AdsConfig>(ResourcesDir + "/AdsConfig.asset");
            CreateAsset<SoundSettings>(ResourcesDir + "/SoundSettings.asset");

            string dbPath = ResourcesDir + "/LevelDatabase.asset";
            if (AssetDatabase.LoadAssetAtPath<LevelDatabase>(dbPath) == null)
            {
                var db = ScriptableObject.CreateInstance<LevelDatabase>();
                db.Levels = LevelCatalog.BuildAll();
                AssetDatabase.CreateAsset(db, dbPath);
            }

            EnsureFolder(ResourcesDir + "/Worlds");
            for (int i = 0; i < LevelCatalog.WorldCount; i++)
            {
                string path = $"{ResourcesDir}/Worlds/World{i + 1}.asset";
                if (AssetDatabase.LoadAssetAtPath<WorldData>(path) == null)
                    AssetDatabase.CreateAsset(WorldData.CreateDefault(i), path);
            }
        }

        private static void CreateMaterial(string path, string shaderName)
        {
            var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                Debug.LogWarning($"[ArrowQuest] Shader '{shaderName}' not found for {path}");
                return;
            }
            if (existing != null)
            {
                if (existing.shader != shader)
                {
                    existing.shader = shader; // pipeline changed: keep material in sync
                    EditorUtility.SetDirty(existing);
                }
                return;
            }
            AssetDatabase.CreateAsset(new Material(shader), path);
        }

        private static void CreateAsset<T>(string path) where T : ScriptableObject
        {
            if (AssetDatabase.LoadAssetAtPath<T>(path) != null) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<T>(), path);
        }

        // ------------------------------------------------------------------ 6. Scene
        private static void CreateMainScene()
        {
            if (!File.Exists(ScenePath))
            {
                EnsureFolder("Assets/Scenes");
                if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var go = new GameObject("ArrowQuest Bootstrapper");
                go.AddComponent<GameBootstrapper>();
                EditorSceneManager.SaveScene(scene, ScenePath);
                Debug.Log("[ArrowQuest] Created " + ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
