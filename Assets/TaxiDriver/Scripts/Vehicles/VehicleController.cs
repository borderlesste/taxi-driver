using System;
using UnityEngine;

namespace TaxiDriver
{
    /// <summary>Entradas normalizadas que recibe el vehículo (de teclado, controles táctiles o inclinación).</summary>
    public struct DriveInput
    {
        public float throttle;   // 0..1
        public float brake;      // 0..1
        public float steer;      // -1..1
        public float clutch;     // 0..1 (1 = pedal/maneta a fondo, embrague desacoplado)
        public bool handbrake;
    }

    /// <summary>
    /// Física del vehículo con WheelCollider: motor con curva de par, embrague con deslizamiento (permite calar el motor),
    /// caja automática (P R N D) o manual (R N 1-5), frenos, intermitentes y luces.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class VehicleController : MonoBehaviour
    {
        public VehicleKind kind;
        public VehicleSpec spec;
        public Rigidbody body;

        public WheelCollider[] wheels;
        public Transform[] wheelVisuals;
        public Quaternion[] wheelVisualOffset;
        public bool[] steerWheel, driveWheel, rearWheel;
        public Transform leanRoot;            // moto: se inclina en las curvas
        public Transform steeringVisual;      // manillar o volante
        public Transform bodyVisual;          // carrocería: se inclina al frenar, acelerar y en las curvas (solo visual)

        public DriveInput input;
        public bool inputEnabled = true;

        // Estado del motor y la caja
        public bool EngineOn { get; private set; }
        public float Rpm { get; private set; }
        public int Gear { get; private set; }          // -1 R, 0 N, 1..n
        public AutoMode Mode { get; private set; } = AutoMode.P;
        public float ClutchEngagement { get; private set; }
        public int Indicator { get; private set; }      // -1 izq, 0, 1 der
        public bool Hazard { get; private set; }
        public bool Headlights { get; set; }
        public bool BrakeLightsOn => input.brake > 0.05f || (spec.automatic && Mode == AutoMode.P);
        public bool ReverseLightsOn => Gear < 0;
        public float SteerAngle { get; private set; }
        public float Lean { get; private set; }

        public float ForwardSpeed => Vector3.Dot(body.GetVelocity(), transform.forward);
        public float SpeedKmh => body.GetVelocity().magnitude * 3.6f;
        public bool IndicatorBlinkOn => (Indicator != 0 || Hazard) && Mathf.Repeat(Time.time, 0.8f) < 0.45f;

        public event Action OnStall;
        public event Action<Collision> OnHit;
        public event Action OnShift;

        float engineW;            // rad/s
        float wheelRpmF;
        Quaternion bodyRest;
        Vector3 lastLocalVel, bodyAccel; float bodyRoll, bodyPitch, bodyRollV, bodyPitchV;
        // Rozamiento interno del motor: se opone al giro y es nulo con el motor parado
        float EngineDrag(float rpm) => (spec.engineFriction + Mathf.Abs(rpm) * spec.engineFriction * 0.00035f) * Mathf.Clamp(engineW / 5f, -1f, 1f);
        float wheelbase = 2.6f;
        float finalDrive;         // grupo final ajustado al tamaño real de las ruedas del modelo
        float[] abs, traction, lateralOffset;
        float staticFrontShare;
        int frontCount, rearCount;
        float shiftTimer;
        float lastIndicatorTime = -99f;
        int lastIndicatorSide;
        const float RpmToRad = Mathf.PI * 2f / 60f;

        public int MaxGear => spec.gearRatios.Length;

        void Awake()
        {
            if (body == null) body = GetComponent<Rigidbody>();
        }

        public void Init(VehicleKind k, VehicleSpec s)
        {
            kind = k; spec = s;
            body.mass = s.mass;
            body.centerOfMass = s.centerOfMass;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.Continuous;
            // Ya calculamos la resistencia del aire y la rodadura. El amortiguamiento lineal las duplicaba.
            body.SetDamping(0f, 0.15f);
            if (bodyVisual != null) bodyRest = bodyVisual.localRotation;
            if (s.isBike) body.constraints = RigidbodyConstraints.FreezeRotationZ;
            // Paso de física más fino: con 50 Hz las ruedas vibran y la dirección responde a saltos
            if (Time.fixedDeltaTime > 0.0101f) Time.fixedDeltaTime = 0.01f;
            foreach (var w in wheels)
            {
                if (w == null) continue;
                w.ConfigureVehicleSubsteps(5f, 12, 15);
            }
            // Batalla (distancia entre ejes) para la dirección y el control de estabilidad
            float zf = 0f, zr = 0f, xf = 0f;
            frontCount = rearCount = 0;
            lateralOffset = new float[wheels.Length];
            for (int i = 0; i < wheels.Length; i++)
            {
                var p = transform.InverseTransformPoint(wheels[i].transform.position);
                lateralOffset[i] = p.x;
                if (rearWheel[i]) { zr += p.z; rearCount++; }
                else { zf += p.z; xf += p.x; frontCount++; }
            }
            if (frontCount > 0 && rearCount > 0)
            {
                wheelbase = Mathf.Max(1.2f, zf / frontCount - zr / rearCount);
                staticFrontShare = (s.centerOfMass.z - zr / rearCount) / wheelbase;
                for (int i = 0; i < wheels.Length; i++) lateralOffset[i] -= xf / frontCount;
            }
            // El modelo 3D trae ruedas de otro tamaño que el de la ficha: se ajusta el grupo final para que
            // la velocidad en cada marcha (km/h por cada 1000 rpm) sea la del coche real
            float realRadius = wheels.Length > 0 && wheels[0] != null ? wheels[0].radius : spec.wheelRadius;
            finalDrive = spec.finalDrive * Mathf.Clamp(realRadius / Mathf.Max(0.1f, spec.wheelRadius), 0.5f, 2f);
            abs = new float[wheels.Length];
            traction = new float[wheels.Length];
            for (int i = 0; i < abs.Length; i++) abs[i] = traction[i] = 1f;
            Gear = 0;
            Mode = s.automatic ? AutoMode.P : AutoMode.N;
            EngineOn = false;
            Rpm = 0;
        }

        // ---------- Controles del conductor ----------

        public bool CanStart => !EngineOn && (spec.automatic ? (Mode == AutoMode.P || Mode == AutoMode.N) : (Gear == 0 || input.clutch > 0.8f));

        public bool TryStartEngine()
        {
            if (EngineOn) return true;
            if (!CanStart) return false;
            EngineOn = true;
            engineW = spec.idleRpm * RpmToRad;
            return true;
        }

        public void StopEngine() { EngineOn = false; }

        public void SetAutoMode(AutoMode m)
        {
            if (!spec.automatic) return;
            if (m == Mode) return;
            // Pasar por N no debe permitir invertir el sentido de marcha en movimiento.
            float fwd = ForwardSpeed;
            if (!VehicleDynamics.CanSelect(m, fwd, body.GetVelocity().sqrMagnitude)) return;
            Mode = m;
            Gear = m == AutoMode.R ? -1 : 0;
            // Si vuelve de N a D rodando, escoger una marcha compatible con la velocidad actual.
            if (m == AutoMode.D)
            {
                float shaftRpm = fwd * spec.finalDrive / (spec.wheelRadius * RpmToRad);
                Gear = VehicleDynamics.DriveGear(shaftRpm, spec.gearRatios, input.throttle);
            }
            shiftTimer = 0f;
            OnShift?.Invoke();
        }

        /// <summary>Caja manual: sube/baja una marcha. Secuencia R, N, 1..n.</summary>
        public void ShiftManual(int delta)
        {
            if (spec.automatic) return;
            int g = Gear + delta;
            int min = spec.reverseRatio > 0 ? -1 : 0;
            g = Mathf.Clamp(g, min, MaxGear);
            if (g == Gear) return;
            // Meter marcha sin embrague raspa y no entra (salvo a punto muerto)
            if (EngineOn && input.clutch < 0.5f && g != 0)
            {
                Grind = 0.5f;
                return;
            }
            if ((g == -1 && ForwardSpeed > 1.5f) || (g > 0 && ForwardSpeed < -1.5f)) return;
            Gear = g;
            OnShift?.Invoke();
        }

        public float Grind { get; private set; }   // sonido de engranajes cuando se cambia sin embrague

        public void SetIndicator(int dir)
        {
            Indicator = Indicator == dir ? 0 : dir;
            if (Indicator != 0) { lastIndicatorTime = Time.time; lastIndicatorSide = Indicator; }
            Hazard = false;
        }

        public void ToggleHazard() { Hazard = !Hazard; if (Hazard) Indicator = 0; }

        /// <summary>¿Se ha señalizado hacia 'side' en los últimos 'seconds' segundos (o sigue activo)?</summary>
        public bool SignaledRecently(int side, float seconds)
        {
            if (Indicator == side) return true;
            return lastIndicatorSide == side && Time.time - lastIndicatorTime < seconds;
        }

        // ---------- Simulación ----------

        void FixedUpdate()
        {
            if (spec == null) return;
            float dt = Time.fixedDeltaTime;
            var inp = inputEnabled ? input : new DriveInput { brake = 1f };
            if (Indicator != 0) lastIndicatorTime = Time.time; // mientras está activo cuenta como reciente
            Grind = Mathf.MoveTowards(Grind, 0, dt);

            var v = body.GetVelocity();
            var planar = Vector3.ProjectOnPlane(v, transform.up);
            float speed = planar.magnitude;
            float fwd = Vector3.Dot(planar, transform.forward);

            // Dirección: menos ángulo a más velocidad
            float mechanicalLimit = Mathf.Lerp(spec.maxSteerLow, spec.maxSteerHigh, Mathf.InverseLerp(3f, 30f, speed));
            float maxSteer = VehicleDynamics.SteeringLimit(wheelbase, speed, mechanicalLimit);
            float targetSteer = Mathf.Clamp(inp.steer, -1f, 1f) * maxSteer;
            float steerRate = Mathf.Min(spec.isBike ? 120f : 160f, Mathf.Max(maxSteer, Mathf.Abs(SteerAngle)) * 8f);
            SteerAngle = Mathf.MoveTowards(SteerAngle, targetSteer, steerRate * dt);

            // Ruedas: velocidad media de las motrices, filtrada (la de un solo paso de física es muy ruidosa
            // y, acoplada al motor, hacía vibrar las ruedas)
            float wheelRpm = 0; int driven = 0;
            for (int i = 0; i < wheels.Length; i++)
                if (driveWheel[i]) { wheelRpm += wheels[i].rpm; driven++; }
            if (driven > 0) wheelRpm /= driven;
            wheelRpmF = Mathf.Lerp(wheelRpmF, wheelRpm, 0.35f);
            wheelRpm = wheelRpmF;

            // Caja automática: cambios según rpm y acelerador
            if (spec.automatic && EngineOn && Mode == AutoMode.D)
            {
                shiftTimer -= dt;
                if (shiftTimer <= 0f)
                {
                    float up = VehicleDynamics.UpshiftRpm(inp.throttle);
                    float down = Mathf.Lerp(1150f, 3000f, inp.throttle);
                    float coupledRpm = Mathf.Abs(wheelRpm * spec.gearRatios[Mathf.Max(0, Gear - 1)] * finalDrive);
                    if (coupledRpm > up && Gear < MaxGear) { Gear++; shiftTimer = 0.6f; OnShift?.Invoke(); }
                    else if (coupledRpm < down && Gear > 1) { Gear--; shiftTimer = 0.6f; OnShift?.Invoke(); }
                }
            }

            float ratio = Gear > 0 ? spec.gearRatios[Gear - 1] : Gear < 0 ? -spec.reverseRatio : 0f;
            float totalRatio = ratio * finalDrive;
            float coupledW = wheelRpm * totalRatio * RpmToRad;   // velocidad del motor si el embrague estuviera acoplado

            // Embrague: manual por el jugador. La caja automática usa un convertidor de par (más abajo).
            float engagement;
            if (spec.automatic)
            {
                // Embrague de bloqueo del convertidor: en marchas largas, sin pisar a fondo y con poca diferencia de giro
                float sr = engineW > 1f ? coupledW / engineW : 0f;
                engagement = Gear >= 2 && sr > 0.9f && sr < 1.15f && inp.throttle < 0.9f && shiftTimer <= 0f ? 1f : 0f;
                if (Mode == AutoMode.P || Mode == AutoMode.N) engagement = 0f;
            }
            else
            {
                // Pedal: arriba (suelto) = 1. Punto de fricción entre el 25 % y el 80 % del recorrido, como un coche real
                float pedalUp = 1f - Mathf.Clamp01(inp.clutch);
                engagement = Mathf.Clamp01((pedalUp - 0.25f) / 0.55f);
                engagement = engagement * engagement * (3f - 2f * engagement);
            }
            if (Gear == 0 || !EngineOn && spec.automatic) engagement = 0f;
            ClutchEngagement = engagement;

            // Pedal progresivo, como en un coche real: la primera parte del recorrido ya da bastante par
            float throttle = 1f - Mathf.Pow(1f - Mathf.Clamp01(inp.throttle), 1.6f);
            float rpm = engineW / RpmToRad;
            float engineT;
            if (EngineOn)
            {
                // Ralentí y anticalado: la centralita abre gas cuando las rpm caen por debajo del ralentí
                float gov = rpm < spec.idleRpm * 1.1f ? Mathf.Clamp01((spec.idleRpm - rpm) / 300f + 0.12f) : 0f;
                float effThrottle = Mathf.Max(throttle, gov);
                if (rpm > spec.maxRpm) effThrottle = 0f; // corte de inyección
                engineT = spec.torqueCurve.Evaluate(rpm) * effThrottle - EngineDrag(rpm);
            }
            else engineT = -EngineDrag(rpm) * 3f; // motor apagado: compresión de los cilindros

            float clutchTorque = 0f;
            float cap = spec.clutchCapacity * engagement;
            bool converter = spec.automatic && EngineOn && Gear != 0 && engagement <= 0f && Mode != AutoMode.P && Mode != AutoMode.N;
            if (converter)
            {
                // Convertidor de par: el motor arrastra el aceite (par ∝ velocidad²) y, parado el coche,
                // multiplica el par hasta x2. Así el coche se arrastra en D al ralentí y sale con fuerza al pisar.
                const float StallRpm = 2400f;
                float k = spec.torqueCurve.Evaluate(StallRpm) / Mathf.Pow(StallRpm * RpmToRad, 2f);
                float tw = coupledW;
                float impeller = k * (engineW * engineW - tw * Mathf.Abs(tw));
                float sr = engineW > 1f ? Mathf.Clamp01(tw / engineW) : 0f;
                float ratioTq = impeller > 0f ? Mathf.Lerp(2f, 1f, Mathf.Clamp01(sr / 0.85f)) : 1f;
                engineW += (engineT - impeller) / spec.engineInertia * dt;
                clutchTorque = impeller * ratioTq;
            }
            else if (cap > 0.5f)
            {
                // Ayuda al arranque: mientras el pedal está en la zona de fricción, el embrague no deja caer el motor
                // por debajo de ~600 rpm (como el control de ralentí de los coches modernos). Si se suelta del todo
                // con el coche aún parado, o se frena hasta parar sin pisar el embrague, el motor se cala igual.
                if (!spec.automatic && engagement < 0.98f && EngineOn)
                    cap *= Mathf.Clamp01((rpm - spec.idleRpm * 0.5f) / (spec.idleRpm * 0.4f));
                // Embrague: si puede transmitir el par necesario para igualar velocidades, queda acoplado y el motor gira
                // con las ruedas; si no, patina transmitiendo su capacidad máxima. Resolverlo así es estable (no vibra).
                float needed = engineT - spec.engineInertia * (coupledW - engineW) / dt;
                if (Mathf.Abs(needed) <= cap)
                {
                    engineW = coupledW;
                    clutchTorque = engineT;   // acoplado: pasa el par neto del motor (freno motor incluido)
                }
                else
                {
                    clutchTorque = Mathf.Sign(engineW - coupledW == 0f ? needed : engineW - coupledW) * cap;
                    engineW += (engineT - clutchTorque) / spec.engineInertia * dt;
                }
            }
            else engineW += engineT / spec.engineInertia * dt;

            if (EngineOn)
            {
                // La caja automática nunca cala
                if (spec.automatic) engineW = Mathf.Max(engineW, spec.idleRpm * 0.6f * RpmToRad);
                if (engineW / RpmToRad < spec.idleRpm * 0.35f)
                {
                    EngineOn = false;
                    if (!spec.automatic) OnStall?.Invoke();
                }
            }
            if (!EngineOn && cap <= 0.5f) engineW = Mathf.MoveTowards(engineW, 0f, 3000f * RpmToRad * dt);
            engineW = Mathf.Max(engineW, 0f);
            Rpm = engineW / RpmToRad;

            float wheelTorque = clutchTorque * totalRatio * spec.drivetrainEfficiency;
            float brake = Mathf.Clamp01(inp.brake);
            bool parked = spec.automatic && Mode == AutoMode.P;
            float decel = brake * spec.brakeDeceleration;
            float direction = Mathf.Abs(fwd) > 0.3f ? Mathf.Sign(fwd) : (Gear < 0 ? -1f : 1f);
            float frontShare = VehicleDynamics.FrontBrakeShare(staticFrontShare, spec.centerOfMass.y, wheelbase, direction * decel);
            int contacts = 0;

            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                if (steerWheel[i]) w.steerAngle = VehicleDynamics.WheelAngle(SteerAngle, wheelbase, lateralOffset[i]);
                bool grounded = w.GetGroundHit(out var hit);
                if (grounded) contacts++;
                // El neumático interior recorre menos distancia. Medir la velocidad en cada contacto,
                // proyectada sobre la propia rueda, evita confundir un giro con un bloqueo.
                float road = grounded ? Vector3.Dot(body.GetPointVelocity(hit.point), hit.forwardDir) : 0f;
                float slip = VehicleDynamics.Slip(road, w.rpm * RpmToRad * w.radius);

                float tq = driveWheel[i] && driven > 0 ? wheelTorque / driven : 0f;
                // La tracción solo recorta par propulsor, nunca el freno motor.
                traction[i] = tq * road > 0f ? VehicleDynamics.Traction(traction[i], road, slip, dt) : 1f;
                w.motorTorque = tq * traction[i];

                // De fuerza a par con el radio real de cada modelo. El ABS modula solo el freno de servicio.
                abs[i] = brake > 0.05f ? VehicleDynamics.BrakePressure(abs[i], road, slip, dt) : 1f;
                float share = rearWheel[i] ? (1f - frontShare) / rearCount : frontShare / frontCount;
                float bt = Mathf.Min(spec.maxBrakeTorque, spec.mass * decel * share * w.radius) * abs[i];
                if (parked || (inp.handbrake && rearWheel[i])) bt = Mathf.Max(bt, spec.handbrakeTorque);
                w.brakeTorque = bt;
            }

            // La rodadura depende del contacto con el suelo y se suaviza al detenerse.
            if (speed > 0.001f)
            {
                float rolling = contacts > 0 ? spec.rollingResistance * Mathf.Clamp01(speed / 0.3f) : 0f;
                body.AddForce(-planar.normalized * (spec.dragCoefficient * speed * speed + rolling));
            }

            // Moto: mantener vertical y simular la inclinación visual
            if (spec.isBike)
            {
                var e = transform.eulerAngles;
                float x = Mathf.DeltaAngle(0, e.x);
                if (Mathf.Abs(x) > 25f) transform.rotation = Quaternion.Euler(Mathf.Clamp(x, -25f, 25f), e.y, 0f);
                float yawRate = body.angularVelocity.y;
                float targetLean = Mathf.Clamp(Mathf.Atan2(fwd * yawRate, 9.81f) * Mathf.Rad2Deg, -42f, 42f);
                Lean = Mathf.Lerp(Lean, targetLean, dt * 6f);
                // Estabilidad lateral extra (la moto no derrapa como un coche)
                var lateral = Vector3.Dot(v, transform.right);
                if (contacts > 0) body.AddForce(-transform.right * lateral * spec.mass * 2.5f);
            }
            else
            {
                AntiRoll(0, 1, 14000f);
                AntiRoll(2, 3, 10000f);
                if (contacts >= 2 && !inp.handbrake) StabilityControl(fwd, speed);
                BodyMotion(dt);
            }
        }

