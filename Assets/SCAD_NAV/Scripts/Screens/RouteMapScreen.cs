using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Data;
using SCADNav.Managers;
using SCADNav.Maps;
using SCADNav.Navigation;

namespace SCADNav.UI.Screens
{
    /// <summary>
    /// SCREEN 07 — Route preview / indoor map. Renders the floor plan with the A* route, start and
    /// destination markers, floor selector, zoom/pan controls, route summary (time, distance, floors)
    /// and turn-by-turn steps. Without a destination it works as a browsable building map.
    /// </summary>
    public class RouteMapScreen : ScreenBase
    {
        public class Args
        {
            public string destinationId;
        }

        public override ScreenId Id { get { return ScreenId.Map; } }

        TextMeshProUGUI _title, _subtitle;
        FloorMapView _map;
        RectTransform _floorSelector;
        RectTransform _panel;
        RectTransform _panelContent;
        ScrollRect _stepsScroll;
        RectTransform _steps;
        bool _expanded;
        LayoutElement _stepsLayout;

        Destination _dest;
        NavigationSession _session;
        string _floorId;
        int _selectedStep = -1;
        RouteMode _lastWalkingMode = RouteMode.Neutral;

        const float PanelCollapsedSteps = 330f;
        const float PanelExpandedSteps = 900f;

        protected override void Build()
        {
            // Header
            var header = UIFactory.Rect(Content, "Header").TopBar(Metrics.HeaderHeight);
            header.HStack(24f, UIFactory.Pad(Metrics.Margin - 16f, Metrics.Margin, 24f, 8f));
            UIFactory.IconButton(header, "arrow_back", () => AppManager.Screens.Back(), ColorRole.Surface, ColorRole.TextPrimary, 112f);
            var titles = UIFactory.Rect(header, "Titles");
            titles.VStack(0f, null, TextAnchor.MiddleLeft);
            titles.Layout(-1, -1, 1);
            _title = UIFactory.Text(titles, "Indoor map", TextSize.Title, FontWeight.Bold).SingleLine();
            _subtitle = UIFactory.Text(titles, "", TextSize.Micro, FontWeight.Regular, ColorRole.TextSecondary).SingleLine();
            UIFactory.IconButton(header, "search", () => AppManager.Screens.Push(ScreenId.Search), ColorRole.Surface, ColorRole.TextPrimary, 112f);

            // Map area
            var mapArea = UIFactory.Rect(Content, "MapArea").Fill(0, Metrics.HeaderHeight, 0, 0);
            _map = FloorMapView.Create(mapArea);
            _map.RoomTapped += OnRoomTapped;

            // Sample-layout notice
            var notice = UIFactory.Badge(mapArea, "Measured corridor · some interior offsets approximate", ColorRole.Warning, ColorRole.Warning, 0.18f, "info");
            notice.rectTransform.Anchor(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0, -24f), Vector2.zero);
            notice.name = "FixtureNotice";

            // Floor selector (left)
            _floorSelector = UIFactory.Rect(mapArea, "Floors");
            _floorSelector.Anchor(new Vector2(0, 1), new Vector2(0, 1), new Vector2(36f, -120f), new Vector2(112f, 720f));
            var fbg = _floorSelector.gameObject.AddComponent<Image>();
            fbg.sprite = SpriteFactory.RoundedRect(56f);
            fbg.type = Image.Type.Sliced;
            _floorSelector.gameObject.AddComponent<ThemedGraphic>().Set(ColorRole.Surface, 0.95f);
            _floorSelector.VStack(8f, UIFactory.Pad(8f, 12f), TextAnchor.UpperCenter, true);

            // Zoom controls (right)
            var zoom = UIFactory.Rect(mapArea, "Zoom");
            zoom.Anchor(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-36f, -120f), new Vector2(112f, 380f));
            zoom.VStack(16f, null, TextAnchor.UpperCenter);
            UIFactory.IconButton(zoom, "add", () => _map.ZoomBy(1.4f), ColorRole.Surface, ColorRole.TextPrimary, 112f);
            UIFactory.IconButton(zoom, "remove", () => _map.ZoomBy(1f / 1.4f), ColorRole.Surface, ColorRole.TextPrimary, 112f);
            UIFactory.IconButton(zoom, "zoom_out_map", () => _map.FitToView(true), ColorRole.Surface, ColorRole.TextPrimary, 112f);

