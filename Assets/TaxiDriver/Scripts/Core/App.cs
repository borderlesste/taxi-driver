using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace TaxiDriver
{
    /// <summary>
    /// Punto de entrada. Se crea solo al cargar cualquier escena: carga datos, genera la ciudad, la cámara y la interfaz,
    /// y coordina el paso entre menús (vertical) y conducción (horizontal).
    /// </summary>
    public class App : MonoBehaviour
    {
        public static App Instance { get; private set; }
        public static PlayerData Settings => SaveSystem.Data;

        public DriveCamera Camera { get; private set; }
        public UIRoot UI { get; private set; }
        public LessonRunner Runner { get; private set; }
        public PlayerInput Input { get; private set; }
        public LessonResult LastResult { get; private set; }
        public bool Paused { get; private set; }
        int lessonsSinceAd;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (Instance != null) return;
            var go = new GameObject("Taxi-Driver App");
            DontDestroyOnLoad(go);
            go.AddComponent<App>();
        }

        void Awake()
        {
            Instance = this;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            SaveSystem.Load();
            Loc.SetLanguage(string.IsNullOrEmpty(Settings.language) ? Loc.SystemLanguage() : Settings.language);
            EngineAudio.Muted = !Settings.sound;
            AudioListener.volume = Settings.sound ? 1f : 0f;
        }

        void Start()
        {
            SetPortrait(true);
            var q = (GraphicsQuality)Settings.graphics;
            // quitar cámaras de la escena (el proyecto usa la suya)
            foreach (var c in FindObjectsByType<UnityEngine.Camera>(FindObjectsSortMode.None)) if (c.GetComponent<DriveCamera>() == null) c.gameObject.SetActive(false);
            EnvironmentSetup.Apply(q);
            CityBuilder.Build(q);
            Camera = DriveCamera.Create(q);
            DontDestroyOnLoad(Camera.gameObject);
            AdsService.Init();
            PurchaseService.Init();
            UI = UIRoot.Create();
            if (Application.internetReachability == NetworkReachability.NotReachable) UI.Go(new OfflineScreen());
            else UI.Go(Settings.onboardingDone ? (UIScreen)new HomeScreen() : new WelcomeScreen());
        }

        public static void SetPortrait(bool portrait)
        {
            if (portrait)
            {
                Screen.autorotateToPortrait = true; Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = false; Screen.autorotateToLandscapeRight = false;
                Screen.orientation = ScreenOrientation.Portrait;
            }
            else
            {
                Screen.autorotateToPortrait = false; Screen.autorotateToPortraitUpsideDown = false;
                Screen.autorotateToLandscapeLeft = true; Screen.autorotateToLandscapeRight = true;
                Screen.orientation = ScreenOrientation.LandscapeLeft;
                Screen.orientation = ScreenOrientation.AutoRotation;
            }
        }

        // ---------- lecciones ----------

        public void StartLesson(LessonDef lesson)
        {
            EndLessonObjects();
            SetPortrait(false);
            AdsService.HideBanner();
            Time.timeScale = 1f; Paused = false;
            TouchControls.Reset();
            var q = (GraphicsQuality)Settings.graphics;
            Runner = LessonRunner.Begin(lesson, SaveSystem.Vehicle, q);
            Runner.OnFinished += OnLessonFinished;
            Input = Runner.gameObject.AddComponent<PlayerInput>();
            Input.vehicle = Runner.Vehicle;
            Input.cam = Camera;
            Input.CalibrateTilt();
            Camera.mode = CameraMode.Chase;
            Camera.Follow(Runner.Vehicle);
            UI.Go(new HudScreen());
        }

        void OnLessonFinished(LessonResult r)
        {
            if (r.lesson.kind == LessonKind.FreeDrive) { QuitLesson(); return; }
            LastResult = r;
            if (!r.aborted || r.penalties.Count > 0) SaveSystem.RecordAttempt(r.lesson.id, r.vehicle, r.score);
            if (r.passed && r.lesson.kind == LessonKind.Exam)
            {
                Settings.certificates.Add((int)r.vehicle + "|" + System.DateTime.Now.ToString("yyyy-MM-dd") + "|" + r.score);
                SaveSystem.Save();
            }
            Invoke(nameof(ShowResult), 1.2f);
        }

        void ShowResult()
        {
            EndLessonObjects();
            SetPortrait(true);
            lessonsSinceAd++;
            var res = new ResultScreen(LastResult);
            if (!Settings.adsRemoved && lessonsSinceAd >= 2)
            {
                lessonsSinceAd = 0;
                AdsService.ShowInterstitial(() => UI.Go(res));
            }
            else UI.Go(res);
        }

        public void RestartLesson()
        {
            var l = Runner != null ? Runner.Lesson : LastResult?.lesson;
            if (l != null) StartLesson(l);
        }

        public void QuitLesson()
        {
            if (Runner != null && Runner.Running)
            {
                Runner.OnFinished -= OnLessonFinished;
                Runner.Finish(true);
            }
            EndLessonObjects();
            SetPortrait(true);
            UI.Go(new HomeScreen());
        }

        void EndLessonObjects()
        {
            CancelInvoke(nameof(ShowResult));
            Time.timeScale = 1f; Paused = false;
            AudioListener.pause = false;
            if (Runner != null) Destroy(Runner.gameObject);
            Runner = null; Input = null;
            TrafficManager.Clear();
            TrafficCar.PlayerVehicle = null;
            if (Camera != null) Camera.Follow(null);
        }

        public void SetPaused(bool p)
        {
            Paused = p;
            Time.timeScale = p ? 0f : 1f;
            AudioListener.pause = p;
        }

        public void ApplyGraphics()
        {
            var q = (GraphicsQuality)Settings.graphics;
            EnvironmentSetup.Apply(q);
            if (Camera != null) PostFX.SetupCamera(Camera.cam, q, Camera.mode == CameraMode.Orbit && UI.Current is not GarageScreen);
        }

        void Update()
        {
            if (BackPressed() && UI != null) UI.Back();
        }

        static bool BackPressed()
        {
#if ENABLE_INPUT_SYSTEM
            return Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
#elif ENABLE_LEGACY_INPUT_MANAGER
            return UnityEngine.Input.GetKeyDown(KeyCode.Escape);
#else
            return false;
#endif
        }

        void OnApplicationPause(bool pause)
        {
            if (pause && Runner != null && Runner.Running && !Paused) UI.ShowPause();
            if (pause) SaveSystem.Save();
        }
    }
}