        /// <summary>
        /// Balanceo de la carrocería sobre la suspensión (solo visual): se hunde de morro al frenar, se agacha al
        /// acelerar y se inclina hacia fuera en las curvas, como un coche real. La física sigue estable.
        /// </summary>
        void BodyMotion(float dt)
        {
            if (bodyVisual == null) return;
            var lv = transform.InverseTransformDirection(body.GetVelocity());
            var a = (lv - lastLocalVel) / dt;
            lastLocalVel = lv;
            // aceleración lateral real = derivada + término centrípeto (yaw · velocidad)
            a.x += body.angularVelocity.y * lv.z;
            bodyAccel = Vector3.Lerp(bodyAccel, a, dt * 8f);
            float targetRoll = Mathf.Clamp(bodyAccel.x * 0.45f, -4.5f, 4.5f);
            float targetPitch = Mathf.Clamp(-bodyAccel.z * 0.28f, -2.5f, 3f);
            // muelle amortiguado (un pequeño rebote al soltar el freno)
            bodyRollV += ((targetRoll - bodyRoll) * 90f - bodyRollV * 13f) * dt;
            bodyPitchV += ((targetPitch - bodyPitch) * 110f - bodyPitchV * 14f) * dt;
            bodyRoll += bodyRollV * dt; bodyPitch += bodyPitchV * dt;
            bodyVisual.localRotation = Quaternion.Euler(bodyPitch, 0f, bodyRoll) * bodyRest;
        }

