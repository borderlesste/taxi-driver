// Ejecutar desde la raíz en PowerShell 7:
// Add-Type -Path Assets/TaxiDriver/Scripts/Vehicles/VehicleDynamics.cs,Assets/TaxiDriver/Editor/DynamicsChecks.cs
// [TaxiDriver.DynamicsChecks]::Run()
using System;
using static TaxiDriver.VehicleDynamics;

namespace TaxiDriver
{
    public static class DynamicsChecks
    {
        static void Check(bool ok, string label)
        {
            if (!ok) throw new Exception(label);
        }

        static void Near(float actual, float expected, string label)
        {
            Check(Math.Abs(actual - expected) < 0.0001f, $"{label}: {actual} != {expected}");
        }

        public static void Run()
        {
            Check(CanSelect(AutoMode.N, 15f, 225f), "N en movimiento");
            Check(!CanSelect(AutoMode.R, 15f, 225f), "No pasar por N para invertir a R");
            Check(!CanSelect(AutoMode.D, -5f, 25f), "No pasar por N para invertir a D");
            Check(!CanSelect(AutoMode.P, 0f, 9f), "No aparcar mientras se desliza lateralmente");
            Check(CanSelect(AutoMode.P, 0f, 0f) && CanSelect(AutoMode.R, 0f, 0f), "Selector detenido");
            float[] gears = { 3.6f, 2.15f, 1.45f, 1.08f, 0.85f };
            Check(DriveGear(0f, gears, 0f) == 1, "Arranque en D");
            Check(DriveGear(1500f, gears, 0f) == 3, "Reanudar D rodando");
            Check(DriveGear(3000f, gears, 0f) == 5, "Límite de marchas");
            Check(DriveGear(1500f, gears, 1f) == 1, "Reducción al acelerar a fondo");
            const float wheelbase = 2.73f, halfTrack = 0.78f, rad = MathF.PI / 180f;
            Near(WheelAngle(0f, wheelbase, halfTrack), 0f, "Dirección centrada");
            Near(WheelAngle(-21f, 1.4f, 0f), -21f, "Moto de una rueda delantera");
            foreach (float direction in new[] { -1f, 1f })
            {
                float inner = WheelAngle(direction * 30f, wheelbase, direction * halfTrack) * direction;
                float outer = WheelAngle(direction * 30f, wheelbase, -direction * halfTrack) * direction;
                Check(inner > 30f && outer < 30f && outer > 0f, "Ángulo interior y exterior");
                Near(wheelbase / MathF.Tan(inner * rad) + halfTrack,
                    wheelbase / MathF.Tan(outer * rad) - halfTrack, "Centro de giro común");

                float road = 12f * direction;
                Near(Slip(road, road), 0f, "Rodadura libre");
                float spin = Slip(road, 1.6f * road), locked = Slip(road, 0f);
                Near(spin, 0.6f, "Patinaje");
                Near(locked, -1f, "Bloqueo");
                float pressure = 1f, torque = 1f;
                for (int i = 0; i < 30; i++)
                {
                    pressure = BrakePressure(pressure, road, locked, 0.01f);
                    torque = Traction(torque, road, spin, 0.01f);
                    Check(pressure > 0 && pressure < 1 && torque > 0 && torque < 1, "Modulación ABS y tracción");
                }
                Near(BrakePressure(pressure, road, -0.3f, 0.01f), pressure, "Histéresis ABS");
                Near(Traction(torque, road, 0.35f, 0.01f), torque, "Histéresis de tracción");
                for (int i = 0; i < 30; i++)
                {
                    pressure = BrakePressure(pressure, road, 0, 0.01f);
                    torque = Traction(torque, road, 0, 0.01f);
                }
                Near(pressure, 1f, "Recupera presión");
                Near(torque, 1f, "Recupera par");
                Near(BrakePressure(1f, road, spin, 0.01f), 1f, "Patinar no activa ABS");
                Near(Traction(1f, road, locked, 0.01f), 1f, "Bloquear no activa tracción");
            }

            Near(Slip(0f, 0f), 0f, "Parado");
            Near(Traction(0.2f, 1f, 8f, 0.01f), 1f, "Salida con embrague");
            Near(BrakePressure(0.3f, -1f, -1f, 0.01f), 1f, "Detención en reversa");
            Near(SteeringLimit(wheelbase, 0f, 36f), 36f, "Maniobra de estacionamiento");
            foreach (float span in new[] { wheelbase, 1.4f })
            {
                float previous = 36f;
                for (int speed = 1; speed <= 50; speed++)
                {
                    float limit = SteeringLimit(span, speed, 36f);
                    Check(limit > 0f && limit <= previous, "Límite continuo de dirección");
                    float lateral = speed * speed * MathF.Tan(limit * rad) / span;
                    Check(lateral < 9.1f, "Aceleración lateral solicitada");
                    previous = limit;
                }
            }
            float front = FrontBrakeShare(0.55f, 0.32f, wheelbase, 9.3f);
            float reverse = FrontBrakeShare(0.55f, 0.32f, wheelbase, -9.3f);
            Check(front > 0.55f && reverse < 0.55f, "Reparto de frenada según dirección");
            Near(front + reverse, 1.1f, "Transferencia simétrica de carga");
            Check(FrontBrakeShare(0.45f, 0.45f, 1.4f, 8.5f) > front, "Mayor transferencia en moto");
            const string result = "OK: selección de marchas, dirección, reparto de frenada, ABS y tracción en ambos sentidos.";
#if UNITY_EDITOR
            UnityEngine.Debug.Log(result);
#else
            Console.WriteLine(result);
#endif
        }
    }
}
