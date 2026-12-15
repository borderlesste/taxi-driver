using UnityEngine;
using UnityEngine.Rendering;
using static TaxiDriver.ProceduralTextures;

namespace TaxiDriver
{
    // El retrovisor y el cuadro solo se crean al entrar por primera vez en la cabina del GT.
    public sealed class CockpitInstruments : MonoBehaviour
    {
        const int Width = 256, Height = 64;
        static readonly string[] Gears = { "R", "N", "1", "2", "3", "4", "5", "P" };
        static readonly Color32 Ink = new(8, 17, 25, 255), White = new(233, 242, 255, 255),
            Sky = new(51, 197, 250, 255), Orange = new(255, 127, 33, 255), Dim = new(53, 74, 92, 255);
        VehicleController vehicle;
        MeshRenderer screen, glass;
        Material screenMaterial, mirrorMaterial;
        Camera rear;
        RenderTexture reflection;
        Texture2D display;
        Color32[] pixels;
        float nextFrame, nextPanel;
        int speed = -1, gear = -1, rpm = -1;

        public void Bind(VehicleController owner, MeshRenderer part, bool gauge)
        {
            vehicle = owner;
            if (gauge) screen = part;
            else glass = part;
            part.shadowCastingMode = ShadowCastingMode.Off;
        }

        void Setup()
        {
            pixels = new Color32[Width * Height];
            display = new Texture2D(Width, Height, TextureFormat.RGBA32, false)
                { name = "Instrumentos", wrapMode = TextureWrapMode.Clamp };
            screenMaterial = new Material(MaterialFactory.Unlit(Color.white)) { mainTexture = display };
            screen.sharedMaterial = screenMaterial;
            reflection = new RenderTexture(384, 100, 16, RenderTextureFormat.ARGB32)
                { name = "Retrovisor", useMipMap = false };
            mirrorMaterial = new Material(MaterialFactory.Unlit(Color.white)) { mainTexture = reflection };
            glass.sharedMaterial = mirrorMaterial;
            rear = new GameObject("Vista trasera").AddComponent<Camera>();
            rear.transform.SetParent(transform, false);
            rear.transform.localPosition = new Vector3(0, 1.13f, -2.42f);
            rear.transform.localRotation = Quaternion.Euler(3f, 180f, 0);
            rear.depth = -5;
            rear.opaqueSortMode = OpaqueSortMode.FrontToBack;
            rear.targetTexture = reflection;
            rear.aspect = 3.84f;
            rear.fieldOfView = 22f;
            rear.nearClipPlane = .15f;
            rear.farClipPlane = 135f;
            rear.allowHDR = false;
            rear.allowMSAA = false;
        }

        void LateUpdate()
        {
            var cam = App.Instance.Camera;
            bool cockpit = cam != null && cam.vehicle == vehicle && cam.mode == CameraMode.Cockpit && !cam.LookingBack;
            if (!cockpit)
            {
                if (rear != null && rear.enabled) rear.enabled = false;
                if (screen.enabled) { screen.enabled = false; glass.enabled = false; }
                return;
            }
            if (rear == null) Setup();
            if (!screen.enabled)
            {
                glass.enabled = screen.enabled = true;
                nextFrame = nextPanel = 0;
            }
            // La cámara auxiliar dibuja una textura pequeña a 8 o 15 Hz. El coche y la cámara principal
            // mantienen su propio ritmo. Al pausar se conserva el último fotograma.
            rear.enabled = Time.time >= nextFrame || !reflection.IsCreated();
            if (rear.enabled) nextFrame = Time.time + (App.Settings.graphics == (int)GraphicsQuality.Low ? .125f : 1f/15f);
            if (Time.time >= nextPanel)
            {
                nextPanel = Time.time + .066f;
                RefreshPanel();
            }
        }

        void RefreshPanel()
        {
            int velocity = Mathf.Clamp(Mathf.RoundToInt(vehicle.SpeedKmh), 0, 999);
            int selected = vehicle.spec.automatic && vehicle.Mode == AutoMode.P ? 7 : vehicle.Gear + 1;
            int bars = Mathf.Clamp(Mathf.RoundToInt(vehicle.Rpm * 30f / vehicle.spec.maxRpm), 0, 30);
            if (velocity == speed && selected == gear && bars == rpm) return;
            speed = velocity;
            gear = selected;
            rpm = bars;
            FillRect(pixels, Width, 0, 0, Width, Height, Ink);
            for (int i = 0; i < 30; i++)
            {
                int x = 9 + 8*i;
                FillRect(pixels, Width, x, 48, x + 6, 59, i < rpm ? (i >= 26 ? Orange : Sky) : Dim);
            }
            DrawText(pixels, Width, "RPM", 28, 33, 2, Sky);
            DrawText(pixels, Width, speed.ToString(), 123, 26, 7, White);
            DrawText(pixels, Width, "KMH", 183, 25, 2, Sky);
            FillRect(pixels, Width, 205, 9, 207, 42, Dim);
            DrawText(pixels, Width, Gears[gear], 228, 26, 6, Orange);
            display.SetPixels32(pixels);
            display.Apply(false, false);
        }

        void OnDestroy()
        {
            if (rear != null) { rear.enabled = false; rear.targetTexture = null; }
            if (reflection != null) { reflection.Release(); Destroy(reflection); }
            if (display != null) Destroy(display);
            if (screenMaterial != null) Destroy(screenMaterial);
            if (mirrorMaterial != null) Destroy(mirrorMaterial);
        }
    }
}
