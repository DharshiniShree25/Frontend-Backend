using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Data;
using SCADNav.Managers;
using SCADNav.Utilities;

namespace SCADNav.UI.Screens
{
    /// <summary>Mike's weekly classes plus the class/lab subject directory for the selected floor.</summary>
    public class ScheduleScreen : ScreenBase
    {
        public class Args { public string floorId; }
        public override ScreenId Id { get { return ScreenId.Schedule; } }

        RectTransform _list;
        ScrollRect _scroll;
        string _floorId = "G";

        protected override void Build()
        {
            BuildHeader("Timetable & Floor Board", true);
            var body = BodyBelowHeader();
            _scroll = UIFactory.ScrollList(body, out _list, Metrics.Gap);
            _scroll.GetComponent<RectTransform>().Fill();
        }

        public override void OnShow(object args)
        {
            var a = args as Args;
            if (a != null && !string.IsNullOrEmpty(a.floorId)) _floorId = a.floorId;
            if (AppManager.Map.Floor(_floorId) == null && AppManager.Map.Floors.Count > 0) _floorId = AppManager.Map.Floors[0].id;
            Render();
        }

        void Render()
        {
            UIFactory.Clear(_list);
            UIFactory.Text(_list, "TIMETABLE & MY SCHEDULE", TextSize.Micro, FontWeight.SemiBold, ColorRole.Primary).Layout(56f);
            UIFactory.Text(_list, "Same schedule Monday to Friday for " + AppManager.Schedule.DurationMonths + " months", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary).Layout(52f);
            if (!AppManager.Schedule.IsActive)
                UIFactory.Text(_list, "This timetable period has ended. Ask the department for an updated schedule.",
                    TextSize.Caption, FontWeight.Medium, ColorRole.Warning).Layout(76f);
            UIFactory.Button(_list, "Add class to my schedule", ButtonStyle.Primary, ShowAddScheduleModal, "add");
            UIFactory.Text(_list, "Dustin’s floor board · choose a floor to see its subjects and room numbers", TextSize.Caption, FontWeight.Medium, ColorRole.TextPrimary).Layout(76f);
            BuildFloorPicker();

            UIFactory.SectionHeader(_list, "Classes on " + AppManager.Map.FloorName(_floorId), "Add", ShowAddScheduleModal);
            var timed = AppManager.Schedule.ForFloor(_floorId);
            if (timed.Count == 0)
                UIFactory.Text(_list, "No timetable periods are assigned to this floor yet. Tap Add above to add your class, or browse the room & lab directory below.",
                    TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary).Layout(96f);
            else
                foreach (var entry in timed) BuildTimedEntry(entry);

            if (AppManager.Schedule.HiddenBuiltInCount > 0)
            {
                UIFactory.Button(_list, "Restore hidden default classes (" + AppManager.Schedule.HiddenBuiltInCount + ")", ButtonStyle.Ghost, () =>
                {
                    AppManager.Schedule.RestoreBuiltInEntries();
                    Overlays.Toast("Restored default timetable classes", "refresh");
                    Render();
                }, "refresh", 100f);
            }

            UIFactory.SectionHeader(_list, "Room & lab subject directory", "Capture / Add",
                () => AppManager.Screens.Push(ScreenId.CapturePlace, new CapturePlaceScreen.Args { floorId = _floorId }));
            var places = new List<Destination>();
            foreach (var d in AppManager.Destinations.All)
                if (d.floorId == _floorId && (d.category == "classroom" || d.category == "laboratory" || AppManager.Destinations.IsCustomClassroom(d.id)))
                    places.Add(d);
            places.Sort((a, b) => string.Compare(a.roomNumber, b.roomNumber, StringComparison.OrdinalIgnoreCase));
            foreach (var d in places)
            {
                string id = d.id;
                bool isCustom = AppManager.Destinations.IsCustomClassroom(id);
                string sub = d.roomNumber + "  ·  " + AppManager.Destinations.CategoryName(d.category) + (isCustom ? "  ·  Added" : "");
                Widgets.DestinationRow(_list, d, () => AppManager.Screens.Push(ScreenId.Details, id), sub, null, "chevron_right");
                if (isCustom)
                {
                    UIFactory.Button(_list, "Remove added place (" + d.roomNumber + ")", ButtonStyle.Ghost, () =>
                    {
                        AppManager.Destinations.RemoveCustomClassroom(id);
                        if (AppManager.CloudPlaces != null) AppManager.CloudPlaces.DeleteOnlinePlace(id, null);
                        Overlays.Toast("Removed " + d.roomNumber, "delete");
                        Render();
                    }, "delete", 92f);
                }
            }
            UIFactory.Button(_list, "Open floor map", ButtonStyle.Secondary,
                () => AppManager.Screens.Push(ScreenId.Map, null), "map");
        }

