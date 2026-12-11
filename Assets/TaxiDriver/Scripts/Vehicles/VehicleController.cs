using System;
using UnityEngine;

namespace TaxiDriver
{
    public enum AutoMode { P, R, N, D }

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
        float wheelbase = 2.6f;
        float[] abs;              // factor de ABS por rueda (1 = freno completo)
        const float MaxLateralAccel = 8.0f;   // m/s², agarre de un neumático de calle en asfalto seco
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
            body.SetDamping(0.02f, 0.15f);
            if (s.isBike) body.constraints = RigidbodyConstraints.FreezeRotationZ;
            // Paso de física más fino: con 50 Hz las ruedas vibran y la dirección responde a saltos
            if (Time.fixedDeltaTime > 0.0101f) Time.fixedDeltaTime = 0.01f;
            foreach (var w in wheels)
            {
                if (w == null) continue;
                w.ConfigureVehicleSubsteps(5f, 12, 15);
            }
            // Batalla (distancia entre ejes) para la dirección y el control de estabilidad
            float zf = 0f, zr = 0f; int nf = 0, nr = 0;
            for (int i = 0; i < wheels.Length; i++)
            {
                float z = transform.InverseTransformPoint(wheels[i].transform.position).z;
                if (rearWheel[i]) { zr += z; nr++; } else { zf += z; nf++; }
            }
            wheelbase = (nf > 0 && nr > 0) ? Mathf.Max(1.2f, zf / nf - zr / nr) : 2.6f;
            abs = new float[wheels.Length];
            for (int i = 0; i < abs.Length; i++) abs[i] = 1f;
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
            // Cambiar entre marcha adelante/atrás o a P solo casi detenido
            bool needStop = (m == AutoMode.P) || (m == AutoMode.R && Mode == AutoMode.D) || (m == AutoMode.D && Mode == AutoMode.R);
            if (needStop && Mathf.Abs(ForwardSpeed) > 1.0f) return;
            Mode = m;
            Gear = m == AutoMode.D ? 1 : m == AutoMode.R ? -1 : 0;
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
            if (g == -1 && ForwardSpeed > 1.5f) return;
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

            float speed = body.GetVelocity().magnitude;
            float fwd = ForwardSpeed;

            // Dirección: menos ángulo a más velocidad
            float maxSteer = Mathf.Lerp(spec.maxSteerLow, spec.maxSteerHigh, Mathf.InverseLerp(3f, 30f, speed));
            if (!spec.isBike && speed > 1f)
            {
                // Con el volante a tope el coche toma la curva más cerrada que permite el agarre,
                // en lugar de girar las ruedas de golpe y hacer trompo (como la dirección asistida de un coche real).
                float gripSteer = Mathf.Atan(wheelbase * MaxLateralAccel / (speed * speed)) * Mathf.Rad2Deg;
                maxSteer = Mathf.Clamp(gripSteer * 1.15f, 3f, spec.maxSteerLow);
            }
            float targetSteer = inp.steer * maxSteer;
            SteerAngle = Mathf.MoveTowards(SteerAngle, targetSteer, (spec.isBike ? 120f : 160f) * dt);

            // Ruedas: velocidad media de las motrices
            float wheelRpm = 0; int driven = 0;
            for (int i = 0; i < wheels.Length; i++)
                if (driveWheel[i]) { wheelRpm += wheels[i].rpm; driven++; }
            if (driven > 0) wheelRpm /= driven;

            // Caja automática: cambios según rpm y acelerador
            if (spec.automatic && EngineOn && Mode == AutoMode.D)
            {
                shiftTimer -= dt;
                if (shiftTimer <= 0f)
                {
                    float up = Mathf.Lerp(2300f, 5600f, inp.throttle);
                    float down = Mathf.Lerp(1150f, 3000f, inp.throttle);
                    float coupledRpm = Mathf.Abs(wheelRpm * spec.gearRatios[Mathf.Max(0, Gear - 1)] * spec.finalDrive);
                    if (coupledRpm > up && Gear < MaxGear) { Gear++; shiftTimer = 0.6f; OnShift?.Invoke(); }
                    else if (coupledRpm < down && Gear > 1) { Gear--; shiftTimer = 0.6f; OnShift?.Invoke(); }
                }
            }

            float ratio = Gear > 0 ? spec.gearRatios[Gear - 1] : Gear < 0 ? -spec.reverseRatio : 0f;
            float totalRatio = ratio * spec.finalDrive;
            float coupledW = wheelRpm * totalRatio * RpmToRad;   // velocidad del motor si el embrague estuviera acoplado

            // Embrague: manual por el jugador; automático = convertidor de par simplificado
            float engagement;
            if (spec.automatic)
            {
                float rpmNow = engineW / RpmToRad;
                engagement = (shiftTimer > 0.35f) ? 0.15f : 0.08f + 0.92f * Mathf.Clamp01((rpmNow - spec.idleRpm * 0.95f) / 1400f);
                if (Mode == AutoMode.P || Mode == AutoMode.N) engagement = 0f;
            }
            else
            {
                engagement = 1f - Mathf.Clamp01(inp.clutch);
                engagement = engagement * engagement; // punto de fricción progresivo
            }
            if (Gear == 0 || !EngineOn && spec.automatic) engagement = 0f;
            ClutchEngagement = engagement;

