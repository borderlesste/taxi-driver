using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace TaxiDriver
{
    public static class CityVisibility
    {
        // Un lote por material y sector, manteniendo los materiales animados de
        // cada semáforo, sin fusionar las transparencias de orden sensible.
        public static void BatchStreetFurniture(Transform root, Transform output)
        {
            var groups = new Dictionary<(Material material, ShadowCastingMode shadows, int x, int z), List<MeshFilter>>();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>())
            {
                var mesh = filter.sharedMesh;
                var renderer = filter.GetComponent<MeshRenderer>();
                if (!mesh || !mesh.isReadable || mesh.subMeshCount != 1 || !renderer) continue;
                var m = renderer.sharedMaterial;
                if (!m || m.renderQueue >= 3000) continue;
                var pos = filter.transform.position;
                var key = (m, renderer.shadowCastingMode, Mathf.FloorToInt((pos.x + 22) / 144f), Mathf.FloorToInt((pos.z + 22) / 144f));
                if (!groups.TryGetValue(key, out var group)) groups[key] = group = new List<MeshFilter>();
                group.Add(filter);
            }
            var worldToLocal = output.worldToLocalMatrix;
            foreach (var pair in groups)
            {
                if (pair.Value.Count < 2) continue;
                var parts = new CombineInstance[pair.Value.Count];
                int vertices = 0;
                for (int i = 0; i < parts.Length; i++)
                {
                    var f = pair.Value[i];
                    parts[i].mesh = f.sharedMesh;
                    parts[i].transform = worldToLocal * f.transform.localToWorldMatrix;
                    vertices += f.sharedMesh.vertexCount;
                }
                var mesh = new Mesh { name = "Mobiliario urbano" };
                if (vertices > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.CombineMeshes(parts, true, true);
                if (mesh.vertexCount != vertices) { Object.Destroy(mesh); continue; }
                mesh.UploadMeshData(true);
                var go = MeshBuilder.MakeObject(mesh.name, mesh, pair.Key.material, output);
                go.GetComponent<MeshRenderer>().shadowCastingMode = pair.Key.shadows;
                foreach (var f in pair.Value)
                {
                    Object.Destroy(f.GetComponent<MeshRenderer>());
                    Object.Destroy(f);
                }
            }
        }

        // Solo el volumen macizo común a todas las plantas. Se exige que los
        // ocho vértices queden tras una misma fachada, conservando las sombras.
        static readonly List<Bounds> walls = new List<Bounds>(200);
        static readonly Plane[] planes = new Plane[6];
        static int frame = -1;
        static Vector3 ray;
        static float shadowReach;

        public static void Clear()
        {
            walls.Clear();
            frame = -1;
        }

        // Barrido conservador de la caja hasta debajo de la cota más baja
        // de la calle. Incluye ventanas, paredes y suelo que reciben sombra.
        public static Bounds ShadowVolume(Bounds body, Vector3 sunlight)
        {
            var end = body.center + sunlight * (Mathf.Max(0, body.max.y + 1f) / -sunlight.y);
            var sweep = new Bounds((body.center + end) * .5f, body.size);
            sweep.Encapsulate(body);
            sweep.Encapsulate(new Bounds(end, body.size));
            sweep.Expand(1f);
            return sweep;
        }

        public static void Visibility(DriveCamera camera, Vector3 pos, Vector3 extent, out bool visible, out bool casts)
        {
            visible = casts = true;
            if (!camera || !camera.cam || camera.mode == CameraMode.Orbit) return;
            var eye = camera.transform.position;
            // El espejo ve detrás del conductor y puede recibir sombras
            // de objetos más allá de su plano lejano.
            if (camera.mode == CameraMode.Cockpit && (eye - pos).sqrMagnitude < 155f * 155f) return;
            if (frame != Time.frameCount)
            {
                frame = Time.frameCount;
                GeometryUtility.CalculateFrustumPlanes(camera.cam, planes);
                ray = EnvironmentSetup.Sun ? EnvironmentSetup.Sun.transform.forward : Vector3.zero;
                shadowReach = QualitySettings.shadowDistance + 2f;
            }
            var box = new Bounds(pos, extent * 2f);
            visible = GeometryUtility.TestPlanesAABB(planes, box) && !Hidden(eye, pos, extent);
            if (ray.y >= -.01f) return;
            var sweep = ShadowVolume(box, ray);
            casts = sweep.SqrDistance(eye) <= shadowReach * shadowReach &&
                (visible || (GeometryUtility.TestPlanesAABB(planes, sweep) && !Hidden(eye, sweep.center, sweep.extents)));
        }
        public static void Building(Vector3 ground, float w, float h, float d) =>
            walls.Add(new Bounds(ground + Vector3.up * (0.5f * h), new Vector3(w - 0.2f, h - 0.1f, d - 0.2f)));

        public static bool Hidden(Vector3 eye, Vector3 center, Vector3 extent)
        {
            var delta = center - eye;
            if (delta.sqrMagnitude < 18f * 18f) return false;
            for (int k = 0; k < walls.Count; k++)
            {
                var box = walls[k];
                var mid = box.center - eye;
                var size = box.extents;
                // Intersección con el plano medio del edificio. Los extremos
                // de la proyección están en la cara próxima o en la lejana.
                if (Mathf.Abs(delta.x) > Mathf.Abs(delta.z))
                {
                    if (Behind(delta.x, delta.z, delta.y, extent.x, extent.z, extent.y, mid.x, mid.z, mid.y, size.z, size.y)) return true;
                }
                else if (Behind(delta.z, delta.x, delta.y, extent.z, extent.x, extent.y, mid.z, mid.x, mid.y, size.x, size.y)) return true;
            }
            return false;
        }

        static bool Behind(float depth, float x, float y, float dz, float dx, float dy,
            float plane, float cx, float cy, float w, float h)
        {
            if (depth * plane <= 0f || Mathf.Abs(plane) < 0.2f || Mathf.Abs(plane) >= Mathf.Abs(depth) - dz) return false;
            float a = plane / (depth - dz), b = plane / (depth + dz);
            return Mathf.Abs(x * a - cx) + dx * a < w && Mathf.Abs(x * b - cx) + dx * b < w &&
                   Mathf.Abs(y * a - cy) + dy * a < h && Mathf.Abs(y * b - cy) + dy * b < h;
        }
    }

    [DefaultExecutionOrder(500)]
    public sealed class StreetActor : MonoBehaviour
    {
        Renderer[] parts;
        ShadowCastingMode[] modes;
        Vector3 center, extent;
        bool visible = true, casts = true;
        Pedestrian pedestrian;

        public static void Register(GameObject go, bool car)
        {
            var actor = go.AddComponent<StreetActor>();
            if (!car) actor.pedestrian = go.GetComponent<Pedestrian>();
            actor.parts = go.GetComponentsInChildren<Renderer>(true);
            actor.modes = new ShadowCastingMode[actor.parts.Length];
            for (int i = 0; i < actor.parts.Length; i++) actor.modes[i] = actor.parts[i].shadowCastingMode;
            // Cajas invariantes bajo cualquier giro de las ruedas o zancada.
            actor.center = Vector3.up;
            actor.extent = car ? new Vector3(3.6f, 1.35f, 3.6f) : new Vector3(1.05f, 1.15f, 1.05f);
        }

        void LateUpdate()
        {
            var camera = App.Instance.Camera;
            var pos = transform.position + center;
            CityVisibility.Visibility(camera, pos, extent, out bool next, out bool shadow);
            if (pedestrian && (next || shadow)) pedestrian.ApplyPose();
            if (visible == next && casts == shadow) return;
            visible = next;
            casts = shadow;
            for (int i = 0; i < parts.Length; i++)
            {
                var r = parts[i];
                if (!r) continue;
                bool caster = casts && modes[i] != ShadowCastingMode.Off;
                r.forceRenderingOff = !visible && !caster;
                if (modes[i] != ShadowCastingMode.Off)
                    r.shadowCastingMode = !caster ? ShadowCastingMode.Off :
                        visible ? modes[i] : ShadowCastingMode.ShadowsOnly;
            }
        }
    }
}
