using System;
using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    public class Penalty
    {
        public string key;      // clave de texto (penalty.*)
        public int points;
        public float time;
        public Vector3 where;
    }

    public class LessonResult
    {
        public LessonDef lesson;
        public VehicleKind vehicle;
        public int score;
        public bool passed;
        public bool aborted;
        public float seconds;
        public float maxSpeedKmh;
        public readonly List<Penalty> penalties = new List<Penalty>();
        public int Stars => SaveSystem.StarsFor(score);
    }

    /// <summary>
    /// Ejecuta una lección: coloca el vehículo, crea objetivos, tráfico y peatones, guía al alumno y evalúa las normas.
    /// Empieza con 100 puntos; cada falta resta. Se aprueba con 80.
    /// </summary>
    public class LessonRunner : MonoBehaviour
    {
        class Checkpoint
        {
            public Vector3 pos;
            public float radius;
            public bool requireStop;
            public bool requireReverse;
            public int requireLane = -1;
            public Vector2Int node = new Vector2Int(-99, -99);
            public string instrKey;
            public int instrArg;
        }

        public LessonDef Lesson { get; private set; }
        public VehicleController Vehicle { get; private set; }
        public int Score { get; private set; } = 100;
        public float Elapsed { get; private set; }
        public bool Running { get; private set; }
        public string InstructionKey { get; private set; } = "";
        public int InstructionArg { get; private set; }
        public float DistanceToNext { get; private set; }
        public Vector3 NextTarget => cpIndex < checkpoints.Count ? checkpoints[cpIndex].pos : Vector3.zero;
        public int SpeedLimit { get; private set; }
        public float Progress => checkpoints.Count == 0 ? 0 : cpIndex / (float)checkpoints.Count;
        public IReadOnlyList<Vector3> RoutePoints => routePoints;

        public event Action<Penalty> OnPenalty;
        public event Action<LessonResult> OnFinished;

        readonly List<Checkpoint> checkpoints = new List<Checkpoint>();
        readonly List<Vector3> routePoints = new List<Vector3>();
        readonly LessonResult result = new LessonResult();
        readonly Dictionary<string, float> cooldown = new Dictionary<string, float>();
        readonly List<Cone> cones = new List<Cone>();
        int cpIndex;
        Transform lessonRoot;
        GameObject beacon, arrow;
        float stopHold;

        // estado de reglas
        bool inNode; Vector2Int curNode; Vector3 entryDir;
        TrafficRules.SignalPass signalPass;
        float frontOffset;
        float speedingTime, wrongWayTime, offroadTime, tailgateTime, roundWrongTime;
        int lastLane = -1;
        readonly HashSet<Pedestrian> yieldedFault = new HashSet<Pedestrian>();
        bool roundaboutWrongGiven;

        public static LessonRunner Begin(LessonDef lesson, VehicleKind kind, GraphicsQuality q)
        {
            var go = new GameObject("Lección " + lesson.id);
            var r = go.AddComponent<LessonRunner>();
            r.Setup(lesson, kind, q);
            return r;
        }

        void Setup(LessonDef lesson, VehicleKind kind, GraphicsQuality q)
        {
            Lesson = lesson;
            result.lesson = lesson; result.vehicle = kind;
            lessonRoot = new GameObject("Objetos de la lección").transform;
            lessonRoot.SetParent(transform, false);
            TrafficRules.TimeOffset = Time.time;

            Vector3 spawn; Quaternion rot;
            BuildObjectives(lesson, out spawn, out rot);
            Vehicle = VehicleFactory.CreatePlayer(kind, spawn + Vector3.up * 0.3f, rot);
            Vehicle.transform.SetParent(transform, true);
            var body = Vehicle.GetComponent<BoxCollider>();
            frontOffset = body != null ? body.center.z + body.size.z * 0.5f
                : Vehicle.wheels[0].transform.localPosition.z + Vehicle.wheels[0].radius;
            signalPass = new TrafficRules.SignalPass(Vehicle.transform.position + Vehicle.transform.forward * frontOffset, 0f);
            Vehicle.OnHit += HandleHit;
            Vehicle.OnStall += () => Fault("penalty.stall", 3, 0f);
            TrafficCar.PlayerVehicle = Vehicle.transform;

            TrafficManager.Populate(lesson, spawn, q == GraphicsQuality.High);
            if (lesson.parkedObstacle && lesson.route != null && lesson.route.Length > 2)
                TrafficManager.SpawnBrokenCar(lesson.route[1], lesson.route[2], CityLayout.Pitch * 0.5f);

            if (lesson.kind != LessonKind.FreeDrive) CreateGuides();
            Running = true;
            UpdateInstruction();
        }

        // ---------- objetivos ----------

        void BuildObjectives(LessonDef l, out Vector3 spawn, out Quaternion rot)
        {
            var y = CityLayout.Yard;
            switch (l.kind)
            {
                case LessonKind.StopInBox:
                {
                    spawn = new Vector3(y.xMin + 22, 0, y.yMin + 14); rot = Quaternion.identity;
                    var box = spawn + Vector3.forward * 55f;
                    PaintBox(box, 3.2f, 6.5f);
                    for (int k = 1; k <= 6; k++)
                    {
                        AddCone(spawn + new Vector3(-2.6f, 0, k * 8f)); AddCone(spawn + new Vector3(2.6f, 0, k * 8f));
                    }
                    AddCone(box + new Vector3(0, 0, 7f));
                    checkpoints.Add(new Checkpoint { pos = box, radius = 2.2f, requireStop = true, instrKey = "instr.stop_box" });
                    break;
                }
                case LessonKind.Slalom:
                {
                    spawn = new Vector3(y.center.x, 0, y.yMin + 10); rot = Quaternion.identity;
                    for (int k = 0; k < 6; k++)
                    {
                        float x = spawn.x + (k % 2 == 0 ? -3.5f : 3.5f);
                        var gate = new Vector3(x, 0, spawn.z + 20 + k * 13);
                        AddCone(gate + Vector3.left * 2f); AddCone(gate + Vector3.right * 2f);
                        checkpoints.Add(new Checkpoint { pos = gate, radius = 2.1f, instrKey = "instr.cones" });
                    }
                    var end = new Vector3(spawn.x, 0, spawn.z + 20 + 6 * 13 + 6);
                    PaintBox(end, 3.2f, 6f);
                    checkpoints.Add(new Checkpoint { pos = end, radius = 2.4f, requireStop = true, instrKey = "instr.stop_box" });
                    break;
                }
                case LessonKind.Reverse:
                {
                    spawn = new Vector3(y.xMax - 26, 0, y.yMin + 58); rot = Quaternion.identity;
                    var box = spawn + Vector3.back * 16f;
                    PaintBox(box, 3.2f, 6f);
                    AddCone(box + new Vector3(-2.6f, 0, -3.5f)); AddCone(box + new Vector3(2.6f, 0, -3.5f));
                    AddCone(box + new Vector3(-2.6f, 0, 3f)); AddCone(box + new Vector3(2.6f, 0, 3f));
                    AddCone(box + new Vector3(0, 0, -5.5f));
                    checkpoints.Add(new Checkpoint { pos = box, radius = 1.9f, requireStop = true, requireReverse = true, instrKey = "instr.reverse" });
                    break;
                }
                default:
                {
                    var r = l.route;
                    var d0 = CityLayout.Dir(r[0], r[1]);
                    spawn = CityLayout.LanePoint(r[0], r[1], CityLayout.HalfAlong(r[0], d0) + 10f);
                    rot = Quaternion.LookRotation(d0);
                    if (l.kind == LessonKind.FreeDrive)
                    {
                        InstructionKey = "home.free";
                        break;
                    }
                    routePoints.Add(spawn);
                    for (int k = 1; k < r.Length - 1; k++)
                    {
                        var n = r[k];
                        var din = CityLayout.Dir(r[k - 1], n);
                        var dout = CityLayout.Dir(n, r[k + 1]);
                        var cp = new Checkpoint { node = n };
                        if (CityLayout.Control(n) == NodeControl.Roundabout)
                        {
                            float o = 3f, R = CityLayout.RoundaboutRadius;
                            cp.pos = CityLayout.NodePos(n) + dout * (R + 3f) + CityLayout.Right(dout) * o;
                            cp.radius = 5.5f;
                            cp.instrKey = "instr.round_exit";
                            cp.instrArg = RoundaboutExitNumber(din, dout);
                        }
                        else
                        {
                            cp.pos = CityLayout.NodePos(n);
                            var h = CityLayout.NodeHalf(n);
                            cp.radius = Mathf.Max(h.x, h.y) + 1.5f;
                            float turn = Vector3.Cross(din, dout).y;
                            cp.instrKey = turn < -0.5f ? "instr.left" : turn > 0.5f ? "instr.right" : "instr.straight";
                        }
                        checkpoints.Add(cp);
                        routePoints.Add(CityLayout.NodePos(n));
                    }
                    var last = r.Length - 1;
                    var dl = CityLayout.Dir(r[last - 1], r[last]);
                    var target = CityLayout.LanePoint(r[last - 1], r[last], CityLayout.Pitch * 0.55f);
                    if (l.kind == LessonKind.LaneChange)
                    {
                        // carril izquierdo para rebasar el auto averiado y volver al derecho
                        var mid = CityLayout.LanePoint(r[1], r[2], CityLayout.Pitch * 0.5f, 0);
                        checkpoints.Insert(1, new Checkpoint { pos = mid, radius = 2.5f, requireLane = 0, instrKey = "instr.lane_left" });
                        var back = CityLayout.LanePoint(r[1], r[2], CityLayout.Pitch * 0.85f, 1);
                        checkpoints.Insert(2, new Checkpoint { pos = back, radius = 2.6f, requireLane = 1, instrKey = "instr.lane_right" });
                    }
                    checkpoints.Add(new Checkpoint { pos = target, radius = 4.5f, requireStop = true, instrKey = "instr.finish" });
                    routePoints.Add(target);
                    PaintBox(target, 2.6f, 6f, Quaternion.LookRotation(dl));
                    break;
                }
            }
        }

        static int RoundaboutExitNumber(Vector3 din, Vector3 dout)
        {
            // salidas en sentido antihorario: derecha = 1ª, recto = 2ª, izquierda = 3ª
            float turn = Vector3.Cross(din, dout).y;
            if (turn > 0.5f) return 1;
            if (turn < -0.5f) return 3;
            return Vector3.Dot(din, dout) > 0 ? 2 : 4;
        }

        void PaintBox(Vector3 c, float w, float d, Quaternion? rotation = null)
        {
            var rot = rotation ?? Quaternion.identity;
            var m = MaterialFactory.Lit(VehicleFactory.TaxiYellow, 0.3f);
            void Line(Vector3 off, Vector3 size)
            {
                var g = MeshBuilder.Primitive(PrimitiveType.Cube, "Marca", lessonRoot, Vector3.zero, size, m);
                g.transform.SetPositionAndRotation(c + rot * off + Vector3.up * 0.015f, rot);
            }
            Line(new Vector3(-w / 2, 0, 0), new Vector3(0.15f, 0.01f, d));
            Line(new Vector3(w / 2, 0, 0), new Vector3(0.15f, 0.01f, d));
            Line(new Vector3(0, 0, -d / 2), new Vector3(w, 0.01f, 0.15f));
            Line(new Vector3(0, 0, d / 2), new Vector3(w, 0.01f, 0.15f));
        }

        void AddCone(Vector3 p)
        {
            cones.Add(Cone.Create(lessonRoot, p));
        }

        void CreateGuides()
        {
            beacon = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Baliza", lessonRoot, Vector3.zero, new Vector3(2f, 8f, 2f), MaterialFactory.Unlit(new Color(1f, 0.79f, 0.24f, 0.22f), null, true));
            beacon.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mb = new MeshBuilder();
            // flecha plana (chevrón) apuntando a +Z
            var pts = new[] { new Vector2(0, 1.1f), new Vector2(0.9f, 0f), new Vector2(0.45f, 0f), new Vector2(0.45f, -0.9f), new Vector2(-0.45f, -0.9f), new Vector2(-0.45f, 0f), new Vector2(-0.9f, 0f) };
            for (int k = 1; k < pts.Length - 1; k++)
            {
                var a = new Vector3(pts[0].x, 0, pts[0].y); var b = new Vector3(pts[k].x, 0, pts[k].y); var c = new Vector3(pts[k + 1].x, 0, pts[k + 1].y);
                mb.Quad(a, c, b, b, Vector2.zero, Vector2.one);
                mb.Quad(a, b, c, c, Vector2.zero, Vector2.one);
            }
            arrow = MeshBuilder.MakeObject("Flecha guía", mb.Build("flecha"), MaterialFactory.Unlit(new Color(1f, 0.79f, 0.24f, 0.85f), null, true), lessonRoot, false, false);
        }

        // ---------- bucle ----------

        void Update()
        {
            if (!Running || Vehicle == null) return;
            float dt = Time.deltaTime;
            Elapsed += dt;
            var pos = Vehicle.transform.position;
            float kmh = Vehicle.SpeedKmh;
            result.maxSpeedKmh = Mathf.Max(result.maxSpeedKmh, kmh);
            SpeedLimit = CityLayout.SpeedLimitAt(pos);

            CheckCheckpoints(pos, kmh, dt);
            if (!Running) return;
            CheckSpeed(kmh, dt);
            CheckIntersections(pos, kmh);
            CheckLaneAndSide(pos, kmh, dt);
            CheckPedestrians(pos, kmh);
            CheckFollowing(pos, kmh, dt);
            CheckCones();
            if (Lesson.kind != LessonKind.FreeDrive) UpdateGuides(pos);
        }

        void CheckCheckpoints(Vector3 pos, float kmh, float dt)
        {
            if (cpIndex >= checkpoints.Count) return;
            var cp = checkpoints[cpIndex];
            var flat = new Vector3(pos.x - cp.pos.x, 0, pos.z - cp.pos.z);
            DistanceToNext = flat.magnitude;
            if (DistanceToNext <= cp.radius)
            {
                if (cp.requireLane >= 0)
                {
                    int lane = CityLayout.LaneIndexAt(pos, Vehicle.transform.forward, out _);
                    if (lane != cp.requireLane) return;
                }
                if (cp.requireStop)
                {
                    bool reverseOk = !cp.requireReverse || Vehicle.Gear < 0;
                    if (kmh < 1.5f && reverseOk) stopHold += dt; else stopHold = 0;
                    if (stopHold < 0.6f) return;
                }
                cpIndex++;
                stopHold = 0;
                if (cpIndex >= checkpoints.Count) { Finish(false); return; }
                UpdateInstruction();
            }
            else if (cp.requireStop && Lesson.kind != LessonKind.Route && Lesson.kind != LessonKind.Exam && Lesson.kind != LessonKind.LaneChange)
            {
                // se pasó del recuadro en el patio
                var fwd = cp.requireReverse ? -Vehicle.transform.forward : Vehicle.transform.forward;
                if (Vector3.Dot(pos - cp.pos, fwd) > cp.radius + 4f && Fault("penalty.overshoot", 15, 6f)) { }
            }
        }

        void UpdateInstruction()
        {
            if (cpIndex >= checkpoints.Count) return;
            var cp = checkpoints[cpIndex];
            InstructionKey = cp.instrKey; InstructionArg = cp.instrArg;
            if (cpIndex == checkpoints.Count - 1 && cp.requireStop && Lesson.kind != LessonKind.Reverse && Lesson.kind != LessonKind.StopInBox && Lesson.kind != LessonKind.Slalom)
                InstructionKey = "instr.finish";
        }

        void CheckSpeed(float kmh, float dt)
        {
            if (kmh > SpeedLimit + 4f) speedingTime += dt; else speedingTime = 0f;
            if (speedingTime > 1.5f) { Fault("penalty.speeding", 10, 8f); }
        }

        void CheckIntersections(Vector3 pos, float kmh)
        {
            var front = pos + Vehicle.transform.forward * frontOffset;
            var lineFault = signalPass.Check(front, Time.time - TrafficRules.TimeOffset, kmh);
            if (lineFault == TrafficRules.LineFault.RedLight) Fault("penalty.red_light", 25, 0f);
            if (lineFault == TrafficRules.LineFault.StopSign) Fault("penalty.stop_sign", 15, 0f);
            var vel = Vehicle.body.GetVelocity(); vel.y = 0;
            bool inside = CityLayout.TryGetNodeAt(pos, out var node);
            if (inside && !inNode && vel.magnitude > 0.5f)
            {
                inNode = true; curNode = node;
                entryDir = Dominant(vel);
                var ctl = CityLayout.Control(node);
                if (ctl == NodeControl.Roundabout)
                {
                    if (CarCirculatingNear(node, pos)) Fault("penalty.roundabout_yield", 10, 0f);
                }
                roundaboutWrongGiven = false;
            }
            else if (inNode && !inside)
            {
                inNode = false;
                var exitDir = Dominant(vel);
                if (CityLayout.Control(curNode) != NodeControl.Roundabout)
                {
                    float turn = Vector3.Cross(entryDir, exitDir).y;
                    if (Mathf.Abs(turn) > 0.5f)
                    {
                        int side = turn < 0 ? -1 : 1;
                        if (!Vehicle.SignaledRecently(side, 7f)) Fault("penalty.no_signal", 5, 0f);
                    }
                }
            }
            // sentido de giro en la rotonda (antihorario)
            var rc = CityLayout.NodePos(CityLayout.RoundaboutNode);
            var rel = pos - rc; rel.y = 0;
            if (rel.magnitude < CityLayout.RoundaboutRadius + 3f && rel.magnitude > CityLayout.IslandRadius && vel.magnitude > 1.5f)
            {
                float cw = Vector3.Cross(rel, vel).y; // >0 = horario
                if (cw > 2f) roundWrongTime += Time.deltaTime; else roundWrongTime = 0f;
                if (roundWrongTime > 0.8f && !roundaboutWrongGiven) { roundaboutWrongGiven = true; Fault("penalty.roundabout_dir", 25, 0f); }
            }
        }

        static Vector3 Dominant(Vector3 v) => Mathf.Abs(v.x) > Mathf.Abs(v.z) ? new Vector3(Mathf.Sign(v.x), 0, 0) : new Vector3(0, 0, Mathf.Sign(v.z));

        bool CarCirculatingNear(Vector2Int node, Vector3 pos)
        {
            var c = CityLayout.NodePos(node);
            foreach (var o in TrafficCar.All)
            {
                var p = o.transform.position - c; p.y = 0;
                if (p.magnitude > CityLayout.RoundaboutRadius + 2f || o.Speed < 1f) continue;
                if (Vector3.Distance(o.transform.position, pos) < 9f) return true;
            }
            return false;
        }

        void CheckLaneAndSide(Vector3 pos, float kmh, float dt)
        {
            if (CityLayout.ZoneAt(pos) == Zone.Yard) return;
            // acera / fuera de la calzada
            if (!CityLayout.OnRoad(pos) && kmh > 1f) offroadTime += dt; else offroadTime = 0f;
            if (offroadTime > 0.4f) Fault("penalty.sidewalk", 10, 8f);

            int lane = CityLayout.LaneIndexAt(pos, Vehicle.transform.forward, out bool wrongWay);
            if (wrongWay && kmh > 3f) wrongWayTime += dt; else wrongWayTime = 0f;
            if (wrongWayTime > 1.5f) Fault("penalty.wrong_way", 20, 8f);

            if (lane >= 0 && lastLane >= 0 && lane != lastLane && !wrongWay)
            {
                int side = lane < lastLane ? -1 : 1; // hacia el interior = izquierda
                if (!Vehicle.SignaledRecently(side, 5f)) Fault("penalty.lane_no_signal", 5, 3f);
            }
            if (lane >= 0) lastLane = lane;
            if (lane < 0 && inNode) lastLane = -1;
        }

        void CheckPedestrians(Vector3 pos, float kmh)
        {
            foreach (var p in Pedestrian.All)
            {
                if (!p.OnCrosswalk) { yieldedFault.Remove(p); continue; }
                if (yieldedFault.Contains(p)) continue;
                var c = p.CrosswalkCenter;
                var rel = pos - c;
                float along = Mathf.Abs(Vector3.Dot(rel, p.approachDir));
                float lat = Mathf.Abs(Vector3.Dot(rel, CityLayout.Right(p.approachDir)));
                if (along < 3.2f && lat < p.RoadHalf && kmh > 2f)
                {
                    yieldedFault.Add(p);
                    Fault("penalty.pedestrian_yield", 20, 0f);
                }
            }
        }

        void CheckFollowing(Vector3 pos, float kmh, float dt)
        {
            if (!Lesson.followDistance || kmh < 15f) { tailgateTime = 0; return; }
            var fwd = Vehicle.transform.forward;
            float v = kmh / 3.6f;
            bool close = false;
            foreach (var o in TrafficCar.All)
            {
                var d = o.transform.position - pos;
                float along = Vector3.Dot(d, fwd);
                float lat = Mathf.Abs(Vector3.Dot(d, Vehicle.transform.right));
                if (along > 0 && lat < 1.6f && along - 4.4f < v * 1.2f) { close = true; break; }
            }
            if (close) tailgateTime += dt; else tailgateTime = 0f;
            if (tailgateTime > 2.5f) Fault("penalty.tailgating", 5, 10f);
        }

        void CheckCones()
        {
            foreach (var c in cones)
                if (c != null && !c.counted && c.Knocked) { c.counted = true; Fault("penalty.cone", 5, 0f); }
        }

        void HandleHit(Collision col)
        {
            if (!Running) return;
            var other = col.collider;
            if (other.GetComponentInParent<Pedestrian>() != null)
            {
                Fault("penalty.pedestrian_hit", 40, 0f);
                if (Lesson.kind != LessonKind.FreeDrive) Finish(true);
                return;
            }
            if (other.GetComponentInParent<Cone>() != null) return;
            if (other.GetComponentInParent<TrafficCar>() != null || other.name == "Averiado" || other.GetComponentInParent<HazardBlinker>() != null)
                Fault("penalty.crash_car", 20, 3f);
            else if (col.relativeVelocity.magnitude > 2f)
                Fault("penalty.crash_object", 10, 3f);
        }

        /// <summary>Resta puntos con tiempo de espera para no repetir la misma falta en bucle.</summary>
        bool Fault(string key, int points, float cool)
        {
            if (!Running) return false;
            if (cool > 0f && cooldown.TryGetValue(key, out var until) && Time.time < until) return false;
            if (cool > 0f) cooldown[key] = Time.time + cool;
            if (Lesson.kind == LessonKind.FreeDrive) points = 0;
            Score = Mathf.Max(0, Score - points);
            var p = new Penalty { key = key, points = points, time = Elapsed, where = Vehicle != null ? Vehicle.transform.position : Vector3.zero };
            if (points > 0) result.penalties.Add(p);
            OnPenalty?.Invoke(p);
            if (App.Settings.vibration) Haptics.Pulse();
            return true;
        }

        void UpdateGuides(Vector3 pos)
        {
            if (cpIndex >= checkpoints.Count) { beacon.SetActive(false); arrow.SetActive(false); return; }
            var target = checkpoints[cpIndex].pos;
            // Marca baja sobre el pavimento. No cubrir semáforos ni peatones con un pilar.
            beacon.transform.position = target + Vector3.up * 0.045f;
            float diameter = Mathf.Min(4.2f, checkpoints[cpIndex].radius * 1.4f);
            beacon.transform.localScale = new Vector3(diameter, 0.025f, diameter);
            var to = target - pos; to.y = 0;
            var fwd = Vehicle.transform.forward; fwd.y = 0;
            arrow.SetActive(to.magnitude > 6f);
            arrow.transform.position = new Vector3(pos.x, 0.085f, pos.z) + fwd.normalized * (checkpoints[cpIndex].requireReverse ? -7f : 7f);
            if (to.sqrMagnitude > 0.01f)
                arrow.transform.rotation = Quaternion.Slerp(arrow.transform.rotation, Quaternion.LookRotation(to.normalized), Time.deltaTime * 6f);
            float pulse = 1f + Mathf.Sin(Time.time * 4f) * 0.08f;
            arrow.transform.localScale = Vector3.one * 0.9f * pulse;
        }

        public void Finish(bool aborted)
        {
            if (!Running) return;
            Running = false;
            result.score = Score;
            result.aborted = aborted;
            result.passed = !aborted && Score >= LessonCatalog.PassScore;
            result.seconds = Elapsed;
            if (Vehicle != null) Vehicle.inputEnabled = false;
            OnFinished?.Invoke(result);
        }

        public LessonResult Result => result;

        void OnDestroy()
        {
            // Destroy se difiere al fin de cuadro. Al reiniciar puede haber ya otro conductor.
            if (Vehicle != null && TrafficCar.PlayerVehicle != Vehicle.transform) return;
            if (App.Instance != null && App.Instance.Runner != null && App.Instance.Runner != this) return;
            TrafficManager.Clear();
            TrafficCar.PlayerVehicle = null;
        }
    }

    /// <summary>Cono de señalización. Se considera derribado si se mueve o se inclina.</summary>
    public class Cone : MonoBehaviour
    {
        Vector3 start;
        public bool counted;
        public bool Knocked => Vector3.Distance(transform.position, start) > 0.35f || Vector3.Angle(transform.up, Vector3.up) > 30f;

        public static Cone Create(Transform parent, Vector3 p)
        {
            var go = new GameObject("Cono");
            go.transform.SetParent(parent, false);
            go.transform.position = p;
            var mb = new MeshBuilder();
            // cono de 16 lados
            int seg = 16; float r0 = 0.18f, h = 0.7f;
            for (int k = 0; k < seg; k++)
            {
                float a0 = k * Mathf.PI * 2 / seg, a1 = (k + 1) * Mathf.PI * 2 / seg;
                var b0 = new Vector3(Mathf.Cos(a0) * r0, 0.04f, Mathf.Sin(a0) * r0);
                var b1 = new Vector3(Mathf.Cos(a1) * r0, 0.04f, Mathf.Sin(a1) * r0);
                var t0 = new Vector3(Mathf.Cos(a0) * 0.03f, h, Mathf.Sin(a0) * 0.03f);
                var t1 = new Vector3(Mathf.Cos(a1) * 0.03f, h, Mathf.Sin(a1) * 0.03f);
                mb.Quad(b0, t0, t1, b1, new Vector2(0, 0), new Vector2(1, 1));
            }
            MeshBuilder.MakeObject("Cuerpo", mb.Build("cono"), MaterialFactory.Lit(new Color(1f, 0.38f, 0.05f), 0.4f), go.transform);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Base", go.transform, new Vector3(0, 0.02f, 0), new Vector3(0.42f, 0.04f, 0.42f), MaterialFactory.Lit(new Color(0.08f, 0.08f, 0.08f), 0.2f));
            var band = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Banda", go.transform, new Vector3(0, 0.38f, 0), new Vector3(0.21f, 0.05f, 0.21f), MaterialFactory.Lit(new Color(0.95f, 0.95f, 0.95f), 0.6f));
            band.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.17f; col.height = 0.7f; col.center = new Vector3(0, 0.35f, 0);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = 2f;
            var c = go.AddComponent<Cone>();
            c.start = p;
            return c;
        }
    }
}
