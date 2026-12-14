using UnityEngine;
using UnityEngine.Rendering;

namespace TaxiDriver
{
    /// <summary>Entornos especulares para URP Lit. Se generan una vez, sin cámaras ni sondas en tiempo real.</summary>
    public static class CarReflections
    {
        // Siete niveles de detalle para la rugosidad de Lit. 256 KiB por entorno en RGBAHalf.
        const int Size = 64;
        static Cubemap streetMap, studioMap;

        public static void Apply(bool studio)
        {
            var map = studio ? studioMap : streetMap;
            if (map == null)
            {
                map = Create(studio);
                if (studio) studioMap = map;
                else streetMap = map;
            }
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
#if UNITY_6000_0_OR_NEWER
            RenderSettings.customReflectionTexture = map;
#else
            RenderSettings.customReflection = map;
#endif
        }

        static Cubemap Create(bool studio)
        {
            bool hdr = SystemInfo.SupportsTextureFormat(TextureFormat.RGBAHalf);
            var map = new Cubemap(Size, hdr ? TextureFormat.RGBAHalf : TextureFormat.RGBA32, true)
            {
                name = studio ? "Reflejos de estudio" : "Reflejos de avenida",
                filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp
            };
            var light = RenderSettings.sun;
            var sun = light != null ? -light.transform.forward : new Vector3(0.481f, 0.545f, -0.687f).normalized;
            var pixels = new Color[Size * Size];
            for (int i = 0; i < 6; i++)
            {
                var face = (CubemapFace)i;
                for (int y = 0; y < Size; y++)
                for (int x = 0; x < Size; x++)
                {
                    var ray = Direction(face, (2f * x + 1f) / Size - 1f, (2f * y + 1f) / Size - 1f);
                    var radiance = studio ? Studio(ray) : Street(ray, sun);
                    // La alternativa LDR guarda los colores en sRGB y conserva el tono de los brillos.
                    if (!hdr) radiance = (radiance / Mathf.Max(1f, radiance.maxColorComponent)).gamma;
                    radiance.a = 1f;
                    pixels[y * Size + x] = radiance;
                }
                map.SetPixels(pixels, face);
            }
            map.Apply(updateMipmaps: true, makeNoLongerReadable: true);
            return map;
        }

        // Bases de muestreo de las seis caras del cubo. El eje vertical de las caras laterales apunta a -Y.
        static Vector3 Direction(CubemapFace face, float u, float v)
        {
            Vector3 ray = face switch
            {
                CubemapFace.PositiveX => new Vector3(1, -v, -u),
                CubemapFace.NegativeX => new Vector3(-1, -v, u),
                CubemapFace.PositiveY => new Vector3(u, 1, v),
                CubemapFace.NegativeY => new Vector3(u, -1, -v),
                CubemapFace.PositiveZ => new Vector3(u, -v, 1),
                _ => new Vector3(-u, -v, -1)
            };
            return ray.normalized;
        }

        static Color Street(Vector3 ray, Vector3 sun)
        {
            float x = Mathf.Abs(ray.x), z = Mathf.Abs(ray.z);
            float distance = Mathf.Max(x, z);
            if (ray.y < -0.08f * distance)
            {
                float curb = Mathf.Clamp01(1f - Mathf.Abs(ray.y + 0.135f * distance) * 25f);
                return new Color(0.064f, 0.068f, 0.074f) * (1.7f + ray.y + 2.4f * curb);
            }

            // Intersección con cuatro hileras de fachadas. Dejar las esquinas libres para las bocacalles.
            if (ray.y < 0.69f * distance)
            {
                float u = (x > z ? ray.z : ray.x) / distance;
                float v = ray.y / distance + 0.08f;
                int row = x > z ? (ray.x > 0 ? 0 : 1) : (ray.z > 0 ? 2 : 3);
                float facade = (u + 1f) * 3.5f;
                int block = Mathf.FloorToInt(facade);
                float seed = Compat.Hash01(block, row, 34);
                float height = 0.23f + 0.13f * Mathf.Floor(seed * 4f);
                if (Mathf.Abs(u) < 0.94f && v < height && (row < 2 || block != 3))
                {
                    float pane = Mathf.Repeat(facade * 3f, 1f);
                    float floor = Mathf.Repeat(v / 0.13f, 1f);
                    if (pane > 0.16f && pane < 0.84f && floor > 0.17f && floor < 0.81f)
                    {
                        float glint = Compat.Hash01(Mathf.FloorToInt(facade * 3f), Mathf.FloorToInt(v / 0.13f), row);
                        return glint > 0.944f ? new Color(2.25f, 2.08f, 1.75f)
                            : new Color(0.09f, 0.154f, 0.205f) * (0.4f + glint);
                    }
                    float exposure = row == 1 || row == 2 ? 0.82f : 0.36f;
                    return Color.Lerp(new Color(0.26f, 0.31f, 0.35f), new Color(0.91f, 0.79f, 0.62f), seed) * exposure;
                }
            }

            var sky = Color.Lerp(new Color(1.45f, 1.61f, 1.79f), new Color(0.18f, 0.41f, 0.84f),
                Mathf.Sqrt(Mathf.Clamp01(ray.y)));
            float gap = 1f - Mathf.Clamp01(Vector3.Dot(ray, sun));
            float disc = Mathf.Clamp01(1f - 1150f * gap);
            return sky + new Color(1f, 0.89f, 0.72f) * (18f * disc * disc + 1.42f / (1f + 40f * gap));
        }

        // Panel rectangular con penumbra. Las bandas largas dibujan las curvas de la chapa al girar.
        static float Panel(float u, float v, float width, float height) =>
            Mathf.Clamp01(0.5f + 13f * Mathf.Min(width - Mathf.Abs(u), height - Mathf.Abs(v)));

        static Color Studio(Vector3 ray)
        {
            float wall = Mathf.Clamp01(1f - Mathf.Abs(ray.y - 0.09f) * 1.65f);
            var baseLight = Color.Lerp(new Color(0.025f, 0.03f, 0.041f), new Color(0.39f, 0.44f, 0.52f), wall * wall);
            if (ray.y > 0.64f)
            {
                float x = ray.x / ray.y, z = ray.z / ray.y;
                float strip = Panel(Mathf.Abs(x) - 0.37f, z, 0.12f, 0.83f);
                return baseLight + new Color(3.9f, 4.15f, 4.45f) * strip;
            }
            if (ray.y < -0.22f) return baseLight;

            bool side = Mathf.Abs(ray.x) > Mathf.Abs(ray.z);
            float inv = 1f / Mathf.Max(Mathf.Abs(ray.x), Mathf.Abs(ray.z));
            float u = (side ? ray.z : ray.x) * inv, v = ray.y * inv;
            float key = Panel(u, v - 0.52f, side ? 0.72f : 0.53f, 0.105f);
            float rim = Panel(Mathf.Abs(u) - 0.8f, v - 0.14f, 0.054f, 0.29f);
            return baseLight + new Color(5.6f, 5.35f, 5.02f) * (key * (ray.x > 0 ? 1f : 0.64f))
                + new Color(1.75f, 2.28f, 3.1f) * rim;
        }
    }
}
