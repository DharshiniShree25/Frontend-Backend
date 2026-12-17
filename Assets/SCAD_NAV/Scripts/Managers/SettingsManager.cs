using System;
using UnityEngine;
using SCADNav.Navigation;
using SCADNav.UI;
using SCADNav.Data;

namespace SCADNav.Managers
{
    /// <summary>User preferences persisted with PlayerPrefs (saved immediately on every change).</summary>
    public class SettingsManager
    {
        const string KeyTheme = "scadnav.theme";
        const string KeyVibration = "scadnav.vibration";
        const string KeyOnboarding = "scadnav.onboarding_done";
        const string KeyLoginPromptComplete = "scadnav.login_prompt_done";
        const string KeyStartPoint = "scadnav.start_point";
        const string KeyStepFree = "scadnav.step_free";
        const string KeyCameraDirections = "scadnav.camera_directions";
        const string KeyCameraRationaleShown = "scadnav.camera_rationale_shown";
        const string KeyLanguage = "scadnav.language";
        const string KeyGuide = "scadnav.guide";
        const string KeyStudentAvatar = "scadnav.student_avatar";
        const string KeySpooky = "scadnav.spooky_effects";
        const string KeySpokenGuide = "scadnav.spoken_guide";

        public event Action Changed;

        public ThemeMode Theme
        {
            get { return (ThemeMode)PlayerPrefs.GetInt(KeyTheme, (int)ThemeMode.Dark); }
            set { SetInt(KeyTheme, (int)value); }
        }

        public bool Vibration
        {
            get { return PlayerPrefs.GetInt(KeyVibration, 1) == 1; }
            set { SetInt(KeyVibration, value ? 1 : 0); }
        }

        public bool OnboardingComplete
        {
            get { return PlayerPrefs.GetInt(KeyOnboarding, 0) == 1; }
            set { SetInt(KeyOnboarding, value ? 1 : 0); }
        }

        /// <summary>Whether the fresh-install sign-in/guest choice has been completed.</summary>
        public bool FirstRunLoginComplete
        {
            get { return PlayerPrefs.GetInt(KeyLoginPromptComplete, 0) == 1; }
            set { SetInt(KeyLoginPromptComplete, value ? 1 : 0); }
        }

        public bool PreferStepFree
        {
            get { return PlayerPrefs.GetInt(KeyStepFree, 0) == 1; }
            set { SetInt(KeyStepFree, value ? 1 : 0); }
        }

        public RouteMode PreferredRouteMode
        {
            get { return PreferStepFree ? RouteMode.StepFree : RouteMode.Neutral; }
        }

        /// <summary>Show the turn-by-turn panel on top of the live camera preview.</summary>
        public bool CameraDirections
        {
            get { return PlayerPrefs.GetInt(KeyCameraDirections, 1) == 1; }
            set { SetInt(KeyCameraDirections, value ? 1 : 0); }
        }

        public bool CameraRationaleShown
        {
            get { return PlayerPrefs.GetInt(KeyCameraRationaleShown, 0) == 1; }
            set { SetInt(KeyCameraRationaleShown, value ? 1 : 0); }
        }

        public string Language
        {
            get { return PlayerPrefs.GetString(KeyLanguage, "en"); }
            set { SetString(KeyLanguage, value ?? "en"); CampusLocalization.NotifyLanguageChanged(); }
        }
        public string GuideCharacter { get { return PlayerPrefs.GetString(KeyGuide, "Eleven"); } set { SetString(KeyGuide, value ?? "Eleven"); } }
        public string StudentAvatar { get { return PlayerPrefs.GetString(KeyStudentAvatar, "Will"); } set { SetString(KeyStudentAvatar, value ?? "Will"); } }
        public bool SpookyEffects { get { return PlayerPrefs.GetInt(KeySpooky, 1) == 1; } set { SetInt(KeySpooky, value ? 1 : 0); } }
        public bool SpokenGuide { get { return PlayerPrefs.GetInt(KeySpokenGuide, 1) == 1; } set { SetInt(KeySpokenGuide, value ? 1 : 0); } }

        public string StartPointId
        {
            get { return PlayerPrefs.GetString(KeyStartPoint, ""); }
            set
            {
                PlayerPrefs.SetString(KeyStartPoint, value ?? "");
                PlayerPrefs.Save();
                if (Changed != null) Changed();
            }
        }

        public string ExportJson()
        {
            return JsonUtility.ToJson(new SettingsBackupData
            {
                theme = (int)Theme,
                vibration = Vibration,
                onboardingComplete = OnboardingComplete,
                loginPromptComplete = FirstRunLoginComplete,
                startPointId = StartPointId,
                preferStepFree = PreferStepFree,
                cameraDirections = CameraDirections,
                cameraRationaleShown = CameraRationaleShown,
                language = Language,
                guideCharacter = GuideCharacter,
                studentAvatar = StudentAvatar,
                spookyEffects = SpookyEffects,
                spokenGuide = SpokenGuide
            });
        }

        public void ImportJson(string json)
        {
            if (string.IsNullOrEmpty(json)) return;
            SettingsBackupData d;
            try { d = JsonUtility.FromJson<SettingsBackupData>(json); }
            catch (Exception) { return; }
            if (d == null) return;
            Theme = (ThemeMode)Mathf.Clamp(d.theme, 0, 1);
            Vibration = d.vibration;
            OnboardingComplete = d.onboardingComplete;
            FirstRunLoginComplete = d.loginPromptComplete;
            StartPointId = d.startPointId;
            PreferStepFree = d.preferStepFree;
            CameraDirections = d.cameraDirections;
            CameraRationaleShown = d.cameraRationaleShown;
            Language = string.IsNullOrEmpty(d.language) ? "en" : d.language;
            GuideCharacter = string.IsNullOrEmpty(d.guideCharacter) ? "Eleven" : d.guideCharacter;
            StudentAvatar = string.IsNullOrEmpty(d.studentAvatar) ? "Will" : d.studentAvatar;
            SpookyEffects = d.spookyEffects;
            SpokenGuide = d.spokenGuide;
            PlayerPrefs.Save();
        }

        void SetInt(string key, int value)
        {
            if (PlayerPrefs.GetInt(key, int.MinValue) == value) return;
            PlayerPrefs.SetInt(key, value);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }

        void SetString(string key, string value)
        {
            if (PlayerPrefs.GetString(key, "\u0000") == value) return;
            PlayerPrefs.SetString(key, value);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }

        /// <summary>Clears preferences (not favourites/history) - used by "Reset app" in Settings.</summary>
        public void ResetAll()
        {
            foreach (var k in new[] { KeyTheme, KeyVibration, KeyOnboarding, KeyLoginPromptComplete, KeyStartPoint, KeyStepFree, KeyCameraDirections,
                                     KeyCameraRationaleShown, KeyLanguage, KeyGuide, KeyStudentAvatar, KeySpooky, KeySpokenGuide })
                PlayerPrefs.DeleteKey(k);
            PlayerPrefs.Save();
            if (Changed != null) Changed();
        }
    }
}
