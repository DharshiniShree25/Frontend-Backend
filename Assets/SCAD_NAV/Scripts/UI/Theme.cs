using System;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.TextCore.LowLevel;
using TMPro;

namespace SCADNav.UI
{
    public enum ThemeMode { Dark = 0, Light = 1 }

    /// <summary>Semantic colour roles. UI never hard-codes palette colours; it asks for a role.</summary>
    public enum ColorRole
    {
        Background, Surface, Elevated, Primary, Accent, PrimarySoft, OnPrimary,
        TextPrimary, TextSecondary, TextMuted, Border, Divider,
        Success, Warning, Danger, Overlay, Shadow, Chip, ChipSelected,
        MapBackground, MapOutline, MapCorridor, MapRoom, MapRoomHighlight, MapCore, MapRoute, MapLabel,
        NavBar, InputField, White, Transparent
    }

    public class Palette
    {
        readonly Color[] _colors = new Color[Enum.GetValues(typeof(ColorRole)).Length];
        public Color this[ColorRole r] { get { return _colors[(int)r]; } set { _colors[(int)r] = value; } }

        public static Color Hex(string hex, float alpha = 1f)
        {
            Color c;
            if (!ColorUtility.TryParseHtmlString(hex, out c)) c = Color.magenta;
            c.a = alpha;
            return c;
        }

        /// <summary>Dark red and black supernatural campus palette.</summary>
        public static Palette Dark()
        {
            var p = new Palette();
            p[ColorRole.Background] = Hex("#08080B");
            p[ColorRole.Surface] = Hex("#151318");
            p[ColorRole.Elevated] = Hex("#201A20");
            p[ColorRole.Primary] = Hex("#E31B32");
            p[ColorRole.Accent] = Hex("#FF4052");
            p[ColorRole.PrimarySoft] = Hex("#FF8994");
            p[ColorRole.OnPrimary] = Hex("#FFFFFF");
            p[ColorRole.TextPrimary] = Hex("#FFF8F7");
            p[ColorRole.TextSecondary] = Hex("#C4B9BB");
            p[ColorRole.TextMuted] = Hex("#A99C9E", 0.68f);
            p[ColorRole.Border] = Hex("#FF4052", 0.22f);
            p[ColorRole.Divider] = Hex("#FFF8F7", 0.08f);
            p[ColorRole.Success] = Hex("#70D8A0");
            p[ColorRole.Warning] = Hex("#FFC36B");
            p[ColorRole.Danger] = Hex("#FF3348");
            p[ColorRole.Overlay] = Hex("#030204", 0.80f);
            p[ColorRole.Shadow] = Hex("#000000", 0.45f);
            p[ColorRole.Chip] = Hex("#241B21");
            p[ColorRole.ChipSelected] = Hex("#E31B32");
            p[ColorRole.MapBackground] = Hex("#0B090D");
            p[ColorRole.MapOutline] = Hex("#FF8994", 0.38f);
            p[ColorRole.MapCorridor] = Hex("#24171D");
            p[ColorRole.MapRoom] = Hex("#19141A");
            p[ColorRole.MapRoomHighlight] = Hex("#E31B32", 0.32f);
            p[ColorRole.MapCore] = Hex("#321820");
            p[ColorRole.MapRoute] = Hex("#FF4052");
            p[ColorRole.MapLabel] = Hex("#C4B9BB");
            p[ColorRole.NavBar] = Hex("#100D12");
            p[ColorRole.InputField] = Hex("#151318");
            p[ColorRole.White] = Color.white;
            p[ColorRole.Transparent] = new Color(0, 0, 0, 0);
            return p;
        }

