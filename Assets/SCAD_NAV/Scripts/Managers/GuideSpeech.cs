using UnityEngine;
using SCADNav.Core;
using SCADNav.UI;

namespace SCADNav.Managers
{
    /// <summary>Speaks the current direction in the selected language using an installed Android voice.</summary>
    public static class GuideSpeech
    {
        public static void Initialize()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var bridge = new AndroidJavaClass("com.scadnav.voice.ScadNavVoice"))
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    bridge.CallStatic("initialize", activity);
            }
            catch (System.Exception e) { Debug.LogWarning("[SCAD NAV] Speech initialisation failed: " + e.Message); }
#endif
        }

        public static void Speak(string englishText)
        {
            if (AppManager.Settings == null || !AppManager.Settings.SpokenGuide) return;
            string text = CampusLocalization.Speech(englishText);
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var bridge = new AndroidJavaClass("com.scadnav.voice.ScadNavVoice"))
                    bridge.CallStatic("speak", text, CampusLocalization.Locale,
                        AppManager.Settings.GuideCharacter == "Eleven" ? "female" : "male");
            }
            catch (System.Exception e) { Debug.LogWarning("[SCAD NAV] Speech playback failed: " + e.Message); }
#endif
        }

        /// <summary>Starts Android speech recognition and sends its best transcript back to a Unity object.</summary>
        public static void Listen(string targetObject, string callbackMethod, string languageTag)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var bridge = new AndroidJavaClass("com.scadnav.voice.ScadNavSpeechInput"))
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                    bridge.CallStatic("listen", activity, targetObject, callbackMethod, languageTag);
            }
            catch (System.Exception e) { Debug.LogWarning("[SCAD NAV] Voice input could not start: " + e.Message); }
#else
            Debug.Log("[SCAD NAV] Voice input requires an Android device.");
#endif
        }

        public static void StopListening()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { using (var bridge = new AndroidJavaClass("com.scadnav.voice.ScadNavSpeechInput")) bridge.CallStatic("stop"); }
            catch (System.Exception e) { Debug.LogWarning("[SCAD NAV] Voice input could not stop: " + e.Message); }
#endif
        }

        public static void Stop()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try { using (var bridge = new AndroidJavaClass("com.scadnav.voice.ScadNavVoice")) bridge.CallStatic("stop"); }
            catch { }
#endif
        }
    }
}