            // Bottom panel
            var panelImg = UIFactory.RoundRect(mapArea, "Panel", ColorRole.Surface, 56f);
            panelImg.raycastTarget = true;
            _panel = panelImg.rectTransform;
            _panel.anchorMin = new Vector2(0, 0);
            _panel.anchorMax = new Vector2(1, 0);
            _panel.pivot = new Vector2(0.5f, 0);
            _panel.offsetMin = new Vector2(0, -56f);
            _panel.offsetMax = new Vector2(0, 0);
            var shadow = UIFactory.Image(_panel, "Shadow", ColorRole.Shadow, 1f, SpriteFactory.SoftShadow(56f, 40f));
            shadow.rectTransform.Fill(-40f, -40f, -40f, -40f);
            shadow.transform.SetAsFirstSibling();
            shadow.IgnoreLayout();
            // shadow must render behind the panel: move it to a sibling placed before the panel
            shadow.transform.SetParent(mapArea, false);
            shadow.transform.SetSiblingIndex(panelImg.transform.GetSiblingIndex());
            var shRt = shadow.rectTransform;
            shRt.anchorMin = new Vector2(0, 0);
            shRt.anchorMax = new Vector2(1, 0);
            shRt.pivot = new Vector2(0.5f, 0);
            _panelShadow = shRt;

