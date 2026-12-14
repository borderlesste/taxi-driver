#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TaxiDriver.EditorTools
{
    /// <summary>
    /// Compila la app de Android.
    /// Desde el editor: menú Taxi-Driver > Compilar APK / Compilar AAB.
    /// Desde la línea de comandos (CI):
    ///   Unity -batchmode -quit -projectPath . -buildTarget Android -executeMethod TaxiDriver.EditorTools.BuildAndroid.Build
    ///         [-tdBoth] [-aab] [-tdVersionCode N] [-tdVersionName X.Y.Z]
    ///         [-tdChecks] [-tdSigningDir directorio]
    /// Resultado: Builds/TaxiDriver.apk y/o Builds/TaxiDriver.aab.
    /// Sin -tdSigningDir ni -tdKeystore se firma con la llave de depuración (solo para probar).
    /// </summary>
    public static class BuildAndroid
    {
        [MenuItem("Taxi-Driver/Compilar APK")]
        public static void BuildFromMenu() => Run(false, false, false);

        [MenuItem("Taxi-Driver/Compilar AAB (Google Play)")]
        public static void BuildAabFromMenu() => Run(true, false, false);

        /// <summary>Punto de entrada para -executeMethod (CI).</summary>
        public static void Build()
        {
            bool both = HasArg("-tdBoth");
            bool aab = HasArg("-aab") || Arg("-androidExportType") == "androidAppBundle";
            Run(aab, both, true);
        }

        static void Run(bool aab, bool both, bool exitOnFinish)
        {
            ProjectSetup.Run();
            if (HasArg("-tdChecks"))
            {
                DynamicsChecks.Run();
                Debug.Log("DynamicsChecks OK");
                SportChecks.Run();
                TrafficChecks.Run();
                SaveChecks.Run();
            }
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.Android, BuildTarget.Android);
            ApplyVersionAndSigning();

            bool ok = both ? DoBuild(false) && DoBuild(true) : DoBuild(aab);
            if (exitOnFinish) EditorApplication.Exit(ok ? 0 : 1);
        }

        static bool DoBuild(bool aab)
        {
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
            if (!Application.isBatchMode && s.result == BuildResult.Succeeded) EditorUtility.RevealInFinder(output);
            return s.result == BuildResult.Succeeded;
        }

        /// <summary>Número de versión (debe subir en cada publicación) y llave de firma fija.</summary>
        static void ApplyVersionAndSigning()
        {
            if (int.TryParse(Arg("-tdVersionCode"), out int code) && code > 0)
                PlayerSettings.Android.bundleVersionCode = code;
            string name = Arg("-tdVersionName");
            if (!string.IsNullOrEmpty(name)) PlayerSettings.bundleVersion = name;

            bool fromDirectory = HasArg("-tdSigningDir");
            bool legacy = HasArg("-tdKeystore") || HasArg("-tdKeystorePass") ||
                          HasArg("-tdKeyAlias") || HasArg("-tdKeyAliasPass");
            if (fromDirectory || legacy)
            {
                if (fromDirectory && legacy)
                    throw new InvalidOperationException("Elige un único método de firma.");
                string dir = fromDirectory ? SigningArg("-tdSigningDir") : null;
                // Compatibilidad con el método local anterior. CI usa exclusivamente los archivos efímeros.
                string ks = dir == null ? SigningArg("-tdKeystore") : Path.Combine(dir, "upload.keystore");
                string Read(string file, string flag) => dir == null ? SigningArg(flag) : File.ReadAllText(Path.Combine(dir, file));
                string storePass = Read("store", "-tdKeystorePass");
                string alias = Read("alias", "-tdKeyAlias");
                string aliasPass = Read("pass", "-tdKeyAliasPass");
                if (!File.Exists(ks) || new FileInfo(ks).Length == 0 || string.IsNullOrEmpty(storePass) ||
                    string.IsNullOrWhiteSpace(alias) || string.IsNullOrEmpty(aliasPass))
                    throw new InvalidOperationException("Configuración de firma incompleta. Se cancela la compilación.");
                PlayerSettings.Android.useCustomKeystore = true;
                PlayerSettings.Android.keystoreName = Path.GetFullPath(ks);
                PlayerSettings.Android.keystorePass = storePass;
                PlayerSettings.Android.keyaliasName = alias;
                PlayerSettings.Android.keyaliasPass = aliasPass;
                Debug.Log("Taxi-Driver: firmando con la llave de publicación.");
            }
            else
            {
                PlayerSettings.Android.useCustomKeystore = false;
            }
            Debug.Log($"Taxi-Driver: versión {PlayerSettings.bundleVersion} (código {PlayerSettings.Android.bundleVersionCode}).");
        }

        static bool HasArg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

        static string SigningArg(string name)
        {
            string value = Arg(name);
            if (string.IsNullOrWhiteSpace(value) || value.StartsWith("-", StringComparison.Ordinal))
                throw new InvalidOperationException("Parámetro de firma incompleto. Usa -tdSigningDir para valores que empiecen por guion.");
            return value;
        }

        static string Arg(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
#endif
