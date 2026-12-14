using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>
    /// Construye el Marea GT o el Car Concept (Khronos, CC BY 4.0) según el estilo elegido.
    /// La moto y el auto de reserva se generan por código.
    /// </summary>
    public static class VehicleFactory
    {
        public static readonly Color TaxiYellow = new Color(0.98f, 0.74f, 0.08f);
        static readonly string[] WheelNames = { "WheelFrontL", "WheelFrontR", "WheelRearL", "WheelRearR" };
        static GameObject carPrefab;
        static bool triedPrefab;

        public static GameObject CarPrefab
        {
            get
            {
                if (!triedPrefab) { carPrefab = Resources.Load<GameObject>("Models/CarConcept"); triedPrefab = true; }
                return carPrefab;
            }
        }

        public static VehicleController CreatePlayer(VehicleKind kind, Vector3 pos, Quaternion rot)
        {
            var root = new GameObject(kind == VehicleKind.Motorcycle ? "Moto jugador" : "Auto jugador");
            // Medir en los ejes del coche. Los límites mundiales de un coche en diagonal
            // mezclan ancho y largo, y antes incluso podían reducir el colisionador a cero.
            root.transform.position = pos;
            root.layer = 0;
            var rb = root.AddComponent<Rigidbody>();
            var vc = root.AddComponent<VehicleController>();
            vc.body = rb;
            var lights = root.AddComponent<VehicleLights>();
            lights.vehicle = vc;
            VehicleSpec spec;
            if (kind == VehicleKind.Motorcycle)
            {
                spec = VehicleSpec.For(kind);
                BuildMoto(root.transform, vc, lights, spec);
            }
            else
            {
                // Solo usar la ficha deportiva si se pudo cargar su modelo completo.
                Transform[] hubs = null;
                Transform steering = null;
                bool marea = App.Settings?.useConcept != true &&
                    MareaGT.Build(root.transform, lights, out hubs, out steering) != null;
                spec = VehicleSpec.For(kind, marea);
                if (marea)
                {
                    vc.steeringVisual = steering;
                    BuildMareaPhysics(root.transform, vc, spec, hubs);
                }
                else if (!BuildGltfCar(root.transform, vc, lights, spec, TaxiYellow))
                    BuildProceduralCarPhysics(root.transform, vc, lights, spec, TaxiYellow);
            }

            vc.Init(kind, spec);
            // Al activar la interpolación, PhysX puede restaurar la orientación de montaje
            // (+Z) en el primer paso. Sincronizar el cuerpo físico y la vista antes de salir.
            vc.Teleport(pos, rot);
            root.AddComponent<EngineAudio>().vehicle = vc;
            return vc;
        }

        static void BuildMareaPhysics(Transform root, VehicleController vc, VehicleSpec spec, Transform[] hubs)
        {
            // Dos volúmenes para respetar la silueta baja. Ni los espejos ni la sombra de contacto
            // forman parte del colisionador. Solo la suspensión física inclina esta carrocería.
            var chassis = root.gameObject.AddComponent<BoxCollider>();
            chassis.center = new Vector3(0f, 0.44f, 0.01f);
            chassis.size = new Vector3(1.90f, 0.58f, 4.40f);
            Compat.SetLowFriction(chassis);
            var cabin = root.gameObject.AddComponent<BoxCollider>();
            cabin.center = new Vector3(0f, 0.94f, -0.32f);
            cabin.size = new Vector3(1.48f, 0.42f, 1.73f);
            cabin.sharedMaterial = chassis.sharedMaterial;

            var centers = new Vector3[hubs.Length];
            for (int i = 0; i < hubs.Length; i++) centers[i] = hubs[i].position;
            SetupWheels(root, vc, spec, centers, spec.wheelRadius, hubs);
        }

        // ---------------- Auto glTF ----------------

        // Mismo modelo, orientación, materiales URP y luces para la IA y el jugador.
        internal static GameObject BuildGltfVisual(Transform root, VehicleLights lights, Color paint, out Transform[] wheelNodes)
        {
            wheelNodes = null;
            var prefab = CarPrefab;
            if (prefab == null) return null;
            var holder = new GameObject("Modelo").transform;
            holder.SetParent(root, false);
            var model = Object.Instantiate(prefab, holder);
            model.name = "CarConcept";
            foreach (var c in model.GetComponentsInChildren<Collider>()) Object.Destroy(c);

            wheelNodes = new Transform[4];
            for (int i = 0; i < 4; i++) wheelNodes[i] = FindDeep(model.transform, WheelNames[i]);
            if (System.Array.Exists(wheelNodes, w => w == null))
            {
                Debug.LogWarning("El modelo del auto no tiene las ruedas esperadas; se usa carrocería generada.");
                Object.Destroy(holder.gameObject);
                return null;
            }

            var emblem = FindDeep(model.transform, "InteriorSteeringEmblem");
            if (emblem != null) emblem.gameObject.SetActive(false);

            // Car Concept lleva las ruedas giradas para la presentación del modelo.
            // Sus ejes locales son X y el centro de cada neumático es el origen del nodo.
            // Quitar esa pose antes de medir evita inflar el radio según el giro original.
            foreach (var wheel in wheelNodes) wheel.localRotation = Quaternion.identity;

            // Alinear el morro con +Z
            var fl = BoundsOf(wheelNodes[0]).center; var fr = BoundsOf(wheelNodes[1]).center;
            var rl = BoundsOf(wheelNodes[2]).center; var rr = BoundsOf(wheelNodes[3]).center;
            var fwd = ((fl + fr) - (rl + rr)); fwd.y = 0;
            if (fwd.sqrMagnitude > 0.001f)
            {
                float yaw = Vector3.SignedAngle(root.rotation * Vector3.forward, fwd.normalized, Vector3.up);
                holder.rotation = Quaternion.AngleAxis(-yaw, Vector3.up) * holder.rotation;
            }
            // Escalar a un largo realista (~4.3 m) y apoyar en el suelo
            var b = BoundsOf(model.transform);
            float length = Vector3.Dot(b.size, Abs(root.forward));
            if (length > 0.1f && (length < 3.5f || length > 5.5f)) holder.localScale *= 4.3f / length;
            b = BoundsOf(model.transform);
            holder.position += new Vector3(root.position.x - b.center.x, root.position.y - b.min.y, root.position.z - b.center.z);

            var plate = FindDeep(model.transform, "License Plate");
            if (plate != null)
            {
                var mount = BoundsOf(plate);
                plate.gameObject.SetActive(false);
                if (lights.traffic == null && mount.size.x > 0.1f)
                {
                    var tag = MeshBuilder.Primitive(PrimitiveType.Quad, "Matrícula", holder, Vector3.zero,
                        new Vector3(0.43f, 0.134f, 1f) / holder.localScale.x,
                        MaterialFactory.Lit(Color.white, 0.35f, 0f, ProceduralTextures.PracticePlate()));
                    tag.transform.SetPositionAndRotation(new Vector3(mount.center.x, mount.center.y, mount.min.z - 0.004f), root.rotation);
                    tag.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            // Pintura, cristales y luces.
            // Todos los materiales del glTF se sustituyen por materiales URP propios: los shaders de glTFast
            // (clearcoat, transmisión, iridiscencia) no siempre entran en el APK y en Android la carrocería
            // se dibujaba invisible (solo se veía la sombra y los pilotos).
            Material brakeMat = null, headMat = null;
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int k = 0; k < mats.Length; k++)
                {
                    string n = mats[k] != null ? mats[k].name : "";
                    if (n.StartsWith("Brakelight") || n.StartsWith("Taillight") || n.StartsWith("Tail Light"))
                    {
                        if (brakeMat == null) { brakeMat = MaterialFactory.Emissive(new Color(0.35f, 0.02f, 0.02f), new Color(0.6f, 0.02f, 0.02f)); lights.brake.Add(brakeMat); }
                        mats[k] = brakeMat;
                    }
                    else if (n.StartsWith("Headlight"))
                    {
                        if (headMat == null) { headMat = MaterialFactory.Emissive(new Color(0.8f, 0.8f, 0.78f), new Color(0.4f, 0.4f, 0.38f)); lights.head.Add(headMat); }
                        mats[k] = headMat;
                    }
                    else mats[k] = CarMaterial(n, mats[k], paint);
                }
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            }
            AddCarIndicators(model.transform, lights);
            return model;
        }

        static bool BuildGltfCar(Transform root, VehicleController vc, VehicleLights lights, VehicleSpec spec, Color paint)
        {
            var model = BuildGltfVisual(root, lights, paint, out var wheelNodes);
            if (model == null) return false;
            vc.bodyVisual = model.transform.parent;
            // El eje de la columna apunta hacia el conductor. El pivote intermedio conserva
            // la inclinación de fábrica y recibe solo el giro que calcula el controlador.
            var column = FindDeep(model.transform, "InteriorSteeringCylinder");
            if (column != null)
            {
                var mount = new GameObject("Eje del volante").transform;
                mount.SetParent(column.parent, false);
                mount.SetPositionAndRotation(column.position, Quaternion.LookRotation(-column.up, root.up));
                vc.steeringVisual = new GameObject("Giro del volante").transform;
                vc.steeringVisual.SetParent(mount, false);
                column.SetParent(vc.steeringVisual, true);
            }

            // Ruedas: pivote en el centro de cada rueda
            var wheelCenters = new Vector3[4];
            float radius = 0f;
            for (int i = 0; i < 4; i++)
            {
                wheelCenters[i] = wheelNodes[i].position;
                radius += BoundsOf(wheelNodes[i]).extents.y;
            }
            radius /= 4f;
            if (radius < 0.2f || radius > 0.6f) radius = spec.wheelRadius;

            AddBodyCollider(root, BoundsOf(model.transform), radius);

            SetupWheels(root, vc, spec, wheelCenters, radius, wheelNodes);
            return true;
        }

        /// <summary>Material URP equivalente a uno del modelo glTF, elegido por su nombre.</summary>
        static Material CarMaterial(string n, Material src, Color paint)
        {
            if (n.StartsWith("Paint 1")) return MaterialFactory.Lit(paint, 0.82f, 0.35f);
            if (n.StartsWith("Paint 2") || n.StartsWith("Panel")) return MaterialFactory.Lit(new Color(0.08f, 0.08f, 0.09f), 0.6f, 0.3f);
            if (n.StartsWith("Glass")) return MaterialFactory.Glass(new Color(0.15f, 0.23f, 0.28f), 0.24f);
            if (n.StartsWith("Mirror")) return MaterialFactory.Lit(new Color(0.7f, 0.72f, 0.75f), 0.95f, 0.9f);
            if (n.StartsWith("Signallight")) return MaterialFactory.Lit(new Color(0.55f, 0.33f, 0.05f), 0.8f);
            if (n.StartsWith("Tire")) return MaterialFactory.Lit(new Color(0.05f, 0.05f, 0.05f), 0.15f);
            if (n.StartsWith("Rim") || n.StartsWith("Disc") || n.StartsWith("Hardware")) return MaterialFactory.Lit(new Color(0.62f, 0.64f, 0.67f), 0.75f, 0.9f);
            if (n.StartsWith("Brake")) return MaterialFactory.Lit(new Color(0.65f, 0.05f, 0.04f), 0.5f);
            if (n.StartsWith("Interior 3")) return MaterialFactory.Lit(new Color(0.45f, 0.06f, 0.05f), 0.35f);
            // Resto (interior, mecánica, salpicadero): color base del glTF, aclarado para que no quede negro puro
            Color c = new Color(0.12f, 0.12f, 0.13f);
            if (src != null)
            {
                if (src.HasProperty("baseColorFactor")) c = src.GetColor("baseColorFactor");
                else if (src.HasProperty("_BaseColor")) c = src.GetColor("_BaseColor");
                c = c.gamma;   // glTF guarda el color en espacio lineal
                c = Color.Lerp(c, new Color(0.12f, 0.12f, 0.13f), c.maxColorComponent < 0.08f ? 0.6f : 0f);
                c.a = 1f;
            }
            return MaterialFactory.Lit(c, 0.35f);
        }

        static void AddBodyCollider(Transform root, Bounds worldBounds, float wheelRadius)
        {
            var col = root.gameObject.AddComponent<BoxCollider>();
            var lc = root.InverseTransformPoint(worldBounds.center);
            var size = root.InverseTransformVector(worldBounds.size);
            size = Abs(size);
            float bottomLift = wheelRadius * 0.9f;
            col.center = new Vector3(lc.x, lc.y + bottomLift * 0.5f, lc.z);
            col.size = new Vector3(size.x * 0.96f, size.y - bottomLift, size.z * 0.98f);
            Compat.SetLowFriction(col);
        }

        static void AddCarIndicators(Transform model, VehicleLights lights)
        {
            // Fijar las luces a las ópticas, no a los extremos de la caja que incluye los espejos.
            var housing = model.parent;
            void Pair(string node, bool reverse, int facing)
            {
                var lens = FindDeep(model, node);
                if (lens == null) return;
                var b = BoundsOf(lens);
                for (int side = -1; side <= 1; side += 2)
                {
                    var m = MaterialFactory.Emissive(reverse ? new Color(0.52f, 0.53f, 0.53f) : new Color(0.58f, 0.24f, 0.02f), Color.black);
                    (reverse ? lights.reverse : side < 0 ? lights.left : lights.right).Add(m);
                    var p = b.center + Vector3.right * (b.extents.x * side * (reverse ? 0.56f : 0.90f));
                    p.z += (b.extents.z * 0.46f + 0.012f) * facing;
                    var lamp = MeshBuilder.Primitive(PrimitiveType.Cube, "Luz", housing, housing.InverseTransformPoint(p),
                        new Vector3(0.105f, reverse ? 0.018f : 0.026f, 0.025f), m);
                    lamp.transform.rotation = Quaternion.Euler(0, side * facing * 25f, 0);
                    lamp.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            Pair("BodyHeadlights", false, 1);
            Pair("BodyTurnsignalsRear", false, -1);
            Pair("BodyTaillights", true, -1);
        }

        static void SetupWheels(Transform root, VehicleController vc, VehicleSpec spec, Vector3[] worldCenters, float radius, Transform[] visualNodes)
        {
            int n = worldCenters.Length;
            float target = spec.isMarea ? 0.35f : 0.45f;
            float frontShare = 0.5f;
            if (spec.isMarea)
            {
                float frontZ = root.InverseTransformPoint(worldCenters[0]).z;
                float rearZ = root.InverseTransformPoint(worldCenters[2]).z;
                frontShare = Mathf.InverseLerp(rearZ, frontZ, spec.centerOfMass.z);
            }
            vc.wheels = new WheelCollider[n];
            vc.wheelVisuals = new Transform[n];
            vc.wheelVisualOffset = new Quaternion[n];
            vc.steerWheel = new bool[n]; vc.driveWheel = new bool[n]; vc.rearWheel = new bool[n];
            for (int i = 0; i < n; i++)
            {
                var local = root.InverseTransformPoint(worldCenters[i]);
                bool front = local.z > 0;
                var wcGo = new GameObject("Rueda " + i);
                wcGo.transform.SetParent(root, false);
                float mount = spec.suspensionDistance * 0.5f;
                if (spec.isMarea)
                {
                    // Altura de montaje según la carga de cada eje y la compresión del muelle (F/k).
                    float load = spec.mass * Physics.gravity.magnitude * (front ? frontShare : 1f - frontShare) * 0.5f;
                    mount = spec.suspensionDistance * (1f - target) - load / spec.spring;
                }
                wcGo.transform.localPosition = local + Vector3.up * mount;
                var wc = wcGo.AddComponent<WheelCollider>();
                wc.radius = radius;
                wc.mass = spec.wheelMass;
                wc.suspensionDistance = spec.suspensionDistance;
                wc.wheelDampingRate = 0.4f;
                wc.forceAppPointDistance = 0.1f;
                var sp = wc.suspensionSpring; sp.spring = spec.spring; sp.damper = spec.damper; sp.targetPosition = target; wc.suspensionSpring = sp;
                // Curvas de agarre de un neumático de calle (~1 g). Antes el lateral daba ~1.9 g: el coche
                // giraba de forma brusca y, al superar el límite, perdía el agarre de golpe.
                var ff = wc.forwardFriction; ff.extremumSlip = 0.4f; ff.extremumValue = 1.0f; ff.asymptoteSlip = 0.8f; ff.asymptoteValue = 0.75f; ff.stiffness = spec.isBike ? 1.6f : 1.25f; wc.forwardFriction = ff;
                var sf = wc.sidewaysFriction; sf.extremumSlip = 0.25f; sf.extremumValue = 1.0f; sf.asymptoteSlip = 0.6f; sf.asymptoteValue = 0.8f; sf.stiffness = spec.isBike ? 2.6f : spec.isMarea ? 1.22f : 1.1f; wc.sidewaysFriction = sf;
                vc.wheels[i] = wc;
                vc.steerWheel[i] = front;
                vc.driveWheel[i] = spec.isBike || spec.isMarea ? !front : front;
                vc.rearWheel[i] = !front;

                if (visualNodes != null && visualNodes[i] != null)
                {
                    vc.wheelVisualOffset[i] = Quaternion.identity;
                    if (spec.isMarea)
                    {
                        // SportWheels ya entrega el pivote centrado que recibe GetWorldPose.
                        vc.wheelVisuals[i] = visualNodes[i];
                        continue;
                    }
                    var pivot = new GameObject("Pivote rueda " + i).transform;
                    pivot.SetParent(root, false);
                    pivot.position = worldCenters[i];
                    pivot.rotation = root.rotation;
                    visualNodes[i].SetParent(pivot, true);
                    vc.wheelVisuals[i] = pivot;
                }
            }
        }

        // ---------------- Auto generado (respaldo y tráfico) ----------------

        static void BuildProceduralCarPhysics(Transform root, VehicleController vc, VehicleLights lights, VehicleSpec spec, Color paint)
        {
            var visual = BuildProceduralCarVisual(root, paint, lights, out var wheelTs);
            var b = BoundsOf(visual);
            AddBodyCollider(root, b, spec.wheelRadius);
            vc.bodyVisual = visual;
            var centers = new Vector3[4];
            for (int i = 0; i < 4; i++) centers[i] = wheelTs[i].position;
            SetupWheels(root, vc, spec, centers, spec.wheelRadius, wheelTs);
        }

        /// <summary>Carrocería de sedán generada (para tráfico y como respaldo). Devuelve las 4 ruedas (FL, FR, RL, RR).</summary>
        public static Transform BuildProceduralCarVisual(Transform parent, Color paint, VehicleLights lights, out Transform[] wheels, float length = 4.4f)
        {
            var vis = new GameObject("Carrocería").transform;
            vis.SetParent(parent, false);
            float s = length / 4.4f;
            var paintMat = MaterialFactory.Lit(paint, 0.82f, 0.35f);
            var glassMat = lights != null && lights.vehicle != null
                ? MaterialFactory.Glass(new Color(0.15f, 0.23f, 0.28f), 0.24f)
                : MaterialFactory.Lit(new Color(0.09f, 0.14f, 0.18f), 0.86f, 0.16f);
            var dark = MaterialFactory.Lit(new Color(0.06f, 0.06f, 0.07f), 0.3f);
            var trim = MaterialFactory.Lit(new Color(0.12f, 0.12f, 0.13f), 0.5f, 0.2f);

            var bodyMb = new MeshBuilder();
            bodyMb.ExtrudeProfile(Scale(new[] { new Vector2(-2.2f, 0.32f), new Vector2(2.2f, 0.32f), new Vector2(2.26f, 0.72f), new Vector2(2.05f, 0.86f), new Vector2(1.3f, 0.98f), new Vector2(-1.85f, 0.98f), new Vector2(-2.2f, 0.9f) }, s), 1.78f * s, 1f);
            MeshBuilder.MakeObject("Chasis", bodyMb.Build("chasis"), paintMat, vis);
            var cab = new MeshBuilder();
            cab.ExtrudeProfile(Scale(new[] { new Vector2(-1.75f, 0.97f), new Vector2(1.28f, 0.97f), new Vector2(0.55f, 1.44f), new Vector2(-0.95f, 1.44f) }, s), 1.56f * s, 1f);
            MeshBuilder.MakeObject("Cabina", cab.Build("cabina"), glassMat, vis);
            var roof = new MeshBuilder();
            roof.Box(new Vector3(0, 1.44f * s, -0.2f * s), new Vector3(1.5f * s, 0.05f * s, 1.42f * s), Vector2.one);
            MeshBuilder.MakeObject("Techo", roof.Build("techo"), paintMat, vis);
            // pilares y paragolpes
            MeshBuilder.Primitive(PrimitiveType.Cube, "Paragolpes del.", vis, new Vector3(0, 0.42f * s, 2.22f * s), new Vector3(1.8f * s, 0.18f * s, 0.12f * s), trim);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Paragolpes tras.", vis, new Vector3(0, 0.42f * s, -2.2f * s), new Vector3(1.8f * s, 0.18f * s, 0.12f * s), trim);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Bajos", vis, new Vector3(0, 0.3f * s, 0), new Vector3(1.6f * s, 0.12f * s, 4.1f * s), dark);

            // faros y pilotos
            var headM = MaterialFactory.Emissive(new Color(0.8f, 0.8f, 0.78f), new Color(0.4f, 0.4f, 0.38f));
            var tailM = MaterialFactory.Emissive(new Color(0.4f, 0.03f, 0.03f), new Color(0.6f, 0.02f, 0.02f));
            var indL = MaterialFactory.Emissive(new Color(0.5f, 0.3f, 0.05f), Color.black);
            var indR = MaterialFactory.Emissive(new Color(0.5f, 0.3f, 0.05f), Color.black);
            foreach (int side in new[] { -1, 1 })
            {
                MeshBuilder.Primitive(PrimitiveType.Cube, "Faro", vis, new Vector3(side * 0.62f * s, 0.74f * s, 2.24f * s), new Vector3(0.42f * s, 0.1f * s, 0.06f * s), headM);
                MeshBuilder.Primitive(PrimitiveType.Cube, "Piloto", vis, new Vector3(side * 0.66f * s, 0.8f * s, -2.21f * s), new Vector3(0.4f * s, 0.1f * s, 0.06f * s), tailM);
                MeshBuilder.Primitive(PrimitiveType.Cube, "Intermitente", vis, new Vector3(side * 0.86f * s, 0.62f * s, 2.22f * s), new Vector3(0.1f * s, 0.06f * s, 0.06f * s), side < 0 ? indL : indR);
                MeshBuilder.Primitive(PrimitiveType.Cube, "Intermitente", vis, new Vector3(side * 0.88f * s, 0.66f * s, -2.2f * s), new Vector3(0.1f * s, 0.06f * s, 0.06f * s), side < 0 ? indL : indR);
                MeshBuilder.Primitive(PrimitiveType.Cube, "Retrovisor", vis, new Vector3(side * 0.98f * s, 1.02f * s, 1.05f * s), new Vector3(0.18f * s, 0.1f * s, 0.08f * s), paintMat);
            }
            if (lights != null)
            {
                lights.head.Add(headM); lights.brake.Add(tailM); lights.left.Add(indL); lights.right.Add(indR);
            }

            // ruedas
            wheels = new Transform[4];
            var tire = MaterialFactory.Lit(new Color(0.05f, 0.05f, 0.05f), 0.15f);
            var rim = MaterialFactory.Lit(new Color(0.7f, 0.72f, 0.75f), 0.75f, 0.9f);
            float r = 0.33f * s;
            var pos = new[] { new Vector3(-0.78f, r, 1.38f), new Vector3(0.78f, r, 1.38f), new Vector3(-0.78f, r, -1.35f), new Vector3(0.78f, r, -1.35f) };
            for (int i = 0; i < 4; i++)
            {
                var w = new GameObject("Rueda visual " + i).transform;
                w.SetParent(vis, false);
                w.localPosition = new Vector3(pos[i].x * s, r, pos[i].z * s);
                var t = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Neumático", w, Vector3.zero, new Vector3(r * 2, 0.11f * s, r * 2), tire);
                t.transform.localRotation = Quaternion.Euler(0, 0, 90);
                var rm = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Llanta", w, new Vector3(Mathf.Sign(pos[i].x) * 0.02f * s, 0, 0), new Vector3(r * 1.3f, 0.112f * s, r * 1.3f), rim);
                rm.transform.localRotation = Quaternion.Euler(0, 0, 90);
                wheels[i] = w;
            }
            return vis;
        }

        static Vector2[] Scale(Vector2[] p, float s)
        {
            for (int i = 0; i < p.Length; i++) p[i] *= s;
            return p;
        }

        // ---------------- Moto 125 cc ----------------

        static void BuildMoto(Transform root, VehicleController vc, VehicleLights lights, VehicleSpec spec)
        {
            var lean = new GameObject("Inclinación").transform;
            lean.SetParent(root, false);
            vc.leanRoot = lean;

            var paint = MaterialFactory.Lit(TaxiYellow, 0.85f, 0.3f);
            var black = MaterialFactory.Lit(new Color(0.05f, 0.05f, 0.06f), 0.35f, 0.1f);
            var metal = MaterialFactory.Lit(new Color(0.65f, 0.67f, 0.7f), 0.8f, 0.95f);
            var seat = MaterialFactory.Lit(new Color(0.08f, 0.08f, 0.08f), 0.2f);
            var tire = MaterialFactory.Lit(new Color(0.04f, 0.04f, 0.04f), 0.15f);
            var jacket = MaterialFactory.Lit(new Color(0.12f, 0.14f, 0.18f), 0.25f);
            var pants = MaterialFactory.Lit(new Color(0.16f, 0.18f, 0.24f), 0.2f);
            var helmet = MaterialFactory.Lit(new Color(0.92f, 0.92f, 0.94f), 0.9f, 0.1f);
            var visor = MaterialFactory.Lit(new Color(0.05f, 0.06f, 0.08f), 0.95f, 0.4f);
            float r = spec.wheelRadius;

            // chasis
            MeshBuilder.Primitive(PrimitiveType.Cube, "Bastidor", lean, new Vector3(0, 0.55f, 0), new Vector3(0.12f, 0.12f, 1.0f), black).transform.localRotation = Quaternion.Euler(-8, 0, 0);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Motor", lean, new Vector3(0, 0.42f, 0.05f), new Vector3(0.28f, 0.3f, 0.42f), metal);
            MeshBuilder.Primitive(PrimitiveType.Sphere, "Depósito", lean, new Vector3(0, 0.82f, 0.22f), new Vector3(0.34f, 0.24f, 0.55f), paint);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Asiento", lean, new Vector3(0, 0.8f, -0.28f), new Vector3(0.26f, 0.1f, 0.62f), seat);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Colín", lean, new Vector3(0, 0.78f, -0.66f), new Vector3(0.2f, 0.12f, 0.3f), paint).transform.localRotation = Quaternion.Euler(-12, 0, 0);
            var exhaust = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Escape", lean, new Vector3(0.16f, 0.38f, -0.42f), new Vector3(0.09f, 0.32f, 0.09f), metal);
            exhaust.transform.localRotation = Quaternion.Euler(80, 0, 0);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Basculante", lean, new Vector3(0.08f, r, -0.42f), new Vector3(0.05f, 0.06f, 0.6f), black);

            // horquilla y manillar (giran)
            var steer = new GameObject("Dirección").transform;
            steer.SetParent(lean, false);
            steer.localPosition = new Vector3(0, 0.95f, 0.55f);
            steer.localRotation = Quaternion.identity;
            vc.steeringVisual = steer;
            foreach (int side in new[] { -1, 1 })
            {
                var f = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Horquilla", steer, new Vector3(side * 0.09f, -0.32f, 0.12f), new Vector3(0.05f, 0.36f, 0.05f), metal);
                f.transform.localRotation = Quaternion.Euler(-22, 0, 0);
            }
            var bar = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Manillar", steer, new Vector3(0, 0.08f, -0.05f), new Vector3(0.04f, 0.36f, 0.04f), black);
            bar.transform.localRotation = Quaternion.Euler(0, 0, 90);
            var headM = MaterialFactory.Emissive(new Color(0.85f, 0.85f, 0.8f), new Color(0.5f, 0.5f, 0.45f));
            MeshBuilder.Primitive(PrimitiveType.Sphere, "Faro", steer, new Vector3(0, -0.06f, 0.14f), new Vector3(0.18f, 0.16f, 0.1f), headM);
            lights.head.Add(headM);
            var indL = MaterialFactory.Emissive(new Color(0.5f, 0.3f, 0.05f), Color.black);
            var indR = MaterialFactory.Emissive(new Color(0.5f, 0.3f, 0.05f), Color.black);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Int. izq", steer, new Vector3(-0.16f, -0.04f, 0.1f), Vector3.one * 0.05f, indL);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Int. der", steer, new Vector3(0.16f, -0.04f, 0.1f), Vector3.one * 0.05f, indR);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Int. izq t", lean, new Vector3(-0.12f, 0.74f, -0.86f), Vector3.one * 0.05f, indL);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Int. der t", lean, new Vector3(0.12f, 0.74f, -0.86f), Vector3.one * 0.05f, indR);
            lights.left.Add(indL); lights.right.Add(indR);
            var tail = MaterialFactory.Emissive(new Color(0.4f, 0.03f, 0.03f), new Color(0.6f, 0.02f, 0.02f));
            MeshBuilder.Primitive(PrimitiveType.Cube, "Piloto", lean, new Vector3(0, 0.8f, -0.84f), new Vector3(0.12f, 0.05f, 0.04f), tail);
            lights.brake.Add(tail);

            // piloto (conductor)
            var rider = new GameObject("Conductor").transform;
            rider.SetParent(lean, false);
            MeshBuilder.Primitive(PrimitiveType.Capsule, "Torso", rider, new Vector3(0, 1.18f, -0.12f), new Vector3(0.38f, 0.34f, 0.26f), jacket).transform.localRotation = Quaternion.Euler(22, 0, 0);
            MeshBuilder.Primitive(PrimitiveType.Sphere, "Casco", rider, new Vector3(0, 1.58f, 0.02f), new Vector3(0.27f, 0.29f, 0.3f), helmet);
            MeshBuilder.Primitive(PrimitiveType.Cube, "Visera", rider, new Vector3(0, 1.58f, 0.15f), new Vector3(0.2f, 0.1f, 0.06f), visor);
            foreach (int side in new[] { -1, 1 })
            {
                MeshBuilder.Primitive(PrimitiveType.Capsule, "Brazo", rider, new Vector3(side * 0.2f, 1.18f, 0.22f), new Vector3(0.1f, 0.24f, 0.1f), jacket).transform.localRotation = Quaternion.Euler(70, 0, side * -10);
                MeshBuilder.Primitive(PrimitiveType.Capsule, "Muslo", rider, new Vector3(side * 0.17f, 0.86f, -0.02f), new Vector3(0.14f, 0.24f, 0.14f), pants).transform.localRotation = Quaternion.Euler(80, 0, 0);
                MeshBuilder.Primitive(PrimitiveType.Capsule, "Pierna", rider, new Vector3(side * 0.19f, 0.6f, 0.12f), new Vector3(0.12f, 0.22f, 0.12f), pants).transform.localRotation = Quaternion.Euler(-20, 0, 0);
            }

            // ruedas visuales
            var wheelTs = new Transform[2];
            var centers = new Vector3[2];
            var local = new[] { new Vector3(0, r, 0.72f), new Vector3(0, r, -0.68f) };
            for (int i = 0; i < 2; i++)
            {
                var w = new GameObject("Rueda visual " + i).transform;
                w.SetParent(lean, false);
                w.localPosition = local[i];
                var t = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Neumático", w, Vector3.zero, new Vector3(r * 2, 0.06f, r * 2), tire);
                t.transform.localRotation = Quaternion.Euler(0, 0, 90);
                var d = MeshBuilder.Primitive(PrimitiveType.Cylinder, "Llanta", w, Vector3.zero, new Vector3(r * 1.45f, 0.065f, r * 1.45f), metal);
                d.transform.localRotation = Quaternion.Euler(0, 0, 90);
                wheelTs[i] = w;
                centers[i] = root.TransformPoint(local[i]);
            }

            // colisionador del conjunto
            var col = root.gameObject.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = 0.28f; col.height = 1.9f; col.center = new Vector3(0, 0.75f, 0);
            var head = root.gameObject.AddComponent<SphereCollider>();
            head.radius = 0.25f; head.center = new Vector3(0, 1.45f, 0);

            SetupWheels(root, vc, spec, centers, r, null);
            // las ruedas visuales cuelgan de 'lean' para inclinarse con la moto; se animan aquí
            var anim = root.gameObject.AddComponent<BikeWheelAnimator>();
            anim.vehicle = vc; anim.visuals = wheelTs; anim.radius = r;
        }

        // ---------------- utilidades ----------------

        public static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++)
            {
                var r = FindDeep(t.GetChild(i), name);
                if (r != null) return r;
            }
            return null;
        }

        public static Bounds BoundsOf(Transform t)
        {
            var rs = t.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(t.position, Vector3.zero);
            var b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return b;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }

    /// <summary>Gira las ruedas visuales de la moto (que se inclinan con el conjunto).</summary>
    public class BikeWheelAnimator : MonoBehaviour
    {
        public VehicleController vehicle;
        public Transform[] visuals;
        public float radius = 0.3f;
        float spin;

        void Update()
        {
            if (vehicle == null) return;
            spin += vehicle.ForwardSpeed / radius * Mathf.Rad2Deg * Time.deltaTime;
            for (int i = 0; i < visuals.Length; i++)
            {
                if (visuals[i] == null) continue;
                float steer = i == 0 ? vehicle.SteerAngle : 0f;
                visuals[i].localRotation = Quaternion.Euler(0, steer, 0) * Quaternion.Euler(spin, 0, 0);
            }
        }
    }
}
