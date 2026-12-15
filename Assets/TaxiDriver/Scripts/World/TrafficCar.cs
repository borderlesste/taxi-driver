using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>
    /// Vehículo del tráfico. Recorre la cuadrícula por su carril, respeta semáforos, PARE (primero en llegar, primero en pasar),
    /// cede en la rotonda, guarda distancia con el de delante y frena ante peatones.
    /// </summary>
    public class TrafficCar : MonoBehaviour
    {
        public static readonly List<TrafficCar> All = new List<TrafficCar>();
        public static readonly List<Transform> StaticObstacles = new List<Transform>();

        public float blinkPhase;
        public bool headlights;
        public bool Braking { get; private set; }
        public int IndicatorDir => parked ? (stay <= 1.6f ? -1 : 0) : arriving ? 1 : laneChange != 0 && dist < laneChangeEnd ? laneChange
            : stopAt - dist <= Mathf.Max(20f, 3f * Speed) ? turnDir : 0;
        public float Speed { get; private set; }
        public Vector2Int TargetNode => to;
        public bool parked { get; private set; }
        public Address Destination { get; private set; }
        public int Visits { get; private set; }
        Address origin;
        int driver;
        bool arriving;
        float stay;

        Vector2Int from, to, next;
        int lane, turnDir, laneChange, incomingLane, entryIndex;
        const float MergeStart = 8f;
        float laneChangeEnd, mergeOffset;
        public const float HalfLength = 2.2f;
        readonly List<Vector3> path = new List<Vector3>(32);
        readonly List<float> cum = new List<float>(32);
        float dist, stopAt, totalLen;
        bool committed, waitedAtStop, stoppingOnAmber;
        float stopTimer, blockedFor, signalDelay;
        Transform[] wheels;
        float wheelSpin, steer, displayedSteer, wheelRadius = 0.33f;
        float cruise;
        Rigidbody rb;
        // Una lectura nativa por coche y paso físico, también cuando Unity
        // recupera varios pasos dentro del mismo fotograma.
        float sampled = float.NegativeInfinity;
        Vector3 cachedPosition, cachedHeading;
        internal Vector3 Position
        {
            get
            {
                if (sampled != Time.fixedTime)
                {
                    cachedPosition = rb.position;
                    cachedHeading = transform.forward;
                    sampled = Time.fixedTime;
                }
                return cachedPosition;
            }
        }
        internal Vector3 Heading { get { _ = Position; return cachedHeading; } }
        public static TrafficCar Spawn(Transform parent, Vector2Int a, Vector2Int b, float t, Color paint, bool detailed,
            int initialLane = -1, float initialSpeed = 0f)
        {
            var go = new GameObject("Tráfico");
            go.transform.SetParent(parent, false);
            var car = go.AddComponent<TrafficCar>();
            var lights = go.AddComponent<VehicleLights>();
            lights.traffic = car;
            if (detailed) car.BuildDetailed(paint, lights);
            if (car.wheels == null) CityVehicles.Build(go.transform, paint, lights, out car.wheels);
            StreetActor.Register(go, true);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.85f, 0); col.size = new Vector3(1.8f, 1.3f, 4.3f);
            car.blinkPhase = Random.value;
            car.cruise = Random.Range(0.82f, 0.98f);
            var lanes = CityLayout.LanesBetween(a, b);
            car.lane = initialLane < 0 ? Random.Range(0, lanes.Length) : initialLane;
            car.driver = All.Count - 1;
            car.from = a; car.to = b;
            car.PickDestination();
            car.PlanLeg(true, t, initialLane >= 0);
            car.Speed = Mathf.Min(initialSpeed, TrafficRules.ApproachSpeed(car.stopAt, 0f));
            // Crear el cuerpo en su punto de salida, sin interpolar desde el origen.
            car.rb = go.AddComponent<Rigidbody>();
            car.rb.isKinematic = true;
            car.rb.interpolation = RigidbodyInterpolation.Interpolate;
            return car;
        }

        void BuildDetailed(Color paint, VehicleLights lights)
        {
            var model = VehicleFactory.BuildGltfVisual(transform, lights, paint, out var nodes);
            if (model == null) return;
            wheels = new Transform[nodes.Length];
            float radius = 0f;
            for (int i = 0; i < nodes.Length; i++)
            {
                radius += VehicleFactory.BoundsOf(nodes[i]).extents.y;
                var pivot = new GameObject("Pivote").transform;
                pivot.SetParent(transform, false);
                pivot.position = nodes[i].position;
                nodes[i].SetParent(pivot, true);
                wheels[i] = pivot;
            }
            radius /= nodes.Length;
            if (radius >= 0.2f && radius <= 0.6f) wheelRadius = radius;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() { All.Remove(this); TrafficRules.Release(to, this); }

        // ---------- planificación de recorrido ----------

        // El centro del vehículo debe quedar medio largo por detrás de la raya.
        public static float StopAlong(Vector2Int to, Vector3 dir) =>
            CityLayout.Pitch - TrafficRules.StopLineDistance(to, dir) - HalfLength - 0.45f;

        public static float SpawnAlong(Vector2Int a, Vector2Int b, float t)
        {
            var dir = CityLayout.Dir(a, b);
            return Mathf.Lerp(CityLayout.HalfAlong(a, dir) + 6f, StopAlong(b, dir) - 6f, t);
        }

        void PickDestination()
        {
            // La reserva dura hasta la salida. Cada conductor mantiene el mismo
            // destino al ceder, pedir paso, desviarse y volver a calcular su ruta.
            var previous = origin;
            origin = Destination;
            var preferred = CityTrips.Choose(driver, Visits, origin, previous);
            int best = int.MaxValue;
            foreach (var p in CityTrips.Places)
            {
                if (p == origin || p == previous || (p.from == from && p.to == to)) continue;
                if (PlayerVehicle != null)
                {
                    var rel = PlayerVehicle.position - CityLayout.NodePos(p.from);
                    var dir = CityLayout.Dir(p.from, p.to);
                    float along = Vector3.Dot(rel, dir);
                    if (along > 0 && along < p.along + 6f &&
                        Mathf.Abs(Vector3.Dot(rel, CityLayout.Right(dir)) - CityLayout.LanesBetween(p.from, p.to)[^1]) < 3.7f)
                        continue;
                }
                bool occupied = false;
                foreach (var other in All)
                    if (other != this && other.Destination == p) { occupied = true; break; }
                if (occupied) continue;
                int score = (p.id - preferred.id + CityTrips.Places.Count) % CityTrips.Places.Count;
                if (Visits == 0) score += 3 * CityTrips.Legs(from, to, p);
                if (score < best) { best = score; Destination = p; }
            }
        }

        // La llegada termina antes del siguiente cruce. Reservamos unos metros
        // paralelos al bordillo para alinear ambas ruedas antes de detenernos.
        void PullOver(Vector3 exit)
        {
            var dir = CityLayout.Dir(from, to);
            var end = Destination.bay;
            var offset = end - exit;
            float length = Vector3.Dot(offset, dir);
            var side = offset - dir * length;
            path.Add(exit);
            for (int i = 1; i <= 16; i++)
            {
                float t = i / 16f;
                float lateral = t * t * (3f - 2f * t);
                path.Add(exit + dir * (5f + (length - 7f) * t) + side * lateral);
            }
            path.Add(end);
            MeasurePath();
            stopAt = totalLen;
            dist = 0;
            committed = false;
            turnDir = laneChange = 0;
        }

        /// <summary>Calcula el tramo from→to y el cruce en 'to' hacia 'next'.</summary>
        void PlanLeg(bool initial, float startT, bool straight = false, bool departing = false)
        {
            Vector3 exit = initial ? Vector3.zero : path[path.Count - 1];
            path.Clear();
            arriving = !initial && from == Destination.from && to == Destination.to;
            if (arriving) { PullOver(exit); return; }
            var through = to + (to - from);
            next = straight && CityLayout.InGrid(through) ? through : CityTrips.Next(from, to, Destination);
            if (departing && !CityLayout.InGrid(through) && CityLayout.LanesBetween(from, to).Length > 1)
                next = to + new Vector2Int(to.y - from.y, from.x - to.x);
            var d1 = CityLayout.Dir(from, to);
            var lanes1 = CityLayout.LanesBetween(from, to);
            if (!initial && lanes1.Length > 1 && next != through)
            {
                int desired = Vector3.Cross(d1, CityLayout.Dir(to, next)).y > 0 ? lanes1.Length - 1 : 0;
                if (desired != lane && !CanMerge(exit, d1, lanes1[desired]))
                {
                    // Si no hay hueco, seguir recto o tomar la salida del carril actual.
                    var right = new Vector2Int((int)d1.z, -(int)d1.x);
                    next = CityLayout.InGrid(through) ? through : lane == 0 ? to - right : to + right;
                }
            }
            var d2 = CityLayout.Dir(to, next);
            float turn = Vector3.Cross(d1, d2).y; // <0 izquierda, >0 derecha
            turnDir = turn < -0.5f ? -1 : turn > 0.5f ? 1 : 0;
            var lanes2 = CityLayout.LanesBetween(to, next);
            // carril: derecha para girar a la derecha, interior para la izquierda
            if (turnDir > 0) lane = lanes1.Length - 1; else if (turnDir < 0) lane = 0;
            lane = Mathf.Clamp(lane, 0, lanes1.Length - 1);
            // evitar un vehículo averiado en este carril
            if (lanes1.Length > 1)
                foreach (var o in StaticObstacles)
                {
                    if (o == null) continue;
                    var lp = o.position - CityLayout.NodePos(from);
                    float along = Vector3.Dot(lp, d1), lat = Vector3.Dot(lp, CityLayout.Right(d1));
                    if (along > 0 && along < CityLayout.Pitch && Mathf.Abs(lat - lanes1[lane]) < 1.5f) lane = lane == 0 ? 1 : 0;
                }
            int lane2 = turnDir > 0 ? lanes2.Length - 1 : turnDir < 0 ? 0 : Mathf.Clamp(lane, 0, lanes2.Length - 1);
            float len = CityLayout.Pitch;
            float startAlong = CityLayout.HalfAlong(from, d1);
            float stopAlong = StopAlong(to, d1);
            float enterAlong = len - CityLayout.HalfAlong(to, d1);
            var origin = CityLayout.NodePos(from) + CityLayout.Right(d1) * lanes1[lane];
            laneChange = 0;
            int mergeIndex = 0;
            if (initial) path.Add(origin + d1 * SpawnAlong(from, to, startT));
            else
            {
                path.Add(exit);
                var laneStart = origin + d1 * startAlong;
                float mergeStart = MergeStart, mergeLength = 16f;
                if (departing)
                {
                    laneStart = origin + d1 * this.origin.along;
                    mergeStart = 0f;
                    mergeLength = Mathf.Min(14f, stopAlong - this.origin.along - 1f);
                }
                // Completar el cruce en el carril original. Cambiar al siguiente
                // de forma progresiva en la recta, sin cortar la esquina.
                var side = CityLayout.Right(d1);
                float offset = Vector3.Dot(laneStart - exit, side);
                if (Mathf.Abs(offset) > 0.1f)
                {
                    laneChange = offset > 0f ? 1 : -1;
                    mergeOffset = lanes1[lane];
                    if (!departing) path.Add(laneStart + d1 * mergeStart - side * offset);
                    for (int k = 1; k <= 8; k++)
                    {
                        float t = k / 8f;
                        float blend = t * t * (3f - 2f * t);
                        path.Add(laneStart + d1 * (mergeStart + mergeLength * t) - side * (offset * (1f - blend)));
                    }
                    mergeIndex = path.Count - 1;
                }
            }
            path.Add(origin + d1 * stopAlong);
            int stopIndex = path.Count - 1;
            path.Add(origin + d1 * enterAlong);
            incomingLane = lane;
            entryIndex = path.Count - 1;
            var c = CityLayout.NodePos(to);
            if (CityLayout.Control(to) == NodeControl.Roundabout)
            {
                float R = CityLayout.RoundaboutRadius;
                float o1 = lanes1[lane], o2 = lanes2[lane2];
                var entryPt = c - d1 * Mathf.Sqrt(R * R - o1 * o1) + CityLayout.Right(d1) * o1;
                var exitPt = c + d2 * Mathf.Sqrt(R * R - o2 * o2) + CityLayout.Right(d2) * o2;
                float a0 = Mathf.Atan2(entryPt.z - c.z, entryPt.x - c.x);
                float a1 = Mathf.Atan2(exitPt.z - c.z, exitPt.x - c.x);
                while (a1 <= a0 + 0.2f) a1 += Mathf.PI * 2f; // antihorario
                for (float a = a0; a < a1; a += 0.17f) path.Add(c + new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)) * R);
                path.Add(exitPt);
            }
            else if (next != from) AppendCurve(d1, d2, lanes1[lane], lanes2[lane2]);
            else
            {
                // media vuelta en un extremo
                var exitPt = c - d1 * CityLayout.HalfAlong(to, d1) + CityLayout.Right(-d1) * lanes1[0];
                path.Add(c + CityLayout.Right(d1) * lanes1[lane] * 0.5f);
                path.Add(exitPt);
            }
            MeasurePath();
            stopAt = cum[stopIndex];
            laneChangeEnd = cum[mergeIndex];
            dist = 0;
            committed = false; waitedAtStop = false; stoppingOnAmber = false;
            stopTimer = blockedFor = signalDelay = 0f;
            lane = lane2;
            if (initial) { transform.position = path[0]; transform.rotation = Quaternion.LookRotation(d1); }
        }

        void AppendCurve(Vector3 d1, Vector3 d2, float startLane, float endLane)
        {
            var center = CityLayout.NodePos(to);
            var entry = path[entryIndex];
            var exit = center + d2 * CityLayout.HalfAlong(to, d2) + CityLayout.Right(d2) * endLane;
            var ctrl = turnDir == 0 ? (entry + exit) / 2f : center + CityLayout.Right(d1) * startLane + CityLayout.Right(d2) * endLane;
            for (int k = 1; k <= 8; k++)
            {
                float t = k / 8f;
                path.Add((1 - t) * (1 - t) * entry + 2 * (1 - t) * t * ctrl + t * t * exit);
            }
        }

        void MeasurePath()
        {
            cum.Clear(); cum.Add(0); totalLen = 0;
            for (int k = 1; k < path.Count; k++) { totalLen += Vector3.Distance(path[k - 1], path[k]); cum.Add(totalLen); }
        }

        // Buscar otra salida antes de entrar al cruce. Nunca invadir otro carril
        // de espera ni cambiar el tramo de aproximación que el coche ya recorrió.
        bool TryDetour(Vector3 incoming)
        {
            var lanes = CityLayout.LanesBetween(from, to);
            var right = new Vector2Int((int)incoming.z, -(int)incoming.x);
            for (int k = 0; k < 3; k++)
            {
                if ((k == 1 && incomingLane != lanes.Length - 1) || (k == 2 && incomingLane != 0)) continue;
                var candidate = k == 0 ? to + (to - from) : k == 1 ? to + right : to - right;
                if (candidate == next || !CityLayout.InGrid(candidate)) continue;
                var outgoing = CityLayout.Dir(to, candidate);
                var exits = CityLayout.LanesBetween(to, candidate);
                int exitLane = k == 0 ? Mathf.Min(incomingLane, exits.Length - 1) : k == 1 ? exits.Length - 1 : 0;
                var exit = CityLayout.NodePos(to) + outgoing * CityLayout.HalfAlong(to, outgoing) +
                    CityLayout.Right(outgoing) * exits[exitLane];
                if (BlockedExit(outgoing, exit) || CrosswalkBusy(incoming, outgoing)) continue;
                next = candidate;
                turnDir = k == 0 ? 0 : k == 1 ? 1 : -1;
                lane = exitLane;

                path.RemoveRange(entryIndex + 1, path.Count - entryIndex - 1);
                AppendCurve(incoming, outgoing, lanes[incomingLane], exits[exitLane]);
                MeasurePath();
                return true;
            }
            return false;
        }

        Vector3 PointAt(float s, out Vector3 tangent)
        {
            for (int k = 1; k < path.Count; k++)
            {
                if (s <= cum[k] || k == path.Count - 1)
                {
                    float seg = cum[k] - cum[k - 1];
                    float t = seg > 0.001f ? Mathf.Clamp01((s - cum[k - 1]) / seg) : 1f;
                    tangent = (path[k] - path[k - 1]).normalized;
                    return Vector3.Lerp(path[k - 1], path[k], t);
                }
            }
            tangent = transform.forward;
            return path[path.Count - 1];
        }

        // ---------- conducción ----------

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (parked)
            {
                stay -= dt;
                if (stay > 0 || !CanMerge(rb.position, CityLayout.Dir(from, to), CityLayout.LanesBetween(from, to)[^1])) return;
                PickDestination();
                parked = false;
                lane = CityLayout.LanesBetween(from, to).Length - 1;
                PlanLeg(false, 0f, true, true);
            }
            if (path.Count < 2) return;
            float limit = CityLayout.SpeedLimitAt(transform.position) / 3.6f * cruise;
            float target = limit;

            var ctl = CityLayout.Control(to);
            float toStop = stopAt - dist;
            if (!arriving && (turnDir != 0 || ctl == NodeControl.Roundabout))
            {
                float corner = ctl == NodeControl.Roundabout ? 4.6f : turnDir > 0 ? 3.8f : 5.6f;
                target = Mathf.Min(target, TrafficRules.ApproachSpeed(toStop + 3f, corner));
            }

            // detención en la línea si hace falta
            bool mustStop = false;
            float available = float.PositiveInfinity;
            if (arriving)
            {
                available = totalLen - dist;
                target = Mathf.Min(5.5f, TrafficRules.ApproachSpeed(available, 0f));
                if (available < 6f) target = Mathf.Min(target, 2.6f);
            }
            else if (!committed)
            {
                var d1 = CityLayout.Dir(from, to);
                var d2 = CityLayout.Dir(to, next);
                signalDelay = Mathf.Max(0f, signalDelay - dt);
                bool blocked = toStop < 35f && BlockedExit(d2, path[path.Count - 1]);
                if (!blocked && toStop < 15f && Destination.from == to && Destination.to == next &&
                    lane == 0 && CityLayout.LanesBetween(to, next).Length > 1)
                {
                    // No entrar en la avenida por el interior si no hay espacio
                    // para desplazarse al exterior camino del estacionamiento.
                    var outside = CityLayout.LanePoint(to, next, CityLayout.HalfAlong(to, d2));
                    blocked = BlockedExit(d2, outside) || !OuterLaneClear(d2, outside);
                }
                blockedFor = blocked && Speed < 0.3f && toStop < 0.3f ? blockedFor + dt : 0f;
                if (blockedFor >= 5f && ctl != NodeControl.Roundabout && !(Destination.from == to && Destination.to == next))
                {
                    blockedFor = 0f;
                    if (TryDetour(d1)) signalDelay = 1.5f;
                }
                mustStop = blocked || signalDelay > 0f || CrosswalkBusy(d1, d2);
                if (ctl == NodeControl.TrafficLight)
                {
                    var s = TrafficRules.LightFor(to, d1);
                    // Mantener la decisión de frenar durante todo el ámbar, incluso a 0 km/h.
                    stoppingOnAmber = s == LightState.Amber &&
                        (stoppingOnAmber || Speed < 0.5f || Speed <= TrafficRules.ApproachSpeed(toStop - 0.5f, 0f));
                    mustStop |= s == LightState.Red || stoppingOnAmber;
                    if (!mustStop && toStop < 35f)
                        mustStop = CrossingTraffic(d1) || (turnDir < 0 && OncomingTraffic(d1));
                }
                else if (ctl == NodeControl.AllWayStop)
                {
                    if (PlayerVehicle != null && CityLayout.TryGetNodeAt(PlayerVehicle.position, out var playerNode, 1f)
                        && playerNode == to) mustStop = true;
                    if (!waitedAtStop) mustStop = true;
                    else if (mustStop)
                    {
                        // Si no podemos salir del cruce, dejar pasar a los demás.
                        TrafficRules.Release(to, this);
                    }
                    else mustStop = !TrafficRules.TryClaim(to, this);
                }
                else if (ctl == NodeControl.Roundabout)
                {
                    if (toStop < 16f && RoundaboutBusy()) mustStop = true;
                }

                if (mustStop)
                {
                    available = toStop;
                    target = Mathf.Min(target, TrafficRules.ApproachSpeed(toStop, 0f));
                    if (toStop < 0.1f && Speed < 0.3f)
                    {
                        target = 0f;
                        if (ctl == NodeControl.AllWayStop && !waitedAtStop) { stopTimer += dt; if (stopTimer > 1.2f) waitedAtStop = true; }
                    }
                }
                if (dist >= stopAt - 0.2f && !mustStop) committed = true;
            }

            if (laneChange != 0 && dist <= MergeStart && !CanMerge(rb.position, CityLayout.Dir(from, to), mergeOffset))
            {
                available = Mathf.Min(available, MergeStart - dist);
                target = Mathf.Min(target, TrafficRules.ApproachSpeed(available, 0f));
            }
            target = SpeedBehindObstacles(target, ref available);

            float accel = target > Speed ? 2.2f : Speed * Speed > 12f * available ? 8.5f : 6f;
            float prev = Speed;
            Speed = Mathf.MoveTowards(Speed, target, accel * dt);
            // El cuerpo es cinemático. Ni siquiera ante una incorporación brusca
            // del jugador debe avanzar más de lo que permite el hueco real.
            Speed = Mathf.Min(Speed, Mathf.Max(0f, available) / dt);
            Braking = Speed < prev - 0.01f || (Speed < 0.1f && target < 0.1f);

            dist += Speed * dt;
            if (arriving && dist >= totalLen - 0.001f)
            {
                parked = true;
                stay = Destination.Stay + driver % 7;
                Visits++;
                Speed = steer = 0;
                Braking = false;
                rb.MovePosition(Destination.bay);
                rb.MoveRotation(Quaternion.LookRotation(CityLayout.Dir(from, to)));
                return;
            }
            if (dist >= totalLen)
            {
                TrafficRules.Release(to, this);
                float carry = dist - totalLen;
                from = to; to = next;
                PlanLeg(false, 0f);
                dist = carry;
            }
            var pos = PointAt(dist, out var tan);
            var look = PointAt(dist + 2.5f, out var ahead) - pos;
            if (look.sqrMagnitude < 0.01f) look = tan;
            float steerTarget = Mathf.Clamp(Vector3.SignedAngle(tan, ahead, Vector3.up), -35f, 35f);
            steer = Mathf.MoveTowards(steer, steerTarget, 120f * dt);
            rb.MovePosition(pos);
            rb.MoveRotation(Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized), 0.25f));
        }

        void Update()
        {
            if (wheels == null || (Speed < 0.01f && steer == displayedSteer)) return;
            wheelSpin = Mathf.Repeat(wheelSpin + Speed / wheelRadius * Mathf.Rad2Deg * Time.deltaTime, 360f);
            // La física sigue activa a distancia. Evitar cuatro escrituras de
            // Transform por coche cuando las ruedas apenas ocupan unos píxeles.
            if (PlayerVehicle != null && (transform.position - PlayerVehicle.position).sqrMagnitude > 100f * 100f) return;
            displayedSteer = steer;
            for (int i = 0; i < wheels.Length; i++)
                if (wheels[i] != null) wheels[i].localRotation = Quaternion.Euler(wheelSpin, i < 2 ? steer : 0f, 0f);
        }

        bool CanMerge(Vector3 pos, Vector3 dir, float offset)
        {
            var right = CityLayout.Right(dir);
            var origin = CityLayout.NodePos(from) + right * offset;
            bool Clear(Vector3 other, Vector3 velocity)
            {
                if (Mathf.Abs(Vector3.Dot(other - origin, right)) > 2.1f) return true;
                return TrafficRules.MergeClear(Vector3.Dot(other - pos, dir), Speed, Vector3.Dot(velocity, dir));
            }
            if (PlayerVehicle != null && !Clear(PlayerVehicle.position, PlayerVelocity)) return false;
            foreach (var car in All)
                if (car != this && !Clear(car.Position, car.Heading * car.Speed)) return false;
            return true;
        }

        bool OuterLaneClear(Vector3 dir, Vector3 exit)
        {
            bool Clear(Vector3 pos)
            {
                var delta = pos - exit;
                return Mathf.Abs(Vector3.Dot(delta, CityLayout.Right(dir))) > 2f ||
                    Vector3.Dot(delta, dir) > 33f || Vector3.Dot(delta, dir) < -8f;
            }
            foreach (var c in All) if (c != this && !Clear(c.rb.position)) return false;
            return PlayerVehicle == null || Clear(PlayerVehicle.position);
        }

        bool BlockedExit(Vector3 outgoing, Vector3 exit)
        {
            var right = CityLayout.Right(outgoing);
            bool Blocked(Vector3 pos, Vector3 velocity)
            {
                var rel = pos - exit;
                return TrafficRules.ExitBlocked(Vector3.Dot(rel, outgoing), Vector3.Dot(rel, right), Vector3.Dot(velocity, outgoing));
            }
            if (PlayerVehicle != null && Blocked(PlayerVehicle.position, PlayerVelocity)) return true;
            foreach (var car in All)
            {
                if (car == this) continue;
                var pos = car.Position;
                if ((pos - exit).sqrMagnitude < 14f * 14f && Blocked(pos, car.Heading * car.Speed)) return true;
            }
            foreach (var obstacle in StaticObstacles)
                if (obstacle != null && Blocked(obstacle.position, Vector3.zero)) return true;
            return false;
        }

        bool CrossingTraffic(Vector3 incoming)
        {
            foreach (var car in All)
            {
                if (car == this || !car.committed || car.to != to) continue;
                float alignment = Vector3.Dot(CityLayout.Dir(car.from, car.to), incoming);
                if (alignment == 0f || (alignment < 0f && (car.turnDir < 0 || turnDir < 0))) return true;
            }
            if (PlayerVehicle == null || !CityLayout.TryGetNodeAt(PlayerVehicle.position, out var node, 1f) || node != to) return false;
            return Mathf.Abs(Vector3.Dot(PlayerVehicle.forward, incoming)) < 0.75f;
        }

        bool OncomingTraffic(Vector3 incoming)
        {
            foreach (var car in All)
            {
                if (car == this || car.to != to || car.turnDir < 0 || CityLayout.Dir(car.from, car.to) != -incoming) continue;
                if (car.committed || (car.Speed > 0.5f && car.stopAt - car.dist < car.Speed * 3.5f)) return true;
            }
            if (PlayerVehicle == null) return false;
            var rel = PlayerVehicle.position - CityLayout.NodePos(to);
            float along = Vector3.Dot(rel, incoming);
            float closing = -Vector3.Dot(PlayerVelocity, incoming);
            float side = Vector3.Dot(rel, CityLayout.Right(incoming));
            return side < 0 && side > -8f && along > -3f && along < 4f + closing * 3.5f;
        }

        bool RoundaboutBusy()
        {
            var c = CityLayout.NodePos(CityLayout.RoundaboutNode);
            var me = transform.position - c;
            float myAng = Mathf.Atan2(me.z, me.x);
            foreach (var o in All)
            {
                if (o == this) continue;
                var p = o.transform.position - c;
                float r = new Vector2(p.x, p.z).magnitude;
                if (r > CityLayout.RoundaboutRadius + 2.5f) continue;
                float a = Mathf.Atan2(p.z, p.x);
                float diff = Mathf.DeltaAngle(a * Mathf.Rad2Deg, myAng * Mathf.Rad2Deg);
                if (diff > -10f && diff < 100f) return true; // viene por la izquierda (ya circula)
            }
            var pl = PlayerVehicle;
            if (pl != null)
            {
                var p = pl.position - c;
                if (new Vector2(p.x, p.z).magnitude < CityLayout.RoundaboutRadius + 2.5f) return true;
            }
            return false;
        }

        bool CrosswalkBusy(Vector3 incoming, Vector3 outgoing)
        {
            foreach (var p in Pedestrian.All)
                if (p.Crossing && p.node == to && (p.approachDir == incoming || p.approachDir == -outgoing)) return true;
            return false;
        }

        internal bool EnteringCrosswalk(Pedestrian p) => committed && to == p.node &&
            (CityLayout.Dir(from, to) == p.approachDir || -CityLayout.Dir(to, next) == p.approachDir);

        public static Transform PlayerVehicle;
        static Rigidbody playerBody;
        internal static Vector3 PlayerVelocity
        {
            get
            {
                if (PlayerVehicle == null) return Vector3.zero;
                if (playerBody == null || playerBody.transform != PlayerVehicle) playerBody = PlayerVehicle.GetComponent<Rigidbody>();
                return playerBody != null ? playerBody.GetVelocity() : Vector3.zero;
            }
        }

        float SpeedBehindObstacles(float target, ref float available)
        {
            var fwd = transform.forward;
            var pos = rb.position;
            float room = available;
            void Follow(Vector3 relative, Vector3 heading, Vector3 velocity)
            {
                float gap = TrafficRules.CarGap(relative, fwd, Speed, heading, velocity);
                if (gap > 45f) return;
                room = Mathf.Min(room, gap - 0.3f);
                target = Mathf.Min(target, TrafficRules.FollowingSpeed(gap, Vector3.Dot(fwd, velocity)));
            }

            foreach (var car in All)
            {
                if (car == this) continue;
                var rel = car.Position - pos;
                if (rel.sqrMagnitude > 46f * 46f) continue;
                var heading = car.Heading;
                // La plaza deja 24 cm entre carrocerías en calles de un carril.
                if (car.parked && Vector3.Dot(heading, fwd) > 0.999f &&
                    Mathf.Abs(Vector3.Dot(rel, CityLayout.Right(fwd))) > 1.98f) continue;
                Follow(rel, heading, heading * car.Speed);
            }
            if (PlayerVehicle != null) Follow(PlayerVehicle.position - pos, PlayerVehicle.forward, PlayerVelocity);
            foreach (var s in StaticObstacles)
                if (s != null) Follow(s.position - pos, s.forward, Vector3.zero);

            foreach (var p in Pedestrian.All)
            {
                if (!p.Crossing) continue;
                var rel = p.transform.position - pos;
                float along = Vector3.Dot(rel, fwd);
                if (along <= 0f || along > 40f) continue;
                float lateral = Mathf.Abs(Vector3.Dot(rel, CityLayout.Right(fwd)));
                if (lateral > 1.7f) continue;
                float gap = along - HalfLength - 0.3f;
                room = Mathf.Min(room, gap - 0.5f);
                target = Mathf.Min(target, TrafficRules.FollowingSpeed(gap, 0f));
            }
            available = room;
            return target;
        }
    }
}
