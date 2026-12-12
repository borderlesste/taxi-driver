using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    public enum LightState { Green, Amber, Red }

    /// <summary>Lógica común de semáforos y prioridades (la usan el tráfico y el evaluador de la lección).</summary>
    public static class TrafficRules
    {
        public const float Green = 13f, Amber = 3f, AllRed = 1.5f;
        public const float Cycle = 2f * (Green + Amber + AllRed);
        public static float TimeOffset;   // permite reiniciar el ciclo al empezar una lección

        // Segundos desde el inicio del verde en este sentido. La fase del eje Z
        // está desplazada medio ciclo respecto al eje X.
        public static float Phase(Vector2Int node, Vector3 dir, float elapsed)
        {
            bool xAxis = Mathf.Abs(dir.x) > Mathf.Abs(dir.z);
            return Mathf.Repeat(elapsed + node.x * 4.5f + node.y * 2f - (xAxis ? 0f : Cycle / 2f), Cycle);
        }

        public static LightState LightAt(float phase)
        {
            if (phase < Green) return LightState.Green;
            if (phase < Green + Amber) return LightState.Amber;
            return LightState.Red;
        }

        /// <summary>Estado del semáforo para quien entra al cruce moviéndose en 'dir'.</summary>
        public static LightState LightFor(Vector2Int node, Vector3 dir) =>
            CityLayout.Control(node) == NodeControl.TrafficLight ? LightAt(Phase(node, dir, Time.time - TimeOffset)) : LightState.Green;

        // Dejar salir al último vehículo y reservar tiempo para llegar a la otra acera.
        public static bool CanCrossAt(float phase, float walkSeconds) =>
            phase >= Green + Amber + 0.75f && phase + walkSeconds + 0.5f <= Cycle;

        public static float StopLineDistance(Vector2Int node, Vector3 dir) => CityLayout.HalfAlong(node, dir) + 4f;

        public enum LineFault { None, RedLight, StopSign }

        /// <summary>Evalúa el semáforo o PARE una sola vez, al cruzar la raya con el frente del vehículo.</summary>
        public sealed class SignalPass
        {
            Vector3 lastFront;
            Vector3 stoppedFor;
            float lastTime;
            bool crossed;

            public SignalPass(Vector3 front, float elapsed)
            {
                lastFront = front;
                lastTime = elapsed;
            }

            public LineFault Check(Vector3 front, float elapsed, float kmh)
            {
                var previous = lastFront;
                float start = lastTime;
                lastFront = front;
                lastTime = elapsed;
                // Rearmar al alejarse de la línea. La suspensión puede oscilar sobre la raya.
                if (!CityLayout.TryGetNodeAt(front, out var node, 6.5f) || CityLayout.Control(node) == NodeControl.Roundabout)
                {
                    crossed = false;
                    stoppedFor = Vector3.zero;
                    return LineFault.None;
                }
                if (crossed) return LineFault.None;
                // El brazo del cruce identifica la dirección incluso estando detenido.
                var center = CityLayout.NodePos(node);
                var rel = previous - center;
                var half = CityLayout.NodeHalf(node);
                var dir = Mathf.Abs(rel.x) - half.x > Mathf.Abs(rel.z) - half.y
                    ? Vector3.left * Mathf.Sign(rel.x) : Vector3.back * Mathf.Sign(rel.z);
                if (!CityLayout.InGrid(node - new Vector2Int((int)dir.x, (int)dir.z))) return LineFault.None;
                var line = center - dir * StopLineDistance(node, dir);
                float before = Vector3.Dot(previous - line, dir);
                float after = Vector3.Dot(front - line, dir);
                var right = CityLayout.Right(dir);
                float width = CityLayout.HalfAlong(node, right);
                bool stop = CityLayout.Control(node) == NodeControl.AllWayStop;
                if (stop && after <= 0f)
                {
                    // Detención cerca de la raya, sin exigir una espera cronometrada.
                    float side = Vector3.Dot(front - line, right);
                    if (after < -2f || side < 0f || side > width) stoppedFor = Vector3.zero;
                    else if (kmh <= 0.4f) stoppedFor = dir;
                }
                if (before > 0f || after <= 0f) return LineFault.None;
                float fraction = -before / (after - before);
                float lateral = Vector3.Dot(Vector3.Lerp(previous, front, fraction) - line, right);
                if (lateral < 0f || lateral > width) return LineFault.None;
                crossed = true;
                if (stop) return stoppedFor == dir ? LineFault.None : LineFault.StopSign;
                float crossingTime = Mathf.Lerp(start, elapsed, fraction);
                return LightAt(Phase(node, dir, crossingTime)) == LightState.Red ? LineFault.RedLight : LineFault.None;
            }
        }

        // Unidades SI. Frenada de servicio para llegar a una curva o detenerse
        // sin esperar a estar encima del obstáculo. v² = vf² + 2ad.
        public const float ServiceBrake = 2.8f;
        public const float StandstillGap = 1.8f;
        public const float Headway = 1.7f;
        public static float ApproachSpeed(float distance, float endSpeed) =>
            Mathf.Sqrt(endSpeed * endSpeed + 2f * ServiceBrake * Mathf.Max(0f, distance));

        public static float FollowingSpeed(float bumperGap, float leaderSpeed)
        {
            float usable = Mathf.Max(0f, bumperGap - StandstillGap);
            return Mathf.Min(usable / Headway, ApproachSpeed(usable, Mathf.Max(0f, leaderSpeed)));
        }

        /// <summary>Ocupación de cruces con PARE: quién llegó primero pasa primero.</summary>
        static readonly Dictionary<Vector2Int, Object> occupant = new Dictionary<Vector2Int, Object>();
        static readonly Dictionary<Vector2Int, float> occupiedSince = new Dictionary<Vector2Int, float>();

        public static bool TryClaim(Vector2Int node, Object who)
        {
            if (occupant.TryGetValue(node, out var o) && o != null && o != who && Time.time - occupiedSince[node] < 6f) return false;
            occupant[node] = who; occupiedSince[node] = Time.time;
            return true;
        }

        public static void Release(Vector2Int node, Object who)
        {
            if (occupant.TryGetValue(node, out var o) && o == who) occupant.Remove(node);
        }

        public static void ResetAll() { occupant.Clear(); occupiedSince.Clear(); }
    }
}
