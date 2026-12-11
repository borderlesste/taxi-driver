using System.Collections.Generic;
using UnityEngine;
using P = TaxiDriver.ProceduralTextures;

namespace TaxiDriver
{
    /// <summary>Iconos de la interfaz dibujados por código en blanco (se tiñen con unityBackgroundImageTintColor).</summary>
    public static class Icons
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();
        const int S = 96;

        public static Texture2D Get(string name)
        {
            if (cache.TryGetValue(name, out var t)) return t;
            var px = new Color32[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 0);
            var w = new Color32(255, 255, 255, 255);
            float c = S / 2f;
            switch (name)
            {
                case "play": P.FillPoly(px, S, new[] { new Vector2(30, 16), new Vector2(30, 80), new Vector2(80, 48) }, w); break;
                case "pause": P.FillRect(px, S, 24, 18, 40, 78, w); P.FillRect(px, S, 56, 18, 72, 78, w); break;
                case "check": P.Line(px, S, 18, 50, 40, 28, 6, w); P.Line(px, S, 40, 28, 78, 70, 6, w); break;
                case "lock":
                    P.FillRect(px, S, 22, 14, 74, 54, w);
                    for (float a = 0; a <= 180; a += 4) { float r = a * Mathf.Deg2Rad; P.FillCircle(px, S, c + Mathf.Cos(r) * 17, 54 + Mathf.Sin(r) * 17, 4, w); }
                    break;
                case "star": P.FillPoly(px, S, Star(c, c - 2, 42, 18), w); break;
                case "home":
                    P.FillPoly(px, S, new[] { new Vector2(12, 46), new Vector2(48, 82), new Vector2(84, 46) }, w);
                    P.FillRect(px, S, 22, 12, 74, 48, w);
                    P.FillRect(px, S, 40, 12, 56, 36, new Color32(255, 255, 255, 0));
                    break;
                case "warning":
                    P.FillPoly(px, S, new[] { new Vector2(48, 86), new Vector2(8, 12), new Vector2(88, 12) }, w);
                    P.FillRect(px, S, 44, 34, 52, 64, new Color32(255, 255, 255, 0));
                    P.FillCircle(px, S, 48, 24, 5, new Color32(255, 255, 255, 0));
                    break;
                case "user": P.FillCircle(px, S, c, 64, 17, w); P.FillPoly(px, S, Ellipse(c, 12, 32, 28, true), w); break;
                case "gear":
                    P.FillCircle(px, S, c, c, 28, w);
                    for (int k = 0; k < 8; k++) { float a = k * Mathf.PI / 4; P.FillCircle(px, S, c + Mathf.Cos(a) * 32, c + Mathf.Sin(a) * 32, 8, w); }
                    P.FillCircle(px, S, c, c, 12, new Color32(255, 255, 255, 0));
                    break;
                case "back": P.Line(px, S, 60, 16, 30, 48, 6, w); P.Line(px, S, 30, 48, 60, 80, 6, w); break;
                case "chevron_down": P.Line(px, S, 20, 60, 48, 32, 6, w); P.Line(px, S, 48, 32, 76, 60, 6, w); break;
                case "arrow_left": P.FillPoly(px, S, new[] { new Vector2(8, 48), new Vector2(44, 80), new Vector2(44, 60), new Vector2(88, 60), new Vector2(88, 36), new Vector2(44, 36), new Vector2(44, 16) }, w); break;
                case "arrow_right": P.FillPoly(px, S, new[] { new Vector2(88, 48), new Vector2(52, 80), new Vector2(52, 60), new Vector2(8, 60), new Vector2(8, 36), new Vector2(52, 36), new Vector2(52, 16) }, w); break;
                case "arrow_up": P.FillPoly(px, S, new[] { new Vector2(48, 88), new Vector2(16, 52), new Vector2(36, 52), new Vector2(36, 8), new Vector2(60, 8), new Vector2(60, 52), new Vector2(80, 52) }, w); break;
                case "close": P.Line(px, S, 22, 22, 74, 74, 6, w); P.Line(px, S, 22, 74, 74, 22, 6, w); break;
                case "flame":
                    P.FillPoly(px, S, new[] { new Vector2(48, 90), new Vector2(26, 56), new Vector2(24, 34), new Vector2(34, 16), new Vector2(48, 10), new Vector2(62, 16), new Vector2(72, 34), new Vector2(70, 56), new Vector2(58, 50), new Vector2(56, 70) }, w);
                    break;
                case "car":
                    P.FillPoly(px, S, new[] { new Vector2(8, 30), new Vector2(88, 30), new Vector2(88, 48), new Vector2(74, 52), new Vector2(64, 70), new Vector2(32, 70), new Vector2(22, 52), new Vector2(8, 48) }, w);
                    P.FillCircle(px, S, 26, 28, 10, new Color32(255, 255, 255, 0)); P.FillCircle(px, S, 70, 28, 10, new Color32(255, 255, 255, 0));
                    P.FillCircle(px, S, 26, 28, 7, w); P.FillCircle(px, S, 70, 28, 7, w);
                    break;
                case "moto":
                    P.FillCircle(px, S, 22, 28, 14, w); P.FillCircle(px, S, 22, 28, 8, new Color32(255, 255, 255, 0));
                    P.FillCircle(px, S, 74, 28, 14, w); P.FillCircle(px, S, 74, 28, 8, new Color32(255, 255, 255, 0));
                    P.Line(px, S, 22, 28, 46, 46, 4, w); P.Line(px, S, 46, 46, 74, 28, 4, w); P.Line(px, S, 66, 66, 74, 28, 4, w);
                    P.FillPoly(px, S, new[] { new Vector2(34, 48), new Vector2(64, 48), new Vector2(60, 58), new Vector2(36, 58) }, w);
                    P.Line(px, S, 60, 68, 72, 70, 4, w);
                    break;
                case "horn": P.FillPoly(px, S, new[] { new Vector2(14, 38), new Vector2(30, 38), new Vector2(58, 18), new Vector2(58, 78), new Vector2(30, 58), new Vector2(14, 58) }, w); P.Line(px, S, 68, 34, 76, 48, 4, w); P.Line(px, S, 76, 48, 68, 62, 4, w); break;
                case "camera":
                    P.FillRect(px, S, 10, 20, 86, 70, w); P.FillRect(px, S, 32, 70, 64, 80, w);
                    P.FillCircle(px, S, c, 45, 16, new Color32(255, 255, 255, 0)); P.FillCircle(px, S, c, 45, 10, w);
                    break;
                case "key": P.FillCircle(px, S, 30, c, 18, w); P.FillCircle(px, S, 30, c, 8, new Color32(255, 255, 255, 0)); P.FillRect(px, S, 44, 44, 88, 52, w); P.FillRect(px, S, 72, 30, 80, 46, w); P.FillRect(px, S, 82, 34, 88, 46, w); break;
                case "hazard":
                    P.FillPoly(px, S, new[] { new Vector2(48, 88), new Vector2(6, 14), new Vector2(90, 14) }, w);
                    P.FillPoly(px, S, new[] { new Vector2(48, 66), new Vector2(26, 26), new Vector2(70, 26) }, new Color32(255, 255, 255, 0));
                    break;
                case "volume": P.FillPoly(px, S, new[] { new Vector2(10, 36), new Vector2(28, 36), new Vector2(52, 16), new Vector2(52, 80), new Vector2(28, 60), new Vector2(10, 60) }, w); P.Line(px, S, 64, 34, 70, 48, 4, w); P.Line(px, S, 70, 48, 64, 62, 4, w); P.Line(px, S, 76, 26, 84, 48, 4, w); P.Line(px, S, 84, 48, 76, 70, 4, w); break;
                case "replay":
                    for (float a = 40; a <= 320; a += 4) { float r = a * Mathf.Deg2Rad; P.FillCircle(px, S, c + Mathf.Cos(r) * 30, c + Mathf.Sin(r) * 30, 5, w); }
                    P.FillPoly(px, S, new[] { new Vector2(c + 30 * Mathf.Cos(0.7f) + 12, c + 30 * Mathf.Sin(0.7f)), new Vector2(c + 30 * Mathf.Cos(0.7f) - 12, c + 30 * Mathf.Sin(0.7f) + 4), new Vector2(c + 30 * Mathf.Cos(0.7f), c + 30 * Mathf.Sin(0.7f) + 18) }, w);
                    break;
                case "trophy":
                    P.FillPoly(px, S, new[] { new Vector2(24, 84), new Vector2(72, 84), new Vector2(66, 52), new Vector2(48, 40), new Vector2(30, 52) }, w);
                    P.FillRect(px, S, 44, 22, 52, 42, w); P.FillRect(px, S, 30, 12, 66, 22, w);
                    break;
                case "globe":
                    P.FillCircle(px, S, c, c, 36, w); P.FillCircle(px, S, c, c, 30, new Color32(255, 255, 255, 0));
                    P.Line(px, S, 14, c, 82, c, 3, w); P.Line(px, S, c, 14, c, 82, 3, w);
                    break;
                default: P.FillCircle(px, S, c, c, 30, w); break;
            }
            t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            t.SetPixels32(px); t.Apply(true, true);
            cache[name] = t;
            return t;
        }

        static Vector2[] Star(float cx, float cy, float r1, float r2)
        {
            var p = new Vector2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = (90 + i * 36) * Mathf.Deg2Rad; float r = i % 2 == 0 ? r1 : r2;
                p[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            }
            return p;
        }

        static Vector2[] Ellipse(float cx, float cy, float rx, float ry, bool upperHalf)
        {
            var p = new List<Vector2>();
            for (int a = 0; a <= 180; a += 10) { float r = a * Mathf.Deg2Rad; p.Add(new Vector2(cx + Mathf.Cos(r) * rx, cy + Mathf.Sin(r) * ry)); }
            return p.ToArray();
        }
    }
}
