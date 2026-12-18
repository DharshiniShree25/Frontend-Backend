using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Data;
using SCADNav.Managers;
using SCADNav.Destinations;
using SCADNav.Navigation;

namespace SCADNav.UI.Screens
{
    /// <summary>Offline campus helper. Answers with the installed destination and timetable data.</summary>
    public class AssistantScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.Assistant; } }
        public override bool ShowsBottomNav { get { return true; } }
        public override ScreenId Tab { get { return ScreenId.Home; } }

        RectTransform _messages;
        ScrollRect _chatScroll;
        TMP_InputField _input;
        string _chatLanguage;
        bool _isListening;

        protected override void Build()
        {
            BuildHeader("Hopper · Campus Assistant", true, out _, "Offline help for rooms, classes and routes");
            var body = UIFactory.Rect(Content, "ChatBody").Fill(0, Metrics.HeaderHeight + 8f, 0, 164f);
            _chatScroll = UIFactory.ScrollList(body, out _messages, 18f, UIFactory.Pad(0, 0, 12f, 24f));
            _chatScroll.GetComponent<RectTransform>().Fill();
            BuildComposer();
        }

        public override void OnShow(object args)
        {
            string language = AppManager.Settings.Language;
            if (_messages.childCount == 0 || _chatLanguage != language)
            {
                UIFactory.Clear(_messages);
                _chatLanguage = language;
                string student = AppManager.Settings != null ? AppManager.Settings.StudentAvatar : "Will";
                AddMessage(false, "Hey, " + student + "! I’m Hopper. Ask me to find a room or lab, check a floor’s subjects, or look up Mike’s timetable.");
                AddQuickPrompt("Find Lab 206");
                AddQuickPrompt("What classes are today?");
                AddQuickPrompt("Where is the women restroom?");
                AddQuickPrompt("What class is happening now?");
                AddQuickPrompt("What is my next class?");
                AddQuickPrompt("Find nearby places");
                AddQuickPrompt("Find a step-free route");
                AddQuickPrompt("Report a campus issue");
            }
        }

        void BuildComposer()
        {
            var panel = UIFactory.RoundRect(Content, "Composer", ColorRole.Surface, 44f);
            var panelRt = panel.rectTransform;
            panelRt.BottomBar(124f, 16f, Metrics.Margin, Metrics.Margin);
            panelRt.HStack(12f, UIFactory.Pad(18f, 14f));
            var field = UIFactory.RoundRect(panel.transform, "MessageField", ColorRole.InputField, 32f);
            var fieldRt = field.rectTransform;
            fieldRt.Layout(96f, -1, 1);
            var go = new GameObject("AssistantInput", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(fieldRt, false);
            var rt = ((RectTransform)go.transform).Fill(18f, 8f, 18f, 8f);
            var placeholder = UIFactory.Text(rt, "Ask Hopper about campus…", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextMuted, TextAlignmentOptions.MidlineLeft, "Placeholder");
            placeholder.rectTransform.Fill();
            var text = UIFactory.Text(rt, "", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextPrimary, TextAlignmentOptions.MidlineLeft, "Text");
            text.rectTransform.Fill();
            _input = go.AddComponent<TMP_InputField>();
            _input.textViewport = rt;
            _input.textComponent = text;
            _input.placeholder = placeholder;
            _input.fontAsset = Fonts.Get(FontWeight.Regular);
            _input.pointSize = TextSize.BodySmall;
            _input.lineType = TMP_InputField.LineType.SingleLine;
            _input.contentType = TMP_InputField.ContentType.Standard;
            _input.shouldHideMobileInput = true;
            _input.characterLimit = 120;
            _input.onSubmit.AddListener(Submit);
            var mic = UIFactory.IconButton(panel.transform, "mic", StartVoiceInput, ColorRole.Elevated, ColorRole.Primary, 88f);
            var micLayout = mic.GetComponent<LayoutElement>();
            if (micLayout != null) { micLayout.preferredWidth = 88f; micLayout.flexibleWidth = 0f; }
            UIFactory.Button(panel.transform, "Send", ButtonStyle.Primary, () => Submit(_input.text), "arrow_upward", 96f);
        }

        void AddQuickPrompt(string prompt)
        {
            var chip = UIFactory.Card(_messages, "Prompt", ColorRole.Elevated, Metrics.CardRadius, true);
            chip.Holder().Layout(76f);
            var label = UIFactory.Text(chip.rectTransform, CampusLocalization.T(prompt), TextSize.Caption, FontWeight.Medium, ColorRole.Primary);
            label.rectTransform.Fill(22f, 8f, 22f, 8f);
            UIFactory.MakeClickable(chip, () => Submit(prompt), 0.97f);
        }

        public override void OnHide()
        {
            if (_isListening) GuideSpeech.StopListening();
            _isListening = false;
        }

        void StartVoiceInput()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            AppManager.Permissions.RequestMicrophone(state =>
            {
                if (state != PermissionState.Granted)
                {
                    AddMessage(false, "Microphone access is needed for voice search. You can still type your question.");
                    return;
                }
                _isListening = true;
                AddMessage(false, "Listening for your question…");
                GuideSpeech.Listen(gameObject.name, "OnVoiceRecognitionResult", CampusLocalization.Locale);
            });
#else
            AddMessage(false, "Voice search is available in the Android app. You can type your question here.");
#endif
        }

        public void OnVoiceRecognitionResult(string result)
        {
            if (!_isListening) return;
            _isListening = false;
            if (string.IsNullOrEmpty(result) || result.StartsWith("__ERROR__", StringComparison.Ordinal))
            {
                AddMessage(false, "I couldn’t hear that clearly. Tap the mic and try again, or type your question.");
                return;
            }
            _input.SetTextWithoutNotify(result);
            Submit(result);
        }

        void Submit(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            string query = raw.Trim();
            AddMessage(true, query);
            _input.SetTextWithoutNotify("");
            _input.DeactivateInputField();
            Respond(query);
            Canvas.ForceUpdateCanvases();
            _chatScroll.verticalNormalizedPosition = 0f;
        }

        void Respond(string query)
        {
            query = CampusLocalization.QueryToEnglish(query);
            string q = query.ToLowerInvariant();
            if (ContainsAny(q, "what class now", "happening now", "current class", "class right now", "what is next", "next class"))
            {
                RespondCurrentOrNextClass(q.Contains("next"));
                return;
            }
            if (ContainsAny(q, "nearby", "near me", "closest", "around me"))
            {
                RespondNearby();
                return;
            }
            if (ContainsAny(q, "step-free", "step free", "wheelchair", "accessible route"))
            {
                AddMessage(false, "Step-free routes can use lifts instead of stairs. Turn on Prefer step-free routes in Settings, then choose a destination to compare its available route.");
                AddAction("Open navigation settings", () => AppManager.Screens.Push(ScreenId.Settings));
                return;
            }
            if (ContainsAny(q, "report", "feedback", "problem", "broken", "issue"))
            {
                AddMessage(false, "I can open the campus issue form so you can report a wrong room label, route, or facility problem.");
                AddAction("Open issue report", () => AppManager.Screens.Push(ScreenId.Feedback));
                return;
            }
            if (ContainsAny(q, "timetable", "schedule", "classes today", "what classes", "my class"))
            {
                if (!AppManager.Schedule.IsActive)
                {
                    AddMessage(false, "Mike’s timetable period has ended. You can still browse the room and lab subject directory from the Schedule screen.");
                    AddAction("Open timetable & floor board", () => AppManager.Screens.Push(ScreenId.Schedule));
                    return;
                }
                AddMessage(false, "Mike’s weekday timetable is the same Monday to Friday:");
                int count = 0;
                foreach (var entry in AppManager.Schedule.Entries)
                {
                    if (entry.profile != "Mike") continue;
                    var d = AppManager.Destinations.Get(entry.destinationId);
                    AddMessage(false, entry.start + "–" + entry.end + "  ·  " + entry.subject + (d != null ? "  ·  " + d.roomNumber + " (" + AppManager.Map.FloorName(d.floorId) + ")" : ""));
                    if (d != null && count < 2)
                    {
                        string id = d.id;
                        AddAction("Navigate to " + d.roomNumber, () => AppManager.Screens.Push(ScreenId.Details, id));
                    }
                    count++;
                }
                if (count == 0) AddMessage(false, "I couldn’t find Mike’s timetable in the campus data yet.");
                return;
            }

            string cleaned = CleanQuery(query);
            var matches = DestinationSearch.Search(AppManager.Destinations.All, cleaned, null, AppManager.Destinations.CategoryName);
            if (matches.Count > 0)
            {
                int shown = Mathf.Min(3, matches.Count);
                AddMessage(false, "Here are the closest campus matches:");
                for (int i = 0; i < shown; i++) AddDestination(matches[i].destination);
                return;
            }
            if (q.Contains("floor") || q.Contains("subject"))
            {
                AddMessage(false, "I can show the subjects and room numbers assigned to a floor. Open the floor board and choose Ground Floor or Floors 1–5.");
                AddAction("Open floor board", () => AppManager.Screens.Push(ScreenId.Schedule));
                return;
            }
            AddMessage(false, "I couldn’t match that to the campus directory. Try a room number (like 001 or 206), a subject, a lab, a restroom, or ask for Mike’s timetable.");
        }

        void RespondCurrentOrNextClass(bool next)
        {
            if (!AppManager.Schedule.IsActive)
            {
                AddMessage(false, "Mike’s timetable period has ended. You can still browse the room and lab subject directory from the Schedule screen.");
                AddAction("Open timetable & floor board", () => AppManager.Screens.Push(ScreenId.Schedule));
                return;
            }
            var now = DateTime.Now;
            if (now.DayOfWeek == DayOfWeek.Saturday || now.DayOfWeek == DayOfWeek.Sunday)
            {
                AddMessage(false, "Mike’s timetable is for weekdays, Monday to Friday. I can still show the room and lab subject directory.");
                AddAction("Open timetable & floor board", () => AppManager.Screens.Push(ScreenId.Schedule));
                return;
            }
            ScheduleEntry selected = null;
            int nowMinutes = now.Hour * 60 + now.Minute;
            int selectedStart = int.MaxValue;
            foreach (var entry in AppManager.Schedule.Entries)
            {
                if (entry.profile != "Mike") continue;
                int start, end;
                if (!TryMinutes(entry.start, out start) || !TryMinutes(entry.end, out end)) continue;
                bool active = nowMinutes >= start && nowMinutes < end;
                bool upcoming = start > nowMinutes && start < selectedStart;
                if ((!next && active) || (next && upcoming))
                {
                    selected = entry;
                    selectedStart = start;
                    if (!next) break;
                }
            }
            if (selected == null)
            {
                AddMessage(false, next ? "There are no more classes in Mike’s timetable today." : "There is no class scheduled right now. Ask for the next class or open Mike’s timetable.");
                AddAction("Open Mike’s timetable", () => AppManager.Screens.Push(ScreenId.Schedule));
                return;
            }
            var destination = AppManager.Destinations.Get(selected.destinationId);
            string message = (next ? "Next class" : "Happening now") + ": " + selected.subject + " · " + selected.start + "–" + selected.end;
            if (destination != null) message += " · " + destination.roomNumber + " (" + AppManager.Map.FloorName(destination.floorId) + ")";
            AddMessage(false, message);
            if (destination != null)
            {
                string id = destination.id;
                AddAction("Navigate to " + destination.roomNumber, () => AppManager.Screens.Push(ScreenId.Details, id));
            }
        }

        static bool TryMinutes(string value, out int minutes)
        {
            minutes = 0;
            var parts = value.Split(':');
            int hour, minute;
            if (parts.Length != 2 || !int.TryParse(parts[0], out hour) || !int.TryParse(parts[1], out minute)) return false;
            minutes = hour * 60 + minute;
            return true;
        }

        void RespondNearby()
        {
            var start = AppManager.Navigation.CurrentStartPoint;
            if (start == null)
            {
                AddMessage(false, "Choose your current entrance, stair or lift lobby first so I can sort nearby places.");
                AddAction("Choose start point", () => StartPointPicker.Show(null));
                return;
            }
            var nearby = new List<KeyValuePair<Destination, float>>();
            foreach (var destination in AppManager.Destinations.All)
            {
                var route = AppManager.Map.Route(start, destination, RouteMode.Neutral);
                if (route.found) nearby.Add(new KeyValuePair<Destination, float>(destination, route.distanceMeters));
            }
            nearby.Sort((a, b) => a.Value.CompareTo(b.Value));
            if (nearby.Count == 0)
            {
                AddMessage(false, "I couldn’t calculate nearby places from this start point. Try choosing another entrance or landmark.");
                return;
            }
            AddMessage(false, "Closest mapped places from " + start.label + ":");
            int shown = Mathf.Min(3, nearby.Count);
            for (int i = 0; i < shown; i++) AddDestination(nearby[i].Key);
        }

        static bool ContainsAny(string text, params string[] values)
        {
            foreach (var value in values) if (text.Contains(value)) return true;
            return false;
        }

        static string CleanQuery(string query)
        {
            string[] remove = { "where is", "where's", "find", "show", "take me to", "navigate to", "go to", "please", "the", "a", "an", "room", "lab", "laboratory", "classroom" };
            string result = " " + query.ToLowerInvariant() + " ";
            foreach (string word in remove) result = result.Replace(" " + word + " ", " ");
            return result.Trim();
        }

        void AddDestination(Destination d)
        {
            string sub = d.roomNumber + "  ·  " + AppManager.Map.FloorName(d.floorId) + "  ·  " + AppManager.Destinations.CategoryName(d.category);
            AddMessage(false, d.name + "\n" + sub);
            string id = d.id;
            AddAction("Open destination & route", () => AppManager.Screens.Push(ScreenId.Details, id));
        }

        void AddAction(string label, Action action)
        {
            UIFactory.Button(_messages, CampusLocalization.T(label), ButtonStyle.Secondary, action, "navigation", 96f);
        }

        void AddMessage(bool user, string message)
        {
            if (!user) message = CampusLocalization.T(message);
            var card = UIFactory.Card(_messages, user ? "UserMessage" : "HopperMessage", user ? ColorRole.Elevated : ColorRole.Surface, Metrics.CardRadius, false);
            card.rectTransform.VStack(8f, UIFactory.Pad(24f, 20f, 18f, 18f));
            UIFactory.Text(card.rectTransform, user ? "YOU" : "HOPPER", TextSize.Micro, FontWeight.SemiBold, user ? ColorRole.TextSecondary : ColorRole.Primary).SingleLine();
            var label = UIFactory.Text(card.rectTransform, message, TextSize.BodySmall, FontWeight.Regular, ColorRole.TextPrimary);
            label.enableWordWrapping = true;
            label.Layout(-1f, Mathf.Clamp(64f + message.Length * 0.52f, 72f, 260f));
        }
    }
}
