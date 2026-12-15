using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Generación de mallas simples con UV en metros (las texturas se repiten según el tamaño real).</summary>
    public class MeshBuilder
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<Vector3> n = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<int> t = new List<int>();

        // Copia directa para geometría estática, sin asignar una malla nativa intermedia por pieza.
        public void Append(MeshBuilder source, Vector3 origin, Quaternion rotation)
        {
            int offset = v.Count;
            for (int i = 0; i < source.v.Count; i++)
            {
                v.Add(origin + rotation * source.v[i]);
                n.Add(rotation * source.n[i]);
                uv.Add(source.uv[i]);
            }
            foreach (int index in source.t) t.Add(offset + index);
        }

        // Los lotes de una manzana ya están en coordenadas de ciudad.
        // El pase de profundidad de opacos solo usa posiciones y normales.
        public void AppendBatch(MeshBuilder source, bool includeUV)
        {
            int offset = v.Count;
            v.AddRange(source.v);
            n.AddRange(source.n);
            if (includeUV) uv.AddRange(source.uv);
            foreach (int index in source.t) t.Add(offset + index);
        }

        // Volumen irregular con normales suaves, UV continuas y silueta distinta en cada rama.
        public void LeafCluster(Vector3 center, Vector3 radius, int seed, int sides)
        {
            const int bands = 5;
            int stride = sides + 1;
            for (int row = 0; row <= bands; row++)
            {
                float height = row / (float)bands;
                float elevation = (height - 0.5f) * Mathf.PI;
                float radial = Mathf.Cos(elevation);
                for (int j = 0; j <= sides; j++)
                {
                    float a = 2 * Mathf.PI * (j % sides) / sides + row * 0.32f;
                    var direction = new Vector3(radial * Mathf.Cos(a), Mathf.Sin(elevation), radial * Mathf.Sin(a));
                    float jitter = row == 0 || row == bands ? 1f : 0.80f + 0.4f * Compat.Hash01(j % sides, row, seed);
                    int i = v.Count;
                    v.Add(center + Vector3.Scale(direction, radius) * jitter);
                    n.Add(direction);
                    uv.Add(new Vector2(2f * j / sides, height));
                    if (row == 0 || j == 0) continue;
                    if (row > 1) { t.Add(i - stride - 1); t.Add(i - 1); t.Add(i - stride); }
                    if (row < bands) { t.Add(i - stride); t.Add(i - 1); t.Add(i); }
                }
            }
        }

        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uvA, Vector2 uvC)
        {
            // a-b-c-d en sentido horario visto desde la cara
            int i = v.Count;
            var normal = Vector3.Cross(b - a, d - a).normalized;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            for (int k = 0; k < 4; k++) n.Add(normal);
            uv.Add(new Vector2(uvA.x, uvA.y)); uv.Add(new Vector2(uvA.x, uvC.y)); uv.Add(new Vector2(uvC.x, uvC.y)); uv.Add(new Vector2(uvC.x, uvA.y));
            t.Add(i); t.Add(i + 1); t.Add(i + 2); t.Add(i); t.Add(i + 2); t.Add(i + 3);
        }

        /// <summary>Caja centrada en 'c' (base en c.y si baseAtBottom). uvScale = metros por repetición (x: ancho, y: alto).</summary>
        public void Box(Vector3 c, Vector3 size, Vector2 uvScale, bool top = true, bool bottom = false, bool baseAtBottom = true, float uvYOffset = 0f)
        {
            float hx = size.x / 2, hz = size.z / 2;
            float y0 = baseAtBottom ? c.y : c.y - size.y / 2, y1 = y0 + size.y;
            var p000 = new Vector3(c.x - hx, y0, c.z - hz); var p100 = new Vector3(c.x + hx, y0, c.z - hz);
            var p001 = new Vector3(c.x - hx, y0, c.z + hz); var p101 = new Vector3(c.x + hx, y0, c.z + hz);
            var p010 = new Vector3(c.x - hx, y1, c.z - hz); var p110 = new Vector3(c.x + hx, y1, c.z - hz);
            var p011 = new Vector3(c.x - hx, y1, c.z + hz); var p111 = new Vector3(c.x + hx, y1, c.z + hz);
            float ux = size.x / uvScale.x, uz = size.z / uvScale.x, uy = size.y / uvScale.y, oy = uvYOffset / uvScale.y;
            Quad(p000, p010, p110, p100, new Vector2(0, oy), new Vector2(ux, oy + uy)); // -Z
            Quad(p101, p111, p011, p001, new Vector2(0, oy), new Vector2(ux, oy + uy)); // +Z
            Quad(p001, p011, p010, p000, new Vector2(0, oy), new Vector2(uz, oy + uy)); // -X
            Quad(p100, p110, p111, p101, new Vector2(0, oy), new Vector2(uz, oy + uy)); // +X
            if (top) Quad(p010, p011, p111, p110, new Vector2(0, 0), new Vector2(size.x / uvScale.x, size.z / uvScale.x));
            if (bottom) Quad(p000, p100, p101, p001, Vector2.zero, Vector2.one);
        }

        /// <summary>Plano horizontal (XZ) con UV en metros.</summary>
        public void Plane(Vector3 c, Vector2 size, float uvScale, float y = 0f)
        {
            float hx = size.x / 2, hz = size.y / 2;
            var a = new Vector3(c.x - hx, c.y + y, c.z - hz); var b = new Vector3(c.x - hx, c.y + y, c.z + hz);
            var cc = new Vector3(c.x + hx, c.y + y, c.z + hz); var d = new Vector3(c.x + hx, c.y + y, c.z - hz);
            Quad(a, b, cc, d, new Vector2(a.x / uvScale, a.z / uvScale), new Vector2(cc.x / uvScale, cc.z / uvScale));
        }

        /// <summary>Disco o anillo horizontal.</summary>
        public void Ring(Vector3 c, float rIn, float rOut, int seg, float uvScale, float y = 0f)
        {
            for (int k = 0; k < seg; k++)
            {
                float a0 = k * Mathf.PI * 2 / seg, a1 = (k + 1) * Mathf.PI * 2 / seg;
                var o0 = c + new Vector3(Mathf.Cos(a0) * rOut, y, Mathf.Sin(a0) * rOut);
                var o1 = c + new Vector3(Mathf.Cos(a1) * rOut, y, Mathf.Sin(a1) * rOut);
                var i0 = c + new Vector3(Mathf.Cos(a0) * rIn, y, Mathf.Sin(a0) * rIn);
                var i1 = c + new Vector3(Mathf.Cos(a1) * rIn, y, Mathf.Sin(a1) * rIn);
                int i = v.Count;
                v.Add(i0); v.Add(o0); v.Add(o1); v.Add(i1);
                for (int q = 0; q < 4; q++) { n.Add(Vector3.up); }
                uv.Add(new Vector2(i0.x, i0.z) / uvScale); uv.Add(new Vector2(o0.x, o0.z) / uvScale); uv.Add(new Vector2(o1.x, o1.z) / uvScale); uv.Add(new Vector2(i1.x, i1.z) / uvScale);
                t.Add(i); t.Add(i + 2); t.Add(i + 1); t.Add(i); t.Add(i + 3); t.Add(i + 2);
            }
        }

        /// <summary>Cilindro vertical (laterales + tapa).</summary>
        public void Cylinder(Vector3 baseC, float r, float h, int seg, float uvScale)
        {
            for (int k = 0; k < seg; k++)
            {
                float a0 = k * Mathf.PI * 2 / seg, a1 = (k + 1) * Mathf.PI * 2 / seg;
                var b0 = baseC + new Vector3(Mathf.Cos(a0) * r, 0, Mathf.Sin(a0) * r);
                var b1 = baseC + new Vector3(Mathf.Cos(a1) * r, 0, Mathf.Sin(a1) * r);
                var up = Vector3.up * h;
                float u0 = a0 * r / uvScale, u1 = a1 * r / uvScale;
                Quad(b0, b0 + up, b1 + up, b1, new Vector2(u0, 0), new Vector2(u1, h / uvScale));
            }
            Ring(baseC, 0f, r, seg, uvScale, h);
        }

        /// <summary>Extruye un perfil lateral (z, y) a lo ancho en X. Útil para carrocerías simples.</summary>
        public void ExtrudeProfile(Vector2[] profile, float width, float uvScale)
        {
            float hx = width / 2;
            // laterales
            for (int s = -1; s <= 1; s += 2)
            {
                int start = v.Count;
                var center = Vector2.zero; foreach (var p in profile) center += p; center /= profile.Length;
                v.Add(new Vector3(s * hx, center.y, center.x)); n.Add(new Vector3(s, 0, 0)); uv.Add(center / uvScale);
                for (int k = 0; k < profile.Length; k++)
                {
                    v.Add(new Vector3(s * hx, profile[k].y, profile[k].x)); n.Add(new Vector3(s, 0, 0)); uv.Add(profile[k] / uvScale);
                }
                for (int k = 0; k < profile.Length; k++)
                {
                    int a = start + 1 + k, b = start + 1 + (k + 1) % profile.Length;
                    if (s > 0) { t.Add(start); t.Add(b); t.Add(a); } else { t.Add(start); t.Add(a); t.Add(b); }
                }
            }
            // contorno
            for (int k = 0; k < profile.Length; k++)
            {
                var p0 = profile[k]; var p1 = profile[(k + 1) % profile.Length];
                var a = new Vector3(-hx, p0.y, p0.x); var b = new Vector3(hx, p0.y, p0.x);
                var c = new Vector3(hx, p1.y, p1.x); var d = new Vector3(-hx, p1.y, p1.x);
                float len = Vector2.Distance(p0, p1);
                Quad(a, b, c, d, Vector2.zero, new Vector2(width / uvScale, len / uvScale));
            }
        }

        public Mesh Build(string name = "mesh", bool tangents = true)
        {
            var m = new Mesh { name = name };
            if (v.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(v); m.SetNormals(n);
            if (uv.Count > 0) m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            if (tangents) m.RecalculateTangents();
            return m;
        }

        public bool Empty => v.Count == 0;

        public static GameObject MakeObject(string name, Mesh mesh, Material mat, Transform parent, bool collider = false, bool shadows = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            if (collider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        public static GameObject Primitive(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }
    }
}
