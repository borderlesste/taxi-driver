using UnityEngine;

namespace TaxiDriver
{
    public enum NodeControl { AllWayStop, TrafficLight, Roundabout }
    public enum Zone { Yard, Residential, Avenue, Downtown }

    /// <summary>
    /// Plano lógico de la ciudad: cuadrícula de calles (filas = eje X, columnas = eje Z).
    /// Tráfico por la derecha. La fila 2 es una avenida de dos carriles por sentido.
    /// </summary>
    public static class CityLayout
    {
        public const int N = 5;              // nodos 0..N en cada eje
        public const float Pitch = 72f;      // distancia entre calles
        public const int AvenueRow = 2;      // fila (z) con avenida y semáforos
        public const int LightColumn = 4;    // columna (x) con semáforos
        public static readonly Vector2Int RoundaboutNode = new Vector2Int(3, 4);
        public const float RoundaboutRadius = 7.5f;   // radio del carril de la rotonda
        public const float IslandRadius = 4.2f;

        // Patio de prácticas (separado de la ciudad)
        public static readonly Rect Yard = new Rect(-170f, 10f, 130f, 120f);

        public static float RowHalf(int j) => j == AvenueRow ? 10f : 6f;
        public static float ColHalf(int i) => 6f;

        // Consultas compartidas de solo lectura. LaneIndexAt se llama en cada fotograma.
        static readonly float[] streetLanes = { 3f };
        static readonly float[] avenueLanes = { 2f, 5.5f };

        /// <summary>Desplazamientos laterales a la derecha. Índice 0 = carril interior.</summary>
        public static float[] RowLanes(int j) => j == AvenueRow ? avenueLanes : streetLanes;
        public static float[] ColLanes(int i) => streetLanes;

        public static Vector3 NodePos(int i, int j) => new Vector3(i * Pitch, 0f, j * Pitch);
        public static Vector3 NodePos(Vector2Int n) => NodePos(n.x, n.y);

        public static bool InGrid(Vector2Int n) => n.x >= 0 && n.y >= 0 && n.x <= N && n.y <= N;

        public static NodeControl Control(Vector2Int n)
        {
            if (n == RoundaboutNode) return NodeControl.Roundabout;
            if (n.y == AvenueRow || n.x == LightColumn) return NodeControl.TrafficLight;
            return NodeControl.AllWayStop;
        }

        /// <summary>Medio ancho del cruce en X y Z.</summary>
        public static Vector2 NodeHalf(Vector2Int n)
        {
            if (n == RoundaboutNode) return new Vector2(RoundaboutRadius + 4f, RoundaboutRadius + 4f);
            return new Vector2(ColHalf(n.x), RowHalf(n.y));
        }

        public static Zone ZoneAt(Vector3 p)
        {
            if (Yard.Contains(new Vector2(p.x, p.z))) return Zone.Yard;
            if (Mathf.Abs(p.z - AvenueRow * Pitch) < 14f) return Zone.Avenue;
            if (p.x < 2.5f * Pitch) return Zone.Residential;
            return Zone.Downtown;
        }

        public static int SpeedLimit(Zone z)
        {
            switch (z)
            {
                case Zone.Yard: return 20;
                case Zone.Residential: return 30;
                case Zone.Avenue: return 50;
                default: return 40;
            }
        }

        public static int SpeedLimitAt(Vector3 p) => SpeedLimit(ZoneAt(p));

        /// <summary>Lateral derecho de una dirección horizontal (izquierda = -right).</summary>
        public static Vector3 Right(Vector3 dir) => new Vector3(dir.z, 0f, -dir.x);

        /// <summary>Dirección unitaria entre dos nodos vecinos.</summary>
        public static Vector3 Dir(Vector2Int from, Vector2Int to)
        {
            var d = to - from;
            return new Vector3(Mathf.Sign(d.x) * (d.x != 0 ? 1 : 0), 0f, Mathf.Sign(d.y) * (d.y != 0 ? 1 : 0));
        }

        /// <summary>Carriles de la vía que une dos nodos vecinos.</summary>
        public static float[] LanesBetween(Vector2Int a, Vector2Int b) => a.y == b.y ? RowLanes(a.y) : ColLanes(a.x);

