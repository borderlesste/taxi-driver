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
        public static void Reset() { wheel = 0; throttle = brake = clutch = handbrake = false; throttleAmount = 1f; }
    }

    /// <summary>Combina teclado (pruebas en el editor), controles táctiles e inclinación en una DriveInput.</summary>
    public class PlayerInput : MonoBehaviour
    {
        public VehicleController vehicle;
        public DriveCamera cam;
        float steer, throttle, brake, clutch;
        float tiltZero;

        void OnEnable()
        {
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
            steer = Mathf.MoveTowards(steer, targetSteer, (anyKey ? 2.5f : 8f) * dt);

            float tThr = Mathf.Max(kThr, TouchControls.throttle ? TouchControls.throttleAmount : 0f);
            float tBrk = Mathf.Max(kBrk, TouchControls.brake ? 1f : 0f);
            float tClu = Mathf.Max(kClu, TouchControls.clutch ? 1f : 0f);
            throttle = Mathf.MoveTowards(throttle, tThr, (tThr > throttle ? 2.2f : 4f) * dt);
            brake = Mathf.MoveTowards(brake, tBrk, (tBrk > brake ? 3f : 5f) * dt);
            // soltar el embrague poco a poco, como en la realidad
            clutch = Mathf.MoveTowards(clutch, tClu, (tClu > clutch ? 6f : 1.1f) * dt);

            vehicle.input = new DriveInput { steer = steer, throttle = throttle, brake = brake, clutch = clutch, handbrake = kHand || TouchControls.handbrake };
        }

        public void CalibrateTilt() => tiltZero = RawTilt();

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
            if (a.sqrMagnitude < 0.01f) return 0f;
            float ang = Screen.orientation == ScreenOrientation.LandscapeRight
                ? Mathf.Atan2(a.y, a.x) * Mathf.Rad2Deg
                : Mathf.Atan2(-a.y, -a.x) * Mathf.Rad2Deg;
            return ang;
        }

        float TiltSteer()
        {
            float ang = Mathf.DeltaAngle(tiltZero, RawTilt());
            float range = 32f / Mathf.Max(0.3f, App.Settings.tiltSensitivity);
            return Mathf.Clamp(ang / range, -1f, 1f);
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
