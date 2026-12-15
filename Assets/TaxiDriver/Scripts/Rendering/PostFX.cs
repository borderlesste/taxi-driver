using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TaxiDriver
{
    /// <summary>Posprocesado URP (tonemapping ACES, bloom de luces, color y viñeta) y escalado de resolución en móvil.</summary>
    public static class PostFX
    {
        static Volume volume;

        public static void Apply(GraphicsQuality q)
        {
            if (volume == null)
            {
                var go = new GameObject("Posprocesado");
                Object.DontDestroyOnLoad(go);
                volume = go.AddComponent<Volume>();
                volume.isGlobal = true;
                var profile = ScriptableObject.CreateInstance<VolumeProfile>();
                volume.sharedProfile = profile;

                var tone = profile.Add<Tonemapping>(true);
                tone.mode.Override(TonemappingMode.ACES);

                var bloom = profile.Add<Bloom>(true);
                bloom.threshold.Override(1.05f);
                bloom.intensity.Override(0.55f);
                bloom.scatter.Override(0.65f);

                var color = profile.Add<ColorAdjustments>(true);
                color.postExposure.Override(0.25f);
                color.contrast.Override(12f);
                color.saturation.Override(6f);

                var wb = profile.Add<WhiteBalance>(true);
                wb.temperature.Override(4f);

                var vig = profile.Add<Vignette>(true);
                vig.intensity.Override(0.18f);
                vig.smoothness.Override(0.45f);
            }
            volume.enabled = q != GraphicsQuality.Low;

            var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                urp.renderScale = q == GraphicsQuality.High ? 1f : q == GraphicsQuality.Medium ? 0.85f : 0.7f;
                urp.msaaSampleCount = q == GraphicsQuality.High ? 4 : q == GraphicsQuality.Medium ? 2 : 1;
                urp.shadowDistance = QualitySettings.shadowDistance;
            }
        }

        /// <summary>Activa el posprocesado en una cámara URP.</summary>
        public static void SetupCamera(Camera cam, GraphicsQuality q, bool covered = false)
        {
            var data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = !covered && q != GraphicsQuality.Low;
            data.antialiasing = covered || q == GraphicsQuality.Low ? AntialiasingMode.None : AntialiasingMode.FastApproximateAntialiasing;
            data.renderShadows = !covered;
        }
    }
}
