using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Semáforo físico de un acceso: poste con brazo sobre la calzada y luces que siguen a TrafficRules.</summary>
    public class TrafficLightHead : MonoBehaviour
    {
        public Vector2Int node;
        public Vector3 dir;
        Material red, amber, green;
        LightState last = (LightState)(-1);

        static readonly Color RedOn = new Color(6f, 0.25f, 0.15f), AmberOn = new Color(6f, 3.2f, 0.2f), GreenOn = new Color(0.3f, 5f, 2.2f);
        static readonly Color Off = new Color(0.03f, 0.03f, 0.03f);

        public static TrafficLightHead Create(Transform parent, Vector3 pos, Vector3 dir, Vector2Int node, float roadHalf,
            TrafficLightHead opposite = null)
        {
            var root = new GameObject("Semáforo").transform;
            root.SetParent(parent, false);
            root.position = pos;
            root.rotation = Quaternion.LookRotation(dir);
            var h = root.gameObject.AddComponent<TrafficLightHead>();
            h.node = node; h.dir = dir;

            var metal = MaterialFactory.Lit(new Color(0.16f, 0.17f, 0.18f), 0.45f, 0.6f);
            var housing = MaterialFactory.Lit(new Color(0.08f, 0.08f, 0.09f), 0.4f, 0.2f);
            MeshBuilder.Primitive(PrimitiveType.Cylinder, "Poste", root, new Vector3(0, 2.8f, 0), new Vector3(0.18f, 2.8f, 0.18f), metal);
            // brazo hacia el centro de la calzada (a la izquierda del sentido de marcha)
            float arm = roadHalf * 0.75f;
            MeshBuilder.Primitive(PrimitiveType.Cube, "Brazo", root, new Vector3(-arm / 2, 5.4f, 0), new Vector3(arm, 0.12f, 0.12f), metal);

            // Los dos accesos opuestos comparten fase. La pareja conserva
            // sus cuatro cabezas, con un solo reloj y tres materiales animados.
            if (opposite != null)
            {
                h.red = opposite.red; h.amber = opposite.amber; h.green = opposite.green;
                h.enabled = false;
            }
            else
            {
                h.red = MaterialFactory.Emissive(new Color(0.25f, 0.02f, 0.02f), Off);
                h.amber = MaterialFactory.Emissive(new Color(0.25f, 0.15f, 0.02f), Off);
                h.green = MaterialFactory.Emissive(new Color(0.02f, 0.2f, 0.1f), Off);
            }

            // cabeza colgada del brazo y otra a la altura del conductor en el poste
            foreach (var (p, sc) in new[] { (new Vector3(-arm + 0.3f, 4.75f, 0), 1f), (new Vector3(0, 2.7f, -0.25f), 0.8f) })
            {
                var head = new GameObject("Cabeza").transform;
                head.SetParent(root, false);
                head.localPosition = p;
                head.localScale = Vector3.one * sc;
                MeshBuilder.Primitive(PrimitiveType.Cube, "Caja", head, Vector3.zero, new Vector3(0.38f, 1.05f, 0.28f), housing);
                MeshBuilder.Primitive(PrimitiveType.Cube, "Placa", head, new Vector3(0, 0, 0.12f), new Vector3(0.6f, 1.25f, 0.04f), housing);
                Lamp(head, 0.32f, h.red);
                Lamp(head, 0f, h.amber);
                Lamp(head, -0.32f, h.green);
            }
            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.radius = 0.2f; col.height = 5.6f; col.center = new Vector3(0, 2.8f, 0);
            h.Refresh(true);
            return h;
        }

        static void Lamp(Transform head, float y, Material m)
        {
            var l = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Luz", head, new Vector3(0, y, -0.15f), new Vector3(0.24f, 0.02f, 0.24f), m);
            l.transform.localRotation = Quaternion.Euler(90, 0, 0);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Visera", head, new Vector3(0, y + 0.13f, -0.24f), new Vector3(0.3f, 0.02f, 0.16f), MaterialFactory.Lit(new Color(0.08f, 0.08f, 0.09f), 0.3f));
        }

        void Update() => Refresh(false);

        void Refresh(bool force)
        {
            var s = TrafficRules.LightFor(node, dir);
            if (!force && s == last) return;
            last = s;
            MaterialFactory.SetEmission(red, s == LightState.Red ? RedOn : Off);
            MaterialFactory.SetEmission(amber, s == LightState.Amber ? AmberOn : Off);
            MaterialFactory.SetEmission(green, s == LightState.Green ? GreenOn : Off);
        }
    }
}
