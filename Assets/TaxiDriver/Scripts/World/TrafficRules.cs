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

        /// <summary>Estado del semáforo para quien entra al cruce moviéndose en 'dir'.</summary>
        public static LightState LightFor(Vector2Int node, Vector3 dir)
        {
            if (CityLayout.Control(node) != NodeControl.TrafficLight) return LightState.Green;
            bool xAxis = Mathf.Abs(dir.x) > Mathf.Abs(dir.z);
            float t = Mathf.Repeat(Time.time - TimeOffset + node.x * 4.5f + node.y * 2f, Cycle);
            // Fase A: eje X verde. Fase B: eje Z verde.
            if (xAxis)
            {
                if (t < Green) return LightState.Green;
                if (t < Green + Amber) return LightState.Amber;
                return LightState.Red;
            }
            float h = Green + Amber + AllRed;
            if (t < h) return LightState.Red;
            if (t < h + Green) return LightState.Green;
            if (t < h + Green + Amber) return LightState.Amber;
            return LightState.Red;
        }

        public static float StopLineDistance(Vector2Int node, Vector3 dir) => CityLayout.HalfAlong(node, dir) + 4f;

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