        /// <summary>
        /// Control de estabilidad (ESP) sencillo: si el coche gira sobre sí mismo más de lo que pide el volante
        /// (derrape o trompo), aplica un par que lo corrige. Todos los coches modernos lo llevan.
        /// </summary>
        void StabilityControl(float fwd, float speed)
        {
            if (speed < 3f || wheels.Length < 4) return;
            float expected = fwd * Mathf.Tan(SteerAngle * Mathf.Deg2Rad) / wheelbase;   // rad/s (modelo de bicicleta)
            float limit = VehicleDynamics.MaxLateralAccel / speed;
            expected = Mathf.Clamp(expected, -limit, limit);
            float actual = Vector3.Dot(body.angularVelocity, transform.up);
            float err = actual - expected;
            // Solo amortiguar el sobreviraje. No añadir giro si el agarre no alcanza para la curva.
            if (Mathf.Abs(err) < 0.08f || err * actual <= 0f) return;
            float inertia = body.inertiaTensor.y;
            body.AddTorque(transform.up * (-err * inertia * 4f), ForceMode.Force);
            // y reduce el deslizamiento lateral de la carrocería
            float lateral = Vector3.Dot(body.GetVelocity(), transform.right);
            body.AddForce(-transform.right * lateral * body.mass * 0.6f);
        }