        /// <summary>Light theme: values from the SCAD NAV design system.</summary>
        public static Palette Light()
        {
            var p = new Palette();
            p[ColorRole.Background] = Hex("#F5F8FB");
            p[ColorRole.Surface] = Hex("#FFFFFF");
            p[ColorRole.Elevated] = Hex("#EAF2F7");
            p[ColorRole.Primary] = Hex("#B70E25");
            p[ColorRole.Accent] = Hex("#E31B32");
            p[ColorRole.PrimarySoft] = Hex("#E31B32");
            p[ColorRole.OnPrimary] = Hex("#FFFFFF");
            p[ColorRole.TextPrimary] = Hex("#122333");
            p[ColorRole.TextSecondary] = Hex("#647788");
            p[ColorRole.TextMuted] = Hex("#647788", 0.65f);
            p[ColorRole.Border] = Hex("#B70E25", 0.22f);
            p[ColorRole.Divider] = Hex("#DCCFD1");
            p[ColorRole.Success] = Hex("#1E9E6A");
            p[ColorRole.Warning] = Hex("#C98A00");
            p[ColorRole.Danger] = Hex("#D64545");
            p[ColorRole.Overlay] = Hex("#122333", 0.45f);
            p[ColorRole.Shadow] = Hex("#0B2A3F", 0.12f);
            p[ColorRole.Chip] = Hex("#EAF2F7");
            p[ColorRole.ChipSelected] = Hex("#B70E25");
            p[ColorRole.MapBackground] = Hex("#EEF4F8");
            p[ColorRole.MapOutline] = Hex("#B70E25", 0.35f);
            p[ColorRole.MapCorridor] = Hex("#FFFFFF");
            p[ColorRole.MapRoom] = Hex("#DDE9F1");
            p[ColorRole.MapRoomHighlight] = Hex("#E31B32", 0.30f);
            p[ColorRole.MapCore] = Hex("#C9DAE6");
            p[ColorRole.MapRoute] = Hex("#B70E25");
            p[ColorRole.MapLabel] = Hex("#647788");
            p[ColorRole.NavBar] = Hex("#FFFFFF");
            p[ColorRole.InputField] = Hex("#FFFFFF");
            p[ColorRole.White] = Color.white;
            p[ColorRole.Transparent] = new Color(0, 0, 0, 0);
            return p;
        }
    }

    /// <summary>
    /// Attach to any Graphic (Image, RawImage, TMP text) to keep it in sync with the active theme.
    /// </summary>
    [DisallowMultipleComponent]
    public class ThemedGraphic : MonoBehaviour
    {
        public ColorRole role = ColorRole.TextPrimary;
        [Range(0f, 1f)] public float alpha = 1f;
        Graphic _graphic;

        public void Set(ColorRole newRole, float newAlpha = 1f)
        {
            role = newRole;
            alpha = newAlpha;
            Apply();
        }

        void OnEnable()
        {
            Managers.ThemeManager.Changed += Apply;
            Apply();
        }

        void OnDisable()
        {
            Managers.ThemeManager.Changed -= Apply;
        }

        public void Apply()
        {
            if (_graphic == null) _graphic = GetComponent<Graphic>();
            if (_graphic == null) return;
            var c = Managers.ThemeManager.Color(role);
            c.a *= alpha;
            _graphic.color = c;
        }
    }

    /// <summary>Text metrics used throughout the app (canvas units at 1080x2400 reference).</summary>
    public static class TextSize
    {
        public const float Display = 88f;
        public const float H1 = 64f;
        public const float H2 = 52f;
        public const float Title = 44f;
        public const float Body = 40f;
        public const float BodySmall = 36f;
        public const float Caption = 32f;
        public const float Micro = 28f;
    }

    public static class Metrics
    {
        public const float Margin = 56f;
        public const float Gap = 32f;
        public const float SmallGap = 18f;
        public const float CardRadius = 44f;
        public const float ButtonHeight = 148f;
        public const float ButtonRadius = 74f;
        public const float HeaderHeight = 168f;
        public const float BottomNavHeight = 196f;
        public const float ListItemHeight = 196f;
        public const float IconSize = 64f;
        public const float SearchHeight = 140f;
    }

    public enum FontWeight { Regular, Medium, SemiBold, Bold }

    /// <summary>Resolves Inter TMP font assets (created by the editor setup) with a safe fallback.</summary>
    public static class Fonts
    {
        static TMP_FontAsset _regular, _medium, _semibold, _bold;
        static bool _loaded;

