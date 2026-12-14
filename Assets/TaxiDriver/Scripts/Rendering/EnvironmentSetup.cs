using UnityEngine;
using UnityEngine.Rendering;

namespace TaxiDriver
{
    /// <summary>Sol, cielo, niebla de distancia y calidad gráfica según el ajuste del jugador.</summary>
    public static class EnvironmentSetup
    {
        public static Light Sun { get; private set; }

        public static void Apply(GraphicsQuality q)
        {
            if (Sun == null)
            {
                var go = new GameObject("Sol");
                Sun = go.AddComponent<Light>();
                Sun.type = LightType.Directional;
                go.transform.rotation = Quaternion.Euler(33f, -35f, 0f);
                Object.DontDestroyOnLoad(go);
            }
            Sun.color = new Color(1f, 0.93f, 0.81f);
            Sun.intensity = 1.52f;
            Sun.shadows = q == GraphicsQuality.Low ? LightShadows.Hard : LightShadows.Soft;
            Sun.shadowStrength = 0.85f;
            Sun.shadowBias = 0.04f; Sun.shadowNormalBias = 0.35f;
            RenderSettings.sun = Sun;

            var sky = Resources.Load<Material>("Materials/Sky");
            if (sky == null) { var sh = Shader.Find("Skybox/Procedural"); if (sh != null) sky = new Material(sh); }
            if (sky != null)
            {
                if (sky.HasProperty("_SunSize")) sky.SetFloat("_SunSize", 0.035f);
                if (sky.HasProperty("_AtmosphereThickness")) sky.SetFloat("_AtmosphereThickness", 0.9f);
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", new Color(0.52f, 0.6f, 0.72f));
                if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", new Color(0.38f, 0.37f, 0.35f));
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", 1.25f);
                RenderSettings.skybox = sky;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.66f, 0.78f);
            RenderSettings.ambientEquatorColor = new Color(0.5f, 0.52f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.25f, 0.23f);
            RenderSettings.ambientIntensity = 1f;
            RenderSettings.reflectionIntensity = 0.9f;
            CarReflections.Apply(false);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.77f, 0.81f, 0.84f);
            RenderSettings.fogStartDistance = 48f;
            RenderSettings.fogEndDistance = q == GraphicsQuality.Low ? 360f : 540f;
            DynamicGI.UpdateEnvironment();

            QualitySettings.shadowDistance = q == GraphicsQuality.High ? 120f : q == GraphicsQuality.Medium ? 80f : 45f;
            QualitySettings.lodBias = q == GraphicsQuality.High ? 1.5f : 1f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = q == GraphicsQuality.Low ? 30 : 60;
            PostFX.Apply(q);
        }
    }
}
