#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TaxiDriver.EditorTools
{
    /// <summary>
    /// Deja el proyecto listo para compilar en Android la primera vez que se abre en Unity:
    /// URP, materiales base (para que sus shaders entren en el APK), tema de UI Toolkit,
    /// escena principal y ajustes del reproductor. Se puede repetir desde el menú Taxi-Driver.
    /// </summary>
    [InitializeOnLoad]
    public static class ProjectSetup
    {
        const string Root = "Assets/TaxiDriver";
        const string Settings = Root + "/Settings";
        const string Mats = Root + "/Resources/Materials";
        const string UiDir = Root + "/Resources/UI";
        const string ScenePath = "Assets/Scenes/Main.unity";
        const string DoneKey = "TaxiDriver.SetupDone.v1";

        static ProjectSetup()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isBatchMode) return;               // en CI lo llama BuildAndroid
                if (!SessionState.GetBool(DoneKey, false) && NeedsSetup())
                    Run();
                SessionState.SetBool(DoneKey, true);
            };
        }

        static bool NeedsSetup() =>
            !File.Exists(ScenePath) || !File.Exists(Mats + "/BaseLit.mat") ||
            !File.Exists(Settings + "/TaxiDriver_Post.asset") || GraphicsSettings.defaultRenderPipeline == null;

        [MenuItem("Taxi-Driver/Configurar proyecto")]
        public static void Run()
        {
            EnsureFolder(Settings); EnsureFolder(Mats); EnsureFolder(UiDir); EnsureFolder("Assets/Scenes");
            var urp = SetupUrp();
            CreateMaterials();
            CreateTheme();
            SetupPlayer();
            CreateScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("Taxi-Driver: proyecto configurado (URP: " + (urp != null ? urp.name : "ninguno") + ").");
        }

        // ---------------- URP ----------------
        static UniversalRenderPipelineAsset SetupUrp()
        {
            string assetPath = Settings + "/TaxiDriver_URP.asset";
            string rendererPath = Settings + "/TaxiDriver_Renderer.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            EnsurePostProcessData(renderer);
            ConfigureGrading(renderer);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(renderer);
                urp.name = "TaxiDriver_URP";
                AssetDatabase.CreateAsset(urp, assetPath);
            }
            urp.supportsHDR = true;
            urp.colorGradingMode = ColorGradingMode.HighDynamicRange;
            urp.colorGradingLutSize = 48;
            // El sol es la única luz de la escena. Los faros y señales son emisivos.
            var settings = new SerializedObject(urp);
            var additional = settings.FindProperty("m_AdditionalLightsRenderingMode");
            if (additional != null)
            {
                additional.intValue = (int)LightRenderingMode.Disabled;
                settings.ApplyModifiedPropertiesWithoutUndo();
            }
            urp.useSRPBatcher = true;
            urp.supportsCameraDepthTexture = false;
            urp.supportsCameraOpaqueTexture = false;
            urp.msaaSampleCount = 2;
            urp.shadowDistance = 60f;
            urp.renderScale = 1f;
            EditorUtility.SetDirty(urp);

            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);
            return urp;
        }

        // Trabajar sobre una copia. No modificar los recursos compartidos de URP.
        static void ConfigureGrading(UniversalRendererData renderer)
        {
            const string path = Settings + "/TaxiDriver_Post.asset";
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Shaders/StreetGrading.shader");
            if (shader == null || ShaderUtil.ShaderHasError(shader) || renderer.postProcessData == null)
                throw new System.InvalidOperationException("No se pudo configurar el color de la ciudad.");
            var post = AssetDatabase.LoadAssetAtPath<PostProcessData>(path);
            if (post == null)
            {
                post = Object.Instantiate(renderer.postProcessData);
                AssetDatabase.CreateAsset(post, path);
            }
            post.shaders.lutBuilderHdrPS = shader;
            renderer.postProcessData = post;
            EditorUtility.SetDirty(post);
            EditorUtility.SetDirty(renderer);
        }

        /// <summary>El posprocesado necesita PostProcessData en el renderer. Se busca el del paquete URP.</summary>
        static void EnsurePostProcessData(UniversalRendererData renderer)
        {
            if (renderer.postProcessData != null) return;
            PostProcessData data = null;
            // método interno en algunas versiones de URP
            var m = typeof(PostProcessData).GetMethod("GetDefaultPostProcessData",
                System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
            if (m != null) data = m.Invoke(null, null) as PostProcessData;
            if (data == null)
            {
                foreach (var guid in AssetDatabase.FindAssets("t:PostProcessData", new[] { "Packages/com.unity.render-pipelines.universal" }))
                {
                    data = AssetDatabase.LoadAssetAtPath<PostProcessData>(AssetDatabase.GUIDToAssetPath(guid));
                    if (data != null) break;
                }
            }
            if (data != null) { renderer.postProcessData = data; EditorUtility.SetDirty(renderer); }
            else Debug.LogWarning("Taxi-Driver: no se encontró PostProcessData; el posprocesado puede no verse.");
        }

        // ---------------- materiales base ----------------
        static void CreateMaterials()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (lit == null || unlit == null) { Debug.LogError("Taxi-Driver: no se encuentran los shaders de URP. ¿Está instalado el paquete URP?"); return; }

            MakeMat("BaseLit", lit, m => { m.SetFloat("_Smoothness", 0.3f); });
            MakeMat("BaseEmissive", lit, m =>
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            });
            MakeMat("BaseGlass", lit, m => { Transparent(m); m.SetFloat("_Smoothness", 0.95f); m.SetFloat("_Metallic", 0.1f); m.SetColor("_BaseColor", new Color(0.1f, 0.14f, 0.18f, 0.55f)); });
            MakeMat("BaseUnlit", unlit, m => { });
            MakeMat("BaseUnlitTransparent", unlit, Transparent);

            var skySh = Shader.Find("Skybox/Procedural");
            if (skySh != null)
                MakeMat("Sky", skySh, m =>
                {
                    m.SetFloat("_SunSize", 0.04f);
                    m.SetFloat("_AtmosphereThickness", 0.9f);
                    m.SetColor("_SkyTint", new Color(0.52f, 0.62f, 0.78f));
                    m.SetColor("_GroundColor", new Color(0.36f, 0.35f, 0.33f));
                    m.SetFloat("_Exposure", 1.15f);
                });

            // Que los shaders se incluyan siempre (tráfico, señales, glTF).
            AddAlwaysIncluded(lit); AddAlwaysIncluded(unlit);
            var gltf = Shader.Find("Shader Graphs/glTF-pbrMetallicRoughness");
            if (gltf != null) AddAlwaysIncluded(gltf);
        }

        static void MakeMat(string name, Shader sh, System.Action<Material> setup)
        {
            string path = Mats + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            else m.shader = sh;
            setup(m);
            EditorUtility.SetDirty(m);
        }

        static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        static void AddAlwaysIncluded(Shader shader)
        {
            var gs = AssetDatabase.LoadAssetAtPath<GraphicsSettings>("ProjectSettings/GraphicsSettings.asset");
            if (gs == null) return;
            var so = new SerializedObject(gs);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            if (arr == null) return;
            for (int i = 0; i < arr.arraySize; i++)
                if (arr.GetArrayElementAtIndex(i).objectReferenceValue == shader) return;
            arr.InsertArrayElementAtIndex(arr.arraySize);
            arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = shader;
            so.ApplyModifiedProperties();
        }

        // ---------------- tema UI Toolkit ----------------
        static void CreateTheme()
        {
            string path = UiDir + "/TaxiDriverTheme.tss";
            if (File.Exists(path)) return;
            File.WriteAllText(path, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(path);
        }

        // ---------------- reproductor ----------------
        static void SetupPlayer()
        {
            PlayerSettings.companyName = "TaxiDriver";
            PlayerSettings.productName = "Taxi-Driver";
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion == "0.1") PlayerSettings.bundleVersion = "0.1.0";
            var android = NamedBuildTarget.Android;
            // Mismo identificador de la versión 15, también al regenerar ProjectSettings en CI.
            if (Application.isBatchMode || string.IsNullOrEmpty(PlayerSettings.GetApplicationIdentifier(android)) ||
                PlayerSettings.GetApplicationIdentifier(android).StartsWith("com.DefaultCompany"))
                PlayerSettings.SetApplicationIdentifier(android, "com.TaxiDriver.TaxiDriver");
            PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.vulkanEnablePreTransform = true;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.forceInternetPermission = false;
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.055f, 0.067f, 0.086f);

            // El manejador de entrada (activeInputHandler) no se cambia aquí: el editor solo lo aplica
            // al reiniciarse, y cambiarlo justo antes de compilar hace que el editor y el APK compilen
            // con sistemas de entrada distintos ("script class layout is incompatible").
            // El código funciona con cualquiera de los dos (#if ENABLE_INPUT_SYSTEM / ENABLE_LEGACY_INPUT_MANAGER).
        }

        // ---------------- escena ----------------
        static void CreateScene()
        {
            if (!File.Exists(ScenePath))
            {
                var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                // Incluir la variante FOG_LINEAR para la ciudad que se crea en tiempo de ejecución.
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogStartDistance = 48f;
                RenderSettings.fogEndDistance = 540f;
                // La app crea todo en tiempo de ejecución (App.cs). Solo dejamos una cámara de arranque.
                var cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
                cam.tag = "MainCamera";
                cam.GetComponent<Camera>().clearFlags = CameraClearFlags.SolidColor;
                cam.GetComponent<Camera>().backgroundColor = new Color(0.055f, 0.067f, 0.086f);
                EditorSceneManager.SaveScene(scene, ScenePath);
            }
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            if (!Application.isBatchMode && SceneManager.GetActiveScene().path != ScenePath && !SceneManager.GetActiveScene().isDirty)
                EditorSceneManager.OpenScene(ScenePath);
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
#endif
