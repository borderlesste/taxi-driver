using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Peatón que cruza por un paso de cebra de un acceso a un cruce, espera en la acera y vuelve a cruzar.</summary>
    public class Pedestrian : MonoBehaviour
    {
        public static readonly List<Pedestrian> All = new List<Pedestrian>();
        public Vector2Int node;
        public Vector3 approachDir;   // sentido de los vehículos que pasan por este paso
        public bool Crossing { get; private set; }
        public Vector3 CrosswalkCenter { get; private set; }
        public float RoadHalf { get; private set; }

        Vector3 a, b;
        float wait;
        bool toB = true;
        Transform legL, legR, armL, armR, body;
        float phase;
        const float WalkSpeed = 1.35f;

        public static Pedestrian Spawn(Transform parent, Vector2Int node, Vector3 approachDir, int seed)
        {
            var go = new GameObject("Peatón");
            go.transform.SetParent(parent, false);
            var p = go.AddComponent<Pedestrian>();
            p.node = node; p.approachDir = approachDir;
            float roadHalf = Mathf.Abs(approachDir.x) > 0.5f ? CityLayout.RowHalf(node.y) : CityLayout.ColHalf(node.x);
            p.RoadHalf = roadHalf;
            var c = CityLayout.NodePos(node) - approachDir * (CityLayout.HalfAlong(node, approachDir) + 2f);
            p.CrosswalkCenter = c;
            var right = CityLayout.Right(approachDir);
            p.a = c - right * (roadHalf + 1.6f) + Vector3.up * 0.15f;
            p.b = c + right * (roadHalf + 1.6f) + Vector3.up * 0.15f;
            go.transform.position = p.a;
            var rnd = new System.Random(seed);
            p.wait = 2f + (float)rnd.NextDouble() * 6f;
            p.BuildVisual(rnd);
            var col = go.AddComponent<CapsuleCollider>();
            col.radius = 0.3f; col.height = 1.75f; col.center = new Vector3(0, 0.88f, 0);
            var rb = go.AddComponent<Rigidbody>(); rb.isKinematic = true;
            return p;
        }

        void BuildVisual(System.Random rnd)
        {
            Color[] shirts = { new Color(0.8f, 0.25f, 0.2f), new Color(0.2f, 0.45f, 0.75f), new Color(0.9f, 0.85f, 0.75f), new Color(0.25f, 0.55f, 0.35f), new Color(0.55f, 0.3f, 0.6f) };
            Color[] skins = { new Color(0.95f, 0.8f, 0.68f), new Color(0.78f, 0.58f, 0.42f), new Color(0.5f, 0.34f, 0.24f), new Color(0.88f, 0.7f, 0.55f) };
            var shirt = MaterialFactory.Lit(shirts[rnd.Next(shirts.Length)], 0.2f);
            var pants = MaterialFactory.Lit(new Color(0.15f, 0.17f, 0.22f) * (0.8f + (float)rnd.NextDouble() * 0.5f), 0.2f);
            var skin = MaterialFactory.Lit(skins[rnd.Next(skins.Length)], 0.35f);
            var hair = MaterialFactory.Lit(new Color(0.08f, 0.06f, 0.05f), 0.3f);
            float h = 0.9f + (float)rnd.NextDouble() * 0.15f;
            body = new GameObject("Cuerpo").transform; body.SetParent(transform, false); body.localScale = Vector3.one * h;
            MeshBuilder.Primitive(PrimitiveType.Capsule, "Torso", body, new Vector3(0, 1.25f, 0), new Vector3(0.42f, 0.36f, 0.26f), shirt);
            MeshBuilder.Primitive(PrimitiveType.Sphere, "Cabeza", body, new Vector3(0, 1.72f, 0), new Vector3(0.22f, 0.25f, 0.23f), skin);
            MeshBuilder.Primitive(PrimitiveType.Sphere, "Pelo", body, new Vector3(0, 1.79f, -0.02f), new Vector3(0.23f, 0.15f, 0.24f), hair);
            legL = Limb(body, new Vector3(-0.11f, 0.86f, 0), 0.43f, 0.15f, pants);
            legR = Limb(body, new Vector3(0.11f, 0.86f, 0), 0.43f, 0.15f, pants);
            armL = Limb(body, new Vector3(-0.27f, 1.5f, 0), 0.34f, 0.1f, shirt);
            armR = Limb(body, new Vector3(0.27f, 1.5f, 0), 0.34f, 0.1f, shirt);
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

        void Update()
        {
            float dt = Time.deltaTime;
            if (!Crossing)
            {
                wait -= dt;
                Pose(0f);
                if (wait <= 0f) Crossing = true;
                return;
            }
            var target = toB ? b : a;
            var p = transform.position;
            var d = target - p; d.y = 0;
            if (d.magnitude < 0.1f)
            {
                Crossing = false; toB = !toB; wait = 4f + Random.value * 8f;
                return;
            }
            transform.rotation = Quaternion.LookRotation(d.normalized);
            transform.position = Vector3.MoveTowards(p, new Vector3(target.x, p.y, target.z), WalkSpeed * dt);
            // bajar a la calzada / subir a la acera
            float y = CityLayout.OnRoad(transform.position) ? 0f : 0.15f;
            transform.position = new Vector3(transform.position.x, Mathf.MoveTowards(transform.position.y, y, dt * 2f), transform.position.z);
            phase += dt * WalkSpeed * 4.2f;
            Pose(1f);
        }

        void Pose(float amount)
        {
            float s = Mathf.Sin(phase) * 32f * amount;
            if (legL == null) return;
            legL.localRotation = Quaternion.Euler(s, 0, 0); legR.localRotation = Quaternion.Euler(-s, 0, 0);
            armL.localRotation = Quaternion.Euler(-s * 0.8f, 0, 0); armR.localRotation = Quaternion.Euler(s * 0.8f, 0, 0);
            body.localPosition = new Vector3(0, Mathf.Abs(Mathf.Cos(phase)) * 0.04f * amount, 0);
        }

        /// <summary>¿Está el peatón dentro de la calzada (o a punto de bajar) en este paso?</summary>
        public bool OnCrosswalk => Crossing && Vector3.Distance(new Vector3(transform.position.x, 0, transform.position.z), new Vector3(CrosswalkCenter.x, 0, CrosswalkCenter.z)) < RoadHalf + 1.2f;
    }
}
