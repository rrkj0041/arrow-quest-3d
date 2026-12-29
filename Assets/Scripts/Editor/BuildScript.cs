using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ArrowQuest.EditorTools
{
    /// <summary>
    /// Build entry points, usable from the menu or the command line:
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod ArrowQuest.EditorTools.BuildScript.BuildWebGL
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod ArrowQuest.EditorTools.BuildScript.BuildAndroidApk
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod ArrowQuest.EditorTools.BuildScript.BuildAndroidAab
    ///   Unity.exe -batchmode -quit -projectPath . -executeMethod ArrowQuest.EditorTools.BuildScript.BuildWindows
    /// Android release signing is read from environment variables (never stored in the project):
    ///   ARROWQUEST_KEYSTORE, ARROWQUEST_KEYSTORE_PASS, ARROWQUEST_KEY_ALIAS, ARROWQUEST_KEY_PASS
    /// Or set ARROWQUEST_SIGN_LATER=1 to build a debug-signed AAB and re-sign it elsewhere with
    /// tools/sign-aab.sh (keeps the upload key off the build machine).
    /// Without them, the debug keystore is used (fine for testing, not for Google Play).
    /// </summary>
    public static class BuildScript
    {
        private static bool _sampleBuild;
        private static string[] _oldDefs;

        [MenuItem("Arrow Quest/Build/WebGL", priority = 20)]
        public static void BuildWebGL() =>
            Build(BuildTarget.WebGL, "Builds/WebGL/ArrowQuest3D", () => { });

        [MenuItem("Arrow Quest/Build/Android APK (test)", priority = 21)]
        public static void BuildAndroidApk() =>
            Build(BuildTarget.Android, "Builds/Android/ArrowQuest3D.apk", () =>
            {
                EditorUserBuildSettings.buildAppBundle = false;
                ApplySigningFromEnvironment();
            });

        /// <summary>Test APK of the sample look under its own package id and name, so the installed Slinqo and its progress stay untouched.</summary>
        [MenuItem("Arrow Quest/Build/Android APK (Slinqo Sample)", priority = 24)]
        public static void BuildAndroidSampleApk()
        {
            _sampleBuild = true;
            string oldName = PlayerSettings.productName;
            string oldId = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.Android);
            try
            {
                PlayerSettings.productName = "Slinqo Sample";
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.slinqo.game.sample");
                PlayerSettings.GetScriptingDefineSymbols(NamedBuildTarget.Android, out string[] oldDefs);
                var withSample = new System.Collections.Generic.List<string>(oldDefs);
                if (!withSample.Contains("SLINQO_SAMPLE")) withSample.Add("SLINQO_SAMPLE");
                PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, withSample.ToArray());
                _oldDefs = oldDefs;
                Build(BuildTarget.Android, "Builds/Android/SlinqoSample.apk", () =>
                {
                    EditorUserBuildSettings.buildAppBundle = false;
                    ApplySigningFromEnvironment();
                });
            }
            finally
            {
                if (_oldDefs != null) PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, _oldDefs);
                _oldDefs = null;
                _sampleBuild = false;
                PlayerSettings.productName = oldName;
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, oldId);
            }
        }

        [MenuItem("Arrow Quest/Build/Android App Bundle (AAB, release)", priority = 22)]
        public static void BuildAndroidAab() =>
            Build(BuildTarget.Android, "Builds/Android/ArrowQuest3D.aab", () =>
            {
                EditorUserBuildSettings.buildAppBundle = true;
                bool signLater = Environment.GetEnvironmentVariable("ARROWQUEST_SIGN_LATER") == "1";
                if (!ApplySigningFromEnvironment() && !signLater)
                    throw new BuildFailedException("Release AAB needs the upload key: set ARROWQUEST_KEYSTORE, ARROWQUEST_KEYSTORE_PASS, ARROWQUEST_KEY_ALIAS and ARROWQUEST_KEY_PASS (see BUILD_GUIDE.md). Google Play rejects debug-signed bundles.");
            });

        [MenuItem("Arrow Quest/Build/Windows (desktop test)", priority = 23)]
        public static void BuildWindows() =>
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/ArrowQuest3D.exe", () => { });

        private static void Build(BuildTarget target, string location, Action prepare)
        {
            ProjectSetup.ConfigurePlayer();
            if (_sampleBuild)
            {
                // ConfigurePlayer resets the identity, so apply the sample identity after it.
                PlayerSettings.productName = "Slinqo Sample";
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.slinqo.game.sample");
            }
            if (!File.Exists(ProjectSetup.ScenePath)) ProjectSetup.Run();

            if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
            {
                Debug.LogError($"[ArrowQuest] {target} build support is not installed. Add the module in Unity Hub > Installs > (version) > Add modules.");
                if (Application.isBatchMode) EditorApplication.Exit(2);
                return;
            }

            try
            {
                prepare();
            }
            catch (BuildFailedException e)
            {
                Debug.LogError("[ArrowQuest] " + e.Message);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                return;
            }
            string dir = Path.GetDirectoryName(location);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = location,
                target = target,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result == BuildResult.Succeeded)
            {
                Debug.Log($"[ArrowQuest] {target} build succeeded: {location} ({summary.totalSize / (1024f * 1024f):F1} MB) in {summary.totalTime}");
            }
            else
            {
                Debug.LogError($"[ArrowQuest] {target} build {summary.result} with {summary.totalErrors} error(s).");
                if (Application.isBatchMode) EditorApplication.Exit(1);
            }
        }

        /// <summary>Returns true when a release keystore was configured from the environment.</summary>
        private static bool ApplySigningFromEnvironment()
        {
            string keystore = Environment.GetEnvironmentVariable("ARROWQUEST_KEYSTORE");
            if (string.IsNullOrEmpty(keystore))
            {
                PlayerSettings.Android.useCustomKeystore = false;
                Debug.Log("[ArrowQuest] No ARROWQUEST_KEYSTORE set: signing with the debug keystore.");
                return false;
            }
            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystore;
            PlayerSettings.Android.keystorePass = Environment.GetEnvironmentVariable("ARROWQUEST_KEYSTORE_PASS") ?? "";
            PlayerSettings.Android.keyaliasName = Environment.GetEnvironmentVariable("ARROWQUEST_KEY_ALIAS") ?? "";
            PlayerSettings.Android.keyaliasPass = Environment.GetEnvironmentVariable("ARROWQUEST_KEY_PASS") ?? "";
            return true;
        }
    }
}