            float throttle = Mathf.Clamp01(inp.throttle);
            float clutchTorque = 0f;
            if (EngineOn)
            {
                float rpm = engineW / RpmToRad;
                // Ralentí: la centralita abre gas para mantener el ralentí
                float idleAssist = Mathf.Clamp01((spec.idleRpm - rpm) / 250f + 0.12f) * (rpm < spec.idleRpm * 1.15f ? 1f : 0f);
                float effThrottle = Mathf.Max(throttle, idleAssist * 0.6f);   // anticalado: la centralita sostiene el ralentí al soltar el embrague
                if (rpm > spec.maxRpm) effThrottle = 0f; // corte de inyección
                float engineT = spec.torqueCurve.Evaluate(rpm) * effThrottle - (spec.engineFriction + rpm * spec.engineFriction * 0.00035f);

                // Embrague con deslizamiento, limitado para no oscilar
                float slip = engineW - coupledW;
                float cap = spec.clutchCapacity * engagement;
                float equalize = Mathf.Abs(slip) * spec.engineInertia / dt * 0.5f;
                clutchTorque = Mathf.Sign(slip) * Mathf.Min(cap, equalize + Mathf.Abs(engineT) * engagement);
                if (engagement <= 0.001f) clutchTorque = 0f;

                engineW += (engineT - clutchTorque) / spec.engineInertia * dt;
                engineW = Mathf.Max(engineW, 0f);
                if (engagement > 0.98f) engineW = Mathf.Lerp(engineW, Mathf.Max(coupledW, 0f), 0.5f);

                // La caja automática nunca cala
                if (spec.automatic) engineW = Mathf.Max(engineW, spec.idleRpm * 0.6f * RpmToRad);
                // Calado: rpm demasiado bajas con marcha metida
                if (engineW / RpmToRad < spec.idleRpm * 0.38f)
                {
                    EngineOn = false;
                    engineW = 0f;
                    if (!spec.automatic) OnStall?.Invoke();
                }
            }
            else
            {
                engineW = Mathf.MoveTowards(engineW, 0f, 4000f * RpmToRad * dt);
                // Motor apagado con marcha metida actúa como freno
                if (Gear != 0 && engagement > 0.5f && !spec.automatic) clutchTorque = -Mathf.Clamp(coupledW * 2f, -spec.clutchCapacity, spec.clutchCapacity) * engagement;
            }
            Rpm = engineW / RpmToRad;

            float wheelTorque = clutchTorque * totalRatio * spec.drivetrainEfficiency;
            float brake = Mathf.Clamp01(inp.brake);
            bool parked = spec.automatic && Mode == AutoMode.P;

            for (int i = 0; i < wheels.Length; i++)
            {
                var w = wheels[i];
                if (steerWheel[i]) w.steerAngle = SteerAngle;
                bool grounded = w.GetGroundHit(out var hit);
                float slipF = grounded ? hit.forwardSlip : 0f;

                // Control de tracción suave: si la rueda motriz patina mucho se recorta el par
                float tq = driveWheel[i] && driven > 0 ? wheelTorque / driven : 0f;
                if (grounded && Mathf.Abs(slipF) > 0.45f && Mathf.Sign(slipF) == Mathf.Sign(tq))
                    tq *= Mathf.Clamp01(1f - (Mathf.Abs(slipF) - 0.45f) * 2.5f);
                w.motorTorque = tq;

                // ABS: suelta el freno de la rueda que se bloquea, para seguir pudiendo girar al frenar
                float slipB = grounded && brake > 0.05f && speed > 2f ? -slipF * Mathf.Sign(fwd) : 0f;
                abs[i] = slipB > 0.35f ? Mathf.MoveTowards(abs[i], 0.35f, dt * 12f) : Mathf.MoveTowards(abs[i], 1f, dt * 6f);
                float bt = brake * spec.maxBrakeTorque * (rearWheel[i] ? 0.45f : 0.75f) * abs[i];
                if ((inp.handbrake || parked) && rearWheel[i]) bt = Mathf.Max(bt, spec.handbrakeTorque);
                if (parked) bt = Mathf.Max(bt, spec.handbrakeTorque);
                w.brakeTorque = bt;
            }

            // Resistencia aerodinámica y de rodadura
            var v = body.GetVelocity();
            if (speed > 0.05f)
            {
                var drag = -v.normalized * (spec.dragCoefficient * speed * speed + (speed > 0.3f ? spec.rollingResistance : 0f));
                body.AddForce(drag);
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
                body.AddForce(-transform.right * lateral * spec.mass * 2.5f);
            }
            else
            {
                AntiRoll(0, 1, 14000f);
                AntiRoll(2, 3, 10000f);
                StabilityControl(fwd, speed, dt);
                // Un poco de carga aerodinámica para que no flote a velocidad
                body.AddForce(-transform.up * speed * speed * 1.2f);
            }
        }

        /// <summary>
        /// Control de estabilidad (ESP) sencillo: si el coche gira sobre sí mismo más de lo que pide el volante
        /// (derrape o trompo), aplica un par que lo corrige. Todos los coches modernos lo llevan.
        /// </summary>
        void StabilityControl(float fwd, float speed, float dt)
        {
            if (speed < 3f || wheels.Length < 4) return;
            bool anyGround = false;
            foreach (var w in wheels) if (w.isGrounded) { anyGround = true; break; }
            if (!anyGround) return;
            float expected = fwd * Mathf.Tan(SteerAngle * Mathf.Deg2Rad) / wheelbase;   // rad/s (modelo de bicicleta)
            expected = Mathf.Clamp(expected, -MaxLateralAccel / speed, MaxLateralAccel / speed);
            float actual = Vector3.Dot(body.angularVelocity, transform.up);
            float err = actual - expected;
            if (Mathf.Abs(err) < 0.08f) return;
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
            foreach (var w in wheels) { w.motorTorque = 0; w.brakeTorque = spec.maxBrakeTorque; }
        }
    }
}
