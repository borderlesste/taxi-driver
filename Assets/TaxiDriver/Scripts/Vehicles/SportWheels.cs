using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Rueda de perfil bajo. X va de -1 a 1 a lo ancho, YZ se miden en radios.</summary>
    public static class SportWheels
    {
        const float Tau = 2f * Mathf.PI;
        const int Rubber = 0, Alloy = 1, Bright = 2, Steel = 3;
        static Mesh wheel, caliper;
        static Material[] finish, enamel;

        public static Transform Build(Transform root, Vector3 localCenter, float radius, float width, int side, bool front)
        {
            if (wheel == null)
            {
                wheel = WheelShape().Upload("Llanta en Y con disco ventilado");
                caliper = CaliperShape().Upload("Pinza monobloque");
                finish = new[]
                {
                    MaterialFactory.Lit(Color.white, 0.21f, 0f, Tread()),
                    MaterialFactory.Lit(new Color(0.205f, 0.219f, 0.241f), 0.62f, 0.72f),
                    MaterialFactory.Lit(new Color(0.81f, 0.83f, 0.85f), 0.86f, 0.86f),
                    MaterialFactory.Lit(new Color(0.49f, 0.48f, 0.46f), 0.43f, 0.55f)
                };
                enamel = new[] { MaterialFactory.Lit(new Color(1f, 0.31f, 0.038f), 0.76f, 0.28f) };
            }

            var pivot = new GameObject(front ? "Rueda delantera" : "Rueda trasera").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = localCenter;
            // Orientar con un giro, sin reflejar las normales ni el orden de los triángulos.
            var outer = side < 0 ? Quaternion.Euler(0f, 180f, 0f) : Quaternion.identity;
            Transform Part(Mesh mesh, Material[] materials, bool shadows)
            {
                var part = new GameObject(mesh.name);
                part.transform.SetParent(pivot, false);
                part.transform.localScale = new Vector3(width * 0.5f, radius, radius);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = part.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                if (!shadows) renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                return part.transform;
            }

            Part(wheel, finish, true).localRotation = outer;
            var clamp = Part(caliper, enamel, false);
            clamp.localRotation = outer * Quaternion.AngleAxis(side * (front ? -83f : 93f), Vector3.right);
            clamp.gameObject.AddComponent<SportCaliper>().Bind(root, pivot);
            return pivot;
        }

        // Los canales longitudinales son geometría. Las laminillas y los flancos usan
        // un mapa común con mipmaps para no producir parpadeo en la cámara de seguimiento.
        static Texture2D Tread()
        {
            const int w = 512, h = 128;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Banda de rodadura", anisoLevel = 4 };
            var colors = new Color32[w * h];
            for (int j = 0; j < h; j++)
            {
                float v = Mathf.Abs((j + 0.5f) / h * 2f - 1f);
                for (int i = 0; i < w; i++)
                {
                    float u = i / (float)w;
                    float cut = Mathf.Repeat(u * 44f + v * (v < 0.55f ? 1.7f : -2.4f), 1f);
                    int shade = 29 + ((i * 17 ^ j * 7 ^ (i * j >> 2)) & 3);
                    if (v < 0.76f)
                    {
                        if (v > 0.10f && cut < 0.12f) shade = 10;
                        else if (cut < 0.19f) shade = 36;
                    }
                    else if (v > 0.93f || v < 0.79f) shade = 21;
                    else if (v < 0.84f && i % 4 == 0) shade = 35;
                    colors[j * w + i] = new Color32((byte)shade, (byte)(shade + 1), (byte)(shade + 3), 255);
                }
            }
            tex.SetPixels32(colors);
            tex.Apply(true, true);
            return tex;
        }

        static Vector3 Polar(float x, float r, float a, float offset = 0f)
        {
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            return new Vector3(x, r * c - offset * s, r * s + offset * c);
        }

        static Shape WheelShape()
        {
            var g = new Shape(4);
            var o = Vector3.zero;
            // Perfil desde el talón interior hasta el exterior, con cuatro surcos y hombros redondeados.
            g.Turn(Rubber, o, 56,
                (-0.91f, 0.751f), (-0.975f, 0.81f), (-1f, 0.883f), (-0.965f, 0.95f),
                (-0.88f, 0.986f), (-0.74f, 0.996f), (-0.56f, 0.999f), (-0.54f, 0.98f),
                (-0.49f, 0.98f), (-0.47f, 1f), (-0.22f, 1f), (-0.20f, 0.98f),
                (-0.14f, 0.98f), (-0.12f, 1f), (0.12f, 1f), (0.14f, 0.98f),
                (0.20f, 0.98f), (0.22f, 1f), (0.47f, 1f), (0.49f, 0.98f),
                (0.54f, 0.98f), (0.56f, 0.999f), (0.74f, 0.996f), (0.88f, 0.986f),
                (0.965f, 0.95f), (1f, 0.883f), (0.975f, 0.81f), (0.91f, 0.751f));
            g.Turn(Alloy, o, 56, (-0.935f, 0.716f), (-0.935f, 0.768f), (0.945f, 0.768f),
                (0.945f, 0.724f), (0.88f, 0.703f), (0.68f, 0.703f), (0.57f, 0.717f), (-0.935f, 0.716f));
            g.Turn(Bright, o, 56, (0.94f, 0.767f), (0.957f, 0.761f), (0.957f, 0.75f), (0.941f, 0.747f));

            Rotor(g);
            g.Turn(Alloy, o, 32, (0.1f, 0f), (0.1f, 0.34f), (0.39f, 0.34f),
                (0.41f, 0.27f), (0.55f, 0.23f), (0.66f, 0.225f), (0.705f, 0.202f), (0.705f, 0f));
            g.Turn(Bright, o, 32, (0.702f, 0.117f), (0.737f, 0.107f), (0.737f, 0.096f));
            g.Turn(Alloy, o, 32, (0.707f, 0.099f), (0.745f, 0.096f), (0.756f, 0f));
            for (int i = 0; i < 5; i++)
            {
                float a = i * Tau / 5f;
                Blade(g, a, (0.64f, 0.178f, 0f, 0.085f), (0.8f, 0.394f, 0f, 0.074f));
                for (int sign = -1; sign <= 1; sign += 2)
                    Blade(g, a, (0.781f, 0.374f, sign * 0.031f, 0.037f), (0.93f, 0.703f, sign * 0.18f, 0.042f));
                var lug = Polar(0f, 0.163f, a + Tau / 10f);
                g.Turn(Alloy, lug, 12, (0.704f, 0.039f), (0.734f, 0.036f), (0.722f, 0.028f));
                g.Turn(Bright, lug, 6, (0.706f, 0.026f), (0.752f, 0.026f), (0.765f, 0.021f), (0.765f, 0f));
            }
            return g;
        }

        // Sección de radio de llanta con dos caras satinadas y dos biseles mecanizados.
        static readonly (float side, float depth)[] bladeSection =
        {
            (-1f, -0.049f), (-0.78f, 0f), (0f, 0.016f), (0.78f, 0f),
            (1f, -0.049f), (1f, -0.155f), (-1f, -0.155f)
        };

        static void Blade(Shape g, float angle, (float x, float r, float shift, float half) start,
            (float x, float r, float shift, float half) end)
        {
            Vector3 At((float x, float r, float shift, float half) p, int i)
            {
                var s = bladeSection[i];
                return Polar(p.x + s.depth, p.r, angle, p.shift + s.side * p.half);
            }
            for (int i = 0; i < bladeSection.Length; i++)
            {
                int j = (i + 1) % bladeSection.Length;
                g.Quad(i == 0 || i == 3 ? Bright : Alloy, At(start, i), At(end, i), At(end, j), At(start, j));
            }
        }

        static void Rotor(Shape g)
        {
            // Cada sector se triangula alrededor de una perforación pasante, con pared interior.
            const int sectors = 18;
            const float x = 0.36f, thickness = 0.18f;
            var back = Vector3.left * thickness;
            g.Turn(Steel, Vector3.zero, sectors * 2, (x - thickness, 0.55f), (x, 0.55f));
            for (int row = 0; row < 2; row++)
            for (int i = 0; i < sectors; i++)
            {
                float r = 0.385f + row * 0.11f;
                float a = (i + row * 0.5f) * Tau / sectors;
                Vector3 Border(int j)
                {
                    float dr = j == 2 || j == 6 ? 0 : j < 2 || j > 6 ? 0.055f : -0.055f;
                    float da = j % 4 == 0 ? 0 : (j < 4 ? 1 : -1) * Tau / (2 * sectors);
                    return Polar(x, r + dr, a + da);
                }
                Vector3 Bore(int j) => Polar(x, r + 0.011f * Mathf.Cos(j * Tau / 8), a, 0.011f * Mathf.Sin(j * Tau / 8));
                for (int j = 0; j < 8; j++)
                {
                    int k = (j + 1) % 8;
                    var b = Border(j); var c = Border(k);
                    var h = Bore(j); var next = Bore(k);
                    g.Quad(Steel, b, c, next, h);
                    g.Quad(Steel, h + back, next + back, c + back, b + back);
                    g.Quad(Alloy, h, next, next + back, h + back);
                }
            }
        }

        static Shape CaliperShape()
        {
            var g = new Shape(1);
            // La pinza abraza el borde del disco y deja holgura detrás de los radios.
            var profile = new (float x, float r)[] { (0.4f, 0.362f), (0.5f, 0.362f), (0.555f, 0.401f),
                (0.574f, 0.537f), (0.535f, 0.598f), (0.44f, 0.625f), (0.08f, 0.625f),
                (0.037f, 0.58f), (0.037f, 0.41f), (0.14f, 0.41f), (0.14f, 0.565f), (0.4f, 0.565f) };
            Vector3 At(int j, int i)
            {
                var p = profile[j];
                float end = Mathf.Clamp01((Mathf.Abs(i) - 3f) / 2f);
                float r = j >= 10 ? p.r : Mathf.Lerp(p.r, j >= 4 && j <= 7 ? 0.565f : 0.50f, end * 0.36f);
                float recess = (j == 2 || j == 3) && Mathf.Abs(i) == 3 ? 0.035f : 0f;
                return Polar(p.x - recess, r, i * 0.113f);
            }
            for (int j = 0; j < profile.Length; j++)
            {
                int k = (j + 1) % profile.Length;
                for (int i = -5; i < 5; i++)
                    g.Quad(0, At(j, i), At(k, i), At(k, i + 1), At(j, i + 1));
            }
            // Tapar los tres tramos de la U sin cerrar el hueco para el disco.
            for (int end = -5; end <= 5; end += 10)
            {
                void Cap(int a, int b, int c, int d) => g.Quad(0, At(a, end),
                    At(end > 0 ? b : d, end), At(c, end), At(end > 0 ? d : b, end));
                Cap(0, 1, 2, 11); Cap(2, 3, 4, 11); Cap(11, 4, 5, 6);
                Cap(11, 6, 7, 10); Cap(10, 7, 8, 9);
            }
            return g;
        }

        sealed class Shape
        {
            readonly List<Vector3> positions = new(), normals = new();
            readonly List<Vector2> uv = new();
            readonly List<int>[] indices;

            public Shape(int materials)
            {
                indices = new List<int>[materials];
                for (int i = 0; i < materials; i++) indices[i] = new List<int>();
            }

            void Face(int mat, int a, int b, int c, int d)
            {
                var list = indices[mat];
                if (a != b) { list.Add(a); list.Add(b); list.Add(c); }
                if (c != d) { list.Add(a); list.Add(c); list.Add(d); }
            }

            public void Quad(int mat, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int start = positions.Count;
                var n = Vector3.Cross(b - a, d - a).normalized;
                positions.Add(a); positions.Add(b); positions.Add(c); positions.Add(d);
                for (int i = 0; i < 4; i++) { normals.Add(n); uv.Add(Vector2.zero); }
                Face(mat, start, start + 1, start + 2, start + 3);
            }

            // Superficie de revolución con normales analíticas y aristas en los cambios de perfil.
            public void Turn(int mat, Vector3 center, int count, params (float x, float r)[] profile)
            {
                for (int j = 1; j < profile.Length; j++)
                {
                    var p = profile[j - 1]; var q = profile[j];
                    int start = positions.Count;
                    for (int i = 0; i <= count; i++)
                    {
                        float u = i / (float)count, angle = i % count * Tau / count;
                        var normal = Polar(p.r - q.r, q.x - p.x, angle).normalized;
                        positions.Add(center + Polar(p.x, p.r, angle));
                        positions.Add(center + Polar(q.x, q.r, angle));
                        normals.Add(normal); normals.Add(normal);
                        uv.Add(new Vector2(u, (j - 1f) / (profile.Length - 1)));
                        uv.Add(new Vector2(u, j / (profile.Length - 1f)));
                        if (i == 0) continue;
                        int a = start + (i - 1) * 2;
                        Face(mat, a, p.r == 0f ? a : a + 2, q.r == 0f ? a + 1 : a + 3, a + 1);
                    }
                }
            }

            public Mesh Upload(string name)
            {
                var mesh = new Mesh { name = name, subMeshCount = indices.Length };
                mesh.SetVertices(positions);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                for (int i = 0; i < indices.Length; i++) mesh.SetTriangles(indices[i], i, false);
                mesh.RecalculateBounds();
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }

    public sealed class SportCaliper : MonoBehaviour
    {
        Transform chassis, wheel;
        Quaternion mount;

        public void Bind(Transform root, Transform pivot)
        {
            chassis = root;
            wheel = pivot;
            mount = transform.localRotation;
        }

        void LateUpdate()
        {
            // Se hereda el recorrido de suspensión del pivote, pero solo se copia su eje.
            transform.rotation = Quaternion.FromToRotation(chassis.right, wheel.right) * chassis.rotation * mount;
        }
    }
}