        void BuildFloorPicker()
        {
            var floorList = AppManager.Map.Floors;
            for (int rowIndex = 0; rowIndex < floorList.Count; rowIndex += 3)
            {
                var row = UIFactory.Rect(_list, "FloorPicker_" + rowIndex);
                var h = row.HStack(14f);
                h.childForceExpandWidth = true;
                row.Layout(116f);
                for (int i = rowIndex; i < Mathf.Min(rowIndex + 3, floorList.Count); i++)
                {
                    var floor = floorList[i];
                    string id = floor.id;
                    UIFactory.Button(row, floor.shortName == "G" ? "Ground" : "Floor " + floor.shortName,
                        id == _floorId ? ButtonStyle.Primary : ButtonStyle.Secondary,
                        () => { _floorId = id; Render(); }, null, 108f);
                }
            }
        }

        void BuildTimedEntry(ScheduleEntry entry)
        {
            var destination = AppManager.Destinations.Get(entry.destinationId);
            var card = UIFactory.Card(_list, "Schedule_" + entry.start);
            card.rectTransform.VStack(10f, UIFactory.Pad(28f, 28f, 24f, 24f));
            string timeLabel = entry.start + "–" + entry.end + (entry.userAdded ? "  ·  MY SCHEDULE" : "");
            UIFactory.Text(card.rectTransform, timeLabel, TextSize.Micro, FontWeight.SemiBold, ColorRole.Primary).SingleLine();
            UIFactory.Text(card.rectTransform, entry.subject, TextSize.Body, FontWeight.SemiBold);
            UIFactory.Text(card.rectTransform, destination != null ? destination.roomNumber + " · " + AppManager.Map.FloorName(destination.floorId) : entry.kind,
                TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary).SingleLine();
            var actions = UIFactory.Rect(card.rectTransform, "Actions");
            actions.HStack(16f);
            actions.Layout(108f);
            if (destination != null)
            {
                string id = destination.id;
                UIFactory.Button(actions, "Navigate", ButtonStyle.Secondary,
                    () => AppManager.Screens.Push(ScreenId.Details, id), "navigation", 108f);
            }
            var captured = entry;
            UIFactory.Button(actions, "Remove", ButtonStyle.Secondary, () =>
            {
                AppManager.Schedule.RemoveEntry(captured);
                Overlays.Toast("Removed " + captured.subject + " from timetable", "delete");
                Render();
            }, "delete", 108f);
        }

