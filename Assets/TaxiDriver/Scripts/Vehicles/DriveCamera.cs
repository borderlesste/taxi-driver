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
        float orbitAngle;
        bool lookBack;
        float gazeYaw;
        Vector3 driverEye;
        RenderTexture preview;

        // Fotograma del propio mundo. La cámara auxiliar y el coche estacionado están activos
        // solo al generar la miniatura. No se mantiene un segundo render durante la conducción.
        public RenderTexture PreviewCity()
        {
            if (preview == null)
                preview = new RenderTexture(896, 352, 24) { name = "Vista de la avenida" };
            if (!preview.IsCreated()) StartCoroutine(RenderAvenue());
            return preview;
        }

        System.Collections.IEnumerator RenderAvenue()
        {
            preview.Create();
            var go = new GameObject("Vista previa");
            var shot = go.AddComponent<Camera>();
            shot.targetTexture = preview;
            shot.fieldOfView = 31f;
            shot.farClipPlane = 650f;
            PostFX.SetupCamera(shot, (GraphicsQuality)App.Settings.graphics);
            var position = CityLayout.LanePoint(new Vector2Int(2, 2), new Vector2Int(3, 2), 35f);
            var display = new GameObject("Vehículo de portada");
            display.transform.position = position;
            var lights = display.AddComponent<VehicleLights>();
            if (VehicleFactory.BuildGltfVisual(display.transform, lights, VehicleFactory.TaxiYellow, out _) == null)
                VehicleFactory.BuildProceduralCarVisual(display.transform, VehicleFactory.TaxiYellow, lights, out _);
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

        public static DriveCamera Create(GraphicsQuality q)
        {
            var go = new GameObject("Cámara");
            go.tag = "MainCamera";
            var c = go.AddComponent<Camera>();
            c.nearClipPlane = 0.08f;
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
                driverEye = column + new Vector3(0, 0.445f, -0.78f);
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
                    var rot = Quaternion.LookRotation(look, Vector3.up) * Quaternion.Euler(4f, lookBack ? 0f : gazeYaw, bike ? -vehicle.Lean * 0.5f : 0);
                    return (p, rot);
                }
                case CameraMode.Hood:
                {
                    float sign = lookBack ? -1f : 1f;
                    var p = t.TransformPoint(bike ? new Vector3(0, 1.25f, sign * 0.75f) : new Vector3(0, 1.13f, sign * 1.56f));
                    return (p, Quaternion.LookRotation(t.forward * sign, Vector3.up) * Quaternion.Euler(5f, 0, 0));
                }
                default:
                {
                    float dist = bike ? 4.6f : 6.2f, h = bike ? 1.9f : 2.3f;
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
            if (mode == CameraMode.Orbit || target == null)
            {
                orbitAngle += Time.deltaTime * 4f;
                var c = new Vector3(CityLayout.Pitch * 2.6f, 0, CityLayout.Pitch * 2.4f);
                var p = c + Quaternion.Euler(0, orbitAngle, 0) * new Vector3(0, 70f, -210f);
                transform.SetPositionAndRotation(p, Quaternion.LookRotation(c + Vector3.up * 8f - p));
                cam.fieldOfView = 50f;
                return;
            }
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
