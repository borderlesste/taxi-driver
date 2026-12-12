using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>
    /// Crea materiales URP en tiempo de ejecución clonando materiales base de Resources/Materials
    /// (los genera el asistente de configuración del editor, así los shaders se incluyen en el APK).
    /// </summary>
    public static class MaterialFactory
    {
        static Material baseLit, baseEmissive, baseGlass, baseUnlit, baseUnlitTransparent;
        // Identidad por propiedades, sin redondear colores ni convertir los ID de texturas a texto.
        static readonly Dictionary<(Color, float, float, Texture, Vector2?, Texture), Material> litCache = new();
        static readonly Dictionary<(Color, Texture, bool), Material> unlitCache = new();
        static readonly Dictionary<Color, Material> glassCache = new();

        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        static readonly int Smoothness = Shader.PropertyToID("_Smoothness");
        static readonly int Metallic = Shader.PropertyToID("_Metallic");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");
        static readonly int BumpMap = Shader.PropertyToID("_BumpMap");

        static Material Base(ref Material slot, string resource, string shaderName)
        {
            if (slot != null) return slot;
            slot = Resources.Load<Material>("Materials/" + resource);
            if (slot == null)
            {
                var sh = Shader.Find(shaderName);
                if (sh == null) sh = Shader.Find("Standard");
                slot = new Material(sh) { name = resource };
                Debug.LogWarning("Falta Resources/Materials/" + resource + ". Ejecuta Taxi-Driver > Configurar proyecto.");
            }
            return slot;
        }

        static Material LitBase => Base(ref baseLit, "BaseLit", "Universal Render Pipeline/Lit");
        static Material EmissiveBase => Base(ref baseEmissive, "BaseEmissive", "Universal Render Pipeline/Lit");
        static Material GlassBase => Base(ref baseGlass, "BaseGlass", "Universal Render Pipeline/Lit");
        static Material UnlitBase => Base(ref baseUnlit, "BaseUnlit", "Universal Render Pipeline/Unlit");
        static Material UnlitTransparentBase => Base(ref baseUnlitTransparent, "BaseUnlitTransparent", "Universal Render Pipeline/Unlit");

        public static Material Lit(Color color, float smoothness = 0.3f, float metallic = 0f, Texture tex = null, Vector2? tiling = null, Texture normal = null)
        {
            var key = (color, smoothness, metallic, tex, tiling, normal);
            if (litCache.TryGetValue(key, out var m)) return m;
            m = new Material(LitBase) { name = "Lit_" + litCache.Count };
            m.SetColor(BaseColor, color);
            m.color = color;
            m.SetFloat(Smoothness, smoothness);
            m.SetFloat(Metallic, metallic);
            if (tex != null)
            {
                m.SetTexture(BaseMap, tex);
                m.mainTexture = tex;
                if (tiling.HasValue) { m.SetTextureScale(BaseMap, tiling.Value); m.mainTextureScale = tiling.Value; }
            }
            if (normal != null && m.HasProperty(BumpMap))
            {
                m.SetTexture(BumpMap, normal);
                if (tiling.HasValue) m.SetTextureScale(BumpMap, tiling.Value);
                m.EnableKeyword("_NORMALMAP");
            }
            litCache[key] = m;
            return m;
        }

        /// <summary>Material con emisión (semáforos, faros, ventanas iluminadas). No se cachea: suele animarse.</summary>
        public static Material Emissive(Color baseColor, Color emission, Texture tex = null, Vector2? tiling = null)
        {
            var m = new Material(EmissiveBase);
            m.SetColor(BaseColor, baseColor);
            m.color = baseColor;
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            m.SetColor(EmissionColor, emission);
            if (tex != null)
            {
                m.SetTexture(BaseMap, tex);
                if (tiling.HasValue) m.SetTextureScale(BaseMap, tiling.Value);
                if (m.HasProperty("_EmissionMap")) { m.SetTexture("_EmissionMap", tex); if (tiling.HasValue) m.SetTextureScale("_EmissionMap", tiling.Value); }
            }
            return m;
        }

        public static void SetEmission(Material m, Color emission)
        {
            if (m != null) m.SetColor(EmissionColor, emission);
        }

        public static Material Glass(Color tint, float alpha = 0.45f)
        {
            tint.a = alpha;
            if (glassCache.TryGetValue(tint, out var m)) return m;
            m = new Material(GlassBase);
            m.SetColor(BaseColor, tint);
            m.SetFloat(Smoothness, 0.95f);
            glassCache[tint] = m;
            return m;
        }

        public static Material Unlit(Color color, Texture tex = null, bool transparent = false)
        {
            var key = (color, tex, transparent);
            if (unlitCache.TryGetValue(key, out var m)) return m;
            m = new Material(transparent ? UnlitTransparentBase : UnlitBase);
            m.SetColor(BaseColor, color);
            m.color = color;
            if (tex != null) { m.SetTexture(BaseMap, tex); m.mainTexture = tex; }
            unlitCache[key] = m;
            return m;
        }

        /// <summary>Cambia el color de un material del modelo glTF (glTFast usa baseColorFactor).</summary>
        public static void Tint(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("baseColorFactor")) m.SetColor("baseColorFactor", c);
            if (m.HasProperty(BaseColor)) m.SetColor(BaseColor, c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }
    }
}
