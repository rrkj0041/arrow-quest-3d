using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ArrowQuest.EditorTools
{
    // Local-only helper (not committed): uncompressed WebGL build for static hosting.
    public static class LocalWebGLUncompressed
    {
        public static void Build()
        {
            ProjectSetup.ConfigurePlayer();
            if (!File.Exists(ProjectSetup.ScenePath)) ProjectSetup.Run();
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.dataCaching = false;
            PlayerSettings.WebGL.debugSymbolMode = WebGLDebugSymbolMode.Off;
            PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.None;
            PlayerSettings.stripEngineCode = true;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.WebGL, ManagedStrippingLevel.High);
            EditorUserBuildSettings.development = false;
            EditorUserBuildSettings.SetPlatformSettings("WebGL", "CodeOptimization", "DiskSize");

            Directory.CreateDirectory(@"E:\ArrowQuestWebGL");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = @"E:\ArrowQuestWebGL",
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            });
            Debug.Log("[LocalWebGL] result=" + report.summary.result + " size=" + report.summary.totalSize);
            EditorApplication.Exit(report.summary.result == BuildResult.Succeeded ? 0 : 1);
        }
    }
}
