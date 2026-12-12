#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver.EditorTools
{
    /// <summary>Comprobaciones deterministas sin depender de una escena guardada ni del reloj del editor.</summary>
    public static class TrafficChecks
    {
        public static void Run()
        {
            CheckSpawnPose();
            CheckFreeDrive();
            CheckStops();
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

        static void CheckSpawnPose()
        {
            // El modelo se mide apuntando a +Z, pero el primer tramo de la avenida va a +X.
            // Comprobar ambos estados antes del primer paso de física, con interpolación.
            var go = new GameObject("Prueba temporal de salida");
            try
            {
                var rb = go.AddComponent<Rigidbody>();
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                var vehicle = go.AddComponent<VehicleController>();
                vehicle.body = rb;
                vehicle.wheels = Array.Empty<WheelCollider>();
                var route = LessonCatalog.FreeDrive.route;
                var start = CityLayout.LanePoint(route[0], route[1], 16f);
                foreach (var dir in new[] { CityLayout.Dir(route[0], route[1]), Vector3.back, Vector3.left, Vector3.forward })
                {
                    vehicle.Teleport(start, Quaternion.LookRotation(dir));
                    Check(Vector3.Dot(go.transform.forward, dir) > 0.9999f &&
                        Vector3.Dot(rb.rotation * Vector3.forward, dir) > 0.9999f, "orientación de salida");
                    Check(Vector3.Distance(rb.position, start) < 0.001f, "posición de salida");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        static void CheckFreeDrive()
        {
            var route = LessonCatalog.FreeDrive.route;
            var first = route[1];
            var seen = new HashSet<(Vector2Int, Vector3)>();
            foreach (var walk in TrafficManager.Crosswalks(route))
                Check(seen.Add(walk), "peatones superpuestos");
            Check(seen.Contains((first, Vector3.right)) && seen.Contains((first, Vector3.forward)) &&
                seen.Contains((first, Vector3.back)), "pasos independientes del primer cruce");

            // En (3,2) hacia +X el verde empieza a los 17,5 s y el rojo a los 33,5 s.
            var line = CityLayout.LanePoint(route[0], first, CityLayout.Pitch - TrafficRules.StopLineDistance(first, Vector3.right));
            var before = line - Vector3.right;
            var after = line + Vector3.right;
            var pass = new TrafficRules.SignalPass(before, 17.2f);
            bool Red(Vector3 p, float t) => pass.Check(p, t, 10f) == TrafficRules.LineFault.RedLight;
            Check(Red(after, 17.6f), "paso en rojo antes de cambiar a verde");
            Check(!Red(line + Vector3.right * 6f, 18f), "doble penalización al entrar al nodo");

            pass = new TrafficRules.SignalPass(before, 33.2f);
            Check(!Red(after, 33.6f), "paso en ámbar antes de cambiar a rojo");
            Check(!Red(line + Vector3.right * 6f, 34f), "rojo después de franquear la línea");
            pass = new TrafficRules.SignalPass(before, 3f);
            Check(!Red(line, 4f) && !Red(line, 5f), "parada sobre la línea");
            Check(Red(after, 6f), "arranque en rojo");
            Check(!Red(before, 7f) && !Red(after, 8f), "oscilación sobre la línea");
            Check(!Red(before - Vector3.right * 2f, 9f) && Red(after, 10f), "nuevo acceso al cruce");
            var opposite = Vector3.forward * 11f;
            pass = new TrafficRules.SignalPass(before + opposite, 3f);
            Check(!Red(after + opposite, 4f), "raya del sentido opuesto");
        }

        static void CheckStops()
        {
            var node = new Vector2Int(1, 1);
            foreach (var dir in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right })
            {
                var line = CityLayout.NodePos(node) - dir * TrafficRules.StopLineDistance(node, dir) + CityLayout.Right(dir) * 3f;
                var far = line - dir * 5f;
                var near = line - dir * 0.6f;
                var after = line + dir * 0.1f;
                var pass = new TrafficRules.SignalPass(far, 0f);
                pass.Check(far, 1f, 0f);
                pass.Check(near, 3f, 2f);
                Check(pass.Check(after, 4f, 2f) == TrafficRules.LineFault.StopSign, "PARE lejano o en movimiento");
                Check(pass.Check(after + dir * 5f, 5f, 10f) == TrafficRules.LineFault.None, "PARE duplicado");
                pass = new TrafficRules.SignalPass(far, 0f);
                pass.Check(near, 2f, 0.2f);
                Check(pass.Check(after, 3f, 5f) == TrafficRules.LineFault.None, "PARE real sin espera obligatoria");
            }
        }

        static void Check(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("TrafficChecks: " + name);
        }
    }
}
#endif
