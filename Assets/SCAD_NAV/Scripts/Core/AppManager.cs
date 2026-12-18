using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using SCADNav.Managers;
using SCADNav.CameraPreview;
using SCADNav.UI;
using SCADNav.UI.Screens;

namespace SCADNav.Core
{
    /// <summary>
    /// Composition root. Creates every manager, loads data, builds the UI and routes Android back presses.
    /// One instance lives for the whole app session (DontDestroyOnLoad).
    /// </summary>
    [DefaultExecutionOrder(-1000)]
    public class AppManager : MonoBehaviour
    {
        public const string Version = "1.0.39";

        public static AppManager Instance { get; private set; }

        public static SettingsManager Settings { get; private set; }
        public static DestinationManager Destinations { get; private set; }
        public static MapManager Map { get; private set; }
        public static FavoritesManager Favorites { get; private set; }
        public static HistoryManager History { get; private set; }
        public static SearchManager Search { get; private set; }
        public static ScheduleManager Schedule { get; private set; }
        public static NavigationManager Navigation { get; private set; }
        public static PermissionManager Permissions { get; private set; }
        public static HapticsManager Haptics { get; private set; }
        public static CloudAccountService CloudAccount { get; private set; }
        public static CloudPlaceService CloudPlaces { get; private set; }
        public static CameraManager Camera { get; private set; }
        public static ScreenManager Screens { get; private set; }

        /// <summary>Raised with true when the app is paused/backgrounded, false when resumed.</summary>
        public static event Action<bool> PauseChanged;

        static readonly Queue<Action> MainThreadQueue = new Queue<Action>();
        static readonly object QueueLock = new object();

        /// <summary>Ensures the app exists even if the scene in Build Settings is empty.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoBootstrap()
        {
            if (FindObjectOfType<AppManager>() == null)
                new GameObject("SCAD NAV App").AddComponent<AppManager>();
        }

        public static void RunOnMainThread(Action action)
        {
            if (action == null) return;
            lock (QueueLock) MainThreadQueue.Enqueue(action);
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);

            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.Portrait;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            Input.multiTouchEnabled = true;

            EnsureCameraAndEventSystem();

            Settings = new SettingsManager();
            Destinations = new DestinationManager();
            Map = new MapManager();
            Favorites = new FavoritesManager();
            History = new HistoryManager();
            Search = new SearchManager(Destinations);
            Schedule = new ScheduleManager();
            Permissions = new PermissionManager();
            Haptics = new HapticsManager(Settings);
            Navigation = new NavigationManager(Map, Settings, History);
            Camera = gameObject.AddComponent<CameraManager>();

            Destinations.Load();
            Map.Load();
            Map.ApplyCustomClassrooms(Destinations.CustomClassrooms);
            Destinations.Changed += () => { Map.ApplyCustomClassrooms(Destinations.CustomClassrooms); };
            Favorites.Load();
            History.Load();
            Search.Load();
            Schedule.Load();
            GuideSpeech.Initialize();

            CloudAccount = CloudAccountService.Create(transform);
            CloudPlaces = CloudPlaceService.Create(transform);
            Favorites.Changed += () => { if (CloudAccount != null) CloudAccount.ScheduleSync(); };
            History.Changed += () => { if (CloudAccount != null) CloudAccount.ScheduleSync(); };
            Search.Changed += () => { if (CloudAccount != null) CloudAccount.ScheduleSync(); };
            Settings.Changed += () => { if (CloudAccount != null) CloudAccount.ScheduleSync(); };

            ThemeManager.Apply(Settings.Theme);
            Settings.Changed += () =>
            {
                if (ThemeManager.Mode != Settings.Theme) ThemeManager.Apply(Settings.Theme);
            };

            var root = UIRoot.Create(transform);
            Screens = new ScreenManager(root);
            Screens.SetRoot(ScreenId.Splash, null);
        }

