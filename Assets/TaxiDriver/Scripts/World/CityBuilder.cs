using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>
    /// Genera la ciudad 3D por código: calles, cruces, rotonda, aceras, edificios por zonas, señales, semáforos,
    /// farolas, árboles y el patio de prácticas. Las mallas estáticas se agrupan por material para que el móvil
    /// dibuje pocas llamadas.
    /// </summary>
    public class CityBuilder : MonoBehaviour
    {
        public static CityBuilder Instance { get; private set; }
        public Transform staticRoot, propsRoot, dynamicRoot;
        public readonly List<TrafficLightHead> lightHeads = new List<TrafficLightHead>();

        readonly Dictionary<Material, MeshBuilder> batches = new Dictionary<Material, MeshBuilder>();
        readonly Dictionary<(Material, int, int), MeshBuilder> grove = new();
        System.Random rnd;
        Material asphalt, sidewalk, grass, lot, marking, markingYellow, roof, houseRoof, curb;
        Material iron, gutter, wheelPath, shopSigns, entryGlass, trim;
        Address northFront, southFront;
        Material[] facades, stores, houseWalls;
        GraphicsQuality quality;

        const float SidewalkH = 0.15f;

        public static CityBuilder Build(GraphicsQuality q)
        {
            var go = new GameObject("Ciudad");
            var cb = go.AddComponent<CityBuilder>();
            Instance = cb;
            cb.quality = q;
            cb.Generate();
            return cb;
        }

        MeshBuilder B(Material m)
        {
            if (!batches.TryGetValue(m, out var b)) { b = new MeshBuilder(); batches[m] = b; }
            return b;
        }

        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        void Generate()
        {
            rnd = new System.Random(1234);
            staticRoot = new GameObject("Estático").transform; staticRoot.SetParent(transform, false);
            propsRoot = new GameObject("Elementos").transform; propsRoot.SetParent(transform, false);
            dynamicRoot = new GameObject("Dinámico").transform; dynamicRoot.SetParent(transform, false);

            var grain = ProceduralTextures.Asphalt();
            var bumps = quality == GraphicsQuality.Low ? null : ProceduralTextures.AggregateNormal();
            asphalt = MaterialFactory.Lit(Color.white, 0.23f, 0f, grain, normal: bumps);
            wheelPath = MaterialFactory.Lit(new Color(0.88f, 0.88f, 0.88f), 0.28f, 0f, grain, normal: bumps);
            iron = MaterialFactory.Lit(new Color(0.19f, 0.19f, 0.18f), 0.42f, 0.42f);
            gutter = MaterialFactory.Lit(new Color(0.7f, 0.68f, 0.64f), 0.18f, 0f, ProceduralTextures.Concrete(0.58f, "gutter"));
            sidewalk = MaterialFactory.Lit(Color.white, 0.12f, 0f, ProceduralTextures.Concrete(0.66f, "sidewalk", 4));
            curb = MaterialFactory.Lit(new Color(0.75f, 0.75f, 0.73f), 0.15f);
            grass = MaterialFactory.Lit(Color.white, 0.05f, 0f, ProceduralTextures.Grass());
            lot = MaterialFactory.Lit(Color.white, 0.1f, 0f, ProceduralTextures.Concrete(0.5f, "lot", 0));
            var paint = ProceduralTextures.Concrete(0.90f, "paint");
            marking = MaterialFactory.Lit(new Color(0.96f, 0.96f, 0.94f), 0.26f, 0f, paint);
            markingYellow = MaterialFactory.Lit(new Color(1f, 0.79f, 0.22f), 0.26f, 0f, paint);
            roof = MaterialFactory.Lit(Color.white, 0.1f, 0f, ProceduralTextures.Roof());
            houseRoof = MaterialFactory.Lit(Color.white, 0.2f, 0f, ProceduralTextures.HouseRoof());
            facades = new Material[5];
            for (int i = 0; i < 5; i++) facades[i] = MaterialFactory.Lit(Color.white, i == 2 ? 0.75f : 0.3f, i == 2 ? 0.3f : 0f, ProceduralTextures.Facade(i));
            stores = new Material[4];
            for (int i = 0; i < 4; i++) stores[i] = MaterialFactory.Lit(Color.white, 0.5f, 0f, ProceduralTextures.Storefront(i));
            houseWalls = new[] { MaterialFactory.Lit(new Color(0.93f, 0.9f, 0.82f), 0.15f), MaterialFactory.Lit(new Color(0.82f, 0.86f, 0.9f), 0.15f), MaterialFactory.Lit(new Color(0.95f, 0.85f, 0.7f), 0.15f), MaterialFactory.Lit(new Color(0.8f, 0.9f, 0.82f), 0.15f) };

            shopSigns = ShopSigns.Create();
            entryGlass = MaterialFactory.Lit(new Color(0.08f, 0.16f, 0.21f), 0.9f, 0.34f);
            trim = MaterialFactory.Lit(new Color(0.74f, 0.62f, 0.42f), 0.55f, 0.62f);
            // Opacos de delante hacia atrás. Pintura y rodadura escriben primero
            // la profundidad para evitar sombrear de nuevo el asfalto debajo.
            foreach (var material in stores) material.renderQueue = 2010;
            foreach (var material in facades) material.renderQueue = 2010;
            foreach (var material in houseWalls) material.renderQueue = 2010;
            wheelPath.renderQueue = gutter.renderQueue = 2020;
            asphalt.renderQueue = 2030;
            lot.renderQueue = grass.renderQueue = 2040;
            sidewalk.renderQueue = 2050;
            CityVisibility.Clear();
            BuildGround();
            BuildRoads();
            BuildBlocks();
            BuildRoundabout();
            BuildYard();
            // El horizonte comparte materiales con las torres, pero está
            // fuera del área de sombras de la ciudad y del retrovisor.
            FlushBatches();
            BuildSkyline();
            BuildSignals();
            BuildSigns();
            BuildStreetProps();
            FlushBatches();

            CityVisibility.BatchStreetFurniture(propsRoot, staticRoot);
        }

        bool Casts(Material m) => m != asphalt && m != wheelPath && m != gutter && m != marking &&
            m != markingYellow && m != grass && m != lot;

        void FlushBatches(bool separateShadows = false)
        {
            foreach (var pair in grove)
            {
                var mesh = pair.Value.Build("Arbolado", false);
                mesh.UploadMeshData(true);
                MeshBuilder.MakeObject(mesh.name, mesh, pair.Key.Item1, staticRoot).isStatic = true;
            }
            grove.Clear();
            foreach (var kv in batches)
            {
                if (kv.Value.Empty) continue;
                bool shadows = !separateShadows && Casts(kv.Key);
                // Solo el asfalto con mapa de normales requiere tangentes. Estos lotes no
                // intervienen en colisiones ni en la combinación posterior de propsRoot.
                var mesh = kv.Value.Build(kv.Key.name, kv.Key.IsKeywordEnabled("_NORMALMAP"));
                mesh.UploadMeshData(true);
                var go = MeshBuilder.MakeObject(kv.Key.name, mesh, kv.Key, staticRoot, false, shadows);
                go.isStatic = true;
            }
            batches.Clear();
        }

        // ---------- suelo y calles ----------

        void BuildGround()
        {
            var g = new MeshBuilder();
            // Todo el rectángulo central ya lo cubren aceras, cruces y asfalto.
            // Mantener el suelo en los cuatro recortes que rodean la isleta.
            float span = CityLayout.N * CityLayout.Pitch, mid = span * 0.5f;
            float band = 800f - mid;
            for (int s = -1; s <= 1; s += 2)
            {
                float outer = mid + s * (mid + band * 0.5f);
                g.Plane(new Vector3(outer, -0.02f, mid), new Vector2(band, 1600f), 6f);
                g.Plane(new Vector3(mid, -0.02f, outer), new Vector2(span, band), 6f);
            }
            g.Plane(CityLayout.NodePos(CityLayout.RoundaboutNode), new Vector2(27f, 27f), 6f, -0.02f);
            var go = MeshBuilder.MakeObject("Suelo", g.Build("suelo", false), grass, staticRoot, false, false);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(CityLayout.N * CityLayout.Pitch / 2f, -0.52f, CityLayout.N * CityLayout.Pitch / 2f);
            col.size = new Vector3(1600, 1f, 1600);
        }

        void BuildRoads()
        {
            float P = CityLayout.Pitch;
            int N = CityLayout.N;
            var road = B(asphalt);
            // cruces
            for (int i = 0; i <= N; i++)
                for (int j = 0; j <= N; j++)
                {
                    var n = new Vector2Int(i, j);
                    var h = CityLayout.NodeHalf(n);
                    road.Plane(CityLayout.NodePos(n), new Vector2(h.x * 2, h.y * 2), 8f, 0.001f);
                }
            // tramos horizontales (filas)
            for (int j = 0; j <= N; j++)
                for (int i = 0; i < N; i++)
                {
                    var a = new Vector2Int(i, j); var b = new Vector2Int(i + 1, j);
                    float x0 = i * P + CityLayout.NodeHalf(a).x, x1 = (i + 1) * P - CityLayout.NodeHalf(b).x;
                    float hw = CityLayout.RowHalf(j);
                    road.Plane(new Vector3((x0 + x1) / 2, 0, j * P), new Vector2(x1 - x0, hw * 2), 8f);
                    Markings(new Vector3(x0, 0, j * P), new Vector3(x1, 0, j * P), Vector3.right, CityLayout.RowLanes(j), hw, j == CityLayout.AvenueRow);
                }
            // tramos verticales (columnas)
            for (int i = 0; i <= N; i++)
                for (int j = 0; j < N; j++)
                {
                    var a = new Vector2Int(i, j); var b = new Vector2Int(i, j + 1);
                    float z0 = j * P + CityLayout.NodeHalf(a).y, z1 = (j + 1) * P - CityLayout.NodeHalf(b).y;
                    float hw = CityLayout.ColHalf(i);
                    road.Plane(new Vector3(i * P, 0, (z0 + z1) / 2), new Vector2(hw * 2, z1 - z0), 8f);
                    Markings(new Vector3(i * P, 0, z0), new Vector3(i * P, 0, z1), Vector3.forward, CityLayout.ColLanes(i), hw, false);
                }
            // líneas de detención y pasos de cebra en cada acceso
            for (int i = 0; i <= N; i++)
                for (int j = 0; j <= N; j++)
                {
                    var n = new Vector2Int(i, j);
                    if (CityLayout.Control(n) == NodeControl.Roundabout) continue;
                    foreach (var d in Dirs)
                    {
                        var from = n - new Vector2Int((int)d.x, (int)d.z);
                        if (!CityLayout.InGrid(from)) continue;
                        // acceso que llega al nodo moviéndose en 'd'
                        float along = CityLayout.HalfAlong(n, d);
                        float roadHalf = Mathf.Abs(d.x) > 0.5f ? CityLayout.RowHalf(j) : CityLayout.ColHalf(i);
                        var c = CityLayout.NodePos(n);
                        var right = CityLayout.Right(d);
                        // paso de cebra (ancho completo)
                        for (float s = -roadHalf + 0.6f; s < roadHalf - 0.4f; s += 1.2f)
                        {
                            var p = c - d * (along + 2f) + right * (s + 0.3f);
                            Stripe(p, d, 3f, 0.6f, marking);
                        }
                        // línea de detención (mitad derecha)
                        var sl = c - d * (along + 4f) + right * (roadHalf / 2f);
                        Stripe(sl, right, roadHalf - 0.4f, 0.45f, marking);
                    }
                }
        }

        static readonly Vector3[] Dirs = { Vector3.right, Vector3.left, Vector3.forward, Vector3.back };

        void Markings(Vector3 a, Vector3 b, Vector3 dir, float[] lanes, float half, bool avenue)
        {
            var right = CityLayout.Right(dir);
            float len = Vector3.Distance(a, b);
            var mid = (a + b) / 2;
            // La textura sigue las coordenadas del firme para que los carriles de rodadura
            // conserven exactamente el grano del asfalto al cruzar la junta.
            Vector2 StripSize(float length, float width) =>
                dir.x != 0f ? new Vector2(length, width) : new Vector2(width, length);
            for (int side = -1; side <= 1; side += 2)
            {
                var edge = mid + right * ((half - 0.12f) * side);
                B(gutter).Plane(edge, StripSize(len, 0.24f), 2f, 0.005f);
                if (quality == GraphicsQuality.Low) continue;
                foreach (float lane in lanes)
                    for (int tire = -1; tire <= 1; tire += 2)
                        B(wheelPath).Plane(mid + right * (lane * side + tire * 0.78f), StripSize(len - 8.6f, 0.39f), 8, 0.004f);
                var drain = edge + dir * (len * 0.29f * side);
                for (int k = -5; k <= 5; k++)
                    B(iron).Plane(drain + dir * (k * 0.065f), StripSize(0.045f, 0.22f), 1f, 0.012f);
            }
            if (quality != GraphicsQuality.Low)
            {
                var cover = mid + right * 1.5f + dir * 7f;
                B(iron).Ring(cover, 0f, 0.34f, 18, 1, 0.008f);
                B(gutter).Ring(cover, 0.34f, 0.39f, 18, 1, 0.008f);
            }
            // bordes
            Stripe(mid + right * (half - 0.35f), dir, len, 0.15f, marking);
            Stripe(mid - right * (half - 0.35f), dir, len, 0.15f, marking);
            if (avenue)
            {
                // doble línea continua central + discontinuas entre carriles
                Stripe(mid + right * 0.12f, dir, len, 0.12f, markingYellow);
                Stripe(mid - right * 0.12f, dir, len, 0.12f, markingYellow);
                float sep = (lanes[0] + lanes[1]) / 2f;
                Dashes(a, b, dir, right * sep, 3f, 6f);
                Dashes(a, b, dir, -right * sep, 3f, 6f);
            }
            else Dashes(a, b, dir, Vector3.zero, 3f, 5f);
        }

        void Dashes(Vector3 a, Vector3 b, Vector3 dir, Vector3 offset, float dash, float gap)
        {
            float len = Vector3.Distance(a, b);
            for (float s = 2f; s + dash < len - 2f; s += dash + gap)
                Stripe(a + dir * (s + dash / 2) + offset, dir, dash, 0.14f, marking);
        }

        /// <summary>Raya pintada: centro, dirección longitudinal, largo y ancho.</summary>
        void Stripe(Vector3 c, Vector3 along, float length, float width, Material m)
        {
            var right = CityLayout.Right(along.normalized);
            var f = along.normalized * (length / 2); var r = right * (width / 2);
            var y = Vector3.up * 0.012f;
            B(m).Quad(c - f - r + y, c + f - r + y, c + f + r + y, c - f + r + y, Vector2.zero, new Vector2(width, length));
        }

        // ---------- manzanas ----------

        void BuildBlocks()
        {
            float P = CityLayout.Pitch;
            int N = CityLayout.N;
            // La cámara usa las texturas originales por franja. El sol solo
            // necesita una malla opaca por manzana, con la misma geometría.
            FlushBatches();
            for (int i = 0; i < N; i++)
            {
                var strip = new Dictionary<Material, MeshBuilder>();
                for (int j = 0; j < N; j++)
                {
                    float x0 = i * P + CityLayout.ColHalf(i), x1 = (i + 1) * P - CityLayout.ColHalf(i + 1);
                    float z0 = j * P + CityLayout.RowHalf(j), z1 = (j + 1) * P - CityLayout.RowHalf(j + 1);
                    var rect = new Rect(x0, z0, x1 - x0, z1 - z0);
                    // esquinas recortadas junto a la rotonda
                    float notch = 0f;
                    var rb = CityLayout.RoundaboutNode;
                    bool nearRb = (i == rb.x || i + 1 == rb.x) && (j == rb.y || j + 1 == rb.y);
                    if (nearRb) notch = 7f;
                    BuildSidewalk(rect, nearRb ? CityLayout.NodePos(rb) : (Vector3?)null, notch);
                    var inner = new Rect(rect.x + 3.2f, rect.y + 3.2f, rect.width - 6.4f, rect.height - 6.4f);
                    var center = new Vector3(rect.center.x, 0, rect.center.y);
                    var zone = CityLayout.ZoneAt(center);
                    if (Mathf.Abs(center.z - CityLayout.AvenueRow * P) < P * 0.6f && zone != Zone.Residential) zone = Zone.Avenue;
                    if (nearRb) inner = Shrink(inner, CityLayout.NodePos(rb), 14f);
                    northFront = CityTrips.Front(i, j, true);
                    southFront = CityTrips.Front(i, j, false);
                    switch (zone)
                    {
                        case Zone.Residential: BuildHouses(inner); break;
                        case Zone.Avenue: BuildTowers(inner, 10f, 26f, 2); break;
                        default: BuildTowers(inner, 16f, 58f, 3); break;
                    }
                    var depth = new MeshBuilder();
                    foreach (var pair in batches)
                    {
                        if (!strip.TryGetValue(pair.Key, out var color))
                            strip[pair.Key] = color = new MeshBuilder();
                        color.AppendBatch(pair.Value, true);
                        if (Casts(pair.Key)) depth.AppendBatch(pair.Value, false);
                    }
                    batches.Clear();
                    if (!depth.Empty)
                    {
                        var mesh = depth.Build("Sombra de manzana", false);
                        mesh.UploadMeshData(true);
                        var caster = MeshBuilder.MakeObject(mesh.name, mesh, curb, staticRoot);
                        caster.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                        caster.isStatic = true;
                    }
                }
                foreach (var pair in strip) batches.Add(pair.Key, pair.Value);
                FlushBatches(separateShadows: true);
            }
        }

        static Rect Shrink(Rect r, Vector3 avoid, float d)
        {
            // aleja el área edificable de la esquina de la rotonda
            if (Mathf.Abs(r.xMin - avoid.x) < Mathf.Abs(r.xMax - avoid.x)) r.xMin += d; else r.xMax -= d;
            return r;
        }

        void BuildSidewalk(Rect rect, Vector3? notchCorner, float notch)
        {
            var mb = B(sidewalk);
            if (notchCorner == null || notch <= 0f)
            {
                mb.Box(new Vector3(rect.center.x, 0, rect.center.y), new Vector3(rect.width, SidewalkH, rect.height), new Vector2(3f, 3f));
                AddCollider(new Vector3(rect.center.x, SidewalkH / 2, rect.center.y), new Vector3(rect.width, SidewalkH, rect.height));
                return;
            }
            // 3x3 celdas: se omite la celda de la esquina cercana a la rotonda
            var nc = notchCorner.Value;
            float[] xs = { rect.xMin, rect.xMin + notch, rect.xMax - notch, rect.xMax };
            float[] zs = { rect.yMin, rect.yMin + notch, rect.yMax - notch, rect.yMax };
            for (int a = 0; a < 3; a++)
                for (int b = 0; b < 3; b++)
                {
                    float cx = (xs[a] + xs[a + 1]) / 2, cz = (zs[b] + zs[b + 1]) / 2;
                    bool corner = (a != 1 && b != 1) && Vector2.Distance(new Vector2(cx, cz), new Vector2(nc.x, nc.z)) < notch * 2.5f;
                    if (corner) continue;
                    var size = new Vector3(xs[a + 1] - xs[a], SidewalkH, zs[b + 1] - zs[b]);
                    mb.Box(new Vector3(cx, 0, cz), size, new Vector2(3f, 3f));
                    AddCollider(new Vector3(cx, SidewalkH / 2, cz), size);
                }
        }

        void AddCollider(Vector3 c, Vector3 size)
        {
            var go = new GameObject("Col");
            go.transform.SetParent(staticRoot, false);
            go.transform.position = c;
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
        }

        void BuildHouses(Rect a)
        {
            // césped del interior de la manzana
            B(grass).Box(new Vector3(a.center.x, SidewalkH, a.center.y), new Vector3(a.width, 0.04f, a.height), new Vector2(6f, 6f));
            float step = 15f;
            for (float x = a.xMin + 6f; x < a.xMax - 5f; x += step)
            {
                House(new Vector3(x, SidewalkH, a.yMin + 5.5f), 0f);
                House(new Vector3(x, SidewalkH, a.yMax - 5.5f), 180f);
            }
            for (float z = a.yMin + 18f; z < a.yMax - 16f; z += step)
            {
                House(new Vector3(a.xMin + 5.5f, SidewalkH, z), 90f);
                House(new Vector3(a.xMax - 5.5f, SidewalkH, z), -90f);
            }
            // árboles del patio interior
            for (int k = 0; k < 4; k++) Tree(new Vector3(R(a.xMin + 16, a.xMax - 16), SidewalkH, R(a.yMin + 16, a.yMax - 16)), R(0.8f, 1.2f));
        }

        void House(Vector3 p, float yaw)
        {
            float w = R(8f, 10.5f), d = R(7.5f, 9f), h = R(5.5f, 7f);
            var rot = Quaternion.Euler(0, yaw, 0);
            if (yaw == 0f && Mathf.Abs(p.x - southFront.walk.x) < 0.1f)
                Entrance(southFront, p.z - d * 0.5f, Vector3.back);
            if (yaw == 180f && Mathf.Abs(p.x - northFront.walk.x) < 0.1f)
                Entrance(northFront, p.z + d * 0.5f, Vector3.forward);
            var wall = houseWalls[rnd.Next(houseWalls.Length)];
            bool sideWall = Mathf.Abs(yaw) == 90f;
            CityVisibility.Building(p, sideWall ? d : w, h, sideWall ? w : d);
            // paredes (caja orientada: construimos en local y rotamos los vértices)
            var walls = new MeshBuilder();
            walls.Box(Vector3.zero, new Vector3(w, h, d), new Vector2(3f, 3f), false);
            AppendTransformed(B(wall), walls, p, rot);
            // ventanas y puerta (rectángulos oscuros en la fachada principal, que mira a -Z local = la calle)
            var win = new MeshBuilder();
            for (int k = -1; k <= 1; k += 2)
            {
                win.Box(new Vector3(k * w * 0.28f, h * 0.55f, -d / 2 - 0.02f), new Vector3(1.3f, 1.2f, 0.06f), Vector2.one, true, false, false);
                win.Box(new Vector3(k * w * 0.28f, h * 0.2f + 0.6f, -d / 2 - 0.02f), new Vector3(1.3f, 1.1f, 0.06f), Vector2.one, true, false, false);
            }
            win.Box(new Vector3(0, 1.05f, -d / 2 - 0.02f), new Vector3(1.0f, 2.1f, 0.08f), Vector2.one, true, false, false);
            AppendTransformed(B(MaterialFactory.Lit(new Color(0.12f, 0.15f, 0.19f), 0.85f, 0.2f)), win, p, rot);
            // tejado a dos aguas
            var rf = new MeshBuilder();
            float rh = 2.2f, ov = 0.5f;
            var A = new Vector3(-w / 2 - ov, h, -d / 2 - ov); var Bv = new Vector3(w / 2 + ov, h, -d / 2 - ov);
            var C = new Vector3(w / 2 + ov, h + rh, 0); var D = new Vector3(-w / 2 - ov, h + rh, 0);
            var E = new Vector3(-w / 2 - ov, h, d / 2 + ov); var F = new Vector3(w / 2 + ov, h, d / 2 + ov);
            rf.Quad(A, D, C, Bv, Vector2.zero, new Vector2(w / 3, 2));
            rf.Quad(F, C, D, E, Vector2.zero, new Vector2(w / 3, 2));
            AppendTransformed(B(houseRoof), rf, p, rot);
            var gable = new MeshBuilder();
            // hastiales (triángulos como quads degenerados)
            gable.Quad(new Vector3(-w / 2, h, d / 2), new Vector3(-w / 2, h + rh - 0.1f, 0), new Vector3(-w / 2, h + rh - 0.1f, 0), new Vector3(-w / 2, h, -d / 2), Vector2.zero, Vector2.one);
            gable.Quad(new Vector3(w / 2, h, -d / 2), new Vector3(w / 2, h + rh - 0.1f, 0), new Vector3(w / 2, h + rh - 0.1f, 0), new Vector3(w / 2, h, d / 2), Vector2.zero, Vector2.one);
            AppendTransformed(B(wall), gable, p, rot);
            AddRotatedCollider(p + Vector3.up * (h / 2), new Vector3(w, h, d), rot);
        }

        void AddRotatedCollider(Vector3 c, Vector3 size, Quaternion rot)
        {
            var go = new GameObject("Col edificio");
            go.transform.SetParent(staticRoot, false);
            go.transform.SetPositionAndRotation(c, rot);
            go.AddComponent<BoxCollider>().size = size;
            go.isStatic = true;
        }

        static void AppendTransformed(MeshBuilder target, MeshBuilder src, Vector3 pos, Quaternion rot)
        {
            target.Append(src, pos, rot);
        }

        void BuildTowers(Rect a, float minH, float maxH, int maxPerSide)
        {
            B(lot).Box(new Vector3(a.center.x, SidewalkH, a.center.y), new Vector3(a.width, 0.03f, a.height), new Vector2(4f, 4f));
            int nx = Mathf.Clamp(Mathf.RoundToInt(a.width / 26f), 1, maxPerSide);
            int nz = Mathf.Clamp(Mathf.RoundToInt(a.height / 26f), 1, maxPerSide);
            float cw = a.width / nx, cd = a.height / nz;
            for (int ix = 0; ix < nx; ix++)
                for (int iz = 0; iz < nz; iz++)
                {
                    if (nx > 2 && nz > 2 && ix == 1 && iz == 1) continue; // patio interior
                    float w = cw - R(1f, 3f), d = cd - R(1f, 3f);
                    float h = Mathf.Round(R(minH, maxH) / 3.2f) * 3.2f;
                    var c = new Vector3(a.xMin + cw * (ix + 0.5f), SidewalkH, a.yMin + cd * (iz + 0.5f));
                    CityVisibility.Building(c, w, h, d);
                    int style = rnd.Next(5);
                    var fac = facades[style];
                    Vector2 tile = style == 2 ? new Vector2(24f, 25.6f) : style == 3 || style == 4 ? new Vector2(style == 3 ? 18f : 15f, 3.2f * (style == 3 ? 6 : 5)) : new Vector2(12f, 12.8f);
                    // planta baja comercial
                    float gh = 4f;
                    B(stores[rnd.Next(4)]).Box(c, new Vector3(w + 0.3f, gh, d + 0.3f), new Vector2(8f, 4f), false);
                    B(fac).Box(c + Vector3.up * gh, new Vector3(w, h - gh, d), tile, false);
                    if (iz == 0 && Mathf.Abs(c.x - southFront.walk.x) < cw * 0.5f)
                        Entrance(southFront, c.z - (d + 0.3f) * 0.5f, Vector3.back);
                    if (iz == nz - 1 && Mathf.Abs(c.x - northFront.walk.x) < cw * 0.5f)
                        Entrance(northFront, c.z + (d + 0.3f) * 0.5f, Vector3.forward);
                    // Marquesina sobre escaparates y forjados con relieve, solo en las caras de calle.
                    if (quality != GraphicsQuality.Low)
                    {
                        for (int side = -1; side <= 1; side += 2)
                        {
                            bool alongX = side < 0 ? iz == 0 : iz == nz - 1;
                            bool alongZ = side < 0 ? ix == 0 : ix == nx - 1;
                            for (float floor = gh; floor < h - 0.5f; floor += 3.2f)
                            {
                                bool canopy = floor == gh;
                                if (!canopy && (style == 2 || quality == GraphicsQuality.Medium)) break;
                                float depth = canopy ? 1.15f : 0.22f;
                                var level = c + Vector3.up * (floor - (canopy ? 0.35f : 0.10f));
                                var ledge = B(canopy ? iron : curb);
                                if (alongX) ledge.Box(level + Vector3.forward * (side * (d + depth) / 2f), new Vector3(w, 0.16f, depth), Vector2.one, true, true);
                                if (alongZ) ledge.Box(level + Vector3.right * (side * (w + depth) / 2f), new Vector3(depth, 0.16f, d), Vector2.one, true, true);
                            }
                        }
                    }
                    // pretil
                    B(curb).Box(c + Vector3.up * h, new Vector3(w + 0.2f, 0.6f, d + 0.2f), new Vector2(3, 3), true);
                    if (h > 30f && rnd.NextDouble() < 0.6)
                        B(roof).Box(c + Vector3.up * (h + 0.6f), new Vector3(w * 0.35f, 3f, d * 0.35f), new Vector2(4, 4));
                    AddCollider(c + Vector3.up * (h / 2), new Vector3(w + 0.3f, h, d + 0.3f));
                }
        }

        void Entrance(Address place, float facade, Vector3 outward)
        {
            var wall = new Vector3(place.walk.x, SidewalkH, facade);
            place.Door = wall + outward * 0.58f + Vector3.up * 0.04f;
            bool home = place.kind == PlaceKind.Home;
            float width = home ? 1.14f : 2.28f;
            float path = Mathf.Abs(wall.z - place.walk.z);
            B(curb).Box(wall + outward * (0.5f * path), new Vector3(width + 0.4f, 0.049f, path), Vector2.one);
            B(iron).Box(wall + outward * 0.08f, new Vector3(width, 2.45f, 0.16f), Vector2.one);
            B(entryGlass).Box(wall + outward * 0.17f + Vector3.up * 0.16f,
                new Vector3(width - 0.18f, 2.17f, 0.06f), Vector2.one);
            for (int side = -1; side <= 1; side += 2)
            {
                var knob = wall + outward * 0.225f + Vector3.right * (home ? 0.32f : side * 0.16f);
                if (!home || side > 0)
                    B(trim).Box(knob + Vector3.up * 0.84f, new Vector3(0.048f, 0.55f, 0.075f), Vector2.one);
                // Delimitar una sola plaza frente a este portal sin invadir el paso.
                Stripe(place.bay + Vector3.right * (3.45f * side), outward, 1.62f, 0.09f, marking);
            }
            if (home)
            {
                B(houseRoof).Box(wall + outward * 0.55f + Vector3.up * 2.48f, new Vector3(1.85f, 0.14f, 1.2f), Vector2.one, true, true);
                B(trim).Box(wall + outward * 0.13f + Vector3.up * 2.26f, new Vector3(1.12f, 0.06f, 0.16f), Vector2.one);
            }
            else
            {
                B(iron).Box(wall + outward * 0.18f, new Vector3(0.055f, 2.4f, 0.08f), Vector2.one);
                var sign = wall + Vector3.up * 3.04f + outward * 0.49f;
                B(iron).Box(sign - outward * 0.25f, new Vector3(5.04f, 0.89f, 0.5f), Vector2.one, true, true, false);
                ShopSigns.Add(B(shopSigns), place, sign + outward * 0.015f, outward);
            }
        }

        // ---------- rotonda ----------

        void BuildRoundabout()
        {
            var c = CityLayout.NodePos(CityLayout.RoundaboutNode);
            float ir = CityLayout.IslandRadius;
            var island = new MeshBuilder();
            island.Cylinder(c, ir, 0.22f, 40, 2f);
            MeshBuilder.MakeObject("Isleta", island.Build(), curb, staticRoot);
            B(grass).Ring(c, 0f, ir - 0.35f, 40, 4f, 0.23f);
            B(marking).Ring(c, ir + 0.4f, ir + 0.55f, 48, 1f, 0.012f);
            var col = new GameObject("Col isleta");
            col.transform.SetParent(staticRoot, false);
            col.transform.position = c + Vector3.up * 0.5f;
            var cc = col.AddComponent<CapsuleCollider>(); cc.radius = ir; cc.height = 1f; cc.direction = 1;
            // escultura central
            var art = MaterialFactory.Lit(VehicleFactory.TaxiYellow, 0.7f, 0.6f);
            var s = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Monumento", propsRoot, c + Vector3.up * 2.2f, new Vector3(0.9f, 2f, 0.9f), art);
            MeshBuilder.Primitive(PrimitiveType.Sphere, "Monumento esfera", propsRoot, c + Vector3.up * 4.6f, Vector3.one * 1.6f, art);
            s.isStatic = true;
            for (int k = 0; k < 6; k++)
            {
                float ang = k * 60f * Mathf.Deg2Rad;
                Tree(c + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * (ir - 1.4f) + Vector3.up * 0.22f, 0.55f);
            }
            // marcas de ceda el paso en las entradas
            foreach (var d in Dirs)
            {
                var entry = c - d * (CityLayout.RoundaboutRadius + 4.6f) + CityLayout.Right(d) * 3f;
                for (int k = -1; k <= 1; k++) Stripe(entry + CityLayout.Right(d) * k * 1.6f, CityLayout.Right(d), 0.9f, 0.5f, marking);
            }
        }

        // ---------- patio de prácticas ----------

        void BuildYard()
        {
            var y = CityLayout.Yard;
            var c = new Vector3(y.center.x, 0, y.center.y);
            B(asphalt).Plane(c, new Vector2(y.width, y.height), 8f, 0.004f);
            // Franjas de separación entre los ejercicios. El eslalon admite ambos giros.
            foreach (var x in new[] { y.xMin + 15f, y.xMin + 29f, c.x - 9f, c.x + 9f, y.xMax - 33f, y.xMax - 19f })
            {
                var lane = new Vector3(x, 0, y.yMin + 7);
                Stripe(lane + Vector3.forward * 47, Vector3.forward, 94, 0.11f, markingYellow);
                Dashes(lane, lane + Vector3.forward * 94, Vector3.forward, Vector3.right * 0.25f, 1.5f, 2.5f);
            }
            foreach (var x in new[] { y.xMin + 22f, c.x, y.xMax - 26f })
            {
                float start = x == c.x ? 10f : x < c.x ? 14f : 58f;
                Stripe(new Vector3(x, 0, y.yMin + start + 4f), Vector3.right, 5f, 0.24f, marking);
                if (quality != GraphicsQuality.Low)
                    for (int side = -1; side <= 1; side += 2)
                        B(wheelPath).Plane(new Vector3(x + side * 0.87f, 0, y.yMin + start + 5), new Vector2(0.42f, 18), 8f, 0.007f);
            }
            // plazas de aparcamiento pintadas y línea perimetral
            Stripe(new Vector3(c.x, 0, y.yMin + 1), Vector3.right, y.width - 2, 0.2f, marking);
            Stripe(new Vector3(c.x, 0, y.yMax - 1), Vector3.right, y.width - 2, 0.2f, marking);
            Stripe(new Vector3(y.xMin + 1, 0, c.z), Vector3.forward, y.height - 2, 0.2f, marking);
            Stripe(new Vector3(y.xMax - 1, 0, c.z), Vector3.forward, y.height - 2, 0.2f, marking);
            for (float x = y.xMin + 8; x < y.xMax - 8; x += 3.2f)
                Stripe(new Vector3(x, 0, y.yMax - 6), Vector3.forward, 5f, 0.12f, marking);
            // valla
            var fence = MaterialFactory.Lit(new Color(0.35f, 0.38f, 0.4f), 0.6f, 0.8f);
            foreach (var e in new[] { (new Vector3(c.x, 0, y.yMin - 0.5f), new Vector3(y.width + 1, 1.6f, 0.1f)), (new Vector3(c.x, 0, y.yMax + 0.5f), new Vector3(y.width + 1, 1.6f, 0.1f)), (new Vector3(y.xMin - 0.5f, 0, c.z), new Vector3(0.1f, 1.6f, y.height + 1)), (new Vector3(y.xMax + 0.5f, 0, c.z), new Vector3(0.1f, 1.6f, y.height + 1)) })
            {
                // Zócalo bajo y barandilla abierta. El límite físico no cambia.
                Vector3 size = e.Item2;
                size.y = 0.37f;
                B(curb).Box(e.Item1, size, Vector2.one);
                size.y = 0.07f;
                for (int rail = 0; rail < 3; rail++)
                    B(fence).Box(e.Item1 + Vector3.up * (0.54f + rail * 0.49f), size, Vector2.one, true, true);
                var direction = size.x > size.z ? Vector3.right : Vector3.forward;
                float length = Mathf.Max(size.x, size.z);
                int count = Mathf.CeilToInt(length / 3.2f);
                for (int i = 0; i < count; i++)
                {
                    var post = e.Item1 + direction * (length * (i / (float)count - 0.5f));
                    B(iron).Box(post, new Vector3(0.11f, 1.62f, 0.11f), Vector2.one);
                    B(markingYellow).Box(post + Vector3.up * 1.25f, new Vector3(0.12f, 0.18f, 0.12f), Vector2.one);
                }
                AddCollider(e.Item1 + Vector3.up * 0.8f, e.Item2);
            }
            // caseta de la autoescuela
            var booth = new Vector3(y.xMax - 10, 0, y.yMin + 8);
            B(houseWalls[0]).Box(booth, new Vector3(8, 3.2f, 5), new Vector2(3, 3), false);
            B(roof).Plane(booth, new Vector2(8.6f, 5.6f), 4, 3.21f);
            B(iron).Box(booth + new Vector3(0, 2.85f, 2.95f), new Vector3(8.4f, 0.13f, 1.25f), Vector2.one, true, true);
            B(stores[2]).Box(booth + new Vector3(0, 0.12f, 2.51f), new Vector3(7.7f, 2.72f, 0.04f), new Vector2(7.7f, 2.72f));
            for (int i = 0; i < 14; i++)
            {
                var outside = new Vector3(y.xMin + 3 + i * 9.5f, 0, y.yMax + 5 + (i % 3) * 1.3f);
                Tree(outside, 1.3f + 0.45f * Compat.Hash01(i, 0, 1));
                if (i % 3 == 0) Lamp(outside + Vector3.back * 3f, Vector3.back);
            }
            AddCollider(booth + Vector3.up * 1.6f, new Vector3(8, 3.2f, 5));
            for (int k = 0; k < 6; k++) Lamp(new Vector3(y.xMin + 6 + k * (y.width - 12) / 5f, 0, y.yMin - 1.5f), Vector3.forward);
        }

        // ---------- horizonte lejano ----------

        void BuildSkyline()
        {
            var center = new Vector3(CityLayout.N * CityLayout.Pitch / 2f, 0, CityLayout.N * CityLayout.Pitch / 2f);
            for (int k = 0; k < 70; k++)
            {
                float ang = k / 70f * Mathf.PI * 2 + R(-0.03f, 0.03f);
                float dist = R(430f, 650f);
                var p = center + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * dist;
                float w = R(18, 40), d = R(18, 40), h = R(20, 110);
                int style = rnd.Next(5);
                B(facades[style]).Box(p, new Vector3(w, h, d), style == 2 ? new Vector2(24f, 25.6f) : new Vector2(12f, 12.8f), false);
                B(roof).Plane(p, new Vector2(w, d), 8, h);
            }
            // colinas/arbolado del perímetro
            for (int k = 0; k < 90; k++)
            {
                float ang = k / 90f * Mathf.PI * 2;
                var p = center + new Vector3(Mathf.Cos(ang), 0, Mathf.Sin(ang)) * R(300f, 380f);
                if (CityLayout.Yard.Contains(new Vector2(p.x, p.z))) continue;
                Tree(p, R(1.3f, 2f));
            }
        }

        // ---------- semáforos ----------

        void BuildSignals()
        {
            for (int i = 0; i <= CityLayout.N; i++)
                for (int j = 0; j <= CityLayout.N; j++)
                {
                    var n = new Vector2Int(i, j);
                    if (CityLayout.Control(n) != NodeControl.TrafficLight) continue;
                    TrafficLightHead horizontal = null, vertical = null;
                    foreach (var d in Dirs)
                    {
                        var from = n - new Vector2Int((int)d.x, (int)d.z);
                        if (!CityLayout.InGrid(from)) continue;
                        float roadHalf = Mathf.Abs(d.x) > 0.5f ? CityLayout.RowHalf(j) : CityLayout.ColHalf(i);
                        var pos = CityLayout.NodePos(n) - d * (CityLayout.HalfAlong(n, d) + 4.5f) + CityLayout.Right(d) * (roadHalf + 1.2f);
                        bool onRow = Mathf.Abs(d.x) > 0.5f;
                        var head = TrafficLightHead.Create(propsRoot, pos, d, n, roadHalf, onRow ? horizontal : vertical);
                        if (onRow) horizontal = head; else vertical = head;
                        lightHeads.Add(head);
                    }
                }
        }

        // ---------- señales verticales ----------

        void BuildSigns()
        {
            for (int i = 0; i <= CityLayout.N; i++)
                for (int j = 0; j <= CityLayout.N; j++)
                {
                    var n = new Vector2Int(i, j);
                    var ctl = CityLayout.Control(n);
                    foreach (var d in Dirs)
                    {
                        var from = n - new Vector2Int((int)d.x, (int)d.z);
                        if (!CityLayout.InGrid(from)) continue;
                        float roadHalf = Mathf.Abs(d.x) > 0.5f ? CityLayout.RowHalf(j) : CityLayout.ColHalf(i);
                        var basePos = CityLayout.NodePos(n) - d * (CityLayout.HalfAlong(n, d) + 4.2f) + CityLayout.Right(d) * (roadHalf + 0.9f);
                        if (ctl == NodeControl.AllWayStop) Sign(basePos, d, "stop", 0.75f);
                        else if (ctl == NodeControl.Roundabout)
                        {
                            Sign(basePos, d, "yield", 0.8f);
                            Sign(basePos - d * 8f, d, "roundabout", 0.7f);
                        }
                        // límites de velocidad al salir de cada cruce
                        var after = CityLayout.NodePos(from) + d * (CityLayout.HalfAlong(from, d) + 8f) + CityLayout.Right(d) * (roadHalf + 0.9f);
                        var mid = Vector3.Lerp(CityLayout.NodePos(from), CityLayout.NodePos(n), 0.5f);
                        if ((i + j) % 2 == 0) Sign(after, d, "limit" + CityLayout.SpeedLimitAt(mid), 0.7f);
                        if (CityLayout.ZoneAt(mid) == Zone.Residential && ctl != NodeControl.Roundabout && (i + j) % 2 == 1)
                            Sign(basePos - d * 10f, d, "crosswalk", 0.7f);
                    }
                }
        }

        public GameObject Sign(Vector3 pos, Vector3 facingTraffic, string id, float size)
        {
            var root = new GameObject("Señal " + id);
            root.transform.SetParent(propsRoot, false);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.LookRotation(facingTraffic);
            var pole = MaterialFactory.Lit(new Color(0.55f, 0.57f, 0.6f), 0.5f, 0.8f);
            MeshBuilder.Primitive(PrimitiveType.Cylinder, "Poste", root.transform, new Vector3(0, 1.2f, 0), new Vector3(0.07f, 1.2f, 0.07f), pole);
            var face = MeshBuilder.Primitive(PrimitiveType.Quad, "Cara", root.transform, new Vector3(0, 2.3f, -0.04f), Vector3.one * size, MaterialFactory.Unlit(Color.white, ProceduralTextures.Sign(id), true));
            var back = MeshBuilder.Primitive(PrimitiveType.Quad, "Dorso", root.transform, new Vector3(0, 2.3f, -0.03f), Vector3.one * size * 0.95f, pole);
            back.transform.localRotation = Quaternion.Euler(0, 180, 0);
            face.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            root.isStatic = true;
            return root;
        }

        // ---------- farolas y árboles ----------

        void BuildStreetProps()
        {
            float P = CityLayout.Pitch;
            for (int j = 0; j <= CityLayout.N; j++)
                for (int i = 0; i < CityLayout.N; i++)
                {
                    float hw = CityLayout.RowHalf(j);
                    for (float x = i * P + 18; x < (i + 1) * P - 14; x += 22)
                    {
                        Lamp(new Vector3(x, SidewalkH, j * P - hw - 0.6f), Vector3.forward);
                        Lamp(new Vector3(x + 11, SidewalkH, j * P + hw + 0.6f), Vector3.back);
                        var z = new Vector3(x + 5.5f, SidewalkH, j * P - hw - 1.6f);
                        if (CityLayout.ZoneAt(z) == Zone.Residential || j == CityLayout.AvenueRow) { Tree(z, R(0.7f, 1f)); Tree(new Vector3(x + 16, SidewalkH, j * P + hw + 1.6f), R(0.7f, 1f)); }
                    }
                }
            for (int i = 0; i <= CityLayout.N; i++)
                for (int j = 0; j < CityLayout.N; j++)
                {
                    float hw = CityLayout.ColHalf(i);
                    for (float z = j * P + 20; z < (j + 1) * P - 14; z += 24)
                    {
                        Lamp(new Vector3(i * P - hw - 0.6f, SidewalkH, z), Vector3.right);
                        Lamp(new Vector3(i * P + hw + 0.6f, SidewalkH, z + 12), Vector3.left);
                    }
                }
        }

        Material lampPole, lampHead, trunk;
        Material[] leaves;

        void Lamp(Vector3 p, Vector3 towardRoad)
        {
            if (lampPole == null)
            {
                lampPole = MaterialFactory.Lit(new Color(0.22f, 0.24f, 0.26f), 0.5f, 0.7f);
                lampHead = MaterialFactory.Emissive(new Color(0.9f, 0.88f, 0.8f), new Color(0.25f, 0.24f, 0.2f));
            }
            var root = new GameObject("Farola").transform;
            root.SetParent(propsRoot, false);
            root.position = p;
            root.rotation = Quaternion.LookRotation(towardRoad);
            MeshBuilder.Primitive(PrimitiveType.Cylinder, "Poste", root, new Vector3(0, 3.5f, 0), new Vector3(0.14f, 3.5f, 0.14f), lampPole);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Brazo", root, new Vector3(0, 6.9f, 0.7f), new Vector3(0.08f, 0.08f, 1.5f), lampPole);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Luminaria", root, new Vector3(0, 6.82f, 1.4f), new Vector3(0.35f, 0.1f, 0.6f), lampHead);
            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.radius = 0.15f; col.height = 7f; col.center = new Vector3(0, 3.5f, 0);
            root.gameObject.isStatic = true;
        }

        void Tree(Vector3 p, float scale)
        {
            // Dividir las copas por sector permite descartar las que quedan
            // fuera de cámara sin simplificar ni una rama del modelo original.
            MeshBuilder Sector(Material material)
            {
                var key = (material, Mathf.FloorToInt((p.x + 22) / 144f), Mathf.FloorToInt((p.z + 22) / CityLayout.Pitch));
                if (!grove.TryGetValue(key, out var mesh)) grove[key] = mesh = new MeshBuilder();
                return mesh;
            }
            if (trunk == null)
            {
                trunk = MaterialFactory.Lit(new Color(0.3f, 0.22f, 0.15f), 0.1f);
                Texture2D texture = ProceduralTextures.Foliage();
                leaves = new[] { MaterialFactory.Lit(new Color(0.35f, 0.53f, 0.28f), 0.08f, 0f, texture),
                    MaterialFactory.Lit(new Color(0.50f, 0.62f, 0.32f), 0.08f, 0f, texture),
                    MaterialFactory.Lit(new Color(0.28f, 0.47f, 0.32f), 0.08f, 0f, texture) };
            }
            var root = new GameObject("Árbol").transform;
            root.SetParent(propsRoot, false);
            root.position = p;
            root.localScale = Vector3.one * scale;
            root.rotation = Quaternion.Euler(0, R(0, 360), 0);
            Sector(trunk).Cylinder(p, 0.14f * scale, 3.7f * scale, 7, 1);
            int palette = rnd.Next(leaves.Length);
            int seed = Mathf.RoundToInt(p.x * 47f + p.z * 31f);
            bool low = quality == GraphicsQuality.Low;
            int branches = low ? 3 : 5;
            Sector(leaves[palette]).LeafCluster(root.TransformPoint(0, 4.5f, 0), new Vector3(1.48f, 1.62f, 1.49f) * scale, seed, low ? 6 : 9);
            for (int k = 0; k < branches; k++)
            {
                float h = 3.4f + 0.9f * Compat.Hash01(seed, k, 7);
                var dir = root.rotation * Quaternion.Euler(0, k * 360f / branches, 0) * Vector3.forward;
                var center = p + (Vector3.up * h + dir * 1.03f) * scale;
                var limb = new MeshBuilder();
                limb.Cylinder(Vector3.zero, 0.065f * scale, 1.65f * scale, 5, 1f);
                Sector(trunk).Append(limb, p + Vector3.up * ((h - 1.55f) * scale), Quaternion.FromToRotation(Vector3.up, dir + Vector3.up * 1.55f));
                Sector(leaves[(palette + k % 2) % leaves.Length]).LeafCluster(center, new Vector3(1.13f, 1.22f, 1.08f) * scale, seed + k, low ? 5 : 7);
            }
            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.radius = 0.2f; col.height = 3f; col.center = new Vector3(0, 1.5f, 0);
            root.gameObject.isStatic = true;
        }
    }
}
