using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Data;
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

            AddGroup("Classrooms & subjects", g =>
            {
                int customCount = AppManager.Destinations.CustomClassrooms.Count;
                LinkRow(g, "photo_camera", "Capture classroom / environment",
                    "Camera photo or video",
                    () => AppManager.Screens.Push(ScreenId.CapturePlace));
                Divider(g);
                LinkRow(g, "add", "Add new classroom or lab",
                    customCount > 0 ? customCount + " added" : "Manual form",
                    () => ShowAddClassroomDialog(Render));
                Divider(g);
                LinkRow(g, "menu_book", "Edit classroom subjects",
                    "Editable by everyone",
                    () => ShowEditSubjectsDialog(Render));
            });

            AddGroup("Online & AWS Cloud", g =>
            {
                var places = AppManager.CloudPlaces;
                string awsLabel = places != null && places.HasAwsEndpoint ? "Configured" : "Set API URL";
                LinkRow(g, "settings", "AWS API endpoint (S3 + DynamoDB)", awsLabel, () => ShowAwsConfigDialog(Render));
                Divider(g);
                LinkRow(g, "refresh", "Sync online classrooms",
                    places != null ? places.LastStatus : "Pull from cloud",
                    () =>
                    {
                        if (places == null) return;
                        Overlays.Toast("Syncing online places…", "refresh");
                        places.FetchOnlinePlaces((ok, count, msg) =>
                        {
                            Overlays.Toast(msg, ok ? "check_circle" : "error_outline");
                            Render();
                        });
                    });
            });

            AddGroup("Stranger Things experience", g =>
            {
                ToggleRow(g, "error_outline", "Upside Down wrong-turn effect", "On by default. Triggers Upside Down 3D world and Vecna visuals when taking a wrong route.",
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

        static void ShowAddClassroomDialog(Action refresh)
        {
            var floors = AppManager.Map.Floors;
            string selectedFloor = floors.Count > 0 ? floors[0].id : "G";
            string selectedCategory = "classroom";
            string selectedAnchorId = "";

            RectTransform body;
            Overlays.ScrollModal("Add new classroom or lab", out body, 0.84f);

            UIFactory.Text(body, "Room / Lab number", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(42f);
            var roomInput = Overlays.ModalInput(body, "e.g. Room 209 or Lab 208");

            UIFactory.Text(body, "Subject / Class name", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(42f);
            var subjectInput = Overlays.ModalInput(body, "e.g. Robotics Studio");

            UIFactory.Text(body, "Room type", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(42f);
            var typeRow = UIFactory.Rect(body, "TypeRow");
            var th = typeRow.HStack(14f);
            th.childForceExpandWidth = true;
            typeRow.Layout(100f);

            UIFactory.Text(body, "Select floor", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(42f);
            var floorHolder = UIFactory.Rect(body, "FloorButtons");
            floorHolder.VStack(12f);

            UIFactory.Text(body, "Corridor location on floor", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(42f);
            var anchorBtn = UIFactory.Button(body, "Near 1st Staircase / SCAD side (Default)", ButtonStyle.Secondary, null, "place", 104f);
            var anchorLabel = anchorBtn.transform.Find("Row/Label").GetComponent<TextMeshProUGUI>();

            Action updateAnchorDefault = () =>
            {
                var stops = AppManager.Map.CorridorStopsForFloor(selectedFloor);
                selectedAnchorId = stops.Count > 0 ? stops[0].id : "";
                anchorLabel.text = stops.Count > 0 && !string.IsNullOrEmpty(stops[0].label)
                    ? "Near " + stops[0].label
                    : "SCAD side corridor (" + AppManager.Map.FloorName(selectedFloor) + ")";
            };

            Action renderSelectors = null;
            renderSelectors = () =>
            {
                UIFactory.Clear(typeRow);
                UIFactory.Button(typeRow, "Classroom", selectedCategory == "classroom" ? ButtonStyle.Primary : ButtonStyle.Secondary,
                    () => { selectedCategory = "classroom"; renderSelectors(); }, "school", 96f);
                UIFactory.Button(typeRow, "Laboratory", selectedCategory == "laboratory" ? ButtonStyle.Primary : ButtonStyle.Secondary,
                    () => { selectedCategory = "laboratory"; renderSelectors(); }, "science", 96f);

                UIFactory.Clear(floorHolder);
                for (int r = 0; r < floors.Count; r += 3)
                {
                    var fRow = UIFactory.Rect(floorHolder, "FloorRow_" + r);
                    var fh = fRow.HStack(12f);
                    fh.childForceExpandWidth = true;
                    fRow.Layout(96f);
                    for (int i = r; i < Mathf.Min(r + 3, floors.Count); i++)
                    {
                        var fl = floors[i];
                        string fid = fl.id;
                        UIFactory.Button(fRow, fl.shortName == "G" ? "Ground" : "F" + fl.shortName,
                            fid == selectedFloor ? ButtonStyle.Primary : ButtonStyle.Secondary,
                            () => { selectedFloor = fid; updateAnchorDefault(); renderSelectors(); }, null, 92f);
                    }
                }
            };

            updateAnchorDefault();
            renderSelectors();

            anchorBtn.onClick.RemoveAllListeners();
            anchorBtn.onClick.AddListener(() =>
            {
                AppManager.Haptics.Tap();
                var stops = AppManager.Map.CorridorStopsForFloor(selectedFloor);
                var choices = new List<Overlays.SheetItem>();
                foreach (var st in stops)
                {
                    var captured = st;
                    string title = string.IsNullOrEmpty(captured.label) ? captured.id : captured.label;
                    choices.Add(new Overlays.SheetItem
                    {
                        icon = "place",
                        title = title,
                        subtitle = Mathf.RoundToInt(captured.y) + " m from SCLAS entrance",
                        selected = captured.id == selectedAnchorId,
                        onPick = () =>
                        {
                            selectedAnchorId = captured.id;
                            anchorLabel.text = "Near " + title;
                        }
                    });
                }
                if (choices.Count > 12) choices.RemoveRange(12, choices.Count - 12);
                Overlays.Sheet("Nearest corridor point", choices);
            });

            UIFactory.Spacer(body, 8f);
            UIFactory.Button(body, "Save classroom", ButtonStyle.Primary, () =>
            {
                string rNum = (roomInput.text ?? "").Trim();
                string subj = (subjectInput.text ?? "").Trim();
                if (string.IsNullOrEmpty(rNum) && string.IsNullOrEmpty(subj))
                {
                    Overlays.Toast("Enter a room number and subject", "error_outline");
                    return;
                }
                if (string.IsNullOrEmpty(rNum)) rNum = subj;
                if (string.IsNullOrEmpty(subj)) subj = rNum;

                var created = AppManager.Destinations.AddCustomClassroom(rNum, subj, selectedCategory, selectedFloor, selectedAnchorId);
                Overlays.CloseTop();
                AppManager.Haptics.Success();
                Overlays.Toast(created.roomNumber + " added to map & search", "check_circle");
                if (refresh != null) refresh();
            }, "check_circle", 120f);
        }

        static void ShowEditSubjectsDialog(Action refresh)
        {
            var floors = AppManager.Map.Floors;
            string floorId = floors.Count > 0 ? floors[0].id : "G";

            RectTransform body;
            Overlays.ScrollModal("Edit classroom subjects", out body, 0.84f);

            Action renderList = null;
            renderList = () =>
            {
                UIFactory.Clear(body);
                UIFactory.Text(body, "Tap any room or lab below to edit its subject name. Visible to everyone on this device.",
                    TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary).Layout(72f);

                for (int r = 0; r < floors.Count; r += 3)
                {
                    var fRow = UIFactory.Rect(body, "SubjFloorRow_" + r);
                    var fh = fRow.HStack(12f);
                    fh.childForceExpandWidth = true;
                    fRow.Layout(96f);
                    for (int i = r; i < Mathf.Min(r + 3, floors.Count); i++)
                    {
                        var fl = floors[i];
                        string fid = fl.id;
                        UIFactory.Button(fRow, fl.shortName == "G" ? "Ground" : "F" + fl.shortName,
                            fid == floorId ? ButtonStyle.Primary : ButtonStyle.Secondary,
                            () => { floorId = fid; renderList(); }, null, 92f);
                    }
                }
                UIFactory.Divider(body);

                var rooms = new List<Destination>();
                foreach (var d in AppManager.Destinations.All)
                    if (d.floorId == floorId && (d.category == "classroom" || d.category == "laboratory"))
                        rooms.Add(d);
                rooms.Sort((a, b) => string.Compare(a.roomNumber, b.roomNumber, StringComparison.OrdinalIgnoreCase));

                foreach (var room in rooms)
                {
                    var captured = room;
                    bool isCustom = AppManager.Destinations.IsCustomClassroom(captured.id);
                    bool edited = AppManager.Destinations.HasSubjectOverride(captured.id);
                    string badge = isCustom ? " (Custom)" : (edited ? " (Edited)" : "");
                    UIFactory.Button(body, captured.roomNumber + " · " + captured.name + badge, ButtonStyle.Secondary,
                        () => ShowEditSingleSubjectDialog(captured, () => { renderList(); if (refresh != null) refresh(); }),
                        captured.category == "laboratory" ? "science" : "school", 112f);
                }
            };
            renderList();
        }

        static void ShowEditSingleSubjectDialog(Destination room, Action onChanged)
        {
            if (room == null) return;
            bool isCustom = AppManager.Destinations.IsCustomClassroom(room.id);
            bool hasOverride = AppManager.Destinations.HasSubjectOverride(room.id);

            RectTransform body;
            Overlays.ScrollModal(room.roomNumber + " subject", out body, 0.56f);
            UIFactory.Text(body, AppManager.Map.FloorName(room.floorId) + " · " + AppManager.Destinations.CategoryName(room.category),
                TextSize.Caption, FontWeight.Medium, ColorRole.TextSecondary).Layout(48f);

            UIFactory.Text(body, "Subject name", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(42f);
            var input = Overlays.ModalInput(body, "Enter subject name", room.name);

            UIFactory.Spacer(body, 6f);
            UIFactory.Button(body, "Save subject", ButtonStyle.Primary, () =>
            {
                string next = (input.text ?? "").Trim();
                if (string.IsNullOrEmpty(next))
                {
                    Overlays.Toast("Subject name cannot be empty", "error_outline");
                    return;
                }
                AppManager.Destinations.SetClassroomSubject(room.id, next);
                Overlays.CloseTop();
                AppManager.Haptics.Success();
                Overlays.Toast(room.roomNumber + " updated to " + next, "check_circle");
                if (onChanged != null) onChanged();
            }, "check_circle", 116f);

            if (!isCustom && hasOverride)
            {
                UIFactory.Button(body, "Reset to default (" + AppManager.Destinations.DefaultSubject(room.id) + ")", ButtonStyle.Secondary, () =>
                {
                    AppManager.Destinations.ResetClassroomSubject(room.id);
                    Overlays.CloseTop();
                    Overlays.Toast("Restored default subject", "refresh");
                    if (onChanged != null) onChanged();
                }, "refresh", 112f);
            }
            else if (isCustom)
            {
                UIFactory.Button(body, "Remove custom classroom", ButtonStyle.Danger, () =>
                {
                    AppManager.Destinations.RemoveCustomClassroom(room.id);
                    if (AppManager.CloudPlaces != null) AppManager.CloudPlaces.DeleteOnlinePlace(room.id, null);
                    Overlays.CloseTop();
                    Overlays.Toast("Removed custom classroom", "delete");
                    if (onChanged != null) onChanged();
                }, "delete", 112f);
            }
        }

        static void ShowAwsConfigDialog(Action refresh)
        {
            var places = AppManager.CloudPlaces;
            string current = places != null ? places.AwsEndpointUrl : "";
            RectTransform body;
            Overlays.ScrollModal("AWS Cloud Backend", out body, 0.62f);
            UIFactory.Text(body, "Paste your AWS API Gateway base URL (from AWSBackend SAM deployment) to upload captured photos/videos to S3 & DynamoDB:",
                TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary).Layout(86f);
            UIFactory.Text(body, "AWS API Gateway URL", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(42f);
            var urlInput = Overlays.ModalInput(body, "https://xxxx.execute-api.region.amazonaws.com", current);

            UIFactory.Spacer(body, 6f);
            UIFactory.Button(body, "Save AWS URL & Sync", ButtonStyle.Primary, () =>
            {
                if (places != null)
                {
                    places.SetAwsEndpointUrl(urlInput.text);
                    places.FetchOnlinePlaces((ok, count, msg) =>
                    {
                        Overlays.Toast(msg, ok ? "check_circle" : "settings");
                        if (refresh != null) refresh();
                    });
                }
                Overlays.CloseTop();
                if (refresh != null) refresh();
            }, "check_circle", 118f);

            if (!string.IsNullOrEmpty(current))
            {
                UIFactory.Button(body, "Clear AWS URL", ButtonStyle.Secondary, () =>
                {
                    if (places != null) places.SetAwsEndpointUrl("");
                    Overlays.CloseTop();
                    Overlays.Toast("Cleared AWS URL", "delete");
                    if (refresh != null) refresh();
                }, "delete", 108f);
            }
        }
    }
}
