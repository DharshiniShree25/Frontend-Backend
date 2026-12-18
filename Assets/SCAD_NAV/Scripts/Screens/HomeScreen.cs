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
    /// SCREEN 04 — Home dashboard: header, search, start-point status, quick map access,
    /// category cards, popular and recent destinations.
    /// </summary>
    public class HomeScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.Home; } }
        public override bool ShowsBottomNav { get { return true; } }
        public override ScreenId Tab { get { return ScreenId.Home; } }

        RectTransform _content;
        ScrollRect _scroll;

        protected override void Build()
        {
            _scroll = UIFactory.ScrollList(Content, out _content, Metrics.Gap);
            _scroll.GetComponent<RectTransform>().Fill();
        }

        public override void OnShow(object args)
        {
            Rebuild();
        }

        void Rebuild()
        {
            UIFactory.Clear(_content);
            var c = _content;

            // Header
            var header = UIFactory.Rect(c, "Header");
            header.HStack(28f, UIFactory.Pad(0, 0, 24f, 8f));
            header.Layout(170f);
            var logo = UIFactory.Picture(header, "Art/Logos/scadnav_mark", "Logo");
            logo.Layout(120f, 120f, 0);
            var titles = UIFactory.Rect(header, "Titles");
            titles.VStack(0f, null, TextAnchor.MiddleLeft);
            titles.Layout(-1, -1, 1);
            UIFactory.Text(titles, "SCAD <color=#" + ColorUtility.ToHtmlStringRGB(ThemeManager.Color(ColorRole.Primary)) + ">NAV</color>",
                TextSize.H2, FontWeight.Bold).SingleLine();
            UIFactory.Text(titles, AppManager.Destinations.Building + "  ·  " + AppManager.Destinations.Institution,
                TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary).SingleLine();
            UIFactory.IconButton(header, "qr_code_scanner", () => AppManager.Screens.Push(ScreenId.QRScanner), ColorRole.Surface, ColorRole.TextPrimary, 112f);
            UIFactory.IconButton(header, "help", () => AppManager.Screens.Push(ScreenId.Help), ColorRole.Surface, ColorRole.TextPrimary, 112f);

            Widgets.SearchLauncher(c, () => AppManager.Screens.Push(ScreenId.Search));

            var hopper = UIFactory.Card(c, "HopperAssistant", ColorRole.Elevated, Metrics.CardRadius, true);
            hopper.Holder().Layout(176f);
            hopper.rectTransform.HStack(24f, UIFactory.Pad(36f, 30f));
            UIFactory.Icon(hopper.rectTransform, "smart_toy", 68f, ColorRole.Primary);
            var hopperText = UIFactory.Rect(hopper.rectTransform, "AssistantText");
            hopperText.VStack(4f, null, TextAnchor.MiddleLeft);
            hopperText.Layout(-1f, -1f, 1f);
            UIFactory.Text(hopperText, "Ask Hopper AI", TextSize.Body, FontWeight.SemiBold).SingleLine();
            UIFactory.Text(hopperText, "Find rooms, labs, classes and routes", TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary);
            UIFactory.Icon(hopper.rectTransform, "arrow_forward", 48f, ColorRole.TextSecondary);
            UIFactory.MakeClickable(hopper, () => AppManager.Screens.Push(ScreenId.Assistant), 0.98f);

            BuildLocationStatus(c);
            BuildTimetableCard(c);
            BuildCapturePlaceCard(c);
            if (AppManager.Destinations.IsFixture) Widgets.FixtureBanner(c, "Development sample data is active.");
            else if (AppManager.Map.IsApproximate) Widgets.FixtureBanner(c, "Measured corridor map · some interior positions are approximate.");
            BuildMapCard(c);

            // Categories (2 x 2)
            UIFactory.SectionHeader(c, "Browse by category", "See all", () => AppManager.Screens.Push(ScreenId.Search));
            var cats = AppManager.Destinations.Categories;
            for (int r = 0; r < cats.Count; r += 2)
            {
                var row = UIFactory.Rect(c, "CategoryRow");
                var h = row.HStack(Metrics.Gap);
                h.childForceExpandWidth = true;
                h.childForceExpandHeight = true;   // equal-height cards
                row.Layout(290f);
                for (int k = r; k < Mathf.Min(r + 2, cats.Count); k++) BuildCategoryCard(row, cats[k]);
            }

            // Popular
            var popular = AppManager.Destinations.Popular();
            if (popular.Count > 0)
            {
                UIFactory.SectionHeader(c, "Popular destinations");
                foreach (var d in popular) DestinationRowWithEta(c, d);
            }

            // Recent
            UIFactory.SectionHeader(c, "Recent destinations", AppManager.History.Entries.Count > 0 ? "History" : null,
                () => AppManager.Screens.SwitchTab(ScreenId.History));
            var recent = AppManager.History.RecentDestinationIds(3);
            if (recent.Count == 0)
            {
                var empty = UIFactory.Card(c, "RecentEmpty", ColorRole.Surface, Metrics.CardRadius, false);
                empty.rectTransform.HStack(28f, UIFactory.Pad(40f, 36f));
                UIFactory.Icon(empty.rectTransform, "history", 60f, ColorRole.TextMuted);
                UIFactory.Text(empty.rectTransform, "Places you navigate to will appear here.", TextSize.BodySmall,
                    FontWeight.Regular, ColorRole.TextSecondary).Layout(-1, -1, 1);
            }
            else
            {
                foreach (var id in recent)
                {
                    var d = AppManager.Destinations.Get(id);
                    if (d != null) DestinationRowWithEta(c, d);
                }
            }
            _scroll.verticalNormalizedPosition = 1f;
        }

        void BuildLocationStatus(RectTransform parent)
        {
            var start = AppManager.Navigation.CurrentStartPoint;
            var card = UIFactory.Card(parent, "LocationStatus");
            card.rectTransform.HStack(28f, UIFactory.Pad(36f, 28f, 30f, 30f));
            var dotHolder = UIFactory.Rect(card.rectTransform, "Dot");
            dotHolder.Layout(96f, 96f, 0);
            var pulse = UIFactory.Circle(dotHolder, "Pulse", ColorRole.Primary, 96f, 0.5f);
            pulse.gameObject.AddComponent<Pulse>();
            var dot = UIFactory.Circle(dotHolder, "Dot", ColorRole.Primary, 40f);
            dot.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            pulse.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));

            var texts = UIFactory.Rect(card.rectTransform, "Texts");
            texts.VStack(4f, null, TextAnchor.MiddleLeft);
            texts.Layout(-1, -1, 1);
            UIFactory.Text(texts, "Starting from", TextSize.Micro, FontWeight.Medium, ColorRole.TextSecondary).SingleLine();
            UIFactory.Text(texts, start != null ? start.label : "No start point", TextSize.Body, FontWeight.SemiBold).SingleLine();
            UIFactory.Text(texts, "Indoor positioning off · set your start manually", TextSize.Micro, FontWeight.Regular,
                ColorRole.TextMuted).SingleLine();
            var change = UIFactory.Button(card.rectTransform, "Change", ButtonStyle.Secondary, () => StartPointPicker.Show(Rebuild), null, 104f);
            var le = change.GetComponent<LayoutElement>();
            le.preferredWidth = 230f;
            le.flexibleWidth = 0f;
        }

        void BuildMapCard(RectTransform parent)
        {
            var card = UIFactory.Card(parent, "MapCard", ColorRole.Elevated);
            card.Holder().Layout(300f);
            var art = UIFactory.Picture(card.transform, ThemeManager.IsDark ? "Art/Illustrations/building_iso_dark" : "Art/Illustrations/building_iso_light", "Art");
            art.rectTransform.anchorMin = new Vector2(0.52f, 0f);
            art.rectTransform.anchorMax = new Vector2(1f, 1f);
            art.rectTransform.offsetMin = new Vector2(0, 10f);
            art.rectTransform.offsetMax = new Vector2(-10f, -10f);
            var texts = UIFactory.Rect(card.transform, "Texts");
            texts.anchorMin = new Vector2(0, 0);
            texts.anchorMax = new Vector2(0.58f, 1);
            texts.offsetMin = new Vector2(48f, 36f);
            texts.offsetMax = new Vector2(0, -36f);
            texts.VStack(10f, null, TextAnchor.MiddleLeft);
            UIFactory.Text(texts, "Indoor floor map", TextSize.Title, FontWeight.Bold).SingleLine();
            int floors = AppManager.Map.Floors.Count;
            UIFactory.Text(texts, floors + (floors == 1 ? " floor" : " floors") + " · rooms, stairs and lifts", TextSize.Caption,
                FontWeight.Regular, ColorRole.TextSecondary);
            var open = UIFactory.Badge(texts, "Open map", ColorRole.Primary, ColorRole.OnPrimary, 1f, "map");
            open.Layout(70f);
            UIFactory.MakeClickable(card, () => AppManager.Screens.Push(ScreenId.Map, null), 0.98f);
        }

        void BuildTimetableCard(RectTransform parent)
        {
            var card = UIFactory.Card(parent, "TimetableCard", ColorRole.Surface);
            card.rectTransform.HStack(26f, UIFactory.Pad(32f, 30f, 22f, 22f));
            var icon = Widgets.IconTile(card.rectTransform, "calendar_month", 100f, ColorRole.Primary, ColorRole.OnPrimary);
            icon.Layout(100f, 100f, 0);
            var texts = UIFactory.Rect(card.rectTransform, "ScheduleText");
            texts.VStack(4f, null, TextAnchor.MiddleLeft);
            texts.Layout(-1, -1, 1);
            UIFactory.Text(texts, "Timetable & My Schedule", TextSize.Body, FontWeight.SemiBold).SingleLine();
            UIFactory.Text(texts, "Add or remove classes · rooms & labs", TextSize.Micro, FontWeight.Regular, ColorRole.TextSecondary);
            UIFactory.Icon(card.rectTransform, "chevron_right", 54f, ColorRole.TextSecondary);
            UIFactory.MakeClickable(card, () => AppManager.Screens.Push(ScreenId.Schedule, null), 0.98f);
        }

        void BuildCapturePlaceCard(RectTransform parent)
        {
            var card = UIFactory.Card(parent, "CapturePlaceCard", ColorRole.Surface);
            card.rectTransform.HStack(26f, UIFactory.Pad(32f, 30f, 22f, 22f));
            var icon = Widgets.IconTile(card.rectTransform, "photo_camera", 100f, ColorRole.Primary, ColorRole.OnPrimary);
            icon.Layout(100f, 100f, 0);
            var texts = UIFactory.Rect(card.rectTransform, "CaptureText");
            texts.VStack(4f, null, TextAnchor.MiddleLeft);
            texts.Layout(-1, -1, 1);
            UIFactory.Text(texts, "Capture & Add Place Online", TextSize.Body, FontWeight.SemiBold).SingleLine();
            UIFactory.Text(texts, "Snap photo/video of new room or environment · AWS sync", TextSize.Micro, FontWeight.Regular, ColorRole.TextSecondary);
            UIFactory.Icon(card.rectTransform, "chevron_right", 54f, ColorRole.TextSecondary);
            UIFactory.MakeClickable(card, () => AppManager.Screens.Push(ScreenId.CapturePlace, null), 0.98f);
        }

        void BuildCategoryCard(RectTransform row, CategoryInfo cat)
        {
            var card = UIFactory.Card(row, "Cat_" + cat.id);
            card.Holder().Layout(-1, -1, 1);
            card.rectTransform.VStack(16f, UIFactory.Pad(40f, 36f), TextAnchor.UpperLeft);
            // holder keeps the icon tile at its own size inside the vertical stack
            var holder = UIFactory.Rect(card.rectTransform, "TileHolder");
            holder.HStack(0, null, TextAnchor.MiddleLeft);
            holder.Layout(116f);
            Widgets.IconTile(holder, cat.icon, 116f, ColorRole.Primary, ColorRole.OnPrimary);
            UIFactory.Spacer(card.rectTransform, 4f);
            UIFactory.Text(card.rectTransform, cat.name, TextSize.Body, FontWeight.SemiBold).SingleLine();
            int n = AppManager.Destinations.CountInCategory(cat.id);
            UIFactory.Text(card.rectTransform, n + (n == 1 ? " place" : " places"), TextSize.Caption, FontWeight.Regular,
                ColorRole.TextSecondary).SingleLine();
            string id = cat.id;
            UIFactory.MakeClickable(card, () => AppManager.Screens.Push(ScreenId.Search, new SearchScreen.Args { category = id }), 0.97f);
        }

        static void DestinationRowWithEta(RectTransform parent, Destination d)
        {
            var nav = AppManager.Navigation;
            var route = AppManager.Map.Route(nav.CurrentStartPoint, d, AppManager.Settings.PreferredRouteMode);
            string eta = route.found ? MapManager.FormatDuration(route.durationSeconds) : null;
            string sub = d.roomNumber + "  ·  " + AppManager.Map.FloorName(d.floorId)
                         + (route.found ? "  ·  " + MapManager.FormatDistance(route.distanceMeters) : "");
            var id = d.id;
            Widgets.DestinationRow(parent, d, () => AppManager.Screens.Push(ScreenId.Details, id), sub, eta);
        }
    }

    /// <summary>Bottom sheet for choosing the manual start point (no indoor positioning yet).</summary>
    public static class StartPointPicker
    {
        public static void Show(System.Action onChanged)
        {
            var floors = new List<Overlays.SheetItem>();
            floors.Add(new Overlays.SheetItem
            {
                icon = "qr_code_scanner",
                title = "Scan entrance QR code",
                subtitle = "SCAD Entrance or SCLAS Entrance",
                onPick = () => AppManager.Screens.Push(ScreenId.QRScanner)
            });
            foreach (var floor in AppManager.Map.Floors)
            {
                string floorId = floor.id;
                floors.Add(new Overlays.SheetItem
                {
                    icon = "layers",
                    title = floor.name,
                    onPick = () => ShowFloor(floorId, onChanged)
                });
            }
            Overlays.Sheet("Choose your current floor", floors,
                "Or scan an entrance QR label, or choose the staircase or lift lobby nearest to you.");
        }

        static void ShowFloor(string floorId, System.Action onChanged)
        {
            var current = AppManager.Navigation.CurrentStartPoint;
            var items = new List<Overlays.SheetItem>();
            if (floorId == "G")
            {
                items.Add(new Overlays.SheetItem
                {
                    icon = "qr_code_scanner",
                    title = "Scan entrance QR code",
                    subtitle = "Use the SCAD or SCLAS entrance QR label",
                    onPick = () => AppManager.Screens.Push(ScreenId.QRScanner)
                });
            }
            items.Add(new Overlays.SheetItem
            {
                icon = "photo_camera",
                title = "Suggest my start point",
                subtitle = "Use the camera to compare this view with the campus videos",
                onPick = () => AppManager.Screens.Push(ScreenId.StartPointRecognition,
                    new StartPointRecognitionScreen.Args { floorId = floorId, onChanged = onChanged })
            });
            foreach (var point in AppManager.Map.StartPoints)
            {
                var p = point;
                var node = AppManager.Map.Graph != null ? AppManager.Map.Graph.GetNode(p.nodeId) : null;
                if (node == null || node.floorId != floorId) continue;
                string icon = p.nodeId.IndexOf("lift", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "elevator" :
                              p.nodeId.IndexOf("stair", System.StringComparison.OrdinalIgnoreCase) >= 0 ? "stairs" : "door_front";
                items.Add(new Overlays.SheetItem
                {
                    icon = icon,
                    title = p.label,
                    selected = current != null && current.id == p.id,
                    onPick = () =>
                    {
                        AppManager.Navigation.SetStartPoint(p.id);
                        Overlays.Toast("Start point set to " + p.label, "my_location");
                        if (onChanged != null) onChanged();
                    }
                });
            }
            Overlays.Sheet("Where are you on " + AppManager.Map.FloorName(floorId) + "?", items,
                "Indoor position is not tracked. Choose the landmark closest to where you are standing.");
        }
    }
}
