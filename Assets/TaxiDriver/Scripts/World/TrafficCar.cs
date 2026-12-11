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
        public int IndicatorDir { get; private set; }
        public float Speed { get; private set; }
        public Vector2Int TargetNode => to;
        public bool parked;               // auto averiado (lección de cambio de carril)

        Vector2Int from, to, next;
        int lane;
        readonly List<Vector3> path = new List<Vector3>();
        readonly List<float> cum = new List<float>();
        float dist, stopAt, totalLen;
        bool committed, waitedAtStop;
        float stopTimer;
        Transform[] wheels;
        float wheelSpin;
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
            Transform[] wts;
            if (detailed && VehicleFactory.CarPrefab != null) wts = BuildDetailed(go.transform, paint, lights);
            else VehicleFactory.BuildProceduralCarVisual(go.transform, paint, lights, out wts);
            car.wheels = wts;
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.85f, 0); col.size = new Vector3(1.8f, 1.3f, 4.3f);
            car.rb = go.AddComponent<Rigidbody>();
            car.rb.isKinematic = true;
            car.rb.interpolation = RigidbodyInterpolation.Interpolate;
            car.blinkPhase = Random.value;
            car.cruise = Random.Range(0.82f, 0.98f);
            var lanes = CityLayout.LanesBetween(a, b);
            car.lane = Random.Range(0, lanes.Length);
            car.from = a; car.to = b;
            car.PlanLeg(true, t);
            return car;
        }

        static Transform[] BuildDetailed(Transform root, Color paint, VehicleLights lights)
        {
            var model = Instantiate(VehicleFactory.CarPrefab, root);
            foreach (var c in model.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var nm in new[] { "License Plate", "InteriorSteeringEmblem" })
            {
                var t = VehicleFactory.FindDeep(model.transform, nm);
                if (t != null) t.gameObject.SetActive(false);
            }
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.materials;
                for (int k = 0; k < mats.Length; k++)
                    if (mats[k].name.StartsWith("Paint 1")) MaterialFactory.Tint(mats[k], paint);
                r.materials = mats;
            }
            // alinear y apoyar como en el auto del jugador
            var names = new[] { "WheelFrontL", "WheelFrontR", "WheelRearL", "WheelRearR" };
            var ws = new Transform[4];
            for (int i = 0; i < 4; i++) ws[i] = VehicleFactory.FindDeep(model.transform, names[i]);
            if (System.Array.Exists(ws, w => w == null)) return new Transform[0];
            var fwd = (VehicleFactory.BoundsOf(ws[0]).center + VehicleFactory.BoundsOf(ws[1]).center) - (VehicleFactory.BoundsOf(ws[2]).center + VehicleFactory.BoundsOf(ws[3]).center);
            fwd.y = 0;
            float yaw = Vector3.SignedAngle(root.forward, fwd.normalized, Vector3.up);
            model.transform.rotation = Quaternion.AngleAxis(-yaw, Vector3.up) * model.transform.rotation;
            var b = VehicleFactory.BoundsOf(model.transform);
            float len = Mathf.Max(b.size.x, b.size.z);
            if (len > 0.1f && (len < 3.5f || len > 5.5f)) model.transform.localScale *= 4.3f / len;
            b = VehicleFactory.BoundsOf(model.transform);
            model.transform.position += new Vector3(root.position.x - b.center.x, root.position.y - b.min.y, root.position.z - b.center.z);
            var pivots = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                var p = new GameObject("Pivote").transform;
                p.SetParent(root, false);
                p.position = VehicleFactory.BoundsOf(ws[i]).center;
                ws[i].SetParent(p, true);
                pivots[i] = p;
            }
            return pivots;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() { All.Remove(this); TrafficRules.Release(to, this); }

        // ---------- planificación de recorrido ----------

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
            path.Clear();
            next = ChooseNext(from, to);
            var d1 = CityLayout.Dir(from, to);
            var d2 = CityLayout.Dir(to, next);
            float turn = Vector3.Cross(d1, d2).y; // <0 izquierda, >0 derecha
            IndicatorDir = turn < -0.5f ? -1 : turn > 0.5f ? 1 : 0;
            var lanes1 = CityLayout.LanesBetween(from, to);
            var lanes2 = CityLayout.LanesBetween(to, next);
            // carril: derecha para girar a la derecha, interior para la izquierda
            if (IndicatorDir > 0) lane = lanes1.Length - 1; else if (IndicatorDir < 0) lane = 0;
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
            int lane2 = IndicatorDir > 0 ? lanes2.Length - 1 : IndicatorDir < 0 ? 0 : Mathf.Clamp(lane, 0, lanes2.Length - 1);
            float len = CityLayout.Pitch;
            float startAlong = CityLayout.HalfAlong(from, d1);
            float stopAlong = len - TrafficRules.StopLineDistance(to, d1) + 0.5f;
            float enterAlong = len - CityLayout.HalfAlong(to, d1);
            if (initial) startAlong = Mathf.Lerp(startAlong, stopAlong - 6f, startT);
            else path.Add(transform.position); // continuidad con el tramo anterior (salida de rotonda)
            path.Add(LanePos(from, to, startAlong + (initial ? 0f : 4f), lane));
            path.Add(LanePos(from, to, stopAlong, lane));
            int stopIndex = path.Count - 1;
            stopAt = -1f;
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
            dist = 0;
            committed = false; waitedAtStop = false; stopTimer = 0; claimed = false;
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
            if (parked || path.Count < 2) { Speed = 0; Braking = parked ? false : true; return; }
            float dt = Time.fixedDeltaTime;
            float limit = CityLayout.SpeedLimitAt(transform.position) / 3.6f * cruise;
            float target = limit;

            // curvas
            if (dist > stopAt + 1f && IndicatorDir != 0) target = Mathf.Min(target, IndicatorDir > 0 ? 4.5f : 6.5f);
            if (CityLayout.Control(to) == NodeControl.Roundabout && dist > stopAt) target = Mathf.Min(target, 6f);

            // detención en la línea si hace falta
            if (!committed)
            {
                float toStop = stopAt - dist;
                bool mustStop = false;
                var ctl = CityLayout.Control(to);
                var d1 = CityLayout.Dir(from, to);
                if (ctl == NodeControl.TrafficLight)
                {
                    var s = TrafficRules.LightFor(to, d1);
                    if (s == LightState.Red) mustStop = true;
                    else if (s == LightState.Amber && toStop > Speed * Speed / 6f + 1f) mustStop = true;
                }
                else if (ctl == NodeControl.AllWayStop)
                {
                    if (!waitedAtStop) mustStop = true;
                    else if (!claimed) { claimed = TrafficRules.TryClaim(to, this); mustStop = !claimed; }
                }
                else if (ctl == NodeControl.Roundabout)
                {
                    if (toStop < 6f && RoundaboutBusy()) mustStop = true;
                }
                if (CrosswalkBusy(to, d1)) mustStop = true;

                if (mustStop)
                {
                    target = Mathf.Min(target, Mathf.Sqrt(Mathf.Max(0f, 2f * 3.5f * (toStop - 0.3f))));
                    if (toStop < 0.8f && Speed < 0.3f)
                    {
                        target = 0f;
                        if (ctl == NodeControl.AllWayStop && !waitedAtStop) { stopTimer += dt; if (stopTimer > 1.2f) waitedAtStop = true; }
                    }
                }
                if (dist >= stopAt - 0.2f && !mustStop) committed = true;
            }

            // vehículo o peatón delante
            float gap = ObstacleAhead();
            if (gap < 40f) target = Mathf.Min(target, Mathf.Max(0f, (gap - 3f) * 0.6f));

            float accel = target > Speed ? 2.2f : 5.5f;
            float prev = Speed;
            Speed = Mathf.MoveTowards(Speed, target, accel * dt);
            Braking = Speed < prev - 0.01f || (Speed < 0.1f && target < 0.1f);

            dist += Speed * dt;
            if (dist >= totalLen)
            {
                TrafficRules.Release(to, this);
                var old = to;
                from = to; to = next;
                if (from == to) { to = old; }
                PlanLeg(false, 0f);
                dist = 0f;
            }
            var pos = PointAt(dist, out var tan);
            var look = PointAt(dist + 2.5f, out _) - pos;
            if (look.sqrMagnitude < 0.01f) look = tan;
            rb.MovePosition(pos);
            rb.MoveRotation(Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(look.normalized), 0.25f));
        }

        void Update()
        {
            if (wheels == null) return;
            wheelSpin += Speed / 0.33f * Mathf.Rad2Deg * Time.deltaTime;
            foreach (var w in wheels) if (w != null) w.localRotation = Quaternion.Euler(wheelSpin, 0, 0);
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

        static bool CrosswalkBusy(Vector2Int node, Vector3 dir)
        {
            foreach (var p in Pedestrian.All)
                if (p.Crossing && p.node == node && Mathf.Abs(Vector3.Dot(p.approachDir, dir)) > 0.9f && Vector3.Dot(p.approachDir, dir) > 0) return true;
            return false;
        }

        public static Transform PlayerVehicle;

        float ObstacleAhead()
        {
            float best = 999f;
            var fwd = transform.forward;
            var pos = transform.position;
            foreach (var o in All)
            {
                if (o == this) continue;
                best = Mathf.Min(best, GapTo(pos, fwd, o.transform.position));
            }
            if (PlayerVehicle != null) best = Mathf.Min(best, GapTo(pos, fwd, PlayerVehicle.position));
            foreach (var s in StaticObstacles) if (s != null) best = Mathf.Min(best, GapTo(pos, fwd, s.position));
            foreach (var p in Pedestrian.All) best = Mathf.Min(best, GapTo(pos, fwd, p.transform.position, 1.6f) + 1.5f);
            return best;
        }

        static float GapTo(Vector3 pos, Vector3 fwd, Vector3 other, float halfWidth = 1.5f)
        {
            var d = other - pos;
            float along = Vector3.Dot(d, fwd);
            if (along < 0.5f || along > 40f) return 999f;
            float lateral = Mathf.Abs(Vector3.Dot(d, new Vector3(fwd.z, 0, -fwd.x)));
            if (lateral > halfWidth) return 999f;
            return along - 4.4f + 3f; // descontar largo del vehículo, conservar margen
        }
    }
}
