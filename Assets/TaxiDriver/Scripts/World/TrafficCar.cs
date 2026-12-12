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
        public int IndicatorDir => laneChange != 0 && dist < laneChangeEnd ? laneChange
            : stopAt - dist <= Mathf.Max(20f, 3f * Speed) ? turnDir : 0;
        public float Speed { get; private set; }
        public Vector2Int TargetNode => to;
        public bool parked;               // auto averiado (lección de cambio de carril)

        Vector2Int from, to, next;
        int lane, turnDir, laneChange;
        float laneChangeEnd;
        public const float HalfLength = 2.2f;
        readonly List<Vector3> path = new List<Vector3>();
        readonly List<float> cum = new List<float>();
        float dist, stopAt, totalLen;
        bool committed, waitedAtStop, stoppingOnAmber;
        float stopTimer;
        Transform[] wheels;
        float wheelSpin, steer, wheelRadius = 0.33f;
        float cruise;
        Rigidbody rb;
        bool claimed;

        public static TrafficCar Spawn(Transform parent, Vector2Int a, Vector2Int b, float t, Color paint, bool detailed)
        {
            var go = new GameObject("Tráfico");
            go.transform.SetParent(parent, false);
            var car = go.AddComponent<TrafficCar>();
            var lights = go.AddComponent<VehicleLights>();
            lights.traffic = car;
            if (detailed) car.BuildDetailed(paint, lights);
            if (car.wheels == null) VehicleFactory.BuildProceduralCarVisual(go.transform, paint, lights, out car.wheels);
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.85f, 0); col.size = new Vector3(1.8f, 1.3f, 4.3f);
            car.blinkPhase = Random.value;
            car.cruise = Random.Range(0.82f, 0.98f);
            var lanes = CityLayout.LanesBetween(a, b);
            car.lane = Random.Range(0, lanes.Length);
            car.from = a; car.to = b;
            car.PlanLeg(true, t);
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

        Vector3 LanePos(Vector2Int a, Vector2Int b, float along, int ln)
        {
            var lanes = CityLayout.LanesBetween(a, b);
            ln = Mathf.Clamp(ln, 0, lanes.Length - 1);
            var d = CityLayout.Dir(a, b);
            return CityLayout.NodePos(a) + d * along + CityLayout.Right(d) * lanes[ln];
        }

        Vector2Int ChooseNext(Vector2Int a, Vector2Int b)
        {
            var d = b - a;
            var options = new List<Vector2Int>();
            var straight = b + d;
            var left = b + new Vector2Int(-d.y, d.x);
            var right = b + new Vector2Int(d.y, -d.x);
            if (CityLayout.InGrid(straight)) { options.Add(straight); options.Add(straight); }
            if (CityLayout.InGrid(left)) options.Add(left);
            if (CityLayout.InGrid(right)) options.Add(right);
            if (options.Count == 0) return a; // callejón: media vuelta
            return options[Random.Range(0, options.Count)];
        }

        /// <summary>Calcula el tramo from→to y el cruce en 'to' hacia 'next'.</summary>
        void PlanLeg(bool initial, float startT)
        {
            Vector3 exit = initial ? Vector3.zero : path[path.Count - 1];
            path.Clear();
            next = ChooseNext(from, to);
            var d1 = CityLayout.Dir(from, to);
            var d2 = CityLayout.Dir(to, next);
            float turn = Vector3.Cross(d1, d2).y; // <0 izquierda, >0 derecha
            turnDir = turn < -0.5f ? -1 : turn > 0.5f ? 1 : 0;
            var lanes1 = CityLayout.LanesBetween(from, to);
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
            laneChange = 0;
            int mergeIndex = 0;
            if (initial) path.Add(LanePos(from, to, SpawnAlong(from, to, startT), lane));
            else
            {
                path.Add(exit);
                var laneStart = LanePos(from, to, startAlong, lane);
                // Completar el cruce en el carril original. Cambiar al siguiente
                // de forma progresiva en la recta, sin cortar la esquina.
                var side = CityLayout.Right(d1);
                float offset = Vector3.Dot(laneStart - exit, side);
                if (Mathf.Abs(offset) > 0.1f)
                {
                    laneChange = offset > 0f ? 1 : -1;
                    path.Add(laneStart + d1 * 5f - side * offset);
                    for (int k = 1; k <= 8; k++)
                    {
                        float t = k / 8f;
                        float blend = t * t * (3f - 2f * t);
                        path.Add(laneStart + d1 * (5f + 18f * t) - side * (offset * (1f - blend)));
                    }
                    mergeIndex = path.Count - 1;
                }
            }
            path.Add(LanePos(from, to, stopAlong, lane));
            int stopIndex = path.Count - 1;
            path.Add(LanePos(from, to, enterAlong, lane));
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
            else if (next != from)
            {
                var exitPt = c + d2 * CityLayout.HalfAlong(to, d2) + CityLayout.Right(d2) * lanes2[lane2];
                var entryPt = path[path.Count - 1];
                Vector3 ctrl;
                if (Mathf.Abs(turn) < 0.5f) ctrl = (entryPt + exitPt) / 2f;
                else ctrl = c + CityLayout.Right(d1) * lanes1[lane] + CityLayout.Right(d2) * lanes2[lane2];
                for (int k = 1; k <= 8; k++)
                {
                    float t = k / 8f;
                    path.Add((1 - t) * (1 - t) * entryPt + 2 * (1 - t) * t * ctrl + t * t * exitPt);
                }
            }
            else
            {
                // media vuelta en un extremo
                var exitPt = c - d1 * CityLayout.HalfAlong(to, d1) + CityLayout.Right(-d1) * lanes1[0];
                path.Add(c + CityLayout.Right(d1) * lanes1[lane] * 0.5f);
                path.Add(exitPt);
            }
            cum.Clear(); cum.Add(0); totalLen = 0;
            for (int k = 1; k < path.Count; k++) { totalLen += Vector3.Distance(path[k - 1], path[k]); cum.Add(totalLen); }
            stopAt = cum[stopIndex];
            laneChangeEnd = cum[mergeIndex];
            dist = 0;
            committed = false; waitedAtStop = false; stoppingOnAmber = false; stopTimer = 0; claimed = false;
            lane = lane2;
            if (initial) { transform.position = path[0]; transform.rotation = Quaternion.LookRotation(d1); }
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
            if (parked || path.Count < 2) { Speed = 0; Braking = !parked; return; }
            float dt = Time.fixedDeltaTime;
            float limit = CityLayout.SpeedLimitAt(transform.position) / 3.6f * cruise;
            float target = limit;

            var ctl = CityLayout.Control(to);
            float toStop = stopAt - dist;
            if (turnDir != 0 || ctl == NodeControl.Roundabout)
            {
                float corner = ctl == NodeControl.Roundabout ? 4.6f : turnDir > 0 ? 3.8f : 5.6f;
                target = Mathf.Min(target, TrafficRules.ApproachSpeed(toStop + 3f, corner));
            }

            // detención en la línea si hace falta
            bool mustStop = false;
            if (!committed)
            {
                var d1 = CityLayout.Dir(from, to);
                mustStop = CrosswalkBusy(d1, CityLayout.Dir(to, next));
                if (ctl == NodeControl.TrafficLight)
                {
                    var s = TrafficRules.LightFor(to, d1);
                    // Mantener la decisión de frenar durante todo el ámbar, incluso a 0 km/h.
                    stoppingOnAmber = s == LightState.Amber &&
                        (stoppingOnAmber || Speed < 0.5f || Speed <= TrafficRules.ApproachSpeed(toStop - 0.5f, 0f));
                    mustStop |= s == LightState.Red || stoppingOnAmber;
                    if (!mustStop && turnDir < 0 && toStop < 32f) mustStop = OncomingTraffic(d1);
                }
                else if (ctl == NodeControl.AllWayStop)
                {
                    if (PlayerVehicle != null && CityLayout.TryGetNodeAt(PlayerVehicle.position, out var playerNode, 1f)
                        && playerNode == to) mustStop = true;
                    if (waitedAtStop && !claimed && !mustStop) claimed = TrafficRules.TryClaim(to, this);
                    mustStop |= !claimed;
                }
                else if (ctl == NodeControl.Roundabout)
                {
                    if (toStop < 12f && RoundaboutBusy()) mustStop = true;
                }

                if (mustStop)
                {
                    target = Mathf.Min(target, TrafficRules.ApproachSpeed(toStop, 0f));
                    if (toStop < 0.1f && Speed < 0.3f)
                    {
                        target = 0f;
                        if (ctl == NodeControl.AllWayStop && !waitedAtStop) { stopTimer += dt; if (stopTimer > 1.2f) waitedAtStop = true; }
                    }
                }
                if (dist >= stopAt - 0.2f && !mustStop) committed = true;
            }

            target = SpeedBehindObstacles(target);

            float accel = target > Speed ? 2.2f : 6f;
            float prev = Speed;
            Speed = Mathf.MoveTowards(Speed, target, accel * dt);
            if (mustStop) Speed = Mathf.Min(Speed, Mathf.Max(0f, toStop) / dt);
            Braking = Speed < prev - 0.01f || (Speed < 0.1f && target < 0.1f);

            dist += Speed * dt;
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
            if (wheels == null) return;
            wheelSpin = Mathf.Repeat(wheelSpin + Speed / wheelRadius * Mathf.Rad2Deg * Time.deltaTime, 360f);
            for (int i = 0; i < wheels.Length; i++)
                if (wheels[i] != null) wheels[i].localRotation = Quaternion.Euler(wheelSpin, i < 2 ? steer : 0f, 0f);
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

        float SpeedBehindObstacles(float target)
        {
            var fwd = transform.forward;
            var pos = transform.position;
            foreach (var o in All)
            {
                if (o == this) continue;
                float gap = GapTo(pos, fwd, o.transform.position);
                if (gap < 40f) target = Mathf.Min(target, TrafficRules.FollowingSpeed(gap, o.Speed * Vector3.Dot(fwd, o.transform.forward)));
            }
            if (PlayerVehicle != null)
            {
                float gap = GapTo(pos, fwd, PlayerVehicle.position);
                if (gap < 40f) target = Mathf.Min(target, TrafficRules.FollowingSpeed(gap, Vector3.Dot(fwd, PlayerVelocity)));
            }
            foreach (var s in StaticObstacles)
                if (s != null) target = Mathf.Min(target, TrafficRules.FollowingSpeed(GapTo(pos, fwd, s.position), 0f));
            foreach (var p in Pedestrian.All)
                if (p.Crossing) target = Mathf.Min(target, TrafficRules.FollowingSpeed(GapTo(pos, fwd, p.transform.position, 0.3f), 0f));
            return target;
        }

        static float GapTo(Vector3 pos, Vector3 fwd, Vector3 other, float otherHalfLength = HalfLength)
        {
            var d = other - pos;
            float along = Vector3.Dot(d, fwd);
            if (along < 0.5f || along > 40f) return 999f;
            float lateral = Mathf.Abs(Vector3.Dot(d, new Vector3(fwd.z, 0, -fwd.x)));
            if (lateral > 1.8f) return 999f;
            return along - HalfLength - otherHalfLength;
        }
    }
}
