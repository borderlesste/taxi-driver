using UnityEngine;

namespace TaxiDriver
{
    public enum CameraMode { Chase, Cockpit, Hood, Orbit }

    /// <summary>Cámara de conducción: perseguidora, cabina (vista del conductor) y capó. En menús orbita la ciudad.</summary>
    public class DriveCamera : MonoBehaviour
    {
        public Camera cam;
        public Transform target;
        public VehicleController vehicle;
        public CameraMode mode = CameraMode.Orbit;
        Vector3 vel;
        bool covered;
        bool lookBack;
        public bool LookingBack => lookBack;
        float gazeYaw;
        Vector3 driverEye;
        RenderTexture preview;
        bool previewConcept;

        // Fotograma del propio mundo. La cámara auxiliar y el coche estacionado están activos
        // solo al generar la miniatura. No se mantiene un segundo render durante la conducción.
        public RenderTexture PreviewCity()
        {
            if (preview == null)
                preview = new RenderTexture(896, 352, 24) { name = "Vista de la avenida" };
            if (!preview.IsCreated() || previewConcept != App.Settings.useConcept)
                StartCoroutine(RenderAvenue());
            return preview;
        }

        static void DisplayCar(Transform root, bool concept)
        {
            var lights = root.gameObject.AddComponent<VehicleLights>();
            if (!concept && MareaGT.Build(root, lights, out _, out _) != null) return;
            if (VehicleFactory.BuildGltfVisual(root, lights, VehicleFactory.TaxiYellow, out _) == null)
                VehicleFactory.BuildProceduralCarVisual(root, VehicleFactory.TaxiYellow, lights, out _);
        }

        System.Collections.IEnumerator RenderAvenue()
        {
            if (!preview.IsCreated()) preview.Create();
            previewConcept = App.Settings.useConcept;
            var go = new GameObject("Vista previa");
            var shot = go.AddComponent<Camera>();
            shot.targetTexture = preview;
            shot.fieldOfView = 31f;
            shot.farClipPlane = 650f;
            PostFX.SetupCamera(shot, (GraphicsQuality)App.Settings.graphics);
            var position = CityLayout.LanePoint(new Vector2Int(2, 2), new Vector2Int(3, 2), 35f);
            var display = new GameObject("Vehículo de portada");
            display.transform.position = position;
            DisplayCar(display.transform, previewConcept);
            display.transform.rotation = Quaternion.LookRotation(Vector3.right);
            shot.transform.position = position + new Vector3(-5.9f, 1.65f, -3.65f);
            shot.transform.LookAt(position + new Vector3(1.7f, -0.16f, 0.1f));
            yield return new WaitForEndOfFrame();
            shot.targetTexture = null;
            Destroy(go);
            Destroy(display);
        }

        void OnDestroy()
        {
            if (preview != null) { preview.Release(); Destroy(preview); }
        }

        GameObject studio, displayCar;
        float azimuth, elevation, hold;
        static Texture2D cyclorama;

        public void OpenStudio(bool concept)
        {
            if (studio == null)
            {
                studio = new GameObject("Garaje");
                studio.transform.position = new Vector3(0, 0, -1400);
                cam.farClipPlane = 34f;
                CarReflections.Apply(true);
                // Plataforma circular y fondo continuo en el mismo espacio que el coche.
                MeshBuilder.Primitive(PrimitiveType.Cylinder, "Plataforma", studio.transform,
                    new Vector3(0, -.09f, 0), new Vector3(12f, .09f, 12f),
                    MaterialFactory.Lit(new Color(.255f, .269f, .301f), .46f, .085f));
                if (cyclorama == null)
                {
                    const int w = 256, h = 128;
                    cyclorama = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
                    var px = new Color[w * h];
                    for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float u = x / (float)w - .5f, v = y / (float)h - .52f;
                        float light = Mathf.Exp(-10 * u*u - 4 * v*v);
                        px[y*w+x] = Color.Lerp(new Color(.083f, .105f, .16f), new Color(.56f, .64f, .73f), light);
                    }
                    cyclorama.SetPixels(px);
                    cyclorama.Apply(false, true);
                }
                var back = MeshBuilder.Primitive(PrimitiveType.Quad, "Fondo", studio.transform,
                    Vector3.zero, Vector3.one, MaterialFactory.Unlit(Color.white, cyclorama));
                back.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                backdrop = back.transform;
                elevation = 7f;
                azimuth = 128f;
                hold = 1.7f;
            }
            if (displayCar != null) Destroy(displayCar);
            displayCar = new GameObject("Exposición");
            displayCar.transform.SetParent(studio.transform, false);
            DisplayCar(displayCar.transform, concept);
        }

