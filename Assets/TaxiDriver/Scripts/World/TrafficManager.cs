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
            new Color(0.88f, 0.89f, 0.88f), new Color(0.10f, 0.31f, 0.63f), new Color(0.65f, 0.08f, 0.11f),
            new Color(0.51f, 0.55f, 0.61f), new Color(0.13f, 0.34f, 0.31f), new Color(0.76f, 0.38f, 0.14f),
            new Color(0.20f, 0.23f, 0.28f), new Color(0.38f, 0.51f, 0.63f), new Color(0.68f, 0.59f, 0.47f),
            new Color(0.11f, 0.13f, 0.17f)
        };

        // El primer grupo conserva los tres perfiles urbanos a cualquier calidad.
        // En alta se alternan dos modelos glTF, en vez de seis copias consecutivas.
        public static bool UseDetailedModel(bool high, LessonKind kind, int index) =>
            high && (index == (kind == LessonKind.FreeDrive ? 3 : 1) || index == 9);

        // Parte del tráfico libre conserva la avenida como eje de su recorrido.
        // Los demás coches, incluidos los del cruce, se dispersan por los barrios.
        public readonly struct Start
        {
            public readonly Vector2Int from, to;
            public readonly int lane, returnRow;
            public readonly float fraction, speed;
            public Vector3 Position => CityLayout.LanePoint(from, to, TrafficCar.SpawnAlong(from, to, fraction), lane);

            public Start(Vector2Int from, Vector2Int to, int lane, float fraction, float speed, int returnRow = -1)
            {
                this.from = from; this.to = to; this.lane = lane;
                this.fraction = fraction; this.speed = speed; this.returnRow = returnRow;
            }
        }

        public static IEnumerable<Start> AvenueFlow()
        {
            var route = LessonCatalog.FreeDrive.route;
            var a = route[0]; var b = route[1]; var c = route[2];
            int north = CityLayout.AvenueRow + 1, south = CityLayout.AvenueRow - 1;
            // Hacia el primer semáforo rojo, con espacio para ponerse en marcha.
            yield return new Start(a, b, 1, 0.475f, 6f, south);
            yield return new Start(a, b, 0, 0.73f, 7f, north);
            yield return new Start(a, b, 1, 0.96f, 4.5f, south);
            // Sentido contrario y dos accesos que tienen verde al inicio.
            yield return new Start(b, a, 0, 0.75f, 8f, south);
            yield return new Start(b, a, 1, 0.33f, 10f, north);
            yield return new Start(b + Vector2Int.down, b, 0, 0.85f, 8f);
            yield return new Start(b + Vector2Int.up, b, 0, 0.56f, 9f);
            yield return new Start(b + Vector2Int.down, b, 0, 0.25f, 7f);
            yield return new Start(c, b, 0, 0.92f, 5f, south);
            yield return new Start(c, b, 1, 0.56f, 8f, north);
            yield return new Start(a + Vector2Int.left, a, 0, 0.83f, 6f, north);
            yield return new Start(b, c, 0, 0.48f, 8f, north);
        }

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
            if (lesson.kind == LessonKind.FreeDrive)
            {
                foreach (var start in AvenueFlow())
                {
                    if (placed >= lesson.trafficCars) break;
                    if (Vector3.Distance(start.Position, playerSpawn) < 12f) continue;
                    TrafficCar.Spawn(root, start.from, start.to, start.fraction, Paints[placed % Paints.Length],
                        UseDetailedModel(detailedCars, lesson.kind, placed), start.lane, start.speed, start.returnRow);
                    placed++;
                }
            }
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
                TrafficCar.Spawn(root, a, b, t, Paints[rnd.Next(Paints.Length)], UseDetailedModel(detailedCars, lesson.kind, placed));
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
            CityVehicles.Build(go.transform, new Color(0.3f, 0.32f, 0.36f), lights, out _);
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
        bool? previous;
        void Update()
        {
            if (lights == null) return;
            bool on = Mathf.Repeat(Time.time, 0.8f) < 0.45f;
            if (previous == on) return;
            previous = on;
            var c = on ? new Color(4f, 1.6f, 0.1f) : Color.black;
            foreach (var m in lights.left) MaterialFactory.SetEmission(m, c);
            foreach (var m in lights.right) MaterialFactory.SetEmission(m, c);
        }
    }
}
