using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Managers;

namespace SCADNav.UI.Screens
{
    /// <summary>
    /// Settings tab. Every control is functional and persisted (PlayerPrefs):
    /// theme, step-free routing, camera directions, vibration, start point, onboarding replay,
    /// plus About / Help & Support / Privacy pages.
    /// </summary>
    public class SettingsScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.Settings; } }
        public override bool ShowsBottomNav { get { return true; } }
        public override ScreenId Tab { get { return ScreenId.Settings; } }

        RectTransform _list;
        ScrollRect _scroll;

        protected override void Build()
        {
            BuildHeader("Settings", false);
            var body = BodyBelowHeader();
            _scroll = UIFactory.ScrollList(body, out _list, 24f);
            _scroll.GetComponent<RectTransform>().Fill();
        }

        public override void OnShow(object args) { Render(); }

        void Render()
        {
            UIFactory.Clear(_list);
            var s = AppManager.Settings;

            // App identity card
            var card = UIFactory.Card(_list, "AppCard");
            card.rectTransform.HStack(32f, UIFactory.Pad(40f, 36f));
            var logo = UIFactory.Picture(card.transform, "Art/Logos/scadnav_mark", "Logo");
            logo.Layout(140f, 140f, 0);
            var texts = UIFactory.Rect(card.transform, "Texts");
            texts.VStack(4f, null, TextAnchor.MiddleLeft);
            texts.Layout(-1, -1, 1);
            UIFactory.Text(texts, "SCAD NAV", TextSize.Title, FontWeight.Bold).SingleLine();
            UIFactory.Text(texts, "Version " + AppManager.Version, TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary).SingleLine();
            UIFactory.Text(texts, AppManager.Destinations.Building + " · " + AppManager.Destinations.Institution, TextSize.Micro,
                FontWeight.Regular, ColorRole.TextMuted).SingleLine();

            AddGroup("Account & backup", g =>
            {
                var account = AppManager.CloudAccount;
                string title = account != null && account.IsSignedIn ? "Account connected" : "Sign in & recover your data";
                string detail = account != null && account.IsSignedIn
                    ? (account.CurrentUser.Email ?? account.CurrentUser.PhoneNumber ?? "SCAD NAV account")
                    : "Back up favorites, history, searches and preferences";
                LinkRow(g, "refresh", title, detail, () => AppManager.Screens.Push(ScreenId.Account));
            });

            AddGroup("Appearance", g =>
            {
                ToggleRow(g, ThemeManager.IsDark ? "dark_mode" : "light_mode", "Dark mode", "Switch between the dark and light theme",
                    s.Theme == ThemeMode.Dark, on =>
                    {
                        s.Theme = on ? ThemeMode.Dark : ThemeMode.Light;   // ThemeManager applies it immediately
                        Render();
                    });
            });

            AddGroup("Navigation", g =>
            {
                var start = AppManager.Navigation.CurrentStartPoint;
                LinkRow(g, "my_location", "Start point", start != null ? start.label : "Not set", () => StartPointPicker.Show(Render));
                Divider(g);
                ToggleRow(g, "elevator", "Prefer step-free routes", "Use lifts instead of stairs when planning routes",
                    s.PreferStepFree, on => s.PreferStepFree = on);
                Divider(g);
                ToggleRow(g, "navigation", "Directions on camera screen", "Show turn-by-turn text over the live camera",
                    s.CameraDirections, on => s.CameraDirections = on);
            });

            AddGroup("Language & guides", g =>
            {
                LinkRow(g, "translate", "Language", LanguageName(s.Language), () => PickLanguage(s, Render));
                Divider(g);
                LinkRow(g, "record_voice_over", "Guide voice", s.GuideCharacter + (s.GuideCharacter == "Eleven" ? " · female" : " · male"),
                    () => PickGuide(s, Render));
                Divider(g);
                ToggleRow(g, "volume_up", "Spoken directions", "Speak each route step in the selected language", s.SpokenGuide,
                    on => { s.SpokenGuide = on; Render(); });
                Divider(g);
                LinkRow(g, "face", "Student character", s.StudentAvatar, () => PickAvatar(s, Render));
            });

            AddGroup("Stranger Things experience", g =>
            {
                ToggleRow(g, "flare", "Upside Down wrong-turn effect", "On by default. Use a spooky warning for the Wrong turn button and AR movement alerts.",
                    s.SpookyEffects, on => { s.SpookyEffects = on; Render(); });
            });

            AddGroup("Feedback", g =>
            {
                ToggleRow(g, "vibration", "Vibration", "Haptic feedback on taps and navigation events", s.Vibration, on =>
                {
                    s.Vibration = on;
                    if (on) AppManager.Haptics.Tap();
                });
            });

            AddGroup("Support", g =>
            {
                LinkRow(g, "info", "About SCAD NAV", null, () => AppManager.Screens.Push(ScreenId.About));
                Divider(g);
                LinkRow(g, "help", "Help & Support", null, () => AppManager.Screens.Push(ScreenId.Help));
                Divider(g);
                LinkRow(g, "error_outline", "Issue report & feedback", null, () => AppManager.Screens.Push(ScreenId.Feedback));
                Divider(g);
                LinkRow(g, "privacy_tip", "Privacy", null, () => AppManager.Screens.Push(ScreenId.Privacy));
                Divider(g);
                LinkRow(g, "touch_app", "Replay introduction", null, () =>
                {
                    s.OnboardingComplete = false;
                    AppManager.Screens.SetRoot(ScreenId.Onboarding);
                });
            });

            UIFactory.Text(_list, "Your data stays on this device unless you sign in and save an account backup.", TextSize.Micro,
                FontWeight.Regular, ColorRole.TextMuted, TextAlignmentOptions.Center).Layout(80f);
        }

        void AddGroup(string title, Action<RectTransform> fill)
        {
            UIFactory.Text(_list, title.ToUpperInvariant(), TextSize.Micro, FontWeight.SemiBold, ColorRole.TextSecondary)
                .Layout(64f);
            var card = UIFactory.Card(_list, "Group_" + title, ColorRole.Surface, Metrics.CardRadius, false);
            card.rectTransform.VStack(0f, UIFactory.Pad(36f, 32f, 8f, 8f));
            fill(card.rectTransform);
        }

        static void Divider(RectTransform g) { UIFactory.Divider(g); }

        static RectTransform RowBase(RectTransform g, string icon, string title, string subtitle, out RectTransform texts)
        {
            var row = UIFactory.Image(g, "Row_" + title, ColorRole.Transparent);
            row.Layout(string.IsNullOrEmpty(subtitle) ? 136f : 164f);
            var rt = row.rectTransform;
            rt.HStack(30f, UIFactory.Pad(0, 0, 16f, 16f));
            var tile = Widgets.IconTile(rt, icon, 84f, ColorRole.Elevated, ColorRole.Primary);
            tile.Layout(84f, 84f, 0);
            texts = UIFactory.Rect(rt, "Texts");
            texts.VStack(2f, null, TextAnchor.MiddleLeft);
            texts.Layout(-1, -1, 1);
            UIFactory.Text(texts, title, TextSize.BodySmall, FontWeight.Medium).SingleLine();
            if (!string.IsNullOrEmpty(subtitle))
                UIFactory.Text(texts, subtitle, TextSize.Micro, FontWeight.Regular, ColorRole.TextSecondary).SingleLine();
            return rt;
        }

        static void ToggleRow(RectTransform g, string icon, string title, string subtitle, bool value, Action<bool> onChanged)
        {
            RectTransform texts;
            var rt = RowBase(g, icon, title, subtitle, out texts);
            var sw = SwitchToggle.Create(rt, value);
            sw.onChanged += v =>
            {
                AppManager.Haptics.Tap();
                onChanged(v);
            };
            // tapping anywhere on the row toggles too
            UIFactory.MakeClickable(rt.GetComponent<Image>(), () =>
            {
                sw.SetIsOn(!sw.IsOn, true);
            }, 1f);
        }

        static void LinkRow(RectTransform g, string icon, string title, string value, Action onClick)
        {
            RectTransform texts;
            var rt = RowBase(g, icon, title, null, out texts);
            if (!string.IsNullOrEmpty(value))
            {
                var v = UIFactory.Text(rt, value, TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary, TextAlignmentOptions.Right);
                v.SingleLine();
                v.Layout(-1, 320f, 0);
            }
            UIFactory.Icon(rt, "chevron_right", 52f, ColorRole.TextSecondary);
            UIFactory.MakeClickable(rt.GetComponent<Image>(), onClick, 0.99f);
        }

        static string LanguageName(string code)
        {
            switch (code)
            {
                case "ta": return "தமிழ்";
                case "hi": return "हिन्दी";
                case "te": return "తెలుగు";
                case "tanglish": return "Tanglish";
                default: return "English";
            }
        }

        static void PickLanguage(SettingsManager settings, Action refresh)
        {
            var items = new System.Collections.Generic.List<Overlays.SheetItem>();
            foreach (var pair in new[] { new[] { "en", "English" }, new[] { "tanglish", "Tanglish" }, new[] { "ta", "தமிழ்" },
                                         new[] { "hi", "हिन्दी" }, new[] { "te", "తెలుగు" } })
            {
                string id = pair[0], label = pair[1];
                items.Add(new Overlays.SheetItem { icon = "translate", title = label, selected = settings.Language == id,
                    onPick = () => { settings.Language = id; if (refresh != null) refresh(); } });
            }
            Overlays.Sheet("Choose language", items, "English is the default. Changes save automatically.");
        }

        static void PickGuide(SettingsManager settings, Action refresh)
        {
            var items = new System.Collections.Generic.List<Overlays.SheetItem>
            {
                new Overlays.SheetItem { icon = "record_voice_over", title = "Eleven · female system voice", selected = settings.GuideCharacter == "Eleven",
                    onPick = () => { settings.GuideCharacter = "Eleven"; if (refresh != null) refresh(); } },
                new Overlays.SheetItem { icon = "record_voice_over", title = "Hopper · male system voice", selected = settings.GuideCharacter == "Hopper",
                    onPick = () => { settings.GuideCharacter = "Hopper"; if (refresh != null) refresh(); } },
            };
            Overlays.Sheet("Choose your guide", items, "Uses an available voice installed on your phone; voice availability depends on Android.");
        }

        static void PickAvatar(SettingsManager settings, Action refresh)
        {
            var items = new System.Collections.Generic.List<Overlays.SheetItem>();
            foreach (var name in new[] { "Will", "Steve", "Robin", "Nancy", "Max", "Jonathan" })
            {
                string choice = name;
                items.Add(new Overlays.SheetItem { icon = "face", title = choice, selected = settings.StudentAvatar == choice,
                    onPick = () => { settings.StudentAvatar = choice; if (refresh != null) refresh(); } });
            }
            Overlays.Sheet("Choose your student character", items);
        }
    }
}