        void AntiRoll(int a, int b, float strength)
        {
            if (wheels.Length <= b) return;
            var wa = wheels[a]; var wb = wheels[b];
            float ta = 1f, tb = 1f;
            bool ga = wa.GetGroundHit(out var ha), gb = wb.GetGroundHit(out var hb);
            if (ga) ta = (-wa.transform.InverseTransformPoint(ha.point).y - wa.radius) / wa.suspensionDistance;
            if (gb) tb = (-wb.transform.InverseTransformPoint(hb.point).y - wb.radius) / wb.suspensionDistance;
            float f = (ta - tb) * strength;
            if (ga) body.AddForceAtPosition(wa.transform.up * -f, wa.transform.position);
            if (gb) body.AddForceAtPosition(wb.transform.up * f, wb.transform.position);
        }

        void Update()
        {
            for (int i = 0; i < wheels.Length; i++)
            {
                if (wheelVisuals == null || i >= wheelVisuals.Length || wheelVisuals[i] == null) continue;
                wheels[i].GetWorldPose(out var pos, out var rot);
                wheelVisuals[i].position = pos;
                wheelVisuals[i].rotation = rot * wheelVisualOffset[i];
            }
            if (leanRoot != null) leanRoot.localRotation = Quaternion.Euler(0, 0, -Lean);
            if (steeringVisual != null)
                steeringVisual.localRotation = spec.isBike ? Quaternion.Euler(0, SteerAngle, 0) : Quaternion.Euler(0, 0, -SteerAngle * 12f);
        }

        void OnCollisionEnter(Collision c)
        {
            if (c.relativeVelocity.magnitude > 1.2f) OnHit?.Invoke(c);
        }

        /// <summary>Coloca el vehículo detenido en una posición y orientación.</summary>
        public void Teleport(Vector3 pos, Quaternion rot)
        {
            body.SetVelocity(Vector3.zero);
            body.angularVelocity = Vector3.zero;
            body.position = pos; body.rotation = rot;
            transform.SetPositionAndRotation(pos, rot);
            wheelRpmF = SteerAngle = Lean = shiftTimer = 0f;
            bodyPitch = bodyRoll = bodyRollV = bodyPitchV = 0f;
            lastLocalVel = bodyAccel = Vector3.zero;
            if (bodyVisual != null) bodyVisual.localRotation = bodyRest;
            for (int i = 0; i < wheels.Length; i++)
            {
                abs[i] = traction[i] = 1f;
                wheels[i].steerAngle = wheels[i].motorTorque = 0f;
                wheels[i].brakeTorque = spec.maxBrakeTorque;
            }
        }
    }
}