            _panel.VStack(20f, UIFactory.Pad(Metrics.Margin, Metrics.Margin, 28f, 56f + 36f), TextAnchor.UpperLeft, true);
            _panelContent = _panel;
        }

        RectTransform _panelShadow;

        void LateUpdate()
        {
            if (_panelShadow != null && _panel != null)
            {
                _panelShadow.offsetMin = new Vector2(-30f, -60f);
                _panelShadow.offsetMax = new Vector2(30f, _panel.rect.height - 56f + 30f);
            }
        }

        public override void OnShow(object args)
        {
            var a = args as Args;
            _dest = a != null ? AppManager.Destinations.Get(a.destinationId) : null;
            _expanded = false;
            _selectedStep = -1;
            transform.Find("SafeArea/Content/MapArea/FixtureNotice").gameObject.SetActive(AppManager.Map.IsApproximate);
            if (_dest != null)
            {
                var cur = AppManager.Navigation.Current;
                _session = cur != null && cur.destination == _dest ? cur : AppManager.Navigation.Prepare(_dest);
                if (_session.mode != RouteMode.StepFree) _lastWalkingMode = _session.mode;
                _floorId = _session.HasRoute ? _session.route.path[0].floorId : _dest.floorId;
            }
            else
            {
                _session = null;
                var start = AppManager.Navigation.CurrentStartPoint;
                var node = start != null && AppManager.Map.Graph != null ? AppManager.Map.Graph.GetNode(start.nodeId) : null;
                _floorId = node != null ? node.floorId : (AppManager.Map.Floors.Count > 0 ? AppManager.Map.Floors[0].id : null);
            }
            RenderAll();
        }

        void RenderAll()
        {
            if (_dest != null)
            {
                _title.text = _dest.name;
                _subtitle.text = _dest.roomNumber + "  ·  " + AppManager.Map.FloorName(_dest.floorId);
            }
            else
            {
                _title.text = "Indoor map";
                _subtitle.text = AppManager.Destinations.Building + "  ·  tap a room for details";
            }
            if (!AppManager.Map.IsLoaded)
            {
                UIFactory.Clear(_panelContent);
                EmptyState(_panelContent, "error_outline", "Map unavailable", AppManager.Map.LoadError ?? "The indoor map could not be loaded.");
                return;
            }
            BuildFloorSelector();
            BuildPanel();
            RenderMap();
        }

        void BuildFloorSelector()
        {
            UIFactory.Clear(_floorSelector);
            var floors = AppManager.Map.Floors;
            _floorSelector.gameObject.SetActive(AppManager.Map.HasMultipleFloors);
            var onRoute = _session != null && _session.HasRoute ? _session.route.FloorsInOrder() : new List<string>();
            // highest floor at the top, like a lift panel
            for (int i = floors.Count - 1; i >= 0; i--)
            {
                var f = floors[i];
                bool sel = f.id == _floorId;
                var cell = UIFactory.Circle(_floorSelector, "Floor_" + f.id, sel ? ColorRole.Primary : ColorRole.Transparent, 96f, 1f);
                cell.Layout(96f, 96f, 0);
                var t = UIFactory.Text(cell.transform, f.shortName, TextSize.BodySmall, FontWeight.Bold,
                    sel ? ColorRole.OnPrimary : ColorRole.TextPrimary, TextAlignmentOptions.Center);
                t.rectTransform.Fill();
                if (onRoute.Contains(f.id) && !sel)
                {
                    var dot = UIFactory.Circle(cell.transform, "RouteDot", ColorRole.Primary, 16f);
                    dot.rectTransform.Anchor(new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8f, -8f), new Vector2(16f, 16f));
                }
                string id = f.id;
                UIFactory.MakeClickable(cell, () => { _floorId = id; BuildFloorSelector(); RenderMap(); }, 0.92f);
            }
        }

        void RenderMap()
        {
            LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);
            _map.BottomInset = Mathf.Max(0f, _panel.rect.height - 56f);
            _map.TopInset = 110f;
            var floor = AppManager.Map.Floor(_floorId);
            _map.Show(floor, AppManager.Map.Graph, _session != null ? _session.route : null, _dest, AppManager.Map.FloorName);
        }

        void BuildPanel()
        {
            UIFactory.Clear(_panelContent);
            var handleRow = UIFactory.Rect(_panelContent, "HandleRow");
            handleRow.HStack(0, null, TextAnchor.MiddleCenter);
            handleRow.Layout(16f);
            UIFactory.RoundRect(handleRow, "Handle", ColorRole.TextSecondary, 6f, 0.35f).Layout(12f, 120f, 0);

            if (_dest == null)
            {
                BuildBrowsePanel();
                return;
            }
            var route = _session.route;
            if (route == null || !route.found)
            {
                var row = UIFactory.Rect(_panelContent, "NoRoute");
                row.HStack(24f);
                row.Layout(120f);
                UIFactory.Icon(row, "error_outline", 60f, ColorRole.Warning);
                UIFactory.Text(row, route != null ? route.failureReason : "Route unavailable.", TextSize.BodySmall, FontWeight.Regular,
                    ColorRole.TextSecondary).Layout(-1, -1, 1);
                if (_session.mode == RouteMode.StepFree)
                {
                    UIFactory.Button(_panelContent, "Show standard route", ButtonStyle.Secondary, () =>
                    {
                        _session = AppManager.Navigation.Prepare(_dest, RouteMode.Standard);
                        RenderAll();
                    }, "directions_walk", 128f);
                }
                UIFactory.Button(_panelContent, "Dustin · subjects on this floor", ButtonStyle.Secondary,
                    () => AppManager.Screens.Push(ScreenId.Schedule, new ScheduleScreen.Args { floorId = _floorId }), "calendar_month");
                return;
            }

            // Summary row
            var summary = UIFactory.Rect(_panelContent, "Summary");
            summary.HStack(36f, UIFactory.Pad(0, 0, 4f, 0));
            summary.Layout(130f);
            var timeCol = UIFactory.Rect(summary, "Time");
            timeCol.VStack(0f, null, TextAnchor.MiddleLeft);
            timeCol.Layout(-1, -1, 1);
            UIFactory.Text(timeCol, MapManager.FormatDuration(route.durationSeconds) + " <size=60%><color=#" +
                ColorUtility.ToHtmlStringRGB(ThemeManager.Color(ColorRole.TextSecondary)) + ">walk</color></size>",
                TextSize.H1, FontWeight.Bold).SingleLine();
            string floorsText = route.floorChanges == 0 ? "Same floor" :
                (route.floorChanges + (route.floorChanges == 1 ? " floor change" : " floor changes") +
                 (_session.mode == RouteMode.StepFree ? " · lift" : ""));
            UIFactory.Text(timeCol, MapManager.FormatDistance(route.distanceMeters) + "  ·  " + floorsText, TextSize.Caption,
                FontWeight.Regular, ColorRole.TextSecondary).SingleLine();
            var modeChip = UIFactory.Chip(summary, RouteModeLabel(_session.mode), true, ToggleMode,
                _session.mode == RouteMode.StepFree ? "elevator" : "directions_walk");
            modeChip.GetComponent<LayoutElement>().flexibleWidth = 0;

            // From -> To
            var fromTo = UIFactory.Rect(_panelContent, "FromTo");
            fromTo.HStack(16f);
            fromTo.Layout(70f);
            UIFactory.Icon(fromTo, "my_location", 44f, ColorRole.Primary);
            var ft = UIFactory.Text(fromTo, (_session.start != null ? _session.start.label : "Start") + "  ›  " + _dest.name,
                TextSize.Caption, FontWeight.Medium, ColorRole.TextPrimary);
            ft.SingleLine();
            ft.Layout(-1, -1, 1);
            var change = UIFactory.Text(fromTo, "Change", TextSize.Caption, FontWeight.SemiBold, ColorRole.Primary, TextAlignmentOptions.Right);
            change.Layout(70f, 160f, 0);
            UIFactory.MakeClickable(change, () => StartPointPicker.Show(() =>
            {
                _session = AppManager.Navigation.Prepare(_dest, _session.mode);
                _floorId = _session.HasRoute ? _session.route.path[0].floorId : _floorId;
                RenderAll();
            }), 0.95f);

            // Steps header
            var stepsHeader = UIFactory.Rect(_panelContent, "StepsHeader");
            stepsHeader.HStack(16f);
            stepsHeader.Layout(70f);
            UIFactory.Text(stepsHeader, "Turn-by-turn", TextSize.BodySmall, FontWeight.SemiBold).SingleLine().Layout(-1, -1, 1);
            var toggle = UIFactory.Text(stepsHeader, _expanded ? "Show less" : route.steps.Count + " steps", TextSize.Caption,
                FontWeight.SemiBold, ColorRole.Primary, TextAlignmentOptions.Right);
            toggle.Layout(70f, 240f, 0);
            UIFactory.MakeClickable(toggle, () => { _expanded = !_expanded; BuildPanel(); }, 0.95f);

            // Steps list (scrollable)
            var stepsHolder = UIFactory.Rect(_panelContent, "StepsHolder");
            _stepsLayout = stepsHolder.Layout(_expanded ? PanelExpandedSteps : PanelCollapsedSteps);
            _stepsScroll = UIFactory.ScrollList(stepsHolder, out _steps, 6f, UIFactory.Pad(0, 0, 0, 8f));
            _stepsScroll.GetComponent<RectTransform>().Fill();
            for (int i = 0; i < route.steps.Count; i++) StepRow(_steps, route.steps[i], i);

            UIFactory.Button(_panelContent, "Dustin · subjects on this floor", ButtonStyle.Secondary,
                () => AppManager.Screens.Push(ScreenId.Schedule, new ScheduleScreen.Args { floorId = _floorId }), "calendar_month");

            // Start navigation
            UIFactory.Button(_panelContent, "Start AR Navigation", ButtonStyle.Primary, () =>
            {
                AppManager.Navigation.StartCameraNavigation(_dest);
            }, "navigation");
        }

        void StepRow(RectTransform parent, RouteStep step, int index)
        {
            bool sel = index == _selectedStep;
            var row = UIFactory.RoundRect(parent, "Step" + index, sel ? ColorRole.Primary : ColorRole.Transparent, 28f, sel ? 0.14f : 0f);
            row.Layout(104f);
            var rt = row.rectTransform;
            rt.HStack(28f, UIFactory.Pad(16f, 16f, 8f, 8f));
            var tile = Widgets.IconTile(rt, StepIcon(step.kind), 80f, ColorRole.Elevated, ColorRole.Primary);
            tile.Layout(80f, 80f, 0);
            UIFactory.Text(rt, step.text, TextSize.BodySmall, FontWeight.Regular, ColorRole.TextPrimary).Layout(-1, -1, 1);
            if (AppManager.Map.HasMultipleFloors)
            {
                var f = AppManager.Map.Floor(step.floorId);
                if (f != null)
                {
                    var b = UIFactory.Text(rt, f.shortName == "G" ? "G" : "F" + f.shortName, TextSize.Micro, FontWeight.SemiBold,
                        ColorRole.TextSecondary, TextAlignmentOptions.Right);
                    b.Layout(-1, 60f, 0);
                }
            }
            string floorId = step.floorId;
            UIFactory.MakeClickable(row, () =>
            {
                _selectedStep = index;
                if (_floorId != floorId)
                {
                    _floorId = floorId;
                    BuildFloorSelector();
                    RenderMap();
                }
                foreach (Transform child in _steps)
                {
                    var tg = child.GetComponent<ThemedGraphic>();
                    if (tg == null) continue;
                    bool on = child.name == "Step" + index;
                    tg.Set(on ? ColorRole.Primary : ColorRole.Transparent, on ? 0.14f : 0f);
                }
            }, 0.98f);
        }

        public static string StepIcon(StepKind kind)
        {
            switch (kind)
            {
                case StepKind.Start: return "trip_origin";
                case StepKind.TurnLeft:
                case StepKind.SlightLeft: return "turn_left";
                case StepKind.TurnRight:
                case StepKind.SlightRight: return "turn_right";
                case StepKind.StairsUp:
                case StepKind.StairsDown: return "stairs";
                case StepKind.LiftUp:
                case StepKind.LiftDown: return "elevator";
                case StepKind.Arrive: return "flag";
                default: return "straight";
            }
        }

        void ToggleMode()
        {
            RouteMode next;
            if (_session.mode == RouteMode.StepFree) next = _lastWalkingMode;
            else { _lastWalkingMode = _session.mode; next = RouteMode.StepFree; }
            _session = AppManager.Navigation.Prepare(_dest, next);
            if (_session.HasRoute) _floorId = _session.route.path[0].floorId;
            _selectedStep = -1;
            RenderAll();
            Overlays.Toast(next == RouteMode.StepFree ? "Showing step-free route (lifts only)" : "Showing a balanced walking pace",
                next == RouteMode.StepFree ? "elevator" : "directions_walk");
        }

        static string RouteModeLabel(RouteMode mode)
        {
            switch (mode)
            {
                case RouteMode.StepFree: return "Step-free";
                case RouteMode.Fast: return "Fast";
                case RouteMode.Slow: return "Slow";
                default: return "Neutral";
            }
        }

        void BuildBrowsePanel()
        {
            var floor = AppManager.Map.Floor(_floorId);
            UIFactory.Text(_panelContent, floor != null ? floor.name : "Floor", TextSize.Title, FontWeight.Bold);
            int rooms = 0, labs = 0;
            foreach (var d in AppManager.Destinations.All)
                if (d.floorId == _floorId) { if (d.category == "classroom") rooms++; else if (d.category == "laboratory") labs++; }
            UIFactory.Text(_panelContent, rooms + " rooms · " + labs + " labs on this floor. Tap a room for details.",
                TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary);
            var legend = UIFactory.Rect(_panelContent, "Legend");
            legend.HStack(28f);
            legend.Layout(64f);
            LegendItem(legend, ColorRole.MapRoom, "Room");
            LegendItem(legend, ColorRole.MapCorridor, "Corridor");
            LegendItem(legend, ColorRole.MapCore, "Stairs / lift");
            UIFactory.Button(_panelContent, "Dustin · subjects on this floor", ButtonStyle.Secondary,
                () => AppManager.Screens.Push(ScreenId.Schedule, new ScheduleScreen.Args { floorId = _floorId }), "calendar_month");
            UIFactory.Button(_panelContent, "Search destinations", ButtonStyle.Primary, () => AppManager.Screens.Push(ScreenId.Search), "search");
        }

        static void LegendItem(RectTransform parent, ColorRole role, string label)
        {
            var sw = UIFactory.RoundRect(parent, "Swatch", role, 8f);
            sw.Layout(36f, 36f, 0);
            UIFactory.Text(parent, label, TextSize.Micro, FontWeight.Medium, ColorRole.TextSecondary).SingleLine();
        }

        void OnRoomTapped(string destinationId)
        {
            var d = AppManager.Destinations.Get(destinationId);
            if (d == null) return;
            var items = new List<Overlays.SheetItem>
            {
                new Overlays.SheetItem { icon = "info", title = "View details", subtitle = d.roomNumber + " · " + d.department,
                    onPick = () => AppManager.Screens.Push(ScreenId.Details, d.id) },
                new Overlays.SheetItem { icon = "directions_walk", title = "Show route here",
                    onPick = () =>
                    {
                        AppManager.Navigation.Prepare(d);
                        AppManager.Screens.Push(ScreenId.Map, new Args { destinationId = d.id });
                    } },
                new Overlays.SheetItem { icon = AppManager.Favorites.IsFavorite(d.id) ? "favorite" : "favorite_border",
                    title = AppManager.Favorites.IsFavorite(d.id) ? "Remove from favorites" : "Add to favorites",
                    onPick = () =>
                    {
                        bool now = AppManager.Favorites.Toggle(d.id);
                        Overlays.Toast(now ? "Saved to favorites" : "Removed from favorites", now ? "favorite" : "favorite_border");
                    } },
            };
            Overlays.Sheet(d.name, items);
        }

        public override bool OnBack()
        {
            if (_expanded) { _expanded = false; BuildPanel(); return true; }
            return false;
        }
    }
}