        void ShowAddScheduleModal()
        {
            var rooms = new List<Destination>();
            foreach (var d in AppManager.Destinations.All)
                if (d.category == "classroom" || d.category == "laboratory" || AppManager.Destinations.IsCustomClassroom(d.id))
                    rooms.Add(d);
            rooms.Sort((a, b) =>
            {
                int fcmp = string.Compare(a.floorId, b.floorId, StringComparison.OrdinalIgnoreCase);
                return fcmp != 0 ? fcmp : string.Compare(a.roomNumber, b.roomNumber, StringComparison.OrdinalIgnoreCase);
            });
            Destination selectedRoom = null;
            foreach (var d in rooms)
                if (d.floorId == _floorId) { selectedRoom = d; break; }
            if (selectedRoom == null && rooms.Count > 0) selectedRoom = rooms[0];

            RectTransform body;
            Overlays.ScrollModal("Add to my schedule", out body, 0.84f);

            UIFactory.Text(body, "Classroom or Lab", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(44f);
            var roomBtn = UIFactory.Button(body,
                selectedRoom != null ? selectedRoom.roomNumber + " · " + selectedRoom.name + " (" + AppManager.Map.FloorName(selectedRoom.floorId) + ")" : "Pick a classroom",
                ButtonStyle.Secondary, null, "meeting_room", 112f);
            var roomBtnLabel = roomBtn.transform.Find("Row/Label").GetComponent<TextMeshProUGUI>();

            UIFactory.Text(body, "Subject name (tap to type)", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(44f);
            var subjectInput = Overlays.ModalInput(body, "e.g. App Development", selectedRoom != null ? selectedRoom.name : "");

            roomBtn.onClick.RemoveAllListeners();
            roomBtn.onClick.AddListener(() =>
            {
                AppManager.Haptics.Tap();
                PickRoomForSchedule(rooms, picked =>
                {
                    selectedRoom = picked;
                    roomBtnLabel.text = picked.roomNumber + " · " + picked.name + " (" + AppManager.Map.FloorName(picked.floorId) + ")";
                    subjectInput.text = picked.name;
                });
            });

            UIFactory.Text(body, "Class time (type or tap a slot)", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(44f);
            var timeRow = UIFactory.Rect(body, "TimeRow");
            var th = timeRow.HStack(16f);
            th.childForceExpandWidth = true;
            timeRow.Layout(108f);
            var startInput = Overlays.ModalInput(timeRow, "Start (09:00)", "09:00", 108f);
            var endInput = Overlays.ModalInput(timeRow, "End (10:00)", "10:00", 108f);

            var presetRow = UIFactory.Rect(body, "TimePresets");
            var ph = presetRow.HStack(10f);
            ph.childForceExpandWidth = true;
            presetRow.Layout(88f);
            foreach (var slot in new[] { new[] { "08:00", "09:00" }, new[] { "10:45", "11:45" }, new[] { "13:30", "14:30" } })
            {
                string st = slot[0], en = slot[1];
                UIFactory.Button(presetRow, st + "–" + en, ButtonStyle.Secondary, () =>
                {
                    startInput.text = st;
                    endInput.text = en;
                }, null, 84f);
            }

            UIFactory.Spacer(body, 8f);
            UIFactory.Button(body, "Save class", ButtonStyle.Primary, () =>
            {
                if (selectedRoom == null)
                {
                    Overlays.Toast("Please pick a classroom or lab", "error_outline");
                    return;
                }
                string subj = (subjectInput.text ?? "").Trim();
                if (string.IsNullOrEmpty(subj)) subj = selectedRoom.name;
                AppManager.Schedule.AddEntry(startInput.text, endInput.text, subj, selectedRoom.id, "class");
                _floorId = selectedRoom.floorId;
                Overlays.CloseTop();
                AppManager.Haptics.Success();
                Overlays.Toast("Added to your schedule", "check_circle");
                Render();
            }, "check_circle", 120f);
        }

        void PickRoomForSchedule(List<Destination> rooms, Action<Destination> onPick)
        {
            string filterFloor = _floorId;
            RectTransform listBody;
            Overlays.ScrollModal("Select classroom / lab", out listBody, 0.82f);

            Action renderPicker = null;
            renderPicker = () =>
            {
                UIFactory.Clear(listBody);
                var floors = AppManager.Map.Floors;
                for (int r = 0; r < floors.Count; r += 3)
                {
                    var row = UIFactory.Rect(listBody, "PickFloorRow_" + r);
                    var h = row.HStack(12f);
                    h.childForceExpandWidth = true;
                    row.Layout(96f);
                    for (int i = r; i < Mathf.Min(r + 3, floors.Count); i++)
                    {
                        var fl = floors[i];
                        string fid = fl.id;
                        UIFactory.Button(row, fl.shortName == "G" ? "Ground" : "F" + fl.shortName,
                            fid == filterFloor ? ButtonStyle.Primary : ButtonStyle.Secondary,
                            () => { filterFloor = fid; renderPicker(); }, null, 92f);
                    }
                }
                UIFactory.Divider(listBody);
                foreach (var d in rooms)
                {
                    if (d.floorId != filterFloor) continue;
                    var picked = d;
                    var btn = UIFactory.Button(listBody, picked.roomNumber + " · " + picked.name, ButtonStyle.Secondary, () =>
                    {
                        Overlays.CloseTop();
                        if (onPick != null) onPick(picked);
                    }, picked.category == "laboratory" ? "science" : "school", 112f);
                }
            };
            renderPicker();
        }
    }

    /// <summary>Feedback email composer, local history, and account-backed owner replies.</summary>
    public class FeedbackScreen : ScreenBase
    {
        [Serializable] class ReportList { public List<Report> reports = new List<Report>(); }
        [Serializable] class Report
        {
            public string id;
            public string category;
            public string message;
            public string contactEmail;
            public string created;
            public long createdAtUtcTicks;
            public bool cloudSynced;
            public string ownerReply;
            public long repliedAtUtcTicks;
        }

        RectTransform _list;
        RectTransform _history;
        RectTransform _form;
        TMP_InputField _message;
        TMP_InputField _contactEmail;
        TextMeshProUGUI _categoryLabel;
        TextMeshProUGUI _status;
        TextMeshProUGUI _historyTitle;
        string _category = "Wrong or missing location";
        const string StoreKey = "scadnav.feedback_reports";

        public override ScreenId Id { get { return ScreenId.Feedback; } }

        protected override void Build()
        {
            BuildHeader("Issue report & feedback", true);
            var body = BodyBelowHeader();
            var scroll = UIFactory.ScrollList(body, out _list, Metrics.Gap);
            scroll.GetComponent<RectTransform>().Fill();

            UIFactory.Text(_list, "Help improve SCAD NAV", TextSize.Title, FontWeight.Bold).Layout(72f);
            UIFactory.Text(_list, "Describe a map issue, incorrect destination, navigation problem, or suggestion.",
                TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary).Layout(98f);
            UIFactory.Text(_list, "Send reports from this screen to save them in Feedback history. Sign in to sync history across devices. Emails sent directly from your email app are not added to this list.",
                TextSize.Micro, FontWeight.Regular, ColorRole.TextMuted).Layout(88f);
            var form = UIFactory.Card(_list, "FeedbackForm");
            _form = form.rectTransform;
            form.rectTransform.VStack(20f, UIFactory.Pad(32f, 32f, 28f, 30f));
            UIFactory.Text(form.transform, "Send a report", TextSize.Body, FontWeight.SemiBold);
            UIFactory.Text(form.transform, "Report type", TextSize.Caption, FontWeight.Medium, ColorRole.TextSecondary);
            var categoryButton = UIFactory.Button(form.transform, _category, ButtonStyle.Secondary, PickCategory, "error_outline", 112f);
            _categoryLabel = categoryButton.GetComponentInChildren<TextMeshProUGUI>();
            _contactEmail = AddInput(form.transform, "Email address so the owner can reply", TMP_InputField.ContentType.EmailAddress, "ContactEmail", 112f);
            if (AppManager.CloudAccount != null && AppManager.CloudAccount.CurrentUser != null &&
                !string.IsNullOrEmpty(AppManager.CloudAccount.CurrentUser.Email))
                _contactEmail.text = AppManager.CloudAccount.CurrentUser.Email;
            UIFactory.Text(form.transform, "Your message", TextSize.Caption, FontWeight.Medium, ColorRole.TextSecondary);
            var field = UIFactory.RoundRect(form.transform, "FeedbackField", ColorRole.InputField, 32f);
            field.raycastTarget = true;
            field.Layout(300f);
            field.gameObject.SetActive(false);
            var area = UIFactory.Rect(field.transform, "TextArea").Fill(28f, 24f, 28f, 24f);
            area.gameObject.AddComponent<RectMask2D>();
            var placeholder = UIFactory.Text(area, "Tell us what happened…", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextMuted);
            placeholder.rectTransform.Fill();
            placeholder.raycastTarget = false;
            var content = UIFactory.Text(area, "", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextPrimary);
            content.rectTransform.Fill();
            content.enableWordWrapping = true;
            content.raycastTarget = false;
            _message = field.gameObject.AddComponent<TMP_InputField>();
            _message.targetGraphic = field;
            _message.textViewport = area;
            _message.textComponent = content;
            _message.placeholder = placeholder;
            _message.fontAsset = Fonts.Get(FontWeight.Regular);
            _message.pointSize = TextSize.BodySmall;
            _message.lineType = TMP_InputField.LineType.MultiLineNewline;
            _message.contentType = TMP_InputField.ContentType.Standard;
            _message.shouldHideMobileInput = false;
            _message.interactable = true;
            _message.characterLimit = 2000;
            field.gameObject.SetActive(true);
            UIFactory.Button(form.transform, "Send feedback by email", ButtonStyle.Primary, SendReport, "arrow_forward", 120f);
            UIFactory.Text(form.transform, "Your email app will open with the report addressed to " + FeedbackSupport.Email + ". You choose whether to send it.",
                TextSize.Micro, FontWeight.Regular, ColorRole.TextMuted);

            _status = UIFactory.Text(_list, "", TextSize.Caption, FontWeight.Medium, ColorRole.TextSecondary);
            _status.Layout(72f);
            _historyTitle = UIFactory.Text(_list, "Feedback history", TextSize.Title, FontWeight.Bold);
            _historyTitle.Layout(76f);
            _history = UIFactory.Rect(_list, "FeedbackHistory");
            _history.VStack(18f);
        }

        public override void OnShow(object args)
        {
            RenderCategory();
            bool supportAddress = AppManager.CloudAccount != null && AppManager.CloudAccount.IsSupportAddress;
            bool owner = AppManager.CloudAccount != null && AppManager.CloudAccount.IsFeedbackOwner;
            _form.gameObject.SetActive(!supportAddress);
            _historyTitle.text = supportAddress ? "Owner inbox · " + FeedbackSupport.Email : "Feedback history";
            LoadLocalHistory();
            if (AppManager.CloudAccount != null && AppManager.CloudAccount.IsSignedIn)
            {
                if (supportAddress && !owner)
                    _status.text = "Verify the support email, then sign out and back in before opening the owner inbox.";
                else
                {
                    _status.text = owner
                        ? "Verified support account. Replies saved here appear in the student's feedback history."
                        : "Signed in. Reports and owner replies sync to your account.";
                    if (!owner) SyncPendingFeedback();
                    RefreshCloudHistory(owner);
                }
            }
            else
            {
                _status.text = "Feedback is saved on this phone. Sign in to SCAD NAV to see replies in the app.";
            }
        }

        void PickCategory()
        {
            var options = new List<Overlays.SheetItem>();
            foreach (var label in new[] { "Wrong or missing location", "Incorrect route", "Accessibility issue", "App problem", "Suggestion" })
            {
                string choice = label;
                options.Add(new Overlays.SheetItem { icon = "error_outline", title = choice, selected = choice == _category,
                    onPick = () => { _category = choice; RenderCategory(); } });
            }
            Overlays.Sheet("Choose report type", options);
        }

        void RenderCategory()
        {
            if (_categoryLabel != null) _categoryLabel.text = CampusLocalization.T(_category);
        }

        TMP_InputField AddInput(Transform parent, string hint, TMP_InputField.ContentType contentType, string name, float height)
        {
            var field = UIFactory.RoundRect(parent, name, ColorRole.InputField, 30f);
            field.raycastTarget = true;
            field.Layout(height);
            field.gameObject.SetActive(false);
            var area = UIFactory.Rect(field.transform, "TextArea").Fill(28f, 12f, 28f, 12f);
            area.gameObject.AddComponent<RectMask2D>();
            var placeholder = UIFactory.Text(area, hint, TextSize.BodySmall, FontWeight.Regular, ColorRole.TextMuted, TextAlignmentOptions.MidlineLeft);
            placeholder.rectTransform.Fill();
            placeholder.SingleLine();
            placeholder.raycastTarget = false;
            var text = UIFactory.Text(area, "", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextPrimary, TextAlignmentOptions.MidlineLeft);
            text.rectTransform.Fill();
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;
            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = field;
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.fontAsset = Fonts.Get(FontWeight.Regular);
            input.pointSize = TextSize.BodySmall;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = contentType;
            input.shouldHideMobileInput = false;
            input.onFocusSelectAll = false;
            input.interactable = true;
            input.characterLimit = 180;
            field.gameObject.SetActive(true);
            return input;
        }

        void SyncPendingFeedback()
        {
            var data = JsonStore.Load<ReportList>(StoreKey);
            if (data.reports == null || AppManager.CloudAccount == null) return;
            foreach (var report in data.reports)
            {
                if (report == null || report.cloudSynced || string.IsNullOrEmpty(report.id)) continue;
                AppManager.CloudAccount.SubmitFeedback(report.id, report.category, report.message,
                    report.contactEmail, report.createdAtUtcTicks, (ok, status) =>
                    {
                        if (!ok) { if (_status != null) _status.text = status; return; }
                        var latest = JsonStore.Load<ReportList>(StoreKey);
                        var saved = latest.reports != null ? latest.reports.Find(r => r.id == report.id) : null;
                        if (saved != null) saved.cloudSynced = true;
                        JsonStore.Save(StoreKey, latest);
                        if (isActiveAndEnabled) RefreshCloudHistory(false);
                    });
            }
        }

        void SendReport()
        {
            string message = _message != null ? _message.text.Trim() : "";
            if (message.Length < 4)
            {
                Overlays.Toast("Add a short description first", "error_outline");
                return;
            }
            string contact = _contactEmail != null ? _contactEmail.text.Trim() : "";
            if (string.IsNullOrEmpty(contact) && AppManager.CloudAccount != null && AppManager.CloudAccount.CurrentUser != null)
                contact = AppManager.CloudAccount.CurrentUser.Email ?? "";
            if (string.IsNullOrEmpty(contact) || !contact.Contains("@"))
            {
                Overlays.Toast("Enter a valid email address so the owner can reply", "person");
                return;
            }
            long ticks = DateTime.UtcNow.Ticks;
            string id = "fb_" + Guid.NewGuid().ToString("N");
            var data = JsonStore.Load<ReportList>(StoreKey);
            if (data.reports == null) data.reports = new List<Report>();
            var report = new Report
            {
                id = id,
                category = _category,
                message = message,
                contactEmail = contact,
                created = DateTime.Now.ToString("yyyy-MM-dd HH:mm"),
                createdAtUtcTicks = ticks
            };
            data.reports.Insert(0, report);
            JsonStore.Save(StoreKey, data);
            _message.text = "";
            string body = "Category: " + _category + "\nReply to: " + (contact.Length == 0 ? "not provided" : contact) +
                          "\nSubmitted: " + report.created + "\nFeedback ID: " + id + "\n\n" + message;
            string url = "mailto:" + FeedbackSupport.Email + "?subject=" + Uri.EscapeDataString("SCAD NAV feedback · " + _category) +
                         "&body=" + Uri.EscapeDataString(body);
            try { Application.OpenURL(url); }
            catch (Exception e) { Debug.LogWarning("[SCAD NAV] Could not open email app: " + e.Message); }

            LoadLocalHistory();
            if (AppManager.CloudAccount != null && AppManager.CloudAccount.IsSignedIn)
            {
                _status.text = "Saved locally and opening email. Adding it to your account reply history…";
                AppManager.CloudAccount.SubmitFeedback(id, _category, message, contact, ticks, (ok, status) =>
                {
                    if (_status != null) _status.text = status;
                    if (ok)
                    {
                        report.cloudSynced = true;
                        var latest = JsonStore.Load<ReportList>(StoreKey);
                        if (latest.reports != null)
                        {
                            var saved = latest.reports.Find(r => r.id == id);
                            if (saved != null) saved.cloudSynced = true;
                            JsonStore.Save(StoreKey, latest);
                        }
                        RefreshCloudHistory(false);
                    }
                });
            }
            else
            {
                _status.text = "Saved to this phone. Your email app is ready to send the report.";
                Overlays.Toast("Report saved. Tap Send in your email app.", "check_circle");
            }
        }

        void LoadLocalHistory()
        {
            UIFactory.Clear(_history);
            var data = JsonStore.Load<ReportList>(StoreKey);
            bool owner = AppManager.CloudAccount != null && AppManager.CloudAccount.IsSupportAddress;
            if (owner)
            {
                UIFactory.Text(_history, "The verified support email can load reports and reply from this inbox.",
                    TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary);
                return;
            }
            if (data.reports == null || data.reports.Count == 0)
            {
                UIFactory.Text(_history, "No feedback sent yet.", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary);
                return;
            }
            foreach (var report in data.reports) AddHistoryCard(report.category, report.message, report.created,
                report.ownerReply, report.cloudSynced ? "Synced to your account" : "Saved on this device", null);
        }

        void RefreshCloudHistory(bool owner)
        {
            AppManager.CloudAccount.LoadFeedback(owner, (ok, items, status) =>
            {
                if (!ok) { if (_status != null) _status.text = status; return; }
                if (_status != null) _status.text = status;
                if (owner)
                {
                    UIFactory.Clear(_history);
                    if (items.Count == 0) UIFactory.Text(_history, "No reports have arrived yet.", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary);
                    foreach (var item in items)
                        AddHistoryCard(item.category, item.message,
                            new DateTime(item.createdAtUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                            item.ownerReply, string.IsNullOrEmpty(item.ownerReply) ? "Waiting for owner reply" : "Replied", item);
                    return;
                }

                var local = JsonStore.Load<ReportList>(StoreKey);
                if (local.reports == null) local.reports = new List<Report>();
                foreach (var item in items)
                {
                    var report = local.reports.Find(r => r.id == item.id);
                    if (report == null)
                    {
                        report = new Report { id = item.id, category = item.category, message = item.message,
                            contactEmail = item.contactEmail, created = new DateTime(item.createdAtUtcTicks, DateTimeKind.Utc).ToLocalTime().ToString("yyyy-MM-dd HH:mm"),
                            createdAtUtcTicks = item.createdAtUtcTicks, cloudSynced = true };
                        local.reports.Add(report);
                    }
                    report.ownerReply = item.ownerReply;
                    report.repliedAtUtcTicks = item.repliedAtUtcTicks;
                    report.cloudSynced = true;
                }
                local.reports.Sort((a, b) => b.createdAtUtcTicks.CompareTo(a.createdAtUtcTicks));
                JsonStore.Save(StoreKey, local);
                LoadLocalHistory();
            });
        }

        void AddHistoryCard(string category, string message, string created, string ownerReply, string status,
            CloudAccountService.FeedbackItem item)
        {
            var card = UIFactory.Card(_history, "FeedbackItem", ColorRole.Surface, Metrics.CardRadius, false);
            card.rectTransform.VStack(12f, UIFactory.Pad(28f, 28f, 24f, 24f));
            var head = UIFactory.Rect(card.rectTransform, "Head");
            head.HStack(16f);
            UIFactory.Text(head, string.IsNullOrEmpty(category) ? "Feedback" : category, TextSize.BodySmall, FontWeight.SemiBold, ColorRole.TextPrimary).Layout(-1, -1, 1);
            UIFactory.Text(head, status, TextSize.Micro, FontWeight.Medium, string.IsNullOrEmpty(ownerReply) ? ColorRole.Warning : ColorRole.Success).SingleLine();
            UIFactory.Text(card.rectTransform, message, TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary);
            UIFactory.Text(card.rectTransform, created, TextSize.Micro, FontWeight.Regular, ColorRole.TextMuted);
            if (!string.IsNullOrWhiteSpace(ownerReply))
            {
                UIFactory.Divider(card.rectTransform);
                UIFactory.Text(card.rectTransform, "SCAD NAV reply", TextSize.Caption, FontWeight.SemiBold, ColorRole.Primary);
                UIFactory.Text(card.rectTransform, ownerReply, TextSize.BodySmall, FontWeight.Regular, ColorRole.TextPrimary);
            }
            if (item != null)
            {
                if (!string.IsNullOrEmpty(item.contactEmail))
                    UIFactory.Text(card.rectTransform, "Reply contact: " + item.contactEmail, TextSize.Micro, FontWeight.Regular, ColorRole.TextMuted);
                var reply = AddInput(card.rectTransform, "Write a reply", TMP_InputField.ContentType.Standard, "ReplyInput", 150f);
                reply.characterLimit = 1000;
                UIFactory.Button(card.rectTransform, "Save reply to app history", ButtonStyle.Primary, () =>
                {
                    AppManager.CloudAccount.ReplyToFeedback(item.id, reply.text, (ok, msg) =>
                    {
                        if (_status != null) _status.text = msg;
                        if (ok) RefreshCloudHistory(true);
                    });
                }, "arrow_forward", 108f);
                if (!string.IsNullOrEmpty(item.contactEmail))
                    UIFactory.Button(card.rectTransform, "Email reply to student", ButtonStyle.Secondary, () =>
                    {
                        string replyBody = string.IsNullOrWhiteSpace(reply.text) ? item.ownerReply : reply.text.Trim();
                        string mail = "mailto:" + Uri.EscapeDataString(item.contactEmail) + "?subject=" +
                            Uri.EscapeDataString("Re: SCAD NAV feedback " + item.id) + "&body=" + Uri.EscapeDataString(replyBody ?? "");
                        Application.OpenURL(mail);
                    }, "open_in_new", 100f);
            }
        }
    }

    /// <summary>Android QR checkpoint scan entry point with quick entrance check-in and manual fallback.</summary>
    public class QRScannerScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.QRScanner; } }

        protected override void Build()
        {
            BuildHeader("Scan an entrance QR", true);
            var body = BodyBelowHeader();
            var content = UIFactory.Rect(body, "QRContent").Fill();
            content.VStack(20f, UIFactory.Pad(Metrics.Margin, Metrics.Margin, 28f, 28f), TextAnchor.MiddleCenter);
            var iconHolder = UIFactory.Rect(content, "QRMarkHolder");
            iconHolder.HStack(0f, null, TextAnchor.MiddleCenter);
            iconHolder.Layout(184f);
            var mark = UIFactory.Circle(iconHolder, "QRMark", ColorRole.Primary, 184f, 0.14f);
            mark.Layout(184f, 184f, 0);
            var icon = UIFactory.Icon(mark.transform, "qr_code_scanner", 96f, ColorRole.Primary);
            icon.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
            var text = UIFactory.Text(content, "Scan the QR label at the SCAD Entrance or SCLAS Entrance to set your starting point.",
                TextSize.Body, FontWeight.Regular, ColorRole.TextSecondary, TextAlignmentOptions.Center);
            text.Layout(120f);
            UIFactory.Button(content, "Start QR scanner", ButtonStyle.Primary, QRScannerBridge.StartScan, "qr_code_scanner");

            var quickRow = UIFactory.Rect(content, "QuickEntrances");
            var qh = quickRow.HStack(16f);
            qh.childForceExpandWidth = true;
            quickRow.Layout(112f);
            UIFactory.Button(quickRow, "SCAD Entrance", ButtonStyle.Secondary, () => PickEntrance("start_scad_entrance"), "door_front", 108f);
            UIFactory.Button(quickRow, "SCLAS Entrance", ButtonStyle.Secondary, () => PickEntrance("start_sclas_entrance"), "door_front", 108f);

            UIFactory.Button(content, "Choose any floor / stairs / lift", ButtonStyle.Ghost,
                () => StartPointPicker.Show(() => { if (AppManager.Screens != null) AppManager.Screens.Back(); }), "my_location");
            UIFactory.Text(content, "Supported QR payloads: SCADNAV:start_scad_entrance and SCADNAV:start_sclas_entrance.",
                TextSize.Micro, FontWeight.Regular, ColorRole.TextMuted, TextAlignmentOptions.Center);
        }

        static void PickEntrance(string startPointId)
        {
            var point = AppManager.Map.GetStartPoint(startPointId);
            if (point == null) return;
            AppManager.Navigation.SetStartPoint(point.id);
            if (AppManager.Screens != null) AppManager.Screens.SwitchTab(ScreenId.Home);
            Overlays.Toast("Start point set: " + point.label, "my_location");
        }
    }
}
