// Sustituto de PostFX (depende de URP, que no está en las referencias de comprobación).
namespace TaxiDriver
{
    public static class PostFX
    {
        public static void Apply(GraphicsQuality q) { }
        public static void SetupCamera(UnityEngine.Camera cam, GraphicsQuality q, bool covered = false) { }
    }
}
