using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Mapa esquemático (1 px = 1 m) de calles y ruta de la lección; mucho más barato que una segunda cámara.</summary>
    public static class MiniMap
    {
        public const float MinX = -180f, MinZ = -30f;
        public const int W = 580, H = 420;

        public static Vector2 ToPixel(Vector3 world) => new Vector2(world.x - MinX, world.z - MinZ);

        public static Texture2D Build(IReadOnlyList<Vector3> route)
        {
            var px = new Color32[W * H];
            var bg = new Color32(20, 24, 31, 235);
            for (int i = 0; i < px.Length; i++) px[i] = bg;
            var road = new Color32(74, 82, 98, 255);
            float P = CityLayout.Pitch;
            for (int j = 0; j <= CityLayout.N; j++)
                Rect(px, MinX * 0 - 6f, j * P - CityLayout.RowHalf(j), CityLayout.N * P + 6f, j * P + CityLayout.RowHalf(j), road);
            for (int i = 0; i <= CityLayout.N; i++)
                Rect(px, i * P - CityLayout.ColHalf(i), -6f, i * P + CityLayout.ColHalf(i), CityLayout.N * P + 6f, road);
            var rb = CityLayout.NodePos(CityLayout.RoundaboutNode);
            Circle(px, rb.x, rb.z, CityLayout.RoundaboutRadius + 3.5f, road);
            Circle(px, rb.x, rb.z, CityLayout.IslandRadius, new Color32(52, 92, 60, 255));
            var y = CityLayout.Yard;
            Rect(px, y.xMin, y.yMin, y.xMax, y.yMax, road);
            if (route != null && route.Count > 1)
            {
                var yel = new Color32(255, 201, 60, 255);
                for (int k = 1; k < route.Count; k++) Line(px, route[k - 1], route[k], 2.2f, yel);
                var last = route[route.Count - 1];
                Circle(px, last.x, last.z, 5f, new Color32(52, 211, 153, 255));
            }
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            t.SetPixels32(px); t.Apply(false, false);
            return t;
        }

        static void Set(Color32[] px, int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < W && y < H) px[y * W + x] = c; }

        static void Rect(Color32[] px, float x0, float z0, float x1, float z1, Color32 c)
        {
            int a = Mathf.FloorToInt(x0 - MinX), b = Mathf.CeilToInt(x1 - MinX), d = Mathf.FloorToInt(z0 - MinZ), e = Mathf.CeilToInt(z1 - MinZ);
            for (int y = Mathf.Max(0, d); y < Mathf.Min(H, e); y++)
                for (int x = Mathf.Max(0, a); x < Mathf.Min(W, b); x++) px[y * W + x] = c;
        }

        static void Circle(Color32[] px, float cx, float cz, float r, Color32 c)
        {
            var p = new Vector2(cx - MinX, cz - MinZ);
            for (int y = Mathf.FloorToInt(p.y - r); y <= p.y + r; y++)
                for (int x = Mathf.FloorToInt(p.x - r); x <= p.x + r; x++)
                    if ((x - p.x) * (x - p.x) + (y - p.y) * (y - p.y) <= r * r) Set(px, x, y, c);
        }

        static void Line(Color32[] px, Vector3 a, Vector3 b, float w, Color32 c)
        {
            int n = Mathf.CeilToInt(Vector3.Distance(a, b));
            for (int i = 0; i <= n; i++)
            {
                var p = Vector3.Lerp(a, b, n == 0 ? 0 : i / (float)n);
                Circle(px, p.x, p.z, w, c);
            }
        }
    }
}