        void EnsureCameraAndEventSystem()
        {
            if (UnityEngine.Camera.main == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                var cam = camGo.AddComponent<UnityEngine.Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.orthographic = true;
                cam.cullingMask = 0;     // UI is Screen Space - Overlay; the camera only clears the screen
                DontDestroyOnLoad(camGo);
            }
            if (FindObjectOfType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<EventSystem>();
                es.AddComponent<StandaloneInputModule>();
                DontDestroyOnLoad(es);
            }
        }

        /// <summary>Called by the Android QR bridge; only the two campus entrance QR codes are supported.</summary>
        public void OnQrScanned(string rawValue)
        {
            RunOnMainThread(() => ResolveQrValue(rawValue));
        }

        public void OnQrScanError(string error)
        {
            RunOnMainThread(() => Overlays.Toast(string.IsNullOrEmpty(error) ? "QR scanner unavailable on this device" : error, "qr_code_scanner"));
        }

        void ResolveQrValue(string rawValue)
        {
            if (string.IsNullOrWhiteSpace(rawValue)) return;
            string value = rawValue.Trim();
            foreach (var prefix in new[] { "SCADNAV:", "SCADNAV|", "scadnav://", "START:" })
                if (value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) { value = value.Substring(prefix.Length).Trim(); break; }

            foreach (var point in Map.StartPoints)
            {
                if (string.IsNullOrEmpty(point.qrValue)) continue;
                if (string.Equals(value, point.qrValue, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(value, point.id, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(value, point.nodeId, StringComparison.OrdinalIgnoreCase))
                {
                    Navigation.SetStartPoint(point.id);
                    Screens.SwitchTab(ScreenId.Home);
                    if (point.id == "start_scad_entrance" || point.id == "start_sclas_entrance")
                    {
                        string prefix = point.id == "start_scad_entrance" ? "start_scad" : "start_sclas";
                        var items = new List<Overlays.SheetItem>
                        {
                            new Overlays.SheetItem { icon = "arrow_forward", title = "Entrance Slide (Ramp · 4.85 m)",
                                subtitle = "Start navigation from the entrance slide",
                                onPick = () => { Navigation.SetStartPoint(prefix + "_slide"); Overlays.Toast("Starting from entrance slide", "my_location"); } },
                            new Overlays.SheetItem { icon = "stairs", title = "Entrance Steps (1.6 m)",
                                subtitle = "Start navigation from the entrance steps",
                                onPick = () => { Navigation.SetStartPoint(prefix + "_steps"); Overlays.Toast("Starting from entrance steps", "my_location"); } },
                        };
                        Overlays.Sheet(point.label, items, "Choose whether you are taking the entrance slide or steps.");
                    }
                    else
                    {
                        Overlays.Toast("Checkpoint set: " + point.label, "my_location");
                    }
                    return;
                }
            }

            Overlays.Toast("Only the SCAD Entrance and SCLAS Entrance QR codes are supported. Choose stairs or lifts manually.", "error_outline");
        }

        void Update()
        {
            while (true)
            {
                Action next = null;
                lock (QueueLock)
                {
                    if (MainThreadQueue.Count > 0) next = MainThreadQueue.Dequeue();
                }
                if (next == null) break;
                try { next(); }
                catch (Exception e) { Debug.LogException(e); }
            }

            // Android system back button / gesture maps to Escape.
            if (Input.GetKeyDown(KeyCode.Escape) && Screens != null)
            {
                if (!Screens.HandleBack()) MoveTaskToBack();
            }
        }

        void OnApplicationPause(bool paused)
        {
            if (PauseChanged != null) PauseChanged(paused);
        }

        void OnApplicationFocus(bool focus)
        {
            // Returning from Android Settings after granting the camera permission.
            if (focus && Screens != null) Screens.NotifyFocusRegained();
        }

        static void MoveTaskToBack()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                    activity.Call<bool>("moveTaskToBack", true);
            }
            catch (Exception) { Application.Quit(); }
#endif
        }
    }
}
