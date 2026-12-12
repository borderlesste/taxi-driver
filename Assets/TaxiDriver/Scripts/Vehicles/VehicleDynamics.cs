using System;

namespace TaxiDriver
{
    public enum AutoMode { P, R, N, D }

    // Cálculos independientes de la escena. Distancias en m, velocidades en m/s y ángulos en grados.
    public static class VehicleDynamics
    {
        const float Rad = MathF.PI / 180f;
        public const float MaxLateralAccel = 7.5f;

        public static bool CanSelect(AutoMode mode, float forwardSpeed, float speedSquared)
        {
            switch (mode)
            {
                case AutoMode.P: return speedSquared <= 1f;
                case AutoMode.D: return forwardSpeed >= -1f;
                case AutoMode.R: return forwardSpeed <= 1f;
                case AutoMode.N: return true;
                default: return false;
            }
        }

        public static float UpshiftRpm(float throttle) => 2300f + 3300f * Math.Clamp(throttle, 0f, 1f);

        public static int DriveGear(float shaftRpm, float[] ratios, float throttle)
        {
            int gear = 1;
            float up = UpshiftRpm(throttle);
            while (gear < ratios.Length && shaftRpm * ratios[gear - 1] > up) gear++;
            return gear;
        }

        public static float SteeringLimit(float wheelbase, float speed, float mechanicalLimit)
        {
            // Modelo de bicicleta con margen para la deriva del neumático. También limita la moto.
            float gripLimit = MathF.Atan2(wheelbase * MaxLateralAccel, speed * speed) / Rad;
            return Math.Min(mechanicalLimit, gripLimit * 1.15f);
        }

        public static float WheelAngle(float centerAngle, float wheelbase, float lateralOffset)
        {
            // Ackermann: las prolongaciones de ambos ejes delanteros se cortan sobre el eje trasero.
            // El signo de X distingue rueda interior y exterior incluso si cambia el orden en el glTF.
            float tangent = MathF.Tan(centerAngle * Rad);
            return MathF.Atan2(tangent, 1f - lateralOffset * tangent / wheelbase) / Rad;
        }

        public static float FrontBrakeShare(float staticShare, float height, float wheelbase, float signedDecel)
        {
            // Transferencia longitudinal de carga. Al frenar en marcha atrás se carga el eje trasero.
            return Math.Clamp(staticShare + height * signedDecel / (9.81f * wheelbase), 0.15f, 0.85f);
        }

        public static float Slip(float roadSpeed, float tireSpeed)
        {
            // Positivo al patinar por exceso de par, -1 al bloquearse, en ambos sentidos.
            return (tireSpeed - roadSpeed) * Math.Sign(roadSpeed) / Math.Max(1f, Math.Abs(roadSpeed));
        }

        public static float BrakePressure(float previous, float roadSpeed, float slip, float dt)
        {
            if (Math.Abs(roadSpeed) <= 2f) return 1f;
            if (slip < -0.35f) return Math.Max(0.2f, previous - 12f * dt);
            if (slip > -0.25f) return Math.Min(1f, previous + 6f * dt);
            return previous;
        }

        public static float Traction(float previous, float roadSpeed, float slip, float dt)
        {
            // El ruido cerca de cero no debe ahogar la salida con el embrague a medio soltar.
            if (Math.Abs(roadSpeed) <= 3f) return 1f;
            if (slip > 0.45f) return Math.Max(0.15f, previous - 10f * dt);
            if (slip < 0.30f) return Math.Min(1f, previous + 4f * dt);
            return previous;
        }
    }
}