        static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;
            _regular = Resources.Load<TMP_FontAsset>("Fonts/Inter-Regular SDF");
            _medium = Resources.Load<TMP_FontAsset>("Fonts/Inter-Medium SDF");
            _semibold = Resources.Load<TMP_FontAsset>("Fonts/Inter-SemiBold SDF");
            _bold = Resources.Load<TMP_FontAsset>("Fonts/Inter-Bold SDF");
            var fallback = TMP_Settings.defaultFontAsset;
            if (_regular == null)
            {
                Debug.LogWarning("[SCAD NAV] Inter SDF font assets not found - run 'SCAD NAV > Setup Project'. Using TMP default font.");
                _regular = fallback;
            }
            if (_medium == null) _medium = _regular;
            if (_semibold == null) _semibold = _medium;
            if (_bold == null) _bold = _semibold;
            AddIndicFallbacks();
        }

        static readonly System.Collections.Generic.Dictionary<string, TMP_FontAsset> IndicFallbacks =
            new System.Collections.Generic.Dictionary<string, TMP_FontAsset>();

        static void AddIndicFallbacks()
        {
            // Bundle OFL-licensed Noto fonts. OS font names differ between Android
            // vendors and Windows, so resolve scripts from app assets first.
            AddBundledFallback("NotoTamil", "Fonts/Indic/NotoSansTamil", "Noto Sans Tamil UI", "Noto Sans Tamil");
            AddBundledFallback("NotoDevanagari", "Fonts/Indic/NotoSansDevanagari", "Noto Sans Devanagari UI", "Noto Sans Devanagari");
            AddBundledFallback("NotoTelugu", "Fonts/Indic/NotoSansTelugu", "Noto Sans Telugu UI", "Noto Sans Telugu");
        }

        static void AddBundledFallback(string key, string resourcePath, params string[] osNames)
        {
            Font bundled = Resources.Load<Font>(resourcePath);
            if (bundled != null)
            {
                TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(bundled, 64, 8, GlyphRenderMode.SDFAA,
                    1024, 1024, AtlasPopulationMode.Dynamic, true);
                if (asset != null)
                {
                    IndicFallbacks[key] = asset;
                    AttachFallback(asset);
                    return;
                }
                Debug.LogWarning("[SCAD NAV] Could not create bundled Indic font asset: " + resourcePath);
            }

            // Keep the platform fallback as a safety net if an asset is missing.
            AddFallback(key, osNames);
        }

        static void AddFallback(string key, params string[] names)
        {
            TMP_FontAsset fallback;
            if (!IndicFallbacks.TryGetValue(key, out fallback))
            {
                try
                {
                    var font = Font.CreateDynamicFontFromOSFont(names, 64);
                    if (font == null)
                    {
                        Debug.LogWarning("[SCAD NAV] No system font found for Indic script fallback: " + string.Join(", ", names));
                        return;
                    }
                    fallback = TMP_FontAsset.CreateFontAsset(font, 64, 8, GlyphRenderMode.SDFAA, 1024, 1024,
                        AtlasPopulationMode.Dynamic, true);
                    if (fallback == null)
                    {
                        Debug.LogWarning("[SCAD NAV] Could not create Indic script font asset for " + key);
                        return;
                    }
                    IndicFallbacks[key] = fallback;
                }
                catch (System.Exception e)
                {
                    Debug.LogWarning("[SCAD NAV] Could not load Indic script font " + key + ": " + e.Message);
                    return;
                }
            }
            AttachFallback(fallback);
        }

        static void AttachFallback(TMP_FontAsset fallback)
        {
            foreach (var asset in new[] { _regular, _medium, _semibold, _bold })
                if (asset != null && !asset.fallbackFontAssetTable.Contains(fallback)) asset.fallbackFontAssetTable.Add(fallback);
        }

        public static TMP_FontAsset Get(FontWeight w)
        {
            EnsureLoaded();
            switch (w)
            {
                case FontWeight.Medium: return _medium;
                case FontWeight.SemiBold: return _semibold;
                case FontWeight.Bold: return _bold;
                default: return _regular;
            }
        }
    }
}
