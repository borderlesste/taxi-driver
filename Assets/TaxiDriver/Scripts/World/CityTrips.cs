using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    public enum PlaceKind { Home, Cafe, Market, Pharmacy, Office, School, Bakery }

    // Dos frentes por manzana. Edificio, acceso peatonal y plaza pertenecen a la
    // misma dirección. El generador ajusta el umbral a la profundidad real del muro.
    public sealed class Address
    {
        public readonly int id;
        public readonly PlaceKind kind;
        public readonly Vector2Int from, to;
        public readonly Vector3 walk, bay;
        public Vector3 Door { get; internal set; }
        public readonly float along;
        public float Stay => kind == PlaceKind.Office || kind == PlaceKind.School ? 48f :
            kind == PlaceKind.Home ? 35f : kind == PlaceKind.Pharmacy || kind == PlaceKind.Bakery ? 12f : 22f;

        internal Address(int i, int j, bool north, int id)
        {
            this.id = id;
            int row = north ? j + 1 : j;
            from = new Vector2Int(north ? i : i + 1, row);
            to = new Vector2Int(north ? i + 1 : i, row);
            var rb = CityLayout.RoundaboutNode;
            bool inset = j == rb.y || j + 1 == rb.y;
            // Segunda casa del frente, o un local de la planta baja.
            float x = i < 2 ? 30.2f : inset && i == rb.x ? 33.1f :
                inset && i == rb.x - 1 ? 38.9f : north ? 43.4f : 28.6f;
            along = north ? x : CityLayout.Pitch - x;
            var d = CityLayout.Dir(from, to);
            var curb = CityLayout.NodePos(from) + d * along + CityLayout.Right(d) * CityLayout.RowHalf(row);
            bay = curb - CityLayout.Right(d) * (row == CityLayout.AvenueRow ? 1.35f : 0.96f);
            walk = curb + CityLayout.Right(d) * CityTrips.WalkInset + Vector3.up * 0.15f;
            Door = curb + CityLayout.Right(d) * 4f + Vector3.up * 0.15f;
            kind = i < 2 ? PlaceKind.Home : (PlaceKind)(1 + (i * 3 + j * 2 + (north ? 1 : 0)) % 6);
        }
    }

    public static class CityTrips
    {
        const int N = CityLayout.N;
        const int Edges = (N + 1) * (N + 1) * 4;
        const int Corners = N * N * 4;
        public const float WalkInset = 2.2f;
        static readonly Vector2Int[] dirs = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
        static readonly Address[] places = new Address[N * N * 2];
        static readonly int[,] road = new int[places.Length, Edges];
        static readonly int[,] foot = new int[places.Length, Corners];
        public static IReadOnlyList<Address> Places => places;
        public static Address Front(int i, int j, bool north) => places[(i * N + j) * 2 + (north ? 1 : 0)];

        static CityTrips()
        {
            for (int id = 0; id < places.Length; id++)
            {
                var p = places[id] = new Address(id / (2 * N), id / 2 % N, id % 2 != 0, id);
                // BFS inversa sobre tramos dirigidos. Una decisión por cruce,
                // sin búsquedas, asignaciones ni dependencia de los FPS al conducir.
                var queue = new Queue<(Vector2Int a, Vector2Int b)>();
                queue.Enqueue((p.from, p.to));
                road[id, Edge(p.from, p.to)] = 1;
                while (queue.Count > 0)
                {
                    var (a, b) = queue.Dequeue();
                    foreach (var d in dirs)
                    {
                        var prev = a + d;
                        if (prev == b || !CityLayout.InGrid(prev)) continue;
                        int e = Edge(prev, a);
                        if (road[id, e] != 0) continue;
                        road[id, e] = road[id, Edge(a, b)] + 1;
                        queue.Enqueue((prev, a));
                    }
                }
                BuildWalkDistances(p);
            }
        }

        static int Edge(Vector2Int a, Vector2Int b) =>
            (a.x * (N + 1) + a.y) * 4 + (b.x > a.x ? 0 : b.y > a.y ? 1 : b.x < a.x ? 2 : 3);

        public static int Legs(Vector2Int a, Vector2Int b, Address p) => road[p.id, Edge(a, b)] - 1;

        public static Vector2Int Next(Vector2Int a, Vector2Int b, Address p)
        {
            int left = Legs(a, b, p);
            if (left == 0) return b;
            var straight = b + (b - a);
            if (CityLayout.InGrid(straight) && Legs(b, straight, p) == left - 1) return straight;
            foreach (var d in dirs)
            {
                var c = b + d;
                if (c != a && CityLayout.InGrid(c) && Legs(b, c, p) == left - 1) return c;
            }
            throw new System.InvalidOperationException("Tramo sin salida");
        }

        // Las cuatro esquinas de cada manzana se conectan por aceras. Solo se
        // cambia de manzana por un brazo de cruce con cebra. La rotonda carece de ella.
        public static int Corner(Vector2Int node, Vector3 side)
        {
            int i = node.x - (side.x < 0 ? 1 : 0), j = node.y - (side.z < 0 ? 1 : 0);
            if (i < 0 || j < 0 || i >= N || j >= N || node == CityLayout.RoundaboutNode) return -1;
            return (i * N + j) * 4 + (side.x < 0 ? 1 : 0) + (side.z < 0 ? 2 : 0);
        }

        static Vector2Int Node(int c) => new Vector2Int(c / (4 * N) + (c & 1), c / 4 % N + ((c >> 1) & 1));
        public static Vector3 Point(int c)
        {
            var n = Node(c);
            return CityLayout.NodePos(n) + new Vector3((CityLayout.ColHalf(n.x) + WalkInset) * ((c & 1) == 0 ? 1 : -1),
                0.15f, (CityLayout.RowHalf(n.y) + WalkInset) * ((c & 2) == 0 ? 1 : -1));
        }

        static int Neighbor(int c, int k)
        {
            if (k < 2)
            {
                int next = c ^ (1 << k);
                return Node(next) == CityLayout.RoundaboutNode ? -1 : next;
            }
            int x = (c & 1) == 0 ? 1 : -1, z = (c & 2) == 0 ? 1 : -1;
            return Corner(Node(c), new Vector3(k == 2 ? -x : x, 0, k == 3 ? -z : z));
        }

        // Coste en decímetros, incluyendo la distancia desde la última esquina al portal.
        static int Cost(Vector3 a, Vector3 b) => Mathf.RoundToInt(Vector3.Distance(a, b) * 10f);
        static int End(Address p, int end) => (p.id / 2) * 4 + (p.id % 2) * 2 + end;
        static void BuildWalkDistances(Address p)
        {
            var done = new bool[Corners];
            for (int c = 0; c < Corners; c++) foot[p.id, c] = int.MaxValue;
            for (int k = 0; k < 2; k++)
            {
                int c = End(p, k);
                if (Node(c) != CityLayout.RoundaboutNode) foot[p.id, c] = Cost(Point(c), p.walk);
            }
            for (;;)
            {
                int best = -1, distance = int.MaxValue;
                for (int i = 0; i < Corners; i++)
                    if (!done[i] && foot[p.id, i] < distance) { best = i; distance = foot[p.id, i]; }
                if (best < 0) break;
                done[best] = true;
                for (int k = 0; k < 4; k++)
                {
                    int n = Neighbor(best, k);
                    if (n < 0 || done[n]) continue;
                    foot[p.id, n] = Mathf.Min(foot[p.id, n], distance + Cost(Point(best), Point(n)));
                }
            }
        }

        public readonly struct Step
        {
            public readonly Vector3 point, approach;
            public readonly Vector2Int node;
            public bool Cross => approach != Vector3.zero;
            public Step(Vector3 point, Vector2Int node = default, Vector3 approach = default)
            { this.point = point; this.node = node; this.approach = approach; }
        }

        public static int StartWalk(Address origin, Address target)
        {
            int best = -1, distance = int.MaxValue;
            for (int k = 0; k < 2; k++)
            {
                int c = End(origin, k);
                if (Node(c) == CityLayout.RoundaboutNode) continue;
                int d = Cost(origin.walk, Point(c)) + foot[target.id, c];
                if (d < distance) { best = c; distance = d; }
            }
            return best;
        }

        public static void Walk(int c, Address target, List<Step> path)
        {
            while (c != End(target, 0) && c != End(target, 1))
            {
                int next = -1;
                for (int k = 0; k < 4; k++)
                {
                    int n = Neighbor(c, k);
                    if (n < 0 || foot[target.id, n] >= foot[target.id, c] ||
                        foot[target.id, n] + Cost(Point(c), Point(n)) != foot[target.id, c]) continue;
                    next = n;
                    var a = Node(c);
                    var approach = k == 2 ? ((c & 2) == 0 ? Vector3.back : Vector3.forward)
                        : k == 3 ? ((c & 1) == 0 ? Vector3.left : Vector3.right) : Vector3.zero;
                    path.Add(new Step(Point(next), a, approach));
                    break;
                }
                if (next < 0) throw new System.InvalidOperationException("Acera sin salida");
                c = next;
            }
            path.Add(new Step(target.walk));
            path.Add(new Step(target.Door));
        }

        // Rutinas individuales. Vuelven a su domicilio después de una o dos
        // actividades y alternan recados, estudios y trabajo al volver a salir.
        public static Address Choose(int person, int trip, Address origin, Address previous, int corner = -1,
            Address home = null, System.Predicate<Address> taken = null)
        {
            home ??= places[(person * 7 + 3) % (4 * N)];
            if (origin != null && origin != home && previous != home && previous != null && taken?.Invoke(home) != true) return home;
            int seed = (person * 17 + trip * 13) % places.Length;
            int best = int.MaxValue;
            Address chosen = null;
            for (int k = 0; k < places.Length; k++)
            {
                var p = places[(seed + k * 7) % places.Length];
                if (p == origin || p == previous || p == home) continue;
                int score = k * 24 + (p.kind == PlaceKind.Home ? 1000 : 0);
                if (corner >= 0) score += foot[p.id, corner];
                if (score < best && taken?.Invoke(p) != true) { best = score; chosen = p; }
            }
            return chosen;
        }
    }
}
