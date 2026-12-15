using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ElectricRide.EditorTools
{
    /// <summary>
    /// Windows 64-bit build (Mono) used by CI, made from the Linux editor:
    ///   Unity -batchmode -quit -buildTarget Win64 -executeMethod ElectricRide.EditorTools.WindowsBuilder.Build
    /// Environment: ER_VERSION, ER_BUILD_DIR (default Builds/Windows).
    /// </summary>
    public static class WindowsBuilder
    {
        [MenuItem("Electric Ride/Build Windows")]
        public static void Build()
        {
            int code = 0;
            try
            {
                string version = Environment.GetEnvironmentVariable("ER_VERSION");
                if (string.IsNullOrEmpty(version)) version = "0.2.0";
                string outDir = Environment.GetEnvironmentVariable("ER_BUILD_DIR");
                if (string.IsNullOrEmpty(outDir)) outDir = "Builds/Windows";
                string folder = Path.Combine(outDir, "ElectricRide");
                Directory.CreateDirectory(folder);
                PlayerSettings.bundleVersion = version;
                PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
                PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
                PlayerSettings.resizableWindow = true;
                PlayerSettings.runInBackground = false;
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ProjectBootstrap.ScenePath },
                    locationPathName = Path.Combine(folder, "ElectricRide.exe"),
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                var summary = report.summary;
                Debug.Log($"[Build] Windows result: {summary.result}, size: {summary.totalSize / (1024f * 1024f):0.0} MB, " +
                          $"time: {summary.totalTime}, errors: {summary.totalErrors}");
                if (summary.result != BuildResult.Succeeded) code = 1;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                code = 1;
            }
            if (code != 0 && Application.isBatchMode) EditorApplication.Exit(code);
        }
    }
}
