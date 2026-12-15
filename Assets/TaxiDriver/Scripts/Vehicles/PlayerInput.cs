using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TaxiDriver
{
    /// <summary>Estado de los controles táctiles del HUD (los escribe la interfaz).</summary>
    public static class TouchControls
    {
        public static float wheel;      // -1..1 volante táctil
        public static bool throttle, brake, clutch, handbrake;
        public static float throttleAmount = 1f;
        public static float brakeAmount = 1f;
        public static void Reset() { wheel = 0; throttle = brake = clutch = handbrake = false; throttleAmount = 1f; brakeAmount = 1f; }
    }

    /// <summary>Combina teclado (pruebas en el editor), controles táctiles e inclinación en una DriveInput.</summary>
    public class PlayerInput : MonoBehaviour
    {
        public VehicleController vehicle;
        public DriveCamera cam;
        float steer, throttle, brake, clutch;
        float tiltZero;
        float neutralDelay;
        ScreenOrientation tiltOrientation;

        void OnEnable()
        {
            neutralDelay = 0.3f;
#if ENABLE_INPUT_SYSTEM
            if (Accelerometer.current != null) InputSystem.EnableDevice(Accelerometer.current);
#endif
        }

        void Update()
        {
            if (vehicle == null) return;
            float dt = Time.deltaTime;
            float kSteer = 0f, kThr = 0f, kBrk = 0f, kClu = 0f; bool kHand = false, anyKey = false;
            ReadKeyboard(ref kSteer, ref kThr, ref kBrk, ref kClu, ref kHand, ref anyKey);

            float targetSteer;
            if (anyKey && Mathf.Abs(kSteer) > 0.01f) targetSteer = kSteer;
            else if ((ControlMode)App.Settings.controlMode == ControlMode.Tilt) targetSteer = TiltSteer();
            else targetSteer = TouchControls.wheel;
            // con teclado la dirección vuelve al centro de forma progresiva
            steer = Mathf.MoveTowards(steer, targetSteer, (anyKey ? 2.5f : 14f) * dt);   // con el volante táctil, casi sin retraso

            float tThr = Mathf.Max(kThr, TouchControls.throttle ? TouchControls.throttleAmount : 0f);
            float tBrk = Mathf.Max(kBrk, TouchControls.brake ? TouchControls.brakeAmount : 0f);
            float tClu = Mathf.Max(kClu, TouchControls.clutch ? 1f : 0f);
            throttle = Mathf.MoveTowards(throttle, tThr, (tThr > throttle ? 2.2f : 4f) * dt);
            // la presión de freno sube progresivamente: un toque frena suave, mantener pulsado frena fuerte
            brake = Mathf.MoveTowards(brake, tBrk, (tBrk > brake ? (brake < 0.4f ? 1.2f : 2f) : 5f) * dt);
            // soltar el embrague poco a poco, como en la realidad
            clutch = ClutchPedal(clutch, tClu, dt);

            vehicle.input = new DriveInput { steer = steer, throttle = throttle, brake = brake, clutch = clutch, handbrake = kHand || TouchControls.handbrake };
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (test != null) RunTest();
            if (telemetry) Telemetry();
#endif
        }

        /// <summary>Pedal de embrague con botón: baja rápido y sube despacio, más despacio aún en la zona de fricción
        /// (entre el 20 % y el 75 % del recorrido), como lo suelta un conductor con cuidado.</summary>
        public static float ClutchPedal(float current, float target, float dt)
        {
            float rate = target > current ? 6f : (current > 0.15f && current < 0.8f ? 0.35f : 0.9f);
            return Mathf.MoveTowards(current, target, rate * dt);
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        // ---------- Pruebas automáticas en compilaciones de desarrollo ----------
        // Si existe <persistentDataPath>/autotest.txt, se ejecuta como guion de conducción y se borra.
        // Líneas: "<segundos> <orden> [valor]"; órdenes: throttle, brake, steer, clutch (0..1), shift (+1/-1),
        // start, mode (P/R/N/D). Los valores se mantienen hasta la siguiente orden.
        // Si existe <persistentDataPath>/telemetry, se escribe el estado en logcat (etiqueta TDTEL).
        System.Collections.Generic.List<string[]> test;
        int testIdx;
        float testT, telT;
        bool telemetry;
        DriveInput testInput;
        float clutchBtn = -1f;

        void Start()
        {
            try
            {
                string dir = Application.persistentDataPath;
                telemetry = System.IO.File.Exists(System.IO.Path.Combine(dir, "telemetry"));
                string f = System.IO.Path.Combine(dir, "autotest.txt");
                if (System.IO.File.Exists(f))
                {
                    test = new System.Collections.Generic.List<string[]>();
                    foreach (var line in System.IO.File.ReadAllLines(f))
                    {
                        var p = line.Trim().Split(new[] { ' ', '\t' }, System.StringSplitOptions.RemoveEmptyEntries);
                        if (p.Length >= 2 && !p[0].StartsWith("#")) test.Add(p);
                    }
                    System.IO.File.Delete(f);
                    telemetry = true;
                    Debug.Log("TDTEL test loaded " + test.Count + " steps");
                }
            }
            catch (System.Exception) { Debug.LogWarning("TDTEL: no se pudo leer la prueba."); }
        }

        static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);

        void RunTest()
        {
            testT += Time.deltaTime;
            while (testIdx < test.Count && F(test[testIdx][0]) <= testT)
            {
                var p = test[testIdx++];
                string v = p.Length > 2 ? p[2] : "";
                switch (p[1])
                {
                    case "throttle": testInput.throttle = F(v); break;
                    case "brake": testInput.brake = F(v); break;
                    case "steer": testInput.steer = F(v); break;
                    case "clutch": testInput.clutch = F(v); clutchBtn = -1f; break;
                    case "clutchbtn": clutchBtn = F(v); break;   // como el botón: 1 pisar, 0 soltar
                    case "start": vehicle.TryStartEngine(); break;
                    case "shift": vehicle.input = testInput; vehicle.ShiftManual((int)F(v)); break;
                    case "mode": vehicle.SetAutoMode((AutoMode)System.Enum.Parse(typeof(AutoMode), v)); break;
                    case "end": test = null; return;
                }
                Debug.Log("TDTEL step " + testIdx + " t=" + testT.ToString("F2"));
            }
            if (clutchBtn >= 0f) testInput.clutch = ClutchPedal(testInput.clutch, clutchBtn, Time.deltaTime);
            vehicle.input = testInput;
        }

        void Telemetry()
        {
            telT += Time.deltaTime;
            if (telT < 0.25f) return;
            telT = 0f;
            var v = vehicle;
            var rb = v.body;
            var vel = rb.GetVelocity();
            float lat = Vector3.Dot(vel, v.transform.right);
            float yaw = Vector3.Dot(rb.angularVelocity, v.transform.up);
            var e = v.transform.eulerAngles;
            string slips = "";
            foreach (var w in v.wheels)
            {
                if (w.GetGroundHit(out var h)) slips += h.forwardSlip.ToString("F2") + "/" + h.sidewaysSlip.ToString("F2") + " ";
                else slips += "air ";
            }
            Debug.Log(string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "TDTEL kmh={0:F1} fwd={1:F2} lat={2:F2} yaw={3:F2} rpm={4:F0} gear={5} on={6} clu={7:F2} thr={8:F2} brk={9:F2} steerIn={10:F2} steerDeg={11:F1} pitch={12:F1} roll={13:F1} y={14:F2} slips={15}",
                v.SpeedKmh, v.ForwardSpeed, lat, yaw, v.Rpm, v.Gear, v.EngineOn, v.ClutchEngagement, v.input.throttle, v.input.brake, v.input.steer, v.SteerAngle,
                Mathf.DeltaAngle(0, e.x), Mathf.DeltaAngle(0, e.z), v.transform.position.y, slips));
        }

#endif

        public void CalibrateTilt()
        {
            tiltOrientation = Screen.orientation;
            tiltZero = RawTilt();
            neutralDelay = 0f;
        }

        // Proyectar la gravedad sobre el eje lateral. Atan2(y,x) amplificaba el
        // ruido con el teléfono sobre una mesa, donde ambos valores rondan cero.
        public static float Roll(Vector3 gravity)
        {
            if (gravity.sqrMagnitude < 0.01f) return 0f;
            return Mathf.Atan2(gravity.x, Mathf.Sqrt(gravity.y * gravity.y + gravity.z * gravity.z)) * Mathf.Rad2Deg;
        }

        float RawTilt()
        {
            Vector3 a;
#if ENABLE_INPUT_SYSTEM
            a = Accelerometer.current != null ? Accelerometer.current.acceleration.ReadValue() : Vector3.zero;
#elif ENABLE_LEGACY_INPUT_MANAGER
            a = Input.acceleration;
#else
            a = Vector3.zero;
#endif
            return Roll(a);
        }

        float TiltSteer()
        {
            if (Screen.width < Screen.height) { neutralDelay = 0.3f; return 0f; }
            if (tiltOrientation != Screen.orientation)
            {
                tiltOrientation = Screen.orientation;
                neutralDelay = 0.3f;
            }
            if (neutralDelay > 0f)
            {
                neutralDelay -= Time.unscaledDeltaTime;
                if (neutralDelay <= 0f) CalibrateTilt();
                return 0f;
            }
            float ang = Mathf.DeltaAngle(tiltZero, RawTilt());
            float range = 32f / Mathf.Max(0.3f, App.Settings.tiltSensitivity);
            const float deadZone = 1.7f;
            return Mathf.Sign(ang) * Mathf.Clamp01((Mathf.Abs(ang) - deadZone) / (range - deadZone));
        }

        void ReadKeyboard(ref float s, ref float t, ref float b, ref float c, ref bool h, ref bool any)
        {
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k == null) return;
            if (k.leftArrowKey.isPressed || k.aKey.isPressed) s -= 1f;
            if (k.rightArrowKey.isPressed || k.dKey.isPressed) s += 1f;
            if (k.upArrowKey.isPressed || k.wKey.isPressed) t = 1f;
            if (k.downArrowKey.isPressed || k.sKey.isPressed) b = 1f;
            if (k.leftShiftKey.isPressed) c = 1f;
            if (k.spaceKey.isPressed) h = true;
            any = k.anyKey.isPressed;
            if (k.eKey.wasPressedThisFrame) vehicle.ShiftManual(1);
            if (k.qKey.wasPressedThisFrame) vehicle.ShiftManual(-1);
            if (k.zKey.wasPressedThisFrame) vehicle.SetIndicator(-1);
            if (k.xKey.wasPressedThisFrame) vehicle.SetIndicator(1);
            if (k.iKey.wasPressedThisFrame) vehicle.TryStartEngine();
            if (k.cKey.wasPressedThisFrame && cam != null) cam.NextMode();
            if (k.digit1Key.wasPressedThisFrame) vehicle.SetAutoMode(AutoMode.P);
            if (k.digit2Key.wasPressedThisFrame) vehicle.SetAutoMode(AutoMode.R);
            if (k.digit3Key.wasPressedThisFrame) vehicle.SetAutoMode(AutoMode.N);
            if (k.digit4Key.wasPressedThisFrame) vehicle.SetAutoMode(AutoMode.D);
#elif ENABLE_LEGACY_INPUT_MANAGER
            if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) s -= 1f;
            if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) s += 1f;
            if (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W)) t = 1f;
            if (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)) b = 1f;
            if (Input.GetKey(KeyCode.LeftShift)) c = 1f;
            if (Input.GetKey(KeyCode.Space)) h = true;
            any = Input.anyKey;
            if (Input.GetKeyDown(KeyCode.E)) vehicle.ShiftManual(1);
            if (Input.GetKeyDown(KeyCode.Q)) vehicle.ShiftManual(-1);
            if (Input.GetKeyDown(KeyCode.Z)) vehicle.SetIndicator(-1);
            if (Input.GetKeyDown(KeyCode.X)) vehicle.SetIndicator(1);
            if (Input.GetKeyDown(KeyCode.I)) vehicle.TryStartEngine();
            if (Input.GetKeyDown(KeyCode.C) && cam != null) cam.NextMode();
            if (Input.GetKeyDown(KeyCode.Alpha1)) vehicle.SetAutoMode(AutoMode.P);
            if (Input.GetKeyDown(KeyCode.Alpha2)) vehicle.SetAutoMode(AutoMode.R);
            if (Input.GetKeyDown(KeyCode.Alpha3)) vehicle.SetAutoMode(AutoMode.N);
            if (Input.GetKeyDown(KeyCode.Alpha4)) vehicle.SetAutoMode(AutoMode.D);
#endif
        }
    }
}
