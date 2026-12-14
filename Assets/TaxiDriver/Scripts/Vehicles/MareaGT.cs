using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

namespace TaxiDriver
{
    /// <summary>Un único montaje glTF para la portada, el garaje y la simulación.</summary>
    public sealed class MareaGT : MonoBehaviour
    {
        static GameObject prefab;
        static Texture2D carbon, shade;
        readonly List<Material> lamps = new();
        Transform contact;

        public static Transform Build(Transform parent, VehicleLights lights, out Transform[] wheels, out Transform steering)
        {
            wheels = null;
            steering = null;
            if (prefab == null) prefab = Resources.Load<GameObject>("Models/MareaGT");
            if (prefab == null) return null;

            var car = parent.gameObject.AddComponent<MareaGT>();
            var body = Instantiate(prefab, parent, false).transform;
            body.name = "Marea GT";
            steering = new GameObject("Columna").transform;
            steering.SetParent(body, false);
            steering.localPosition = new Vector3(-.366f, .655f, .193f);
            foreach (var r in body.GetComponentsInChildren<MeshRenderer>(true))
            {
                var part = r.name;
                if (part == "Gauge" || part == "Mirror")
                {
                    r.enabled = false;
                    if (lights.vehicle != null)
                    {
                        var panel = parent.GetComponent<CockpitInstruments>() ?? parent.gameObject.AddComponent<CockpitInstruments>();
                        panel.Bind(lights.vehicle, r, part == "Gauge");
                    }
                    continue;
                }
                r.sharedMaterial = car.Finish(part, lights);
                if (part == "Steering" || part == "SteeringTrim" || part == "Mark")
                    r.transform.SetParent(steering, true);
            }

            wheels = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2;
                int side = i % 2 == 0 ? -1 : 1;
                var center = new Vector3(side * .816f, .345f, front ? 1.31f : -1.31f);
                wheels[i] = SportWheels.Build(parent, center, .345f, front ? .267f : .29f, side, front);
            }
            var plate = MeshBuilder.Primitive(PrimitiveType.Quad, "Matrícula", body, new Vector3(0, .408f, -2.309f),
                new Vector3(.432f, .134f, 1), MaterialFactory.Lit(Color.white, .35f, 0, ProceduralTextures.PracticePlate()));
            plate.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            if (shade == null) shade = ContactMap();
            var shadow = MeshBuilder.Primitive(PrimitiveType.Quad, "Sombra de contacto", parent, Vector3.zero,
                new Vector3(2.86f, 5.25f, 1), MaterialFactory.Unlit(Color.white, shade, true));
            shadow.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            car.contact = shadow.transform;
            car.LateUpdate();
            return body;
        }

        Material Lamp(Color housing, Color emission, List<Material> circuit = null)
        {
            var m = MaterialFactory.Emissive(housing, emission);
            lamps.Add(m);
            circuit?.Add(m);
            return m;
        }

        Material Finish(string part, VehicleLights lights)
        {
            switch (part)
            {
                case "Body": return MaterialFactory.Lit(new Color(1f, .393f, .028f), .835f, .38f);
                case "Carbon":
                    if (carbon == null) carbon = Weave();
                    return MaterialFactory.Lit(Color.white, .71f, .39f, carbon, new Vector2(5, 5));
                case "Glass": return MaterialFactory.Lit(new Color(.047f, .094f, .14f), .923f, .52f);
                case "Alloy": case "SteeringTrim": return MaterialFactory.Lit(new Color(.56f, .604f, .655f), .77f, .85f);
                case "Lens": return MaterialFactory.Lit(new Color(.075f, .09f, .115f), .90f, .47f);
                case "Trim": return MaterialFactory.Lit(new Color(.084f, .09f, .11f), .6f, .25f);
                case "Seats": case "Steering": return MaterialFactory.Lit(new Color(.103f, .109f, .12f), .24f);
                case "Inlay": case "Mark": return MaterialFactory.Lit(new Color(.9f, .309f, .047f), .48f, .15f);
                case "Tail": return Lamp(new Color(.67f, .018f, .014f), new Color(1.65f, .029f, .015f));
                case "Brake": return Lamp(new Color(.42f, .016f, .009f), new Color(.55f, .017f, .01f), lights.brake);
                case "DRL": return Lamp(Color.white, new Color(1.3f, 1.75f, 2));
                case "Beam": return Lamp(new Color(.76f, .86f, .94f), Color.gray, lights.head);
                case "Reverse": return Lamp(new Color(.455f, .52f, .566f), Color.black, lights.reverse);
                case "IndicatorL": case "IndicatorR":
                    return Lamp(new Color(.42f, .135f, .009f), Color.black, part == "IndicatorL" ? lights.left : lights.right);
                case "Blue": return Lamp(new Color(.01f, .07f, .7f), new Color(.01f, .085f, 2.6f));
                default: return MaterialFactory.Lit(new Color(.026f, .033f, .039f), .21f);
            }
        }

        static Texture2D Weave()
        {
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Fibra de carbono", anisoLevel = 4 };
            var pixels = new Color32[n*n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int u = (x + y) & 127, v = (x - y) & 127;
                bool over = ((u / 8 + v / 8) & 3) < 2;
                int strand = (over ? u : v) & 7;
                byte a = (byte)((over ? 39 : 24) + (strand & 1) * 4 - Mathf.Abs(strand - 4) * 2);
                pixels[y*n + x] = new Color32(a, (byte)(a + 3), (byte)(a + 7), 255);
            }
            t.SetPixels32(pixels);
            t.Apply(true, true);
            return t;
        }

        static Texture2D ContactMap()
        {
            const int w = 128, h = 256;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "Oclusión y luz de los estribos", wrapMode = TextureWrapMode.Clamp };
            var pixels = new Color[w*h];
            for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = Mathf.Abs((i + .5f) / w - .5f) * 2.86f;
                float z = Mathf.Abs((j + .5f) / h - .5f) * 5.25f;
                float dark = Mathf.InverseLerp(1.22f, .79f, x) * Mathf.InverseLerp(2.52f, 1.75f, z);
                float dx = (x - .94f) / .21f;
                float glow = Mathf.Exp(-dx * dx) * Mathf.InverseLerp(1.21f, .63f, z);
                pixels[j*w + i] = new Color(.01f, .016f + .17f * glow, .022f + .91f * glow, Mathf.Max(.83f * dark, .62f * glow));
            }
            t.SetPixels(pixels);
            t.Apply(true, true);
            return t;
        }

        void LateUpdate()
        {
            // La calzada y el suelo del estudio están a cota cero. No inclinar la sombra con la suspensión.
            var p = transform.position;
            contact.SetPositionAndRotation(new Vector3(p.x, .021f, p.z), Quaternion.Euler(90f, transform.eulerAngles.y, 0f));
        }

        void OnDestroy()
        {
            foreach (var m in lamps) Destroy(m);
        }
    }
}
