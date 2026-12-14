using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Perfiles de simulación del deportivo, el auto clásico y la moto de 125 cc.</summary>
    public class VehicleSpec
    {
        public string nameKey;
        public float mass;
        public Vector3 centerOfMass;
        public float idleRpm, redlineRpm, maxRpm;
        public AnimationCurve torqueCurve;   // Nm según rpm
        public float engineInertia;          // kg·m²
        public float engineFriction;         // Nm base
        public float[] gearRatios;           // 1..n
        public float reverseRatio;
        public float finalDrive;
        public float drivetrainEfficiency;
        public float clutchCapacity;         // Nm
        public float maxSteerLow, maxSteerHigh; // grados
        public float brakeDeceleration;      // m/s² solicitados con el pedal a fondo, antes de ABS y agarre
        public float maxBrakeTorque, handbrakeTorque; // Nm por rueda
        public float dragCoefficient;        // F = k·v²
        public float rollingResistance;      // N
        public bool automatic;
        public bool isBike;
        public bool isMarea;
        public float wheelRadius, wheelMass;
        public float suspensionDistance, spring, damper;

        public static VehicleSpec For(VehicleKind kind, bool marea = false)
        {
            switch (kind)
            {
                case VehicleKind.Motorcycle:
                    return new VehicleSpec
                    {
                        nameKey = "vehicle.moto", mass = 215f, centerOfMass = new Vector3(0, 0.45f, -0.05f),
                        idleRpm = 1500, redlineRpm = 9500, maxRpm = 10500,
                        torqueCurve = new AnimationCurve(new Keyframe(0, 4), new Keyframe(1500, 7.5f), new Keyframe(4000, 9.5f), new Keyframe(7500, 11f), new Keyframe(9500, 9f), new Keyframe(10500, 6f)),
                        engineInertia = 0.025f, engineFriction = 0.8f,
                        gearRatios = new[] { 2.92f, 1.88f, 1.42f, 1.18f, 1.0f }, reverseRatio = 0f, finalDrive = 8.4f,
                        drivetrainEfficiency = 0.9f, clutchCapacity = 40f,
                        maxSteerLow = 32f, maxSteerHigh = 5f, brakeDeceleration = 8.5f, maxBrakeTorque = 650f, handbrakeTorque = 350f,
                        dragCoefficient = 0.32f, rollingResistance = 25f, automatic = false, isBike = true,
                        wheelRadius = 0.30f, wheelMass = 12f, suspensionDistance = 0.14f, spring = 22000f, damper = 2200f
                    };
                case VehicleKind.CarAutomatic when marea:
                case VehicleKind.CarManual when marea:
                    // Motor central de cuatro cilindros, propulsión trasera y un 54 % de peso detrás.
                    // Entrega progresiva a bajas vueltas para las maniobras de las primeras lecciones.
                    return new VehicleSpec
                    {
                        nameKey = kind == VehicleKind.CarManual ? "vehicle.car_manual" : "vehicle.car_auto",
                        isMarea = true, automatic = kind == VehicleKind.CarAutomatic,
                        mass = 1410f, centerOfMass = new Vector3(0f, 0.385f, -0.10f),
                        idleRpm = 900, redlineRpm = 6800, maxRpm = 7200,
                        torqueCurve = new AnimationCurve(new Keyframe(0, 70), new Keyframe(900, 138),
                            new Keyframe(1800, 190), new Keyframe(3000, 268), new Keyframe(4500, 320),
                            new Keyframe(6000, 300), new Keyframe(6800, 264), new Keyframe(7200, 195)),
                        engineInertia = 0.205f, engineFriction = 13.5f,
                        gearRatios = new[] { 3.36f, 2.13f, 1.52f, 1.15f, 0.91f }, reverseRatio = 3.56f, finalDrive = 4.10f,
                        drivetrainEfficiency = 0.9f, clutchCapacity = 465f,
                        maxSteerLow = 34f, maxSteerHigh = 7f, brakeDeceleration = 10.1f, maxBrakeTorque = 2400f, handbrakeTorque = 2850f,
                        dragCoefficient = 0.39f, rollingResistance = 150f,
                        wheelRadius = 0.345f, wheelMass = 22f, suspensionDistance = 0.14f, spring = 62000f, damper = 4800f
                    };
                default:
                    return new VehicleSpec
                    {
                        nameKey = kind == VehicleKind.CarManual ? "vehicle.car_manual" : "vehicle.car_auto",
                        mass = 1320f, centerOfMass = new Vector3(0, 0.32f, 0.15f),
                        idleRpm = 850, redlineRpm = 6200, maxRpm = 6800,
                        torqueCurve = new AnimationCurve(new Keyframe(0, 60), new Keyframe(1000, 130), new Keyframe(2500, 185), new Keyframe(4200, 200), new Keyframe(6000, 165), new Keyframe(6800, 120)),
                        engineInertia = 0.18f, engineFriction = 12f,
                        gearRatios = new[] { 3.6f, 2.15f, 1.45f, 1.08f, 0.85f }, reverseRatio = 3.4f, finalDrive = 3.9f,
                        drivetrainEfficiency = 0.88f, clutchCapacity = 420f,
                        maxSteerLow = 36f, maxSteerHigh = 9f, brakeDeceleration = 9.3f, maxBrakeTorque = 2200f, handbrakeTorque = 3200f,
                        dragCoefficient = 0.42f, rollingResistance = 130f, automatic = kind == VehicleKind.CarAutomatic, isBike = false,
                        wheelRadius = 0.33f, wheelMass = 20f, suspensionDistance = 0.18f, spring = 38000f, damper = 4200f
                    };
            }
        }
    }
}
