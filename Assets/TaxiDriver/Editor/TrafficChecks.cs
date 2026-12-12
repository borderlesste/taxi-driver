#if UNITY_EDITOR
using System;
using UnityEngine;

namespace TaxiDriver.EditorTools
{
    /// <summary>Comprobaciones deterministas sin escena ni reloj del editor.</summary>
    public static class TrafficChecks
    {
        public static void Run()
        {
            var node = new Vector2Int(4, 2);
            Check(TrafficRules.LightAt(TrafficRules.Green) == LightState.Amber, "inicio de ámbar");
            Check(TrafficRules.LightAt(TrafficRules.Green + TrafficRules.Amber) == LightState.Red, "inicio de rojo");
            bool wideCrossing = false;
            for (int i = 0; i < TrafficRules.Cycle * 20; i++)
            {
                float t = i / 20f;
                float x = TrafficRules.Phase(node, Vector3.right, t);
                float z = TrafficRules.Phase(node, Vector3.forward, t);
                Check(TrafficRules.LightAt(x) == LightState.Red || TrafficRules.LightAt(z) == LightState.Red, "fases incompatibles");
                Check(TrafficRules.Phase(node, Vector3.left, t) == x, "sentidos opuestos");
                float duration = (CityLayout.RowHalf(node.y) + 1.6f) * 2f / 1.4f + 0.3f;
                if (TrafficRules.CanCrossAt(x, duration))
                {
                    wideCrossing = true;
                    Check(TrafficRules.LightAt(x) == LightState.Red && x + duration < TrafficRules.Cycle, "peatón sin tiempo");
                }
            }
            Check(wideCrossing && !TrafficRules.CanCrossAt(TrafficRules.Cycle - 1f, 12f), "ventana peatonal");

            int segments = 0;
            for (int x = 0; x <= CityLayout.N; x++)
                for (int y = 0; y <= CityLayout.N; y++)
                    foreach (var step in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.right, Vector2Int.left })
                    {
                        var a = new Vector2Int(x, y);
                        var b = a + step;
                        if (!CityLayout.InGrid(b)) continue;
                        var dir = CityLayout.Dir(a, b);
                        float stop = TrafficCar.StopAlong(b, dir);
                        float line = CityLayout.Pitch - TrafficRules.StopLineDistance(b, dir);
                        Check(stop + TrafficCar.HalfLength < line, "parachoques sobre la línea");
                        Check(TrafficCar.SpawnAlong(a, b, 0f) - TrafficCar.HalfLength > CityLayout.HalfAlong(a, dir) + 3.5f, "salida en paso de cebra");
                        Check(TrafficCar.SpawnAlong(a, b, 1f) < stop, "salida después del PARE");
                        segments++;
                    }
            Check(segments == 4 * CityLayout.N * (CityLayout.N + 1), "cobertura del mapa");

            float gap = TrafficRules.StandstillGap;
            Check(TrafficRules.FollowingSpeed(gap, 10f) == 0f, "distancia en cola");
            Check(Mathf.Abs(TrafficRules.FollowingSpeed(gap + 10f * TrafficRules.Headway, 10f) - 10f) < 0.001f, "seguimiento estable");
            Check(TrafficRules.FollowingSpeed(25f, 0f) < TrafficRules.FollowingSpeed(25f, 12f), "velocidad relativa");
            Check(TrafficRules.ApproachSpeed(4f, 4f) < 6.5f && TrafficRules.ApproachSpeed(0f, 4f) == 4f, "frenada antes de curva");
            foreach (float dt in new[] { 0.02f, 0.0333f })
            {
                float speed = 50f / 3.6f, distance = 40f;
                for (int i = 0; i < 1000; i++)
                {
                    speed = Mathf.MoveTowards(speed, TrafficRules.FollowingSpeed(distance, 0f), 6f * dt);
                    distance -= speed * dt;
                    Check(distance >= gap - 0.01f, "alcance de vehículo detenido");
                }
                Check(speed < 0.01f && distance < gap + 0.02f, "aproximación a cola");
            }
            Debug.Log("TrafficChecks OK");
        }

        static void Check(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("TrafficChecks: " + name);
        }
    }
}
#endif
