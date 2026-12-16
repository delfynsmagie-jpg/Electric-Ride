using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ElectricRide.EditorTools
{
    /// <summary>
    /// Reproducible Android build used by CI:
    ///   Unity -batchmode -quit -buildTarget Android -executeMethod ElectricRide.EditorTools.AndroidBuilder.Build
    /// Environment: ER_VERSION (0.1.42), ER_VERSION_CODE (42), ER_BUILD_DIR, ER_AAB=1 for a Play Store bundle,
    /// ER_KEYSTORE_PATH / ER_KEYSTORE_PASS / ER_KEY_ALIAS / ER_KEY_PASS for release signing (otherwise debug key).
    /// </summary>
    public static class AndroidBuilder
    {
        static string Env(string key, string fallback)
        {
            string v = Environment.GetEnvironmentVariable(key);
            return string.IsNullOrEmpty(v) ? fallback : v;
        }

        [MenuItem("Electric Ride/Build Android APK")]
        public static void Build()
        {
            int code = 0;
            try
            {
                string version = Env("ER_VERSION", "0.1.0");
                int versionCode = int.TryParse(Env("ER_VERSION_CODE", "1"), out var vc) ? vc : 1;
                bool aab = Env("ER_AAB", "0") == "1";
                string outDir = Env("ER_BUILD_DIR", "Builds/Android");
                Directory.CreateDirectory(outDir);

                PlayerSettings.bundleVersion = version;
                PlayerSettings.Android.bundleVersionCode = versionCode;
                EditorUserBuildSettings.buildAppBundle = aab;

                string keystore = Env("ER_KEYSTORE_PATH", "");
                if (!string.IsNullOrEmpty(keystore) && File.Exists(keystore))
                {
                    PlayerSettings.Android.useCustomKeystore = true;
                    PlayerSettings.Android.keystoreName = keystore;
                    PlayerSettings.Android.keystorePass = Env("ER_KEYSTORE_PASS", "");
                    PlayerSettings.Android.keyaliasName = Env("ER_KEY_ALIAS", "");
                    PlayerSettings.Android.keyaliasPass = Env("ER_KEY_PASS", "");
                    Debug.Log("[Build] Signing: the project's fixed key (updates install over the game)");
                }
                else
                {
                    PlayerSettings.Android.useCustomKeystore = false;
                    Debug.Log("[Build] Signing: temporary debug key (no ANDROID_SIGNING secret)");
                }
                // the in-game updater reads GitHub
                PlayerSettings.Android.forceInternetPermission = true;

                string file = Path.Combine(outDir, $"ElectricRide-{version}.{(aab ? "aab" : "apk")}");
                var options = new BuildPlayerOptions
                {
                    scenes = new[] { ProjectBootstrap.ScenePath },
                    locationPathName = file,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None
                };
                BuildReport report = BuildPipeline.BuildPlayer(options);
                var summary = report.summary;
                Debug.Log($"[Build] Result: {summary.result}, size: {summary.totalSize / (1024f * 1024f):0.0} MB, " +
                          $"time: {summary.totalTime}, errors: {summary.totalErrors}, file: {file}");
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
