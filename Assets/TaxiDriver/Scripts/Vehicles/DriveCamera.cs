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
        float lookBack;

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
            if (v == null) { mode = CameraMode.Orbit; return; }
            if (mode == CameraMode.Orbit) mode = CameraMode.Chase;
            Snap();
        }

        public void NextMode()
        {
            mode = mode == CameraMode.Chase ? CameraMode.Cockpit : mode == CameraMode.Cockpit ? CameraMode.Hood : CameraMode.Chase;
            Snap();
        }

        public void SetLookBack(bool on) => lookBack = on ? 1f : 0f;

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
                    var eye = bike ? new Vector3(0, 1.55f, 0.05f) : new Vector3(-0.36f, 1.14f, -0.15f);
                    var p = t.TransformPoint(eye);
                    var look = lookBack > 0.5f ? -t.forward : t.forward;
                    var rot = Quaternion.LookRotation(look, Vector3.up) * Quaternion.Euler(4f, 0, bike && vehicle != null ? -vehicle.Lean * 0.5f : 0);
                    return (p, rot);
                }
                case CameraMode.Hood:
                {
                    var p = t.TransformPoint(bike ? new Vector3(0, 1.25f, 0.6f) : new Vector3(0, 1.3f, 0.6f));
                    return (p, Quaternion.LookRotation(t.forward, Vector3.up) * Quaternion.Euler(5f, 0, 0));
                }
                default:
                {
                    float dist = bike ? 4.6f : 6.2f, h = bike ? 1.9f : 2.3f;
                    float speed = vehicle != null ? vehicle.SpeedKmh : 0f;
                    dist += Mathf.Clamp(speed / 60f, 0, 1.5f);
                    var dir = lookBack > 0.5f ? -fwd : fwd;
                    var p = t.position - dir * dist + Vector3.up * h;
                    var look = t.position + dir * 3f + Vector3.up * 0.9f;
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
            var (dp, dr) = Desired();
            if (mode == CameraMode.Chase)
            {
                transform.position = Vector3.SmoothDamp(transform.position, dp, ref vel, 0.12f);
                // evitar atravesar edificios
                var from = target.position + Vector3.up * 1.5f;
                var dir = transform.position - from;
                if (Physics.SphereCast(from, 0.3f, dir.normalized, out var hit, dir.magnitude, ~0, QueryTriggerInteraction.Ignore) && hit.rigidbody == null)
                    transform.position = from + dir.normalized * Mathf.Max(1.5f, hit.distance - 0.2f);
                transform.rotation = Quaternion.Slerp(transform.rotation, dr, Time.deltaTime * 10f);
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
