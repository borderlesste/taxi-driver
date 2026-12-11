#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TaxiDriver.EditorTools
{
    /// <summary>
    /// Compila el APK de Android.
    /// Desde el editor: menú Taxi-Driver > Compilar APK.
    /// Desde la línea de comandos:
    ///   Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod TaxiDriver.EditorTools.BuildAndroid.Build
    /// Resultado: Builds/TaxiDriver.apk (o Builds/TaxiDriver.aab con -aab).
    /// </summary>
    public static class BuildAndroid
    {
        [MenuItem("Taxi-Driver/Compilar APK")]
        public static void BuildFromMenu() => DoBuild(false, false);

        [MenuItem("Taxi-Driver/Compilar AAB (Google Play)")]
        public static void BuildAabFromMenu() => DoBuild(true, false);

        /// <summary>Punto de entrada para -executeMethod (CI).</summary>
        public static void Build()
        {
            bool aab = Array.IndexOf(Environment.GetCommandLineArgs(), "-aab") >= 0;
            DoBuild(aab, true);
        }

        static void DoBuild(bool aab, bool exitOnFinish)
        {
            ProjectSetup.Run();
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            EditorUserBuildSettings.buildAppBundle = aab;

            Directory.CreateDirectory("Builds");
            string output = Path.Combine("Builds", aab ? "TaxiDriver.aab" : "TaxiDriver.apk");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.unity" },
                locationPathName = output,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };
            BuildReport report = BuildPipeline.BuildPlayer(options);
            var s = report.summary;
            Debug.Log($"Taxi-Driver: compilación {s.result}. {s.totalErrors} errores, {s.totalSize / (1024 * 1024)} MB → {output}");
            if (exitOnFinish) EditorApplication.Exit(s.result == BuildResult.Succeeded ? 0 : 1);
            else if (s.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(output);
        }
    }
}
#endif