        Transform backdrop;

        public void RotateStudio(Vector2 delta)
        {
            azimuth -= delta.x * .38f;
            elevation = Mathf.Clamp(elevation + delta.y * .19f, 1.5f, 38f);
            hold = 5f;
        }

        public void CloseStudio()
        {
            if (studio == null) return;
            Destroy(studio);
            studio = null;
            displayCar = null;
            cam.farClipPlane = 1400f;
            CarReflections.Apply(false);
        }

        void StudioShot()
        {
            if (hold > 0) hold -= Time.unscaledDeltaTime;
            else azimuth += Time.unscaledDeltaTime * 8f;
            float aspect = Mathf.Max(.5f, cam.aspect);
            cam.fieldOfView = 26f;
            float distance = 7.7f * Mathf.Max(1f, 1.85f / aspect);
            var point = studio.transform.position + Vector3.up * .613f;
            var position = point + Quaternion.Euler(-elevation, azimuth, 0) * Vector3.forward * distance;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(point - position));
            backdrop.SetPositionAndRotation(position + transform.forward * 29f, transform.rotation);
            backdrop.localScale = new Vector3(14f * aspect, 14f, 1f);
        }

        public static DriveCamera Create(GraphicsQuality q)
        {
            var go = new GameObject("Cámara");
            go.tag = "MainCamera";
            var c = go.AddComponent<Camera>();
            c.nearClipPlane = 0.08f;
            c.opaqueSortMode = UnityEngine.Rendering.OpaqueSortMode.FrontToBack;
            c.farClipPlane = 1400f;
            c.fieldOfView = 60f;
            go.AddComponent<AudioListener>();
            var dc = go.AddComponent<DriveCamera>();
            dc.cam = c;
            PostFX.SetupCamera(c, q);
            return dc;
        }

        public void Follow(VehicleController v)
        {
            vehicle = v;
            target = v != null ? v.transform : null;
            lookBack = false;
            gazeYaw = 0;
            if (v == null) { mode = CameraMode.Orbit; return; }
            driverEye = new Vector3(-0.36f, 1.18f, -0.15f);
            if (!v.spec.isBike && v.steeringVisual != null)
            {
                // El Car Concept tiene volante central y un techo bajo. Situar los ojos
                // con respecto a su columna, no al asiento de un sedán genérico.
                var column = target.InverseTransformPoint(v.steeringVisual.position);
                driverEye = v.spec.isMarea ? new Vector3(column.x, 1.025f, -.262f) :
                    column + new Vector3(0, 0.445f, -0.78f);
            }
            if (mode == CameraMode.Orbit) mode = CameraMode.Chase;
            Snap();
        }

        public void NextMode()
        {
            mode = mode == CameraMode.Chase ? CameraMode.Cockpit : mode == CameraMode.Cockpit ? CameraMode.Hood : CameraMode.Chase;
            Snap();
        }

        public void SetLookBack(bool on)
        {
            if (lookBack == on) return;
            lookBack = on;
            // No interpolar a través de la carrocería al mirar hacia atrás.
            Snap();
        }

        void Snap()
        {
            if (target == null) return;
            var (p, r) = Desired();
            transform.SetPositionAndRotation(p, r);
            vel = Vector3.zero;
        }

        (Vector3, Quaternion) Desired()
        {
            var t = target;
            bool bike = vehicle != null && vehicle.spec != null && vehicle.spec.isBike;
            var fwd = t.forward; fwd.y = 0; fwd.Normalize();
            switch (mode)
            {
                case CameraMode.Cockpit:
                {
                    var eye = bike ? new Vector3(0, 1.58f, 0.21f) : driverEye;
                    var p = bike && vehicle.leanRoot != null ? vehicle.leanRoot.TransformPoint(eye) : t.TransformPoint(eye);
                    if (lookBack) p = t.TransformPoint(new Vector3(0, bike ? 1.6f : 1.3f, bike ? -0.24f : -1.45f));
                    var look = lookBack ? -t.forward : t.forward;
                    float pitch = !lookBack && vehicle.spec.isMarea ? 7f : 4f;
                    var rot = Quaternion.LookRotation(look, Vector3.up) * Quaternion.Euler(pitch, lookBack ? 0f : gazeYaw, bike ? -vehicle.Lean * 0.5f : 0);
                    return (p, rot);
                }
                case CameraMode.Hood:
                {
                    float sign = lookBack ? -1f : 1f;
                    bool hood = !lookBack && vehicle.spec.isMarea;
                    var p = t.TransformPoint(bike ? new Vector3(0, 1.25f, sign * 0.75f) :
                        hood ? new Vector3(0, 1.074f, .74f) : new Vector3(0, 1.13f, sign * 1.56f));
                    return (p, Quaternion.LookRotation(t.forward * sign, Vector3.up) * Quaternion.Euler(hood ? 2f : 5f, 0, 0));
                }
                default:
                {
                    bool gt = vehicle != null && vehicle.spec.isMarea;
                    float dist = bike ? 4.6f : gt ? 5.85f : 6.2f, h = bike ? 1.9f : gt ? 1.95f : 2.3f;
                    float speed = vehicle != null ? vehicle.SpeedKmh : 0f;
                    dist += Mathf.Clamp(speed / 60f, 0, 1.5f);
                    var dir = lookBack ? -fwd : fwd;
                    var p = t.position - dir * dist + Vector3.up * h;
                    var look = t.position + Quaternion.AngleAxis(lookBack ? 0f : gazeYaw, Vector3.up) * dir * 3f + Vector3.up * (bike ? 0.9f : 0.64f);
                    return (p, Quaternion.LookRotation(look - p, Vector3.up));
                }
            }
        }

        void LateUpdate()
        {
            // Las pantallas en vertical son opacas y su portada se captura con
            // otra cámara una sola vez. Mantener únicamente el pase de UI aquí.
            bool menu = studio == null && (mode == CameraMode.Orbit || target == null);
            if (menu != covered)
            {
                covered = menu;
                cam.cullingMask = menu ? 0 : ~0;
                cam.clearFlags = menu ? CameraClearFlags.SolidColor : CameraClearFlags.Skybox;
                PostFX.SetupCamera(cam, (GraphicsQuality)App.Settings.graphics, menu);
            }
            if (menu) return;
            if (studio != null) { StudioShot(); return; }
            // Anticipar la curva a partir de la rotación real del chasis. El volante
            // por sí solo no desplaza la mirada con el coche estacionado.
            var rate = vehicle.body.angularVelocity.y * Mathf.Rad2Deg;
            float anticipation = Mathf.Clamp(rate * 0.24f, -9f, 9f) * Mathf.InverseLerp(0f, 3f, vehicle.ForwardSpeed);
            gazeYaw = Mathf.Lerp(gazeYaw, anticipation, 1f - Mathf.Exp(-5f * Time.deltaTime));
            var (dp, dr) = Desired();
            if (mode == CameraMode.Chase)
            {
                // Compensar el avance para que la distancia al coche no crezca con los FPS.
                var lead = vehicle.body.GetVelocity() * 0.10f;
                transform.position = Vector3.SmoothDamp(transform.position, dp + lead, ref vel, 0.10f);
                // evitar atravesar edificios
                var from = target.position + Vector3.up * 1.5f;
                var dir = transform.position - from;
                if (Physics.SphereCast(from, 0.3f, dir.normalized, out var hit, dir.magnitude, ~0, QueryTriggerInteraction.Ignore) && hit.rigidbody == null)
                    transform.position = from + dir.normalized * Mathf.Max(1.5f, hit.distance - 0.2f);
                transform.rotation = Quaternion.Slerp(transform.rotation, dr, 1f - Mathf.Exp(-12f * Time.deltaTime));
                float speed = vehicle != null ? vehicle.SpeedKmh : 0f;
                cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 58f + Mathf.Clamp(speed / 8f, 0, 10f), Time.deltaTime * 3f);
            }
            else
            {
                transform.SetPositionAndRotation(dp, dr);
                cam.fieldOfView = mode == CameraMode.Cockpit ? 68f : 62f;
            }
        }
    }
}
