using System;
using UnityEngine;
#if UNITY_ANDROID
using UnityEngine.Android;
#endif

namespace SCADNav.Managers
{
    public enum PermissionState { Granted, Denied, DeniedPermanently }

    /// <summary>
    /// Runtime camera permission. Only CAMERA is ever requested, and only when the user starts
    /// camera navigation. Callbacks are marshalled back to Unity's main thread.
    /// </summary>
    public class PermissionManager
    {
        const string KeyDeniedForever = "scadnav.camera_denied_forever";
        bool _requestInFlight;
        bool _microphoneRequestInFlight;

        public bool HasCamera
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.Camera);
#else
                return true;
#endif
            }
        }

        /// <summary>Best-known current state without prompting.</summary>
        public PermissionState CameraState
        {
            get
            {
                if (HasCamera)
                {
                    PlayerPrefs.DeleteKey(KeyDeniedForever);
                    return PermissionState.Granted;
                }
                return PlayerPrefs.GetInt(KeyDeniedForever, 0) == 1 ? PermissionState.DeniedPermanently : PermissionState.Denied;
            }
        }

        public void RequestCamera(Action<PermissionState> onResult)
        {
            if (HasCamera)
            {
                onResult(PermissionState.Granted);
                return;
            }
#if UNITY_ANDROID && !UNITY_EDITOR
            if (_requestInFlight) return;
            _requestInFlight = true;
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => Finish(onResult, PermissionState.Granted);
            callbacks.PermissionDenied += _ => Finish(onResult, PermissionState.Denied);
#pragma warning disable 618 // obsolete in Unity 6 but still raised; kept for 2022.3
            callbacks.PermissionDeniedAndDontAskAgain += _ => Finish(onResult, PermissionState.DeniedPermanently);
#pragma warning restore 618
#if UNITY_6000_0_OR_NEWER
            callbacks.PermissionRequestDismissed += _ => Finish(onResult, PermissionState.Denied);
#endif
            Permission.RequestUserPermission(Permission.Camera, callbacks);
#else
            onResult(PermissionState.Granted);
#endif
        }

        /// <summary>Requests microphone access only when the user starts Hopper voice search.</summary>
        public void RequestMicrophone(Action<PermissionState> onResult)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Permission.HasUserAuthorizedPermission(Permission.Microphone))
            {
                if (onResult != null) onResult(PermissionState.Granted);
                return;
            }
            if (_microphoneRequestInFlight) return;
            _microphoneRequestInFlight = true;
            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ => FinishMicrophone(onResult, PermissionState.Granted);
            callbacks.PermissionDenied += _ => FinishMicrophone(onResult, PermissionState.Denied);
#pragma warning disable 618
            callbacks.PermissionDeniedAndDontAskAgain += _ => FinishMicrophone(onResult, PermissionState.DeniedPermanently);
#pragma warning restore 618
#if UNITY_6000_0_OR_NEWER
            callbacks.PermissionRequestDismissed += _ => FinishMicrophone(onResult, PermissionState.Denied);
#endif
            Permission.RequestUserPermission(Permission.Microphone, callbacks);
#else
            if (onResult != null) onResult(PermissionState.Granted);
#endif
        }

        void FinishMicrophone(Action<PermissionState> onResult, PermissionState state)
        {
            Core.AppManager.RunOnMainThread(() =>
            {
                _microphoneRequestInFlight = false;
                if (onResult != null) onResult(state);
            });
        }

        void Finish(Action<PermissionState> onResult, PermissionState state)
        {
            Core.AppManager.RunOnMainThread(() =>
            {
                _requestInFlight = false;
                if (state == PermissionState.DeniedPermanently) PlayerPrefs.SetInt(KeyDeniedForever, 1);
                else if (state == PermissionState.Granted) PlayerPrefs.DeleteKey(KeyDeniedForever);
                PlayerPrefs.Save();
                onResult(state);
            });
        }

        /// <summary>Opens this app's page in Android Settings so the user can grant the camera permission.</summary>
        public void OpenAppSettings()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    string package = activity.Call<string>("getPackageName");
                    using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                    using (var uri = uriClass.CallStatic<AndroidJavaObject>("parse", "package:" + package))
                    using (var intent = new AndroidJavaObject("android.content.Intent", "android.settings.APPLICATION_DETAILS_SETTINGS", uri))
                    {
                        intent.Call<AndroidJavaObject>("addFlags", 0x10000000); // FLAG_ACTIVITY_NEW_TASK
                        activity.Call("startActivity", intent);
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] Could not open app settings: " + e.Message);
            }
#else
            Debug.Log("[SCAD NAV] OpenAppSettings() is only available on an Android device.");
#endif
        }
    }

    /// <summary>Vibration feedback honouring the user's Vibration preference.</summary>
    public class HapticsManager
    {
        readonly SettingsManager _settings;
        public HapticsManager(SettingsManager settings) { _settings = settings; }

        public void Tap()
        {
            if (!_settings.Vibration) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator"))
                {
                    if (vibrator == null) return;
                    int sdk;
                    using (var version = new AndroidJavaClass("android.os.Build$VERSION")) sdk = version.GetStatic<int>("SDK_INT");
                    if (sdk >= 26)
                    {
                        using (var effectClass = new AndroidJavaClass("android.os.VibrationEffect"))
                        using (var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", 18L, -1))
                            vibrator.Call("vibrate", effect);
                    }
                    else
                    {
                        vibrator.Call("vibrate", 18L);
                    }
                }
            }
            catch (Exception)
            {
                Handheld.Vibrate();
            }
#endif
        }

        /// <summary>Longer confirmation pulse (e.g. navigation complete).</summary>
        public void Success()
        {
            if (!_settings.Vibration) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }
    }
}
