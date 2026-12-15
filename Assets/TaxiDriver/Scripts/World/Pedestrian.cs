using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Vecino con itinerario, paradas en portales y prioridad en pasos de cebra.</summary>
    public class Pedestrian : MonoBehaviour
    {
        public static readonly List<Pedestrian> All = new List<Pedestrian>();
        public Vector2Int node;
        public Vector3 approachDir;   // sentido de los vehículos que pasan por este paso
        public bool Crossing { get; private set; }
        public Vector3 CrosswalkCenter { get; private set; }
        public float RoadHalf { get; private set; }

        public Address Destination { get; private set; }
        public bool AtDoor { get; private set; }
        public int Visits { get; private set; }
        readonly List<CityTrips.Step> route = new List<CityTrips.Step>(24);
        int index, resident;
        Address previous, home;
        static bool Occupied(Address place)
        {
            foreach (var p in All) if (p.Destination == place) return true;
            return false;
        }
        Vector3 target;
        float wait, walkSpeed, speed, height;
        Transform armL, armR, body;
        Leg legL, legR;
        Rigidbody rb;
        float phase;
        const float Hip = 0.84f, Bone = 0.415f, Ankle = 0.07f, Stride = 1.2f;
        struct Leg { public Transform thigh, shin, shoe; }

        public static Pedestrian Spawn(Transform parent, Vector2Int node, Vector3 approachDir, int seed)
        {
            var right = CityLayout.Right(approachDir);
            int end = CityTrips.Corner(node, right - approachDir);
            if (end < 0) { right = -right; end = CityTrips.Corner(node, right - approachDir); }
            float half = CityLayout.HalfAlong(node, right);
            var center = CityLayout.NodePos(node) - approachDir * (CityLayout.HalfAlong(node, approachDir) + CityTrips.WalkInset);
            var start = center - right * (half + CityTrips.WalkInset) + Vector3.up * 0.15f;
            var p = Create(parent, seed, start, right);
            p.Destination = CityTrips.Choose(seed, 0, null, null, end, taken: Occupied);
            p.route.Add(new CityTrips.Step(CityTrips.Point(end), node, approachDir));
            CityTrips.Walk(end, p.Destination, p.route);
            // Si el itinerario exige desandar el primer cruce, salir de la otra acera.
            if ((p.route[1].point - start).sqrMagnitude < 0.01f)
            {
                p.route.RemoveAt(0);
                p.rb.position = CityTrips.Point(end);
                p.rb.rotation = Quaternion.LookRotation(-right);
            }
            p.BeginStep();
            return p;
        }

        public static Pedestrian FromHome(Transform parent, int seed, Address home)
        {
            var p = Create(parent, seed, home.Door, home.walk - home.Door);
            p.home = p.Destination = home;
            p.Depart();
            return p;
        }

        static Pedestrian Create(Transform parent, int seed, Vector3 start, Vector3 forward)
        {
            var go = new GameObject("Peatón");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(start, Quaternion.LookRotation(forward));
            var p = go.AddComponent<Pedestrian>();
            p.resident = seed;
            var rnd = new System.Random(seed);
            p.wait = 2f + (float)rnd.NextDouble() * 6f;
            p.BuildVisual(rnd);
            StreetActor.Register(go, false);
            p.walkSpeed = 1.4f + (float)rnd.NextDouble() * 0.25f;
            p.Pose(0f);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.3f; col.height = 1.84f * p.height; col.center = Vector3.up * (col.height / 2f);
            p.rb = go.AddComponent<Rigidbody>();
            p.rb.isKinematic = true;
            p.rb.interpolation = RigidbodyInterpolation.Interpolate;
            return p;
        }

        void Depart()
        {
            var origin = Destination;
            Destination = CityTrips.Choose(resident, Visits, origin, previous, home: home, taken: Occupied);
            previous = origin;
            AtDoor = false;
            route.Clear();
            index = 0;
            int corner = CityTrips.StartWalk(origin, Destination);
            route.Add(new CityTrips.Step(origin.walk));
            route.Add(new CityTrips.Step(CityTrips.Point(corner)));
            CityTrips.Walk(corner, Destination, route);
            BeginStep();
        }

        void BeginStep()
        {
            var step = route[index];
            target = step.point;
            Crossing = false;
            if (!step.Cross) return;
            node = step.node;
            approachDir = step.approach;
            RoadHalf = CityLayout.HalfAlong(node, CityLayout.Right(approachDir));
            CrosswalkCenter = CityLayout.NodePos(node) - approachDir * (CityLayout.HalfAlong(node, approachDir) + CityTrips.WalkInset);
        }

        void BuildVisual(System.Random rnd)
        {
            Color[] shirts = { new Color(0.8f, 0.25f, 0.2f), new Color(0.2f, 0.45f, 0.75f), new Color(0.9f, 0.85f, 0.75f), new Color(0.25f, 0.55f, 0.35f), new Color(0.55f, 0.3f, 0.6f) };
            Color[] skins = { new Color(0.95f, 0.8f, 0.68f), new Color(0.78f, 0.58f, 0.42f), new Color(0.5f, 0.34f, 0.24f), new Color(0.88f, 0.7f, 0.55f) };
            var shirt = MaterialFactory.Lit(shirts[rnd.Next(shirts.Length)], 0.2f);
            var pants = MaterialFactory.Lit(new Color(0.15f, 0.17f, 0.22f) * (0.8f + (float)rnd.NextDouble() * 0.5f), 0.2f);
            var skin = MaterialFactory.Lit(skins[rnd.Next(skins.Length)], 0.35f);
            var hair = MaterialFactory.Lit(new Color(0.08f, 0.06f, 0.05f), 0.3f);
            height = 0.9f + (float)rnd.NextDouble() * 0.15f;
            body = new GameObject("Cuerpo").transform; body.SetParent(transform, false); body.localScale = Vector3.one * height;
            MeshBuilder.Primitive(PrimitiveType.Capsule, "Torso", body, new Vector3(0, 1.25f, 0), new Vector3(0.42f, 0.36f, 0.26f), shirt);
            MeshBuilder.Primitive(PrimitiveType.Sphere, "Cabeza", body, new Vector3(0, 1.72f, 0), new Vector3(0.22f, 0.25f, 0.23f), skin);
            MeshBuilder.Primitive(PrimitiveType.Sphere, "Pelo", body, new Vector3(0, 1.79f, -0.02f), new Vector3(0.23f, 0.15f, 0.24f), hair);
            MeshBuilder.Primitive(PrimitiveType.Sphere, "Cadera", body, new Vector3(0, 0.89f, 0), new Vector3(0.37f, 0.29f, 0.25f), pants);
            legL = BuildLeg(-0.095f, pants, hair);
            legR = BuildLeg(0.095f, pants, hair);
            armL = Limb(body, new Vector3(-0.27f, 1.5f, 0), 0.34f, 0.1f, shirt);
            armR = Limb(body, new Vector3(0.27f, 1.5f, 0), 0.34f, 0.1f, shirt);
        }

        Leg BuildLeg(float x, Material pants, Material shoe)
        {
            var thigh = Limb(body, new Vector3(x, Hip, 0), Bone / 2f, 0.16f, pants);
            var shin = Limb(thigh, Vector3.down * Bone, Bone / 2f, 0.125f, pants);
            var foot = new GameObject("Tobillo").transform;
            foot.SetParent(shin, false);
            foot.localPosition = Vector3.down * Bone;
            MeshBuilder.Primitive(PrimitiveType.Sphere, "Zapato", foot, new Vector3(0, -0.02f, 0.055f), new Vector3(0.13f, 0.10f, 0.25f), shoe);
            return new Leg { thigh = thigh, shin = shin, shoe = foot };
        }

        static Transform Limb(Transform parent, Vector3 pivot, float len, float thick, Material m)
        {
            var p = new GameObject("Articulación").transform;
            p.SetParent(parent, false);
            p.localPosition = pivot;
            MeshBuilder.Primitive(PrimitiveType.Capsule, "Extremidad", p, new Vector3(0, -len, 0), new Vector3(thick, len, thick), m);
            return p;
        }

        void OnEnable() => All.Add(this);
        void OnDisable() => All.Remove(this);

        bool ClearToCross()
        {
            if (CityLayout.Control(node) == NodeControl.TrafficLight)
            {
                float t = TrafficRules.Phase(node, approachDir, Time.time - TrafficRules.TimeOffset);
                if (!TrafficRules.CanCrossAt(t, (2f * RoadHalf + CityTrips.WalkInset + 1.2f) / walkSpeed + 0.3f)) return false;
            }
            foreach (var car in TrafficCar.All)
            {
                if (car.EnteringCrosswalk(this) || TooClose(car.Position, car.Heading * car.Speed)) return false;
            }
            return TrafficCar.PlayerVehicle == null || !TooClose(TrafficCar.PlayerVehicle.position, TrafficCar.PlayerVelocity);
        }

        bool TooClose(Vector3 position, Vector3 velocity)
        {
            var d = CrosswalkCenter - position;
            if (Mathf.Abs(Vector3.Dot(d, CityLayout.Right(approachDir))) > RoadHalf + 1f) return false;
            float along = Vector3.Dot(d, approachDir);
            float closing = Vector3.Dot(velocity, approachDir) * Mathf.Sign(along);
            float available = Mathf.Abs(along) - TrafficCar.HalfLength - 1.5f;
            return available < 0f || (closing > 0f && closing > TrafficRules.ApproachSpeed(available - 0.5f * closing, 0f));
        }

        // Al girar puede aparecer un coche que no estaba en el paso al bajar
        // de la acera. Detener la marcha antes de su carrocería y reanudarla
        // cuando se despeje el paso, sin atravesar al jugador con el colisionador.
        public static float WalkClearance(Vector3 relative, Vector3 walkDir, Vector3 carDir)
        {
            float ahead = Vector3.Dot(relative, walkDir);
            if (ahead <= 0f) return float.PositiveInfinity;
            var side = CityLayout.Right(walkDir);
            float parallel = Mathf.Abs(Vector3.Dot(carDir, walkDir));
            float cross = Mathf.Abs(Vector3.Dot(carDir, side));
            float width = 0.45f + TrafficCar.HalfLength * cross + parallel;
            if (Mathf.Abs(Vector3.Dot(relative, side)) > width) return float.PositiveInfinity;
            return Mathf.Max(0f, ahead - 0.55f - TrafficCar.HalfLength * parallel - cross);
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (wait > 0f) { wait -= dt; return; }
            if (AtDoor) Depart();
            var p = rb.position;
            var d = target - p; d.y = 0;
            float remaining = d.magnitude;
            if (remaining < 0.01f)
            {
                Crossing = false;
                rb.MovePosition(target);
                if (++index < route.Count)
                {
                    BeginStep();
                    if (!route[index].Cross) return;
                    wait = 0.35f;
                }
                else
                {
                    AtDoor = true;
                    Visits++;
                    wait = Destination.Stay + resident % 5;
                }
                speed = 0f;
                Pose(0f);
                return;
            }
            rb.MoveRotation(Quaternion.RotateTowards(rb.rotation, Quaternion.LookRotation(d), 270f * dt));
            if (route[index].Cross && !Crossing)
            {
                if (!ClearToCross()) { wait = 0.16f; return; }
                Crossing = true;
            }
            float clearance = remaining;
            var player = TrafficCar.PlayerVehicle;
            if (player != null && (player.position - p).sqrMagnitude < 25f)
                clearance = Mathf.Min(clearance, WalkClearance(player.position - p, d / remaining, player.forward));
            speed = Mathf.MoveTowards(speed, Mathf.Min(walkSpeed, Mathf.Sqrt(10f * clearance)), dt * 5f);
            float step = Mathf.Min(speed * dt, clearance);
            p += d * (step / remaining);
            p.y = Mathf.MoveTowards(p.y, CityLayout.OnRoad(p) ? 0f : 0.15f, dt * 1.2f);
            rb.MovePosition(p);
            phase = Mathf.Repeat(phase + step / (Stride * height), 1f);
            // Animar solo la pose aquí sería costoso si el móvil ejecuta
            // varios pasos físicos antes de presentar el mismo fotograma.
            poseDirty = true;
        }

        bool poseDirty;
        // StreetActor aplica la pose antes de dibujar el cuerpo o su sombra.
        // La fase de marcha y todo el recorrido siguen en el paso físico.
        internal void ApplyPose()
        {
            if (!poseDirty) return;
            poseDirty = false;
            Pose(speed / walkSpeed);
        }

        void Pose(float amount)
        {
            float swing = Mathf.Cos(phase * 2f * Mathf.PI);
            float bob = Mathf.Lerp(0.045f, 0.03f * (1f - swing * swing), amount);
            body.localPosition = Vector3.up * (bob * height);
            PoseLeg(legL, phase, amount, bob);
            PoseLeg(legR, Mathf.Repeat(phase + 0.5f, 1f), amount, bob);
            armL.localRotation = Quaternion.Euler(swing * 19f * amount, 0, 0);
            armR.localRotation = Quaternion.Euler(-swing * 19f * amount, 0, 0);
        }

        // Durante el apoyo, el pie recorre hacia atrás la misma distancia que
        // avanza la cadera. Resolver muslo y tibia para mantener la suela plana.
        static void PoseLeg(Leg leg, float t, float amount, float bob)
        {
            float swing = Mathf.Clamp01(2f * t - 1f);
            float forward = (t <= 0.5f ? 0.25f - t : -0.25f * Mathf.Cos(swing * Mathf.PI)) * Stride * amount;
            float drop = Hip + bob - Ankle - 0.115f * amount * Mathf.Sin(swing * Mathf.PI);
            float reach = Mathf.Sqrt(forward * forward + drop * drop);
            float bend = Mathf.Acos(Mathf.Clamp01(reach / (2f * Bone))) * Mathf.Rad2Deg;
            float tilt = -Mathf.Atan2(forward, drop) * Mathf.Rad2Deg;
            leg.thigh.localRotation = Quaternion.Euler(tilt - bend, 0, 0);
            leg.shin.localRotation = Quaternion.Euler(2f * bend, 0, 0);
            leg.shoe.localRotation = Quaternion.Euler(-tilt - bend, 0, 0);
        }

        /// <summary>¿Está el peatón dentro de la calzada (o a punto de bajar) en este paso?</summary>
        public bool OnCrosswalk => Crossing && Vector3.Distance(new Vector3(transform.position.x, 0, transform.position.z), new Vector3(CrosswalkCenter.x, 0, CrosswalkCenter.z)) < RoadHalf + 1.2f;
    }
}
