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
            CheckShadowVolume();
            CheckBlockShadows();
            Check(Mathf.Abs(PlayerInput.Roll(new Vector3(0.01f, 0f, -1f))) < 1f, "teléfono en reposo");
            Check(Mathf.Abs(PlayerInput.Roll(new Vector3(0.5f, -0.8660254f, 0f)) - 30f) < 0.01f, "giro a la derecha");
            Check(Mathf.Abs(PlayerInput.Roll(new Vector3(-4.905f, 0f, -8.4957f)) + 30f) < 0.01f, "giro a la izquierda");
            CheckFreeDrive();
            CheckAvenueFlow();
            JourneyChecks.Run();
            CheckTrafficModels();
            CheckPriority();
            CheckClearance();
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

        static void CheckAvenueFlow()
        {
            var free = LessonCatalog.FreeDrive;
            var a = free.route[0]; var b = free.route[1];
            var player = CityLayout.LanePoint(a, b, CityLayout.HalfAlong(a, CityLayout.Dir(a, b)) + 10f);
            var placed = new List<Vector3>();
            int ahead = 0, opposite = 0, crossing = 0;
            foreach (var car in TrafficManager.AvenueFlow())
            {
                var pos = car.Position;
                Check(Vector3.Distance(player, pos) >= 12f, "espacio de salida");
                foreach (var other in placed) Check(Vector3.Distance(other, pos) >= 7f, "tráfico superpuesto");
                placed.Add(pos);
                var dir = CityLayout.Dir(car.from, car.to);
                float toLine = TrafficCar.StopAlong(car.to, dir) - TrafficCar.SpawnAlong(car.from, car.to, car.fraction);
                Check(car.speed > 0f && car.speed <= TrafficRules.ApproachSpeed(toLine, 0f), "frenada posible al aparecer");
                if (car.from == a && car.to == b && Vector3.Dot(pos - player, dir) > 0f) ahead++;
                if (car.from == b && car.to == a) opposite++;
                if (car.to == b && car.from.x == b.x &&
                    TrafficRules.LightAt(TrafficRules.Phase(b, dir, 0f)) == LightState.Green) crossing++;
            }
            Check(ahead >= 3 && opposite >= 2 && crossing >= 2, "flujo inicial de avenida");
            Check(placed.Count < free.trafficCars && LessonCatalog.All.Count == 12, "tráfico de barrio y lecciones");
        }

        static void CheckPriority()
        {
            var node = new Vector2Int(-1, -1);
            var a = new GameObject("Primero");
            var b = new GameObject("Segundo");
            var c = new GameObject("Tercero");
            try
            {
                Check(TrafficRules.TryClaim(node, a), "primer turno");
                Check(!TrafficRules.TryClaim(node, b) && !TrafficRules.TryClaim(node, c), "exclusión en PARE");
                TrafficRules.Release(node, a);
                Check(!TrafficRules.TryClaim(node, c) && TrafficRules.TryClaim(node, b), "respetar orden al reintentar");
                TrafficRules.Release(node, b);
                Check(TrafficRules.TryClaim(node, c), "liberar el paso si la salida se bloquea");
            }
            finally
            {
                TrafficRules.Release(node, a); TrafficRules.Release(node, b); TrafficRules.Release(node, c);
                UnityEngine.Object.DestroyImmediate(a); UnityEngine.Object.DestroyImmediate(b); UnityEngine.Object.DestroyImmediate(c);
            }
        }

        static void CheckTrafficModels()
        {
            var root = new GameObject("Prueba temporal de carrocerías");
            try
            {
                var bodies = new HashSet<Mesh>();
                var brakes = new HashSet<Material>();
                for (int i = 0; i < 4; i++)
                {
                    Check(!TrafficManager.UseDetailedModel(false, LessonKind.FreeDrive, i), "tráfico ligero");
                    Check(TrafficManager.UseDetailedModel(true, LessonKind.FreeDrive, i) == (i == 3), "variedad en calidad alta");
                    var go = new GameObject("Vehículo");
                    go.transform.SetParent(root.transform, false);
                    var lights = go.AddComponent<VehicleLights>();
                    CityVehicles.Build(go.transform, Color.white, lights, out var wheels);
                    var body = go.transform.GetChild(0).GetComponent<MeshFilter>().sharedMesh;
                    Check(body.vertexCount > 0 && bodies.Add(body) == (i < 3), "tres carrocerías y reutilización de mallas");
                    Check(wheels.Length == 4 && wheels[0].localPosition.z > 0f && wheels[2].localPosition.z < 0f, "ejes del tráfico");
                    Check(lights.left.Count > 0 && lights.right.Count > 0 && lights.brake.Count > 0 &&
                        brakes.Add(lights.brake[0]), "luces independientes por coche");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        static void CheckClearance()
        {
            Check(TrafficRules.ExitBlocked(9f, 0f, 0f) && !TrafficRules.ExitBlocked(9f, 0f, 5f), "espacio de salida");
            Check(!TrafficRules.ExitBlocked(7f, 3.5f, 0f), "cola en otro carril");
            Check(!TrafficRules.MergeClear(1f, 8f, 8f) && !TrafficRules.MergeClear(-16f, 7f, 13f), "ángulo muerto y alcance trasero");
            Check(TrafficRules.MergeClear(-25f, 8f, 8f) && TrafficRules.MergeClear(22f, 8f, 8f), "incorporación segura");
            var fwd = Vector3.forward;
            var adjacent = fwd * 12f + Vector3.right * 3.5f;
            Check(float.IsPositiveInfinity(TrafficRules.CarGap(adjacent, fwd, 10f, fwd, fwd * 7f)), "coche paralelo");
            Check(TrafficRules.CarGap(adjacent, fwd, 10f, fwd, fwd * 7f + Vector3.left * 2f) < 8f, "coche incorporándose");
            Check(TrafficRules.CarGap(fwd * 4f, fwd, 4f, fwd, Vector3.zero) <= 0f, "contacto inminente");
            Check(Pedestrian.WalkClearance(fwd, fwd, Vector3.right) == 0f, "jugador sobre el paso");
            Check(float.IsPositiveInfinity(Pedestrian.WalkClearance(fwd + Vector3.right * 4f, fwd, Vector3.right)), "peatón puede reanudar");
        }

        static void CheckBlockShadows()
        {
            var color = new MeshBuilder();
            var depth = new MeshBuilder();
            for (int i = 0; i < 2; i++)
            {
                var piece = new MeshBuilder();
                piece.Box(new Vector3(8 + i * 15, 0, 12), new Vector3(9, 6, 8), Vector2.one);
                color.AppendBatch(piece, true);
                depth.AppendBatch(piece, false);
            }
            var a = color.Build("Color", false);
            var b = depth.Build("Sombra", false);
            try
            {
                Check(a.vertexCount == 40 && b.vertexCount == a.vertexCount, "vértices de sombras");
                Check(a.uv.Length == a.vertexCount && b.uv.Length == 0, "canales de sombras");
                var vertices = a.vertices;
                var shadow = b.vertices;
                var normals = a.normals;
                var shadowNormals = b.normals;
                for (int i = 0; i < vertices.Length; i++)
                    Check(vertices[i] == shadow[i] && normals[i] == shadowNormals[i], "silueta y normales de la manzana");
                var indices = b.triangles;
                Check(indices.Length == 60 && indices[30] == 20 && indices[59] == 39, "índices de la segunda casa");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(a);
                UnityEngine.Object.DestroyImmediate(b);
            }
        }

        static void CheckShadowVolume()
        {
            var ray = Quaternion.Euler(33f, -35f, 0f) * Vector3.forward;
            foreach (var extent in new[] { new Vector3(1.05f, 1.15f, 1.05f), new Vector3(3.6f, 1.35f, 3.6f) })
            {
                var box = new Bounds(new Vector3(132f, 1.15f, 43f), extent * 2f);
                var sweep = CityVisibility.ShadowVolume(box, ray);
                for (int i = 0; i < 8; i++)
                {
                    var point = box.center + new Vector3((i & 1) == 0 ? extent.x : -extent.x,
                        (i & 2) == 0 ? extent.y : -extent.y, (i & 4) == 0 ? extent.z : -extent.z);
                    Check(sweep.Contains(point), "silueta de actor");
                    Check(sweep.Contains(point + ray * (Mathf.Max(0, point.y + .02f) / -ray.y)), "sombra en el suelo");
                }
            }
        }

        static void Check(bool ok, string name)
        {
            if (!ok) throw new InvalidOperationException("TrafficChecks: " + name);
        }
    }
}
#endif
