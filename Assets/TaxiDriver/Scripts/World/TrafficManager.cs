using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Crea y retira el tráfico y los peatones de cada lección.</summary>
    public static class TrafficManager
    {
        static Transform root;
        static readonly Color[] Paints =
        {
            new Color(0.85f, 0.86f, 0.88f), new Color(0.08f, 0.09f, 0.1f), new Color(0.55f, 0.06f, 0.06f), new Color(0.12f, 0.22f, 0.45f),
            new Color(0.45f, 0.47f, 0.5f), new Color(0.9f, 0.9f, 0.9f), new Color(0.2f, 0.32f, 0.25f), new Color(0.6f, 0.45f, 0.3f)
        };

        public static void Clear()
        {
            if (root != null) Object.Destroy(root.gameObject);
            root = null;
            TrafficCar.All.Clear();
            TrafficCar.StaticObstacles.Clear();
            Pedestrian.All.Clear();
            TrafficRules.ResetAll();
        }

        public static void Populate(LessonDef lesson, Vector3 playerSpawn, bool detailedCars)
        {
            Clear();
            root = new GameObject("Tráfico y peatones").transform;
            var rnd = new System.Random(lesson.id.GetHashCode());
            var dirs = new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
            int placed = 0, guard = 0;
            while (placed < lesson.trafficCars && guard++ < 400)
            {
                var a = new Vector2Int(rnd.Next(0, CityLayout.N + 1), rnd.Next(0, CityLayout.N + 1));
                var b = a + dirs[rnd.Next(4)];
                if (!CityLayout.InGrid(b)) continue;
                // El averiado se coloca después de Populate. Reservar su tramo
                // para que ningún vehículo nazca encima o detrás sin poder salir.
                if (lesson.parkedObstacle && lesson.route != null && lesson.route.Length > 2 &&
                    a == lesson.route[1] && b == lesson.route[2]) continue;
                float t = (float)rnd.NextDouble();
                var probe = CityLayout.NodePos(a) + CityLayout.Dir(a, b) * TrafficCar.SpawnAlong(a, b, t);
                float lateral = CityLayout.LanesBetween(a, b)[^1];
                if (Vector3.Distance(probe, playerSpawn) < 30f + lateral) continue;
                bool clash = false;
                foreach (var o in TrafficCar.All) if (Vector3.Distance(o.transform.position, probe) < 14f + lateral) { clash = true; break; }
                if (clash) continue;
                TrafficCar.Spawn(root, a, b, t, Paints[rnd.Next(Paints.Length)], detailedCars && placed < 6);
                placed++;
            }

            if (lesson.pedestrians)
            {
                int seed = 1;
                foreach (var (node, direction) in Crosswalks(lesson.route))
                    Pedestrian.Spawn(root, node, direction, seed++);
            }
        }

        // Una vuelta puede visitar el mismo paso como acceso principal y luego lateral.
        public static IEnumerable<(Vector2Int node, Vector3 direction)> Crosswalks(Vector2Int[] route)
        {
            if (route == null) yield break;
            var seen = new HashSet<(Vector2Int, Vector3)>();
            for (int k = 1; k < route.Length; k++)
            {
                var node = route[k];
                if (CityLayout.Control(node) == NodeControl.Roundabout) continue;
                var dir = CityLayout.Dir(route[k - 1], node);
                if (seen.Add((node, dir))) yield return (node, dir);
                var side = CityLayout.Right(dir);
                var from = node - new Vector2Int((int)side.x, (int)side.z);
                if (CityLayout.InGrid(from) && seen.Add((node, side))) yield return (node, side);
            }
        }

        /// <summary>Auto averiado con luces de emergencia en el carril derecho (lección de cambio de carril).</summary>
        public static GameObject SpawnBrokenCar(Vector2Int a, Vector2Int b, float along)
        {
            if (root == null) root = new GameObject("Tráfico y peatones").transform;
            var lanes = CityLayout.LanesBetween(a, b);
            var d = CityLayout.Dir(a, b);
            var pos = CityLayout.NodePos(a) + d * along + CityLayout.Right(d) * lanes[lanes.Length - 1];
            var go = new GameObject("Averiado");
            go.transform.SetParent(root, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(d));
            var lights = go.AddComponent<VehicleLights>();
            VehicleFactory.BuildProceduralCarVisual(go.transform, new Color(0.3f, 0.32f, 0.36f), lights, out _);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.85f, 0); col.size = new Vector3(1.8f, 1.3f, 4.3f);
            go.AddComponent<Rigidbody>().isKinematic = true;
            var hz = go.AddComponent<HazardBlinker>();
            hz.lights = lights;
            // triángulo de emergencia
            var tri = MeshBuilder.Primitive(PrimitiveType.Cube, "Triángulo", go.transform, new Vector3(0, 0.3f, -12f), new Vector3(0.5f, 0.45f, 0.05f), MaterialFactory.Emissive(new Color(0.8f, 0.1f, 0.05f), new Color(1f, 0.1f, 0.05f)));
            tri.transform.localRotation = Quaternion.Euler(0, 0, 45);
            TrafficCar.StaticObstacles.Add(go.transform);
            return go;
        }
    }

    /// <summary>Hace parpadear las luces de emergencia de un vehículo detenido.</summary>
    public class HazardBlinker : MonoBehaviour
    {
        public VehicleLights lights;
        void Update()
        {
            if (lights == null) return;
            bool on = Mathf.Repeat(Time.time, 0.8f) < 0.45f;
            var c = on ? new Color(4f, 1.6f, 0.1f) : Color.black;
            foreach (var m in lights.left) MaterialFactory.SetEmission(m, c);
            foreach (var m in lights.right) MaterialFactory.SetEmission(m, c);
        }
    }
}
