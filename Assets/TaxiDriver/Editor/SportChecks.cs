#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

namespace TaxiDriver.EditorTools
{
    public static class SportChecks
    {
        public static void Run()
        {
            var model = Resources.Load<GameObject>("Models/MareaGT");
            if (model == null) throw new InvalidOperationException("Falta el modelo Marea GT importado.");
            var missing = new HashSet<string> { "Body", "Trim", "Black", "Carbon", "Glass", "Alloy", "Lens",
                "Seats", "Inlay", "Steering", "SteeringTrim", "Mark", "Gauge", "Mirror", "Tail", "Brake", "DRL", "Beam",
                "Reverse", "IndicatorL", "IndicatorR", "Blue" };
            foreach (var r in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mesh = r.GetComponent<MeshFilter>()?.sharedMesh;
                if (mesh == null || mesh.vertexCount == 0) throw new InvalidOperationException("Malla vacía en " + r.name);
                missing.Remove(r.name);
                if (r.name == "Body" && (mesh.bounds.size.z < 4.4f || mesh.bounds.size.z > 4.7f))
                    throw new InvalidOperationException("Escala de la carrocería incorrecta.");
                if (r.name == "Steering" && Mathf.Abs(r.transform.localPosition.x + .366f) > .001f)
                    throw new InvalidOperationException("El volante no está en la columna izquierda.");
            }
            if (missing.Count > 0) throw new InvalidOperationException("Faltan partes del Marea GT: " + string.Join(", ", missing));
            foreach (var kind in new[] { VehicleKind.CarAutomatic, VehicleKind.CarManual })
            {
                var spec = VehicleSpec.For(kind, true);
                if (!spec.isMarea || spec.automatic != (kind == VehicleKind.CarAutomatic) || spec.wheelRadius != .345f ||
                    spec.centerOfMass.z >= 0 || !Mathf.Approximately(spec.torqueCurve.Evaluate(4500), 320f) ||
                    VehicleSpec.For(kind).isMarea)
                    throw new InvalidOperationException("Perfil incorrecto del Marea GT o Car Concept.");
            }
            if (VehicleSpec.For(VehicleKind.Motorcycle, true).isMarea)
                throw new InvalidOperationException("La moto heredó el perfil deportivo.");
            Debug.Log("SportChecks OK");
        }
    }
}
#endif
