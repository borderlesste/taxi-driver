using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Turismos del tráfico, en metros. Solo las ruedas se mueven respecto a la carrocería.</summary>
    public static class CityVehicles
    {
        const float Radius = 0.33f, Arch = 0.39f;
        enum Style { Sedan, Hatchback, Crossover }
        static readonly Model[] Models = new Model[3];

        public static void Build(Transform parent, Color paint, VehicleLights lights, out Transform[] wheels)
        {
            // No consumir Random, que también determina los carriles y las rutas.
            int index = parent.GetSiblingIndex() % Models.Length;
            var model = Models[index] ??= new Model((Style)index);
            var trim = TrimMaterial();
            model.body.Attach(parent, MaterialFactory.Lit(paint, 0.8f, 0.32f), true);
            model.glass.Attach(parent, MaterialFactory.Lit(new Color(0.105f, 0.17f, 0.225f), 0.88f, 0.19f), true);
            model.details.Attach(parent, trim);

            var lamps = Lamps.Acquire(parent);
            model.head.Attach(parent, lamps.head);
            model.tail.Attach(parent, lamps.brake);
            model.left.Attach(parent, lamps.left);
            model.right.Attach(parent, lamps.right);
            if (lights != null)
            {
                lights.head.Add(lamps.head);
                lights.brake.Add(lamps.brake);
                lights.left.Add(lamps.left);
                lights.right.Add(lamps.right);
            }

            wheels = new Transform[4];
            for (int i = 0; i < wheels.Length; i++)
            {
                int side = i % 2 == 0 ? -1 : 1;
                var pivot = model.wheel[i % 2].Attach(parent, trim, true);
                pivot.localPosition = new Vector3(side * (model.width - 0.121f), Radius, i < 2 ? model.axle : -model.axle);
                wheels[i] = pivot;
            }
        }

        // La emisión cambia por vehículo. Reciclar los cuatro materiales al terminar una lección.
        sealed class Lamps
        {
            static readonly List<Lamps> Pool = new List<Lamps>();
            Transform owner;
            public readonly Material head = MaterialFactory.Emissive(new Color(0.75f, 0.8f, 0.84f), Color.black);
            public readonly Material brake = MaterialFactory.Emissive(new Color(0.48f, 0.014f, 0.018f), Color.black);
            public readonly Material left = Indicator(), right = Indicator();

            static Material Indicator() => MaterialFactory.Emissive(new Color(0.62f, 0.25f, 0.02f), Color.black);

            public static Lamps Acquire(Transform parent)
            {
                var lamps = Pool.Find(l => l.owner == null);
                if (lamps == null) { lamps = new Lamps(); Pool.Add(lamps); }
                lamps.owner = parent;
                MaterialFactory.SetEmission(lamps.head, new Color(0.4f, 0.4f, 0.38f));
                MaterialFactory.SetEmission(lamps.brake, new Color(0.6f, 0.02f, 0.02f));
                MaterialFactory.SetEmission(lamps.left, Color.black);
                MaterialFactory.SetEmission(lamps.right, Color.black);
                return lamps;
            }
        }

        // Una sola textura sin filtrado para gomas, molduras, llantas y detalles de ambas defensas.
        enum Finish { Black, Rubber, Graphite, Steel, Chrome, Plate, Mirror, Red }
        static readonly Color32[] Palette =
        {
            new Color32(14, 16, 19, 255), new Color32(32, 33, 36, 255),
            new Color32(57, 61, 66, 255), new Color32(127, 134, 143, 255),
            new Color32(200, 206, 214, 255), new Color32(225, 222, 205, 255),
            new Color32(143, 172, 192, 255), new Color32(140, 11, 18, 255)
        };
        static Material trimMaterial;

        static Material TrimMaterial()
        {
            if (trimMaterial != null) return trimMaterial;
            var texture = new Texture2D(Palette.Length, 1, TextureFormat.RGBA32, false)
            {
                name = "Acabados del tráfico", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            texture.SetPixels32(Palette);
            texture.Apply(false, true);
            trimMaterial = MaterialFactory.Lit(Color.white, 0.42f, 0.18f, texture);
            return trimMaterial;
        }

        // Una malla por acabado animable, no por pieza. La misma geometría sirve para todas las pinturas.
        sealed class Part
        {
            readonly string name;
            MeshBuilder builder = new MeshBuilder();
            Mesh mesh;

            public Part(string name) => this.name = name;

            public void Face(Vector3 outward, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Finish finish = Finish.Black)
            {
                var uv = new Vector2(((int)finish + 0.5f) / Palette.Length, 0.5f);
                if (Vector3.Dot(Vector3.Cross(b - a, d - a), outward) < 0f)
                    builder.Quad(a, d, c, b, uv, uv);
                else builder.Quad(a, b, c, d, uv, uv);
            }

            public Transform Attach(Transform parent, Material material, bool shadows = false)
            {
                if (mesh == null)
                {
                    mesh = builder.Build(name, false);
                    builder = null;
                }
                return MeshBuilder.MakeObject(name, mesh, material, parent, shadows: shadows).transform;
            }
        }

        sealed class Model
        {
            public readonly Part body, glass = new Part("Cristales"), details = new Part("Molduras"),
                head = new Part("Faros"), tail = new Part("Pilotos"), left = new Part("Indicador izquierdo"),
                right = new Part("Indicador derecho");
            public readonly Part[] wheel = { new Part("Rueda izquierda"), new Part("Rueda derecha") };
            public readonly float axle, width;
            readonly float end, belt, roof, rearBase, rearTop, frontBase, frontTop;
            readonly Style style;

            public Model(Style style)
            {
                this.style = style;
                body = new Part(style.ToString());
                bool sedan = style == Style.Sedan, suv = style == Style.Crossover;
                end = style == Style.Hatchback ? 2.035f : 2.125f;
                axle = style == Style.Hatchback ? 1.26f : 1.31f;
                width = sedan ? 0.876f : suv ? 0.89f : 0.853f;
                belt = sedan ? 0.935f : suv ? 0.995f : 0.91f;
                roof = sedan ? 1.395f : suv ? 1.49f : 1.44f;
                // Las bases de los cristales coinciden con vértices de los pasos de rueda.
                rearBase = -axle - Arch * (sedan ? Mathf.Cos(Mathf.PI / 4f) : 1f);
                frontBase = axle - Arch * Mathf.Cos(3f * Mathf.PI / 8f);
                rearTop = sedan ? -0.89f : suv ? -1.37f : -1.31f;
                frontTop = sedan ? 0.38f : suv ? 0.55f : 0.46f;

                for (int s = -1; s <= 1; s += 2)
                {
                    SidePanels(s);
                    CabinSide(s);
                    Windscreen(s);
                    Fascia(s);
                    Wheel(s, sedan ? 5 : suv ? 6 : 7);
                }
                details.Face(Vector3.down, new Vector3(-0.65f, 0.22f, -end), new Vector3(0.65f, 0.22f, -end),
                    new Vector3(0.65f, 0.22f, end), new Vector3(-0.65f, 0.22f, end));
            }

            // El ancho se recoge en las cuatro esquinas. El capó y el maletero tienen pendientes distintas.
            float Width(float z)
            {
                float f = Mathf.Clamp01((Mathf.Abs(z) - end + 0.32f) / 0.32f);
                return width - 0.152f * f * f;
            }

            float Deck(float z) => belt - 0.115f * Mathf.Clamp01((z - frontBase) / (end - frontBase))
                - 0.048f * Mathf.Clamp01((rearBase - z) / (end + rearBase));

            Vector3 Side(int s, float z, float y, float offset = 0f) =>
                new Vector3(s * (Width(z) - 0.075f * (Deck(z) - 0.12f - y) + offset), y, z);

            Vector3 Edge(int s, float z) => new Vector3(s * (Width(z) - 0.08f), Deck(z), z);

            void SidePanels(int s)
            {
                var normal = Vector3.right * s;
                void Span(float z0, float h0, float z1, float h1, bool arch)
                {
                    var a = Side(s, z0, h0);
                    var b = Side(s, z1, h1);
                    var c = Side(s, z1, Deck(z1) - 0.12f);
                    var d = Side(s, z0, Deck(z0) - 0.12f);
                    body.Face(normal, a, b, c, d);
                    var e = new Vector3(s * (Width(z0) - 0.021f), Deck(z0) - 0.043f, z0);
                    var f = new Vector3(s * (Width(z1) - 0.021f), Deck(z1) - 0.043f, z1);
                    body.Face(normal, d, c, f, e);
                    body.Face(normal, e, f, Edge(s, z1), Edge(s, z0));
                    if (z0 >= frontBase - 0.001f || z1 <= rearBase + 0.001f)
                    {
                        var u = new Vector3(0, Deck(z0) + 0.018f, z0);
                        var v = new Vector3(0, Deck(z1) + 0.018f, z1);
                        body.Face(Vector3.up, Edge(s, z0), Edge(s, z1), v, u);
                    }
                    if (arch)
                    {
                        var innerA = new Vector3(s * 0.56f, h0, z0);
                        var innerB = new Vector3(s * 0.56f, h1, z1);
                        details.Face(Vector3.down, a, b, innerB, innerA);
                        details.Face(normal, innerA, innerB, new Vector3(innerB.x, 0.22f, z1), new Vector3(innerA.x, 0.22f, z0));
                    }
                    else
                    {
                        var sill = style == Style.Crossover ? details : body;
                        sill.Face(normal, a, b, Side(s, z1, 0.22f), Side(s, z0, 0.22f), Finish.Rubber);
                    }
                }

                for (int endSign = -1; endSign <= 1; endSign += 2)
                {
                    float center = endSign * axle;
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 8f, b = (i + 1) * Mathf.PI / 8f;
                        Vector3 ArchPoint(float angle, float r) => Side(s, center - r * Mathf.Cos(angle),
                            Radius + r * Mathf.Sin(angle), r < Arch ? 0.007f : 0f);
                        var p = ArchPoint(a, Arch);
                        var q = ArchPoint(b, Arch);
                        Span(p.z, p.y, q.z, q.y, true);
                        var lip = style == Style.Crossover ? details : body;
                        lip.Face(normal, p, q, ArchPoint(b, Arch - 0.029f), ArchPoint(a, Arch - 0.029f), Finish.Rubber);
                    }
                    float start = endSign * (axle + Arch);
                    for (int i = 0; i < 4; i++)
                        Span(Mathf.Lerp(start, endSign * end, i / 4f), Radius, Mathf.Lerp(start, endSign * end, (i + 1) / 4f), Radius, false);
                }
                Span(-axle + Arch, Radius, axle - Arch, Radius, false);

                // Juntas, tiradores y estribo. El metal queda ligeramente separado de la pintura.
                void Strip(float z, float y, float length, float height, Finish finish)
                {
                    details.Face(normal, Side(s, z, y, 0.004f), Side(s, z + length, y, 0.004f),
                        Side(s, z + length, y + height, 0.004f), Side(s, z, y + height, 0.004f), finish);
                }
                Strip(-0.15f, 0.32f, 0.012f, belt - 0.44f, Finish.Graphite);
                Strip(0.79f, 0.32f, 0.012f, belt - 0.44f, Finish.Graphite);
                Strip(-0.91f, belt - 0.202f, 0.155f, 0.029f, Finish.Chrome);
                Strip(-0.095f, belt - 0.202f, 0.155f, 0.029f, Finish.Chrome);
                Strip(-axle + Arch, 0.285f, (axle - Arch) * 2, 0.026f, Finish.Graphite);
            }

            void CabinSide(int s)
            {
                var normal = Vector3.right * s;
                Vector3 Window(float z, float t) => new Vector3(s * (width - 0.08f - 0.14f * t),
                    Mathf.Lerp(belt, roof - 0.055f, t), z);
                void Band(Part part, float base0, float top0, float base1, float top1)
                    => part.Face(normal, Window(base0, 0), Window(top0, 1), Window(top1, 1), Window(base1, 0));

                float divider = style == Style.Sedan ? -0.18f : -0.11f;
                Band(body, rearBase, rearTop, rearBase + 0.23f, rearTop + 0.135f);
                if (style == Style.Hatchback)
                {
                    // Piloto vertical en el pilar del portón.
                    Vector3 Light(float t, float dz) => Window(Mathf.Lerp(rearBase, rearTop, t) + dz, t) + normal * 0.006f;
                    tail.Face(normal, Light(0.04f, 0.02f), Light(0.04f, 0.115f), Light(0.67f, 0.077f), Light(0.67f, 0.02f));
                }
                if (style == Style.Crossover)
                {
                    Band(glass, rearBase + 0.23f, rearTop + 0.135f, -1.11f, -1.03f);
                    Band(details, -1.11f, -1.03f, -1.04f, -0.96f);
                    Band(glass, -1.04f, -0.96f, divider - 0.055f, divider - 0.075f);
                }
                else Band(glass, rearBase + 0.23f, rearTop + 0.135f, divider - 0.055f, divider - 0.075f);
                Band(details, divider - 0.055f, divider - 0.075f, divider + 0.045f, divider + 0.025f);
                Band(glass, divider + 0.045f, divider + 0.025f, frontBase - 0.095f, frontTop - 0.095f);
                Band(body, frontBase - 0.095f, frontTop - 0.095f, frontBase, frontTop);
                details.Face(normal, Window(rearBase, 0) + normal * 0.004f, Window(frontBase, 0) + normal * 0.004f,
                    Window(frontBase - 0.045f, 0.045f) + normal * 0.004f, Window(rearBase + 0.045f, 0.045f) + normal * 0.004f, Finish.Steel);

                // Techo abombado, con los largueros integrados en la versión alta.
                Vector3 Crown(float z) => new Vector3(s * (width - 0.31f), roof - 0.014f, z);
                body.Face(Vector3.up, Window(rearTop, 1), Crown(rearTop), Crown(frontTop), Window(frontTop, 1));
                body.Face(Vector3.up, Crown(rearTop), new Vector3(0, roof, rearTop), new Vector3(0, roof, frontTop), Crown(frontTop));
                if (style == Style.Crossover)
                {
                    var rear = new Vector3(s * 0.56f, roof + 0.01f, -1.12f);
                    var front = new Vector3(s * 0.56f, roof + 0.01f, 0.34f);
                    var w = normal * 0.022f;
                    details.Face(Vector3.up, rear - w, rear + w, front + w, front - w, Finish.Steel);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        var drop = new Vector3(0, -0.044f, 0.065f);
                        var r = rear + w * i;
                        var f = front + w * i;
                        details.Face(normal * i, r, f, f + drop, r + new Vector3(0, drop.y, -drop.z), Finish.Graphite);
                        var cap = i < 0 ? rear : front;
                        drop.z *= i;
                        details.Face(Vector3.forward * i, cap - w, cap + w, cap + w + drop, cap - w + drop, Finish.Steel);
                    }
                }

                // Carcasa del espejo y cara reflectante hacia atrás.
                float outer = s * 0.899f;
                var a = Window(frontBase - 0.24f, 0.1f);
                var b = new Vector3(outer, a.y + 0.016f, a.z);
                var c = new Vector3(outer, a.y + 0.092f, a.z);
                var d = Window(frontBase - 0.24f, 0.34f);
                var tip = new Vector3(0, 0.012f, 0.09f);
                details.Face(Vector3.back, a, b, c, d, Finish.Mirror);
                body.Face(Vector3.up, d, c, c + tip, d + tip);
                body.Face(normal, b, c, c + tip, b + tip);
                body.Face(Vector3.forward, a + tip, d + tip, c + tip, b + tip);
                details.Face(Vector3.down, a, b, b + tip, a + tip);
            }

            void Windscreen(int sign)
            {
                float bottom = sign > 0 ? frontBase : rearBase, top = sign > 0 ? frontTop : rearTop;
                var normal = Vector3.forward * sign;
                for (int s = -1; s <= 1; s += 2)
                {
                    var outer = new Vector3(s * (width - 0.22f), roof - 0.055f, top);
                    var inner = new Vector3(s * (width - 0.31f), roof - 0.014f, top);
                    var baseCorner = Edge(s, bottom);
                    var gasket = Vector3.Lerp(baseCorner, new Vector3(0, belt + 0.018f, bottom), 0.11f);
                    body.Face(normal, baseCorner, outer, inner, gasket);
                    glass.Face(normal, gasket, inner, new Vector3(0, roof, top), new Vector3(0, belt + 0.018f, bottom));
                }
            }

            void Fascia(int sign)
            {
                bool front = sign > 0;
                var normal = Vector3.forward * sign;
                float z = sign * end, height = Deck(z);
                Vector3 P(float x, float y, float offset = 0f) => new Vector3(x, y, z + sign * offset);
                void Panel(Part part, float x0, float x1, float y, float h, float depth, Finish finish = Finish.Black)
                    => part.Face(normal, P(x0, y, depth), P(x1, y, depth), P(x1, y + h, depth), P(x0, y + h, depth), finish);

                for (int s = -1; s <= 1; s += 2)
                {
                    var shoulder = P(s * (Width(z) - 0.021f), height - 0.043f);
                    var corner = Side(s, z, height - 0.12f);
                    body.Face(normal, P(0, 0.22f), Side(s, z, 0.22f), corner, P(0, height - 0.12f));
                    body.Face(normal, P(0, height - 0.12f), corner, shoulder, P(0, height - 0.043f));
                    body.Face(normal, P(0, height - 0.043f), shoulder, Edge(s, z), P(0, height + 0.018f));

                    float lampY = height - (front ? 0.176f : 0.186f);
                    var lens = front ? head : tail;
                    var indicator = s < 0 ? left : right;
                    float sweep = style == Style.Sedan ? 0.043f : style == Style.Hatchback ? 0.067f : 0.012f;
                    float inside = style == Style.Hatchback ? 0.39f : 0.32f;
                    Vector3 Lens(float x, float y, float depth) => P(s * x, lampY + y, depth);
                    details.Face(normal, Lens(inside, 0.025f, 0.004f), Lens(0.665f, -0.024f, 0.004f),
                        Lens(0.665f, 0.132f, 0.004f), Lens(inside, 0.132f - sweep, 0.004f));
                    lens.Face(normal, Lens(inside + 0.012f, 0.037f, 0.008f), Lens(0.649f, 0.041f, 0.008f),
                        Lens(0.649f, 0.119f, 0.008f), Lens(inside + 0.012f, 0.12f - sweep, 0.008f));
                    Panel(lens, s * 0.434f, s * 0.51f, lampY + 0.016f, 0.022f, 0.008f);
                    Panel(indicator, s * 0.514f, s * 0.652f, lampY, 0.033f, 0.009f);
                    // Repetidor visible al acercarse por una calle transversal.
                    float step = (end - axle - Arch) / 4f;
                    Vector3 Corner(int k, float dy) => Side(s, z - sign * k * step, lampY + dy, 0.005f);
                    indicator.Face(Vector3.right * s, Corner(0, 0), Corner(1, 0), Corner(1, 0.039f), Corner(0, 0.039f));
                    lens.Face(Vector3.right * s, Corner(1, 0.008f), Corner(2, 0.022f), Corner(2, 0.061f), Corner(1, 0.061f));
                    Panel(details, s * 0.47f, s * 0.6f, 0.34f, 0.038f, 0.006f, front ? Finish.Chrome : Finish.Red);
                }
                Panel(details, -0.63f, 0.63f, 0.23f, 0.07f, 0.004f, Finish.Rubber);
                if (front)
                {
                    float top = style == Style.Hatchback ? 0.23f : 0.315f;
                    float bottom = style == Style.Crossover ? 0.294f : 0.201f;
                    details.Face(normal, P(-bottom, height - 0.225f, 0.004f), P(bottom, height - 0.225f, 0.004f),
                        P(top, height - 0.055f, 0.004f), P(-top, height - 0.055f, 0.004f));
                    if (style == Style.Crossover)
                    {
                        for (int i = -4; i <= 4; i++)
                            Panel(details, i * 0.064f - 0.009f, i * 0.064f + 0.009f, height - 0.217f, 0.154f, 0.009f, Finish.Steel);
                    }
                    else
                    {
                        for (int i = 0; i < 3; i++)
                        {
                            float x = Mathf.Lerp(bottom, top, 0.17f + i * 0.3f);
                            Panel(details, -x, x, height - 0.195f + 0.052f * i, 0.012f, 0.009f, Finish.Steel);
                        }
                    }
                    Panel(details, -0.41f, 0.41f, 0.315f, 0.13f, 0.005f);
                }
                else
                {
                    if (style == Style.Crossover)
                        Panel(tail, -0.34f, 0.34f, height - 0.112f, 0.024f, 0.009f);
                    else Panel(details, -0.29f, 0.29f, height - 0.124f, 0.025f, 0.005f, Finish.Chrome);
                    Panel(tail, -0.17f, 0.17f, height - 0.026f, 0.022f, 0.007f);
                }
                float plate = front ? 0.41f : 0.505f;
                Panel(details, -0.22f, 0.22f, plate, 0.126f, 0.011f);
                Panel(details, -0.205f, 0.205f, plate + 0.01f, 0.106f, 0.014f, Finish.Plate);
                for (int i = 0; i < 6; i++)
                {
                    float x = -0.154f + i * 0.05f + (i >= 3 ? 0.024f : 0f);
                    Panel(details, x, x + 0.029f, plate + 0.032f, 0.058f, 0.016f, Finish.Graphite);
                }
            }

            void Wheel(int s, int spokes)
            {
                Part part = wheel[s < 0 ? 0 : 1];
                var normal = Vector3.right * s;
                Vector3 Rim(float angle, float x, float r) => new Vector3(s * x, Mathf.Sin(angle) * r, Mathf.Cos(angle) * r);
                const int steps = 16;
                for (int i = 0; i < steps; i++)
                {
                    float a = i * 2f * Mathf.PI / steps, b = (i + 1) * 2f * Mathf.PI / steps;
                    void Band(float x0, float r0, float x1, float r1, Vector3 axis, Finish finish)
                        => part.Face(axis, Rim(a, x0, r0), Rim(a, x1, r1), Rim(b, x1, r1), Rim(b, x0, r0), finish);
                    Band(-0.09f, Radius, 0.073f, Radius, Rim(a, 0, 1), Finish.Black);
                    Band(0.073f, Radius, 0.102f, 0.298f, normal, Finish.Rubber);
                    Band(0.102f, 0.298f, 0.102f, 0.218f, normal, Finish.Rubber);
                    Band(0.102f, 0.218f, 0.104f, 0.196f, normal, Finish.Chrome);
                    if (i % 2 != 0) continue;
                    float c = (i + 2) * 2f * Mathf.PI / steps;
                    void Disc(float x, float r, Vector3 axis, Finish finish)
                        => part.Face(axis, Rim(a, x, 0), Rim(a, x, r), Rim(b, x, r), Rim(c, x, r), finish);
                    Disc(-0.09f, Radius, -normal, Finish.Rubber);
                    Disc(0.104f, 0.196f, normal, Finish.Graphite);
                    Disc(0.112f, 0.051f, normal, Finish.Steel);
                }
                for (int i = 0; i < spokes; i++)
                {
                    float a = i * 2f * Mathf.PI / spokes;
                    part.Face(normal, Rim(a - 0.47f, 0.108f, 0.039f), Rim(a - 0.12f, 0.108f, 0.198f),
                        Rim(a + 0.12f, 0.108f, 0.198f), Rim(a + 0.47f, 0.108f, 0.039f), Finish.Chrome);
                }
            }
        }
    }
}
