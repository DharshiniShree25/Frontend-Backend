using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using SCADNav.Core;
using SCADNav.Managers;

namespace SCADNav.UI.Screens
{
    /// <summary>Favorites tab: saved destinations (persisted), remove, navigate.</summary>
    public class FavoritesScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.Favorites; } }
        public override bool ShowsBottomNav { get { return true; } }
        public override ScreenId Tab { get { return ScreenId.Favorites; } }

        RectTransform _list;
        ScrollRect _scroll;

        protected override void Build()
        {
            BuildHeader("Favorites", false);
            var body = BodyBelowHeader();
            _scroll = UIFactory.ScrollList(body, out _list, 28f);
            _scroll.GetComponent<RectTransform>().Fill();
        }

        public override void OnShow(object args) { Render(); }

        void Render()
        {
            UIFactory.Clear(_list);
            var favs = AppManager.Favorites.List(AppManager.Destinations);
            if (favs.Count == 0)
            {
                EmptyState(_list, "favorite_border", "No favorites yet",
                    "Tap the heart on any destination to keep it here for one-tap navigation.",
                    "Find a destination", () => AppManager.Screens.Push(ScreenId.Search));
                return;
            }
            UIFactory.Text(_list, favs.Count + (favs.Count == 1 ? " saved place" : " saved places"), TextSize.Caption,
                FontWeight.Medium, ColorRole.TextSecondary).Layout(56f);
            foreach (var d in favs)
            {
                var dest = d;
                var route = AppManager.Map.Route(AppManager.Navigation.CurrentStartPoint, d, AppManager.Settings.PreferredRouteMode);
                string sub = route.found
                    ? MapManager.FormatDuration(route.durationSeconds) + "  ·  " + MapManager.FormatDistance(route.distanceMeters) + "  ·  " + AppManager.Map.FloorName(d.floorId)
                    : d.roomNumber + "  ·  " + AppManager.Map.FloorName(d.floorId);
                Widgets.DestinationRow(_list, d, () => AppManager.Screens.Push(ScreenId.Details, dest.id), sub, null, "more_vert",
                    () => Options(dest));
            }
        }

        void Options(SCADNav.Data.Destination d)
        {
            Overlays.Sheet(d.name, new List<Overlays.SheetItem>
            {
                new Overlays.SheetItem { icon = "navigation", title = "Start AR Navigation",
                    onPick = () => AppManager.Navigation.StartCameraNavigation(d) },
                new Overlays.SheetItem { icon = "map", title = "View route on map",
                    onPick = () =>
                    {
                        AppManager.Navigation.Prepare(d);
                        AppManager.Screens.Push(ScreenId.Map, new RouteMapScreen.Args { destinationId = d.id });
                    } },
                new Overlays.SheetItem { icon = "info", title = "View details", onPick = () => AppManager.Screens.Push(ScreenId.Details, d.id) },
                new Overlays.SheetItem { icon = "delete", title = "Remove from favorites", destructive = true,
                    onPick = () =>
                    {
                        AppManager.Favorites.Remove(d.id);
                        Overlays.Toast("Removed from favorites", "favorite_border");
                        Render();
                    } },
            });
        }
    }

    /// <summary>History tab: previous navigations with date/time, navigate again, remove, clear all.</summary>
    public class HistoryScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.History; } }
        public override bool ShowsBottomNav { get { return true; } }
        public override ScreenId Tab { get { return ScreenId.History; } }

        RectTransform _list;
        ScrollRect _scroll;
        Button _clear;

        protected override void Build()
        {
            var header = BuildHeader("History", false);
            var clear = UIFactory.Text(header, "Clear all", TextSize.Caption, FontWeight.SemiBold, ColorRole.Danger, TMPro.TextAlignmentOptions.Right);
            clear.Layout(100f, 220f, 0);
            _clear = UIFactory.MakeClickable(clear, ConfirmClear, 0.95f);
            var body = BodyBelowHeader();
            _scroll = UIFactory.ScrollList(body, out _list, 28f);
            _scroll.GetComponent<RectTransform>().Fill();
        }

        public override void OnShow(object args) { Render(); }

        void Render()
        {
            UIFactory.Clear(_list);
            var entries = AppManager.History.Entries;
            _clear.gameObject.SetActive(entries.Count > 0);
            if (entries.Count == 0)
            {
                EmptyState(_list, "history", "No navigation history",
                    "Destinations you navigate to are saved here with the date and time, so you can go again in one tap.",
                    "Find a destination", () => AppManager.Screens.Push(ScreenId.Search));
                return;
            }
            for (int i = 0; i < entries.Count; i++)
            {
                var e = entries[i];
                var d = AppManager.Destinations.Get(e.destinationId);
                if (d == null) continue;
                int index = i;
                var dest = d;
                string when = HistoryManager.FormatTime(e.timestampUtcTicks);
                string trailing = e.durationSeconds > 0 ? MapManager.FormatDuration(e.durationSeconds) : null;
                Widgets.DestinationRow(_list, d, () => AppManager.Screens.Push(ScreenId.Details, dest.id),
                    when + "  ·  " + AppManager.Map.FloorName(d.floorId), trailing, "more_vert", () => Options(index, dest));
            }
        }

        void Options(int index, SCADNav.Data.Destination d)
        {
            Overlays.Sheet(d.name, new List<Overlays.SheetItem>
            {
                new Overlays.SheetItem { icon = "refresh", title = "Navigate again", subtitle = "Open destination details",
                    onPick = () => AppManager.Screens.Push(ScreenId.Details, d.id) },
                new Overlays.SheetItem { icon = "navigation", title = "Start AR Navigation",
                    onPick = () => AppManager.Navigation.StartCameraNavigation(d) },
                new Overlays.SheetItem { icon = AppManager.Favorites.IsFavorite(d.id) ? "favorite" : "favorite_border",
                    title = AppManager.Favorites.IsFavorite(d.id) ? "Remove from favorites" : "Add to favorites",
                    onPick = () =>
                    {
                        bool now = AppManager.Favorites.Toggle(d.id);
                        Overlays.Toast(now ? "Saved to favorites" : "Removed from favorites", now ? "favorite" : "favorite_border");
                    } },
                new Overlays.SheetItem { icon = "delete", title = "Remove from history", destructive = true,
                    onPick = () => { AppManager.History.RemoveAt(index); Render(); } },
            });
        }

        void ConfirmClear()
        {
            Overlays.Confirm("Clear navigation history?", "This removes all " + AppManager.History.Entries.Count +
                " entries from this device. It can't be undone.", "Clear", () =>
            {
                AppManager.History.Clear();
                Overlays.Toast("History cleared", "delete");
                Render();
            }, "Cancel", true);
        }
    }
}