        /// <summary>Medio ancho del cruce a lo largo de la dirección de marcha.</summary>
        public static float HalfAlong(Vector2Int node, Vector3 dir)
        {
            var h = NodeHalf(node);
            return Mathf.Abs(dir.x) > 0.5f ? h.x : h.y;
        }

        /// <summary>Punto de un carril en el tramo a→b, a 'dist' metros del centro de a.</summary>
        public static Vector3 LanePoint(Vector2Int a, Vector2Int b, float dist, int lane = -1)
        {
            var dir = Dir(a, b);
            var lanes = LanesBetween(a, b);
            if (lane < 0 || lane >= lanes.Length) lane = lanes.Length - 1; // carril derecho por defecto
            return NodePos(a) + dir * dist + Right(dir) * lanes[lane];
        }

        public static bool TryGetNodeAt(Vector3 p, out Vector2Int node, float margin = 0f)
        {
            int i = Mathf.RoundToInt(p.x / Pitch), j = Mathf.RoundToInt(p.z / Pitch);
            node = new Vector2Int(i, j);
            if (!InGrid(node)) return false;
            var h = NodeHalf(node);
            var c = NodePos(node);
            return Mathf.Abs(p.x - c.x) <= h.x + margin && Mathf.Abs(p.z - c.z) <= h.y + margin;
        }

        /// <summary>¿Está el punto sobre calzada (calle o cruce)?</summary>
        public static bool OnRoad(Vector3 p)
        {
            if (Yard.Contains(new Vector2(p.x, p.z))) return true;
            float min = -RowHalf(0), max = N * Pitch + RowHalf(0);
            if (p.x < min - 1f || p.x > max + 1f || p.z < min - 1f || p.z > max + 1f) return false;
            int j = Mathf.RoundToInt(p.z / Pitch);
            if (j >= 0 && j <= N && Mathf.Abs(p.z - j * Pitch) <= RowHalf(j)) return true;
            int i = Mathf.RoundToInt(p.x / Pitch);
            if (i >= 0 && i <= N && Mathf.Abs(p.x - i * Pitch) <= ColHalf(i)) return true;
            var rb = NodePos(RoundaboutNode);
            if ((new Vector2(p.x - rb.x, p.z - rb.z)).magnitude <= RoundaboutRadius + 3.5f) return true;
            return false;
        }

        /// <summary>Índice de carril más cercano (0 interior) si el punto está en un tramo recto; -1 si no.</summary>
        public static int LaneIndexAt(Vector3 p, Vector3 heading, out bool wrongWay)
        {
            wrongWay = false;
            int j = Mathf.RoundToInt(p.z / Pitch);
            int i = Mathf.RoundToInt(p.x / Pitch);
            bool onRow = j >= 0 && j <= N && Mathf.Abs(p.z - j * Pitch) <= RowHalf(j);
            bool onCol = i >= 0 && i <= N && Mathf.Abs(p.x - i * Pitch) <= ColHalf(i);
            if (onRow == onCol) return -1; // fuera o dentro de un cruce
            Vector3 dir; float lateral; float[] lanes;
            if (onRow)
            {
                dir = heading.x >= 0 ? Vector3.right : Vector3.left;
                lateral = (p.z - j * Pitch) * (dir.x > 0 ? -1f : 1f); // positivo = derecha
                lanes = RowLanes(j);
            }
            else
            {
                dir = heading.z >= 0 ? Vector3.forward : Vector3.back;
                lateral = (p.x - i * Pitch) * (dir.z > 0 ? 1f : -1f);
                lanes = ColLanes(i);
            }
            if (Vector3.Dot(heading.normalized, dir) < 0.5f) return -1;
            if (lateral < -0.6f) wrongWay = true;
            int best = 0; float bd = float.MaxValue;
            for (int k = 0; k < lanes.Length; k++)
            {
                float d = Mathf.Abs(lateral - lanes[k]);
                if (d < bd) { bd = d; best = k; }
            }
            return best;
        }
    }
}
