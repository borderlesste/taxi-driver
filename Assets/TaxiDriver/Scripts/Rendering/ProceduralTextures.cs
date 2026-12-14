using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Texturas generadas por código (asfalto, aceras, fachadas, señales). Evita depender de assets externos.</summary>
    public static class ProceduralTextures
    {
        static readonly Dictionary<string, Texture2D> cache = new Dictionary<string, Texture2D>();

        static Texture2D New(int w, int h, bool mip = true, bool linear = false)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, mip, linear) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 };
            return t;
        }

        static float Fbm(float x, float y, int oct = 4)
        {
            float a = 0.5f, s = 0f, f = 1f;
            for (int i = 0; i < oct; i++) { s += a * Mathf.PerlinNoise(x * f + 31.7f * i, y * f + 17.3f * i); f *= 2.03f; a *= 0.5f; }
            return s;
        }

        public static Texture2D Asphalt()
        {
            if (cache.TryGetValue("asphalt", out var t)) return t;
            const int S = 512;
            t = New(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float n = Fbm(x * 0.05f, y * 0.05f);
                    float grain = Compat.Hash01(x, y, 3);
                    float v = 0.23f + n * 0.13f + (grain - 0.5f) * 0.14f;
                    if (grain > 0.985f) v += 0.12f; // gravilla clara
                    float patch = Fbm(x * 0.006f + 4f, y * 0.006f, 2);
                    v *= 0.78f + patch * 0.44f;
                    byte b = (byte)(Mathf.Clamp01(v) * 255);
                    px[y * S + x] = new Color32(b, b, (byte)Mathf.Min(255, b + 3), 255);
                }
            t.SetPixels32(px); t.Apply(true, true);
            cache["asphalt"] = t;
            return t;
        }

        public static Texture2D AggregateNormal()
        {
            const string key = "aggregateNormal";
            if (cache.TryGetValue(key, out var t)) return t;
            const int S = 256;
            t = New(S, S, true, true);
            var px = new Color32[S * S];
            // Diferencias centrales periódicas. RG codifica XY, alfa 1 para URP en móvil.
            float H(int x, int y) => Compat.Hash01(x & (S - 1), y & (S - 1), 3);
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    var n = new Vector3(H(x-1,y) - H(x+1,y), H(x,y-1) - H(x,y+1), 3.8f).normalized;
                    px[y * S + x] = new Color((1 + n.x) * 0.5f, (1 + n.y) * 0.5f, (1 + n.z) * 0.5f);
                }
            t.SetPixels32(px); t.Apply(true, true);
            return cache[key] = t;
        }

        public static Texture2D Foliage()
        {
            const string key = "foliage";
            if (cache.TryGetValue(key, out var t)) return t;
            const int S = 128;
            t = New(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float fleck = Compat.Hash01(x, y, 17);
                    float leaf = Fbm(x * 0.13f, y * 0.13f, 3) + (fleck - 0.5f) * 0.36f;
                    float light = Mathf.Clamp01(leaf * 1.6f + 0.5f * y / S - 0.3f);
                    px[y * S + x] = Color.Lerp(new Color(0.14f, 0.24f, 0.22f), new Color(1f, 0.98f, 0.75f), light);
                }
            t.SetPixels32(px); t.Apply(true, true);
            return cache[key] = t;
        }

        public static Texture2D Concrete(float baseV = 0.62f, string key = "concrete", int tile = 0)
        {
            if (cache.TryGetValue(key, out var t)) return t;
            const int S = 256;
            t = New(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float n = Fbm(x * 0.04f + 9f, y * 0.04f);
                    float v = baseV + (n - 0.5f) * 0.12f + (Compat.Hash01(x, y, 5) - 0.5f) * 0.05f;
                    if (tile > 0 && (x % (S / tile) < 2 || y % (S / tile) < 2)) v *= 0.72f; // juntas de baldosa
                    byte b = (byte)(Mathf.Clamp01(v) * 255);
                    px[y * S + x] = new Color32(b, b, (byte)(b * 0.97f), 255);
                }
            t.SetPixels32(px); t.Apply(true, true);
            cache[key] = t;
            return t;
        }

        public static Texture2D Grass()
        {
            if (cache.TryGetValue("grass", out var t)) return t;
            const int S = 256;
            t = New(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    float n = Fbm(x * 0.05f, y * 0.05f + 50f);
                    float g = Compat.Hash01(x, y, 9);
                    var c = Color.Lerp(new Color(0.20f, 0.33f, 0.13f), new Color(0.36f, 0.48f, 0.20f), n);
                    c *= 0.85f + g * 0.3f;
                    px[y * S + x] = c;
                }
            t.SetPixels32(px); t.Apply(true, true);
            cache["grass"] = t;
            return t;
        }

        /// <summary>Fachada con cuadrícula de ventanas. 'style' cambia proporciones y colores.</summary>
        public static Texture2D Facade(int style)
        {
            string key = "facade" + style;
            if (cache.TryGetValue(key, out var t)) return t;
            const int W = 256, H = 256;
            t = New(W, H);
            Color wall, frame, glassA, glassB;
            int cols, rows; float winW, winH;
            switch (style % 5)
            {
                case 0: wall = new Color(0.78f, 0.74f, 0.66f); frame = new Color(0.35f, 0.33f, 0.3f); glassA = new Color(0.16f, 0.22f, 0.3f); glassB = new Color(0.45f, 0.55f, 0.65f); cols = 4; rows = 4; winW = 0.55f; winH = 0.6f; break;
                case 1: wall = new Color(0.62f, 0.36f, 0.28f); frame = new Color(0.9f, 0.88f, 0.82f); glassA = new Color(0.12f, 0.16f, 0.2f); glassB = new Color(0.4f, 0.48f, 0.55f); cols = 4; rows = 4; winW = 0.45f; winH = 0.62f; break;
                case 2: wall = new Color(0.25f, 0.3f, 0.36f); frame = new Color(0.18f, 0.2f, 0.24f); glassA = new Color(0.2f, 0.32f, 0.42f); glassB = new Color(0.55f, 0.68f, 0.78f); cols = 8; rows = 8; winW = 0.88f; winH = 0.8f; break;
                case 3: wall = new Color(0.88f, 0.86f, 0.8f); frame = new Color(0.5f, 0.5f, 0.48f); glassA = new Color(0.14f, 0.18f, 0.22f); glassB = new Color(0.5f, 0.56f, 0.6f); cols = 6; rows = 6; winW = 0.6f; winH = 0.5f; break;
                default: wall = new Color(0.55f, 0.58f, 0.6f); frame = new Color(0.3f, 0.32f, 0.35f); glassA = new Color(0.1f, 0.14f, 0.18f); glassB = new Color(0.36f, 0.44f, 0.52f); cols = 5; rows = 5; winW = 0.7f; winH = 0.55f; break;
            }
            var px = new Color32[W * H];
            float cw = W / (float)cols, ch = H / (float)rows;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int cx = (int)(x / cw), cy = (int)(y / ch);
                    float fx = (x - cx * cw) / cw, fy = (y - cy * ch) / ch;
                    float n = Fbm(x * 0.03f + style * 7, y * 0.03f, 3);
                    Color c = wall * (0.9f + n * 0.2f);
                    float x0 = (1 - winW) / 2, y0 = (1 - winH) / 2;
                    bool inWin = fx > x0 && fx < 1 - x0 && fy > y0 && fy < 1 - y0;
                    bool inFrame = fx > x0 - 0.04f && fx < 1 - x0 + 0.04f && fy > y0 - 0.05f && fy < 1 - y0 + 0.04f;
                    if (inWin)
                    {
                        float r = Compat.Hash01(cx, cy, style * 13);
                        float refl = Mathf.Clamp01((fy - y0) / winH * 0.8f + (fx - x0) * 0.3f);
                        c = Color.Lerp(glassA, glassB, refl * 0.7f + r * 0.3f);
                        if (r > 0.82f) c = Color.Lerp(c, new Color(0.95f, 0.85f, 0.6f), 0.35f); // cortinas/luz
                        // Persiana a distinta altura por ventana, reflejo y sombra del dintel.
                        if (style != 2 && r < 0.42f && fy > 0.55f - r * 0.65f)
                            c = Color.Lerp(c, wall, y % 3 == 0 ? 0.28f : 0.52f);
                        if (fy > 1f - y0 - 0.07f || fx < x0 + 0.045f) c *= 0.65f;
                        if (Mathf.Abs(fx - 0.5f) < 0.015f) c = frame;
                    }
                    else if (inFrame) c = fy < y0 ? Color.Lerp(frame, wall, 0.7f) : frame;
                    else if (style == 1 && (y % 4 == 0 || (x + (y / 4 % 2) * 5) % 10 == 0)) c *= 1.12f;
                    if (fy < 0.04f) c *= 0.8f; // línea de forjado
                    px[y * W + x] = c;
                }
            t.SetPixels32(px); t.Apply(true, true);
            cache[key] = t;
            return t;
        }

        /// <summary>Planta baja comercial con escaparates.</summary>
        public static Texture2D Storefront(int style)
        {
            string key = "store" + style;
            if (cache.TryGetValue(key, out var t)) return t;
            const int W = 256, H = 128;
            t = New(W, H);
            var awning = new[] { new Color(0.75f, 0.2f, 0.18f), new Color(0.15f, 0.45f, 0.35f), new Color(0.2f, 0.3f, 0.6f), new Color(0.85f, 0.6f, 0.15f) }[style % 4];
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float fy = y / (float)H, fx = (x % 128) / 128f;
                    Color c = new Color(0.3f, 0.3f, 0.32f);
                    if (fy > 0.78f && fy < 0.92f) c = awning * (((x / 8) % 2 == 0) ? 1f : 0.85f);
                    else if (fy > 0.08f && fy < 0.74f && fx > 0.06f && fx < 0.94f)
                    {
                        c = Color.Lerp(new Color(0.18f, 0.22f, 0.26f), new Color(0.6f, 0.65f, 0.7f), fy * 0.6f + fx * 0.2f);
                        if (fy < 0.31f) c *= 0.78f;
                        if (fx > 0.4f && fx < 0.6f && fy < 0.65f) c = new Color(0.12f, 0.15f, 0.17f);
                        if (x % 32 < 2 || y == 79) c = new Color(0.11f, 0.12f, 0.13f);
                        if (y > 84 && y < 87 && x % 32 > 6 && x % 32 < 26) c = new Color(0.95f, 0.84f, 0.64f);
                        if (fy > 0.69f) c *= 0.64f;
                    }
                    px[y * W + x] = c;
                }
            t.SetPixels32(px); t.Apply(true, true);
            cache[key] = t;
            return t;
        }

        public static Texture2D Roof()
        {
            if (cache.TryGetValue("roof", out var t)) return t;
            t = Concrete(0.42f, "roof", 4);
            cache["roof"] = t;
            return t;
        }

        public static Texture2D HouseRoof()
        {
            if (cache.TryGetValue("houseroof", out var t)) return t;
            const int S = 128;
            t = New(S, S);
            var px = new Color32[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    int row = y / 8; int off = (row % 2) * 8;
                    bool edge = y % 8 < 1 || (x + off) % 16 < 1;
                    var c = new Color(0.55f, 0.22f, 0.16f) * (0.85f + Compat.Hash01((x + off) / 16, row, 2) * 0.25f);
                    if (edge) c *= 0.6f;
                    px[y * S + x] = c;
                }
            t.SetPixels32(px); t.Apply(true, true);
            cache["houseroof"] = t;
            return t;
        }

        public static Texture2D PracticePlate()
        {
            if (cache.TryGetValue("plate", out var t)) return t;
            const int width = 128, height = 40;
            var px = new Color32[width * height];
            var dark = new Color32(25, 33, 41, 255);
            FillRect(px, width, 0, 0, width, height, dark);
            FillRect(px, width, 3, 3, width - 3, height - 3, new Color32(236, 235, 222, 255));
            FillRect(px, width, 3, 3, 15, height - 3, new Color32(25, 64, 131, 255));
            DrawText(px, width, "TP 725", 70, height / 2, 4, dark);
            t = New(width, height);
            t.wrapMode = TextureWrapMode.Clamp;
            t.SetPixels32(px);
            t.Apply(true, true);
            cache["plate"] = t;
            return t;
        }

        // ---------- Señales de tráfico ----------

        /// <summary>Textura de una señal (círculo de prohibición, triángulo de peligro, octógono de pare, etc.).</summary>
        public static Texture2D Sign(string id)
        {
            string key = "sign_" + id;
            if (cache.TryGetValue(key, out var t)) return t;
            const int S = 128;
            t = new Texture2D(S, S, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear };
            var px = new Color32[S * S];
            for (int i = 0; i < px.Length; i++) px[i] = new Color32(0, 0, 0, 0);
            var red = new Color32(214, 40, 40, 255); var white = new Color32(245, 245, 245, 255);
            var blue = new Color32(30, 90, 190, 255); var black = new Color32(20, 20, 20, 255); var yellow = new Color32(255, 201, 60, 255);
            float c = S / 2f - 0.5f;
            switch (id)
            {
                case "stop":
                    FillPoly(px, S, RegularPoly(8, c, c, 62, 22.5f), red);
                    FillPoly(px, S, RegularPoly(8, c, c, 54, 22.5f), white);
                    FillPoly(px, S, RegularPoly(8, c, c, 50, 22.5f), red);
                    DrawText(px, S, "STOP", (int)c, (int)c, 5, white);
                    break;
                case "yield":
                    FillPoly(px, S, Tri(c, c, 62, true), red);
                    FillPoly(px, S, Tri(c, c + 6, 40, true), white);
                    break;
                case "no_entry":
                    FillCircle(px, S, c, c, 62, red);
                    FillRect(px, S, 22, 54, 106, 74, white);
                    break;
                case "roundabout":
                    FillCircle(px, S, c, c, 62, blue);
                    RingArrows(px, S, c, c, 34, white);
                    break;
                case "keep_right":
                    FillCircle(px, S, c, c, 62, blue);
                    Arrow(px, S, 40, 88, 88, 40, white);
                    break;
                case "turn_left":
                case "turn_right":
                    FillCircle(px, S, c, c, 62, blue);
                    if (id == "turn_left") Arrow(px, S, 80, 30, 80, 70, white, 34, 70); else Arrow(px, S, 48, 30, 48, 70, white, 94, 70);
                    break;
                case "crosswalk":
                    FillRect(px, S, 6, 6, 122, 122, blue);
                    FillPoly(px, S, Tri(c, c, 52, false), white);
                    Person(px, S, (int)c, (int)c - 6, black);
                    break;
                case "children":
                    FillPoly(px, S, Tri(c, c, 62, false), red);
                    FillPoly(px, S, Tri(c, c - 6, 44, false), white);
                    Person(px, S, (int)c - 10, (int)c - 12, black);
                    Person(px, S, (int)c + 12, (int)c - 14, black);
                    break;
                case "light":
                    FillPoly(px, S, Tri(c, c, 62, false), red);
                    FillPoly(px, S, Tri(c, c - 6, 44, false), white);
                    FillRect(px, S, 54, 28, 74, 80, black);
                    FillCircle(px, S, 64, 70, 6, red); FillCircle(px, S, 64, 54, 6, yellow); FillCircle(px, S, 64, 38, 6, new Color32(40, 200, 120, 255));
                    break;
                default:
                    if (id.StartsWith("limit"))
                    {
                        FillCircle(px, S, c, c, 62, red);
                        FillCircle(px, S, c, c, 50, white);
                        DrawText(px, S, id.Substring(5), (int)c, (int)c, 9, black);
                    }
                    else
                    {
                        FillCircle(px, S, c, c, 62, white);
                    }
                    break;
            }
            t.SetPixels32(px); t.Apply(true, true);
            cache[key] = t;
            return t;
        }

        internal static Vector2[] RegularPoly(int n, float cx, float cy, float r, float rotDeg)
        {
            var p = new Vector2[n];
            for (int i = 0; i < n; i++) { float a = (rotDeg + i * 360f / n) * Mathf.Deg2Rad; p[i] = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r); }
            return p;
        }

        internal static Vector2[] Tri(float cx, float cy, float r, bool pointDown)
        {
            float s = pointDown ? -1 : 1;
            return new[] { new Vector2(cx, cy + s * r), new Vector2(cx - r * 0.87f, cy - s * r * 0.5f), new Vector2(cx + r * 0.87f, cy - s * r * 0.5f) };
        }

        internal static void FillPoly(Color32[] px, int S, Vector2[] poly, Color32 col)
        {
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                {
                    bool inside = false;
                    for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
                        if ((poly[i].y > y) != (poly[j].y > y) && x < (poly[j].x - poly[i].x) * (y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                            inside = !inside;
                    if (inside) px[y * S + x] = col;
                }
        }

        internal static void FillCircle(Color32[] px, int S, float cx, float cy, float r, Color32 col)
        {
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) px[y * S + x] = col;
        }

        internal static void FillRect(Color32[] px, int S, int x0, int y0, int x1, int y1, Color32 col)
        {
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(S, y1); y++)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(S, x1); x++) px[y * S + x] = col;
        }

        internal static void Line(Color32[] px, int S, float x0, float y0, float x1, float y1, float w, Color32 col)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1)));
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0 : i / (float)steps;
                FillCircle(px, S, Mathf.Lerp(x0, x1, t), Mathf.Lerp(y0, y1, t), w, col);
            }
        }

        internal static void Arrow(Color32[] px, int S, float x0, float y0, float x1, float y1, Color32 col, float tx = -1, float ty = -1)
        {
            Line(px, S, x0, y0, x1, y1, 5, col);
            float hx = x1, hy = y1, dx = x1 - x0, dy = y1 - y0;
            if (tx >= 0) { Line(px, S, x1, y1, tx, ty, 5, col); hx = tx; hy = ty; dx = tx - x1; dy = ty - y1; }
            var d = new Vector2(dx, dy).normalized; var n = new Vector2(-d.y, d.x);
            var tip = new Vector2(hx, hy) + d * 10;
            FillPoly(px, S, new[] { tip, new Vector2(hx, hy) - d * 8 + n * 14, new Vector2(hx, hy) - d * 8 - n * 14 }, col);
        }

        static void RingArrows(Color32[] px, int S, float cx, float cy, float r, Color32 col)
        {
            for (int k = 0; k < 3; k++)
            {
                float a0 = k * 120f + 20f, a1 = a0 + 80f;
                for (float a = a0; a < a1; a += 2f)
                {
                    float ra = a * Mathf.Deg2Rad;
                    FillCircle(px, S, cx + Mathf.Cos(ra) * r, cy + Mathf.Sin(ra) * r, 5, col);
                }
                float e = a1 * Mathf.Deg2Rad;
                var tip = new Vector2(cx + Mathf.Cos(e + 0.25f) * r, cy + Mathf.Sin(e + 0.25f) * r);
                var b = new Vector2(cx + Mathf.Cos(e) * r, cy + Mathf.Sin(e) * r);
                var radial = (b - new Vector2(cx, cy)).normalized;
                FillPoly(px, S, new[] { tip, b + radial * 11, b - radial * 11 }, col);
            }
        }

        internal static void Person(Color32[] px, int S, int cx, int cy, Color32 col)
        {
            FillCircle(px, S, cx, cy + 22, 6, col);
            Line(px, S, cx, cy + 15, cx, cy - 4, 3.5f, col);
            Line(px, S, cx, cy - 4, cx - 8, cy - 20, 3, col);
            Line(px, S, cx, cy - 4, cx + 8, cy - 20, 3, col);
            Line(px, S, cx, cy + 10, cx - 9, cy, 2.5f, col);
            Line(px, S, cx, cy + 10, cx + 9, cy + 2, 2.5f, col);
        }

        // Fuente de mapa de bits 3x5 para números y letras de señales
        static readonly Dictionary<char, string> Glyphs = new Dictionary<char, string>
        {
            {'0',"111101101101111"},{'1',"010110010010111"},{'2',"111001111100111"},{'3',"111001111001111"},
            {'4',"101101111001001"},{'5',"111100111001111"},{'6',"111100111101111"},{'7',"111001010010010"},
            {'8',"111101111101111"},{'9',"111101111001111"},{'S',"111100111001111"},{'T',"111010010010010"},
            {'O',"111101101101111"},{'P',"111101111100100"},{'A',"111101111101101"},{'R',"110101110101101"},{'E',"111100111100111"},
            {'N',"101111111111101"},{'K',"101101110101101"},{'M',"101111111101101"},{'H',"101101111101101"}
        };

        internal static void DrawText(Color32[] px, int S, string text, int cx, int cy, int scale, Color32 col)
        {
            int cw = 3 * scale, gap = scale;
            int total = text.Length * cw + (text.Length - 1) * gap;
            int x0 = cx - total / 2, y0 = cy + (5 * scale) / 2;
            for (int k = 0; k < text.Length; k++)
            {
                if (!Glyphs.TryGetValue(text[k], out var g)) continue;
                for (int gy = 0; gy < 5; gy++)
                    for (int gx = 0; gx < 3; gx++)
                        if (g[gy * 3 + gx] == '1')
                            FillRect(px, S, x0 + k * (cw + gap) + gx * scale, y0 - (gy + 1) * scale, x0 + k * (cw + gap) + (gx + 1) * scale, y0 - gy * scale, col);
            }
        }
    }
}
