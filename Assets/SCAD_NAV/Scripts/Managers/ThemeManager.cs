using System;
using UnityEngine;
using SCADNav.UI;

namespace SCADNav.Managers
{
    /// <summary>
    /// Owns the active palette. Every <see cref="ThemedGraphic"/> listens to <see cref="Changed"/>,
    /// so switching theme recolours the whole UI instantly without rebuilding screens.
    /// </summary>
    public static class ThemeManager
    {
        static readonly Palette DarkPalette = Palette.Dark();
        static readonly Palette LightPalette = Palette.Light();
        static Palette _current = DarkPalette;

        public static ThemeMode Mode { get; private set; }
        public static event Action Changed;

        public static bool IsDark { get { return Mode == ThemeMode.Dark; } }

        public static Color Color(ColorRole role)
        {
            return _current[role];
        }

        public static void Apply(ThemeMode mode)
        {
            Mode = mode;
            _current = mode == ThemeMode.Light ? LightPalette : DarkPalette;
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            if (cam != null) cam.backgroundColor = _current[ColorRole.Background];
            AndroidSystemBars.Apply(mode);
            var handler = Changed;
            if (handler != null) handler();
        }
    }

    /// <summary>Keeps Android status/navigation bar icon colours readable for the active theme.</summary>
    public static class AndroidSystemBars
    {
        public static void Apply(ThemeMode mode)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                {
                    var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
                    bool light = mode == ThemeMode.Light;
                    activity.Call("runOnUiThread", new AndroidJavaRunnable(() =>
                    {
                        try
                        {
                            using (var window = activity.Call<AndroidJavaObject>("getWindow"))
                            using (var decor = window.Call<AndroidJavaObject>("getDecorView"))
                            {
                                // SYSTEM_UI_FLAG_LIGHT_STATUS_BAR (0x2000) | SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR (0x10)
                                int flags = decor.Call<int>("getSystemUiVisibility");
                                int lightBits = 0x2000 | 0x10;
                                flags = light ? (flags | lightBits) : (flags & ~lightBits);
                                decor.Call("setSystemUiVisibility", flags);
                            }
                        }
                        catch (Exception e) { Debug.LogWarning("[SCAD NAV] System bar styling failed: " + e.Message); }
                    }));
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] System bar styling unavailable: " + e.Message);
            }
#endif
        }
    }
}
