using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Data;
using SCADNav.Managers;
using SCADNav.Navigation;

namespace SCADNav.UI.Screens
{
    /// <summary>
    /// SCREEN 06 — Destination details: identity, room/floor/department/building info, description,
    /// route options (standard vs step-free), favourite toggle, View on Map and Start AR Navigation.
    /// Argument: destination id (string).
    /// </summary>
    public class DestinationDetailsScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.Details; } }

        Destination _dest;
        RouteMode _mode;
        RectTransform _content;
        ScrollRect _scroll;
        Button _favButton;
        Image _favIcon;
        Button _startButton;

        protected override void Build()
        {
            _scroll = UIFactory.ScrollList(Content, out _content, Metrics.Gap, UIFactory.Pad(0, 0, 0, 80f));
            _scroll.GetComponent<RectTransform>().Fill(0, 0, 0, Metrics.ButtonHeight * 2 + 100f);

            // Fixed action bar
            var bar = UIFactory.Image(Content, "ActionBar", ColorRole.Background);
            bar.raycastTarget = true;
            bar.rectTransform.BottomBar(Metrics.ButtonHeight * 2 + 100f);
            var col = UIFactory.Rect(bar.transform, "Buttons").Fill(Metrics.Margin, 24f, Metrics.Margin, 40f);
            col.VStack(24f);
            UIFactory.Button(col, "View on Map", ButtonStyle.Secondary, () =>
            {
                if (_dest == null) return;
                AppManager.Navigation.Prepare(_dest, _mode);
                AppManager.Screens.Push(ScreenId.Map, new RouteMapScreen.Args { destinationId = _dest.id });
            }, "map");
            _startButton = UIFactory.Button(col, "Start AR Navigation", ButtonStyle.Primary, () =>
            {
                if (_dest == null) return;
                AppManager.Navigation.Prepare(_dest, _mode);
                AppManager.Navigation.StartCameraNavigation(_dest);
            }, "navigation");

            // Floating top buttons over the hero
            var top = UIFactory.Rect(Content, "TopButtons").TopBar(150f, 0, Metrics.Margin - 16f, Metrics.Margin - 16f);
            UIFactory.IconButton(top, "arrow_back", () => AppManager.Screens.Back(), ColorRole.Background, ColorRole.TextPrimary, 112f, 0.85f)
                .transform.GetComponent<RectTransform>().Anchor(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(112f, 112f));
            _favButton = UIFactory.IconButton(top, "favorite_border", ToggleFavorite, ColorRole.Background, ColorRole.TextPrimary, 112f, 0.85f);
            ((RectTransform)_favButton.transform).Anchor(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(112f, 112f));
            _favIcon = _favButton.transform.GetChild(0).GetComponent<Image>();
        }

        public override void OnShow(object args)
        {
            _dest = AppManager.Destinations.Get(args as string);
            _mode = AppManager.Settings.PreferredRouteMode;
            Rebuild();
        }

        void Rebuild()
        {
            UIFactory.Clear(_content);
            UpdateFavorite();
            if (_dest == null)
            {
                _startButton.interactable = false;
                EmptyState(_content, "error_outline", "Destination not found", "This place is no longer in the SCAD NAV directory.",
                    "Back", () => AppManager.Screens.Back());
                return;
            }
            _startButton.interactable = true;
            var d = _dest;
            var c = _content;

            BuildHero(c, d);

            var info = UIFactory.Rect(c, "Info");
            info.VStack(14f, UIFactory.Pad(Metrics.Margin, Metrics.Margin, 8f, 0));
            UIFactory.Text(info, d.name, TextSize.H1, FontWeight.Bold);
            UIFactory.Text(info, AppManager.Destinations.Building + "  ·  " + AppManager.Map.FloorName(d.floorId),
                TextSize.Body, FontWeight.Regular, ColorRole.TextSecondary);
            var badges = UIFactory.Rect(info, "Badges");
            var bh = badges.HStack(16f);
            bh.childControlWidth = true;
            badges.Layout(80f);
            UIFactory.Badge(badges, AppManager.Destinations.CategoryName(d.category), ColorRole.Primary, ColorRole.Primary, 0.15f,
                AppManager.Destinations.CategoryIcon(d.category));
            UIFactory.Badge(badges, d.roomNumber, ColorRole.Elevated, ColorRole.TextPrimary);
            if (AppManager.Destinations.IsFixture) UIFactory.Badge(badges, "Sample data", ColorRole.Warning, ColorRole.Warning, 0.15f);
            else if (AppManager.Destinations.IsApproximate) UIFactory.Badge(badges, "Approx. map", ColorRole.Warning, ColorRole.Warning, 0.15f);

            // Info grid
            var grid = UIFactory.Card(c, "Facts", ColorRole.Surface, Metrics.CardRadius, true);
            grid.rectTransform.VStack(0f, UIFactory.Pad(40f, 40f, 16f, 16f));
            WrapMargins(grid.Holder());
            Fact(grid.rectTransform, "door_front", "Room number", d.roomNumber, true);
            Fact(grid.rectTransform, "layers", "Floor", AppManager.Map.FloorName(d.floorId), true);
            Fact(grid.rectTransform, "badge", "Department", d.department, true);
            Fact(grid.rectTransform, "apartment", "Building", AppManager.Destinations.Building + ", " + AppManager.Destinations.Institution, false);

            // About
            var about = UIFactory.Rect(c, "About");
            about.VStack(12f, UIFactory.Pad(Metrics.Margin, Metrics.Margin, 8f, 0));
            UIFactory.Text(about, "About", TextSize.Title, FontWeight.SemiBold);
            UIFactory.Text(about, string.IsNullOrEmpty(d.description) ? "No description available yet." : d.description,
                TextSize.Body, FontWeight.Regular, ColorRole.TextSecondary);

            BuildRouteSection(c, d);
            _scroll.verticalNormalizedPosition = 1f;
        }

        static void WrapMargins(RectTransform holder)
        {
            // Cards inside the zero-padding scroll content get side margins via a wrapper.
            var parent = holder.parent;
            int index = holder.GetSiblingIndex();
            var wrap = UIFactory.Rect(parent, holder.name + "_Wrap");
            wrap.SetSiblingIndex(index);
            wrap.VStack(0, UIFactory.Pad(Metrics.Margin, Metrics.Margin, 0, 0));
            holder.SetParent(wrap, false);
        }

        void BuildHero(RectTransform c, Destination d)
        {
            var hero = UIFactory.Rect(c, "Hero");
            hero.Layout(620f);
            var grad = UIFactory.Image(hero, "Gradient", ColorRole.White, 1f,
                SpriteFactory.VerticalGradient(ThemeManager.Color(ColorRole.Elevated), ThemeManager.Color(ColorRole.Background)));
            grad.Fixed(Color.white);
            grad.rectTransform.Fill();
            var glow = UIFactory.Image(hero, "Glow", ColorRole.Primary, 0.35f, SpriteFactory.Glow());
            glow.type = Image.Type.Simple;
            glow.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -10f), new Vector2(720f, 720f));
            var tile = Widgets.IconTile(hero, d.icon, 280f, ColorRole.Primary, ColorRole.OnPrimary);
            tile.IgnoreLayout();
            tile.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -20f), new Vector2(280f, 280f));
            var floor = UIFactory.Badge(hero, AppManager.Map.FloorName(d.floorId), ColorRole.Background, ColorRole.TextPrimary, 0.85f, "layers");
            floor.rectTransform.Anchor(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 40f), Vector2.zero);
        }

        static void Fact(RectTransform parent, string icon, string label, string value, bool divider)
        {
            var row = UIFactory.Rect(parent, "Fact_" + label);
            row.HStack(28f, UIFactory.Pad(0, 0, 22f, 22f));
            row.Layout(128f);
            UIFactory.Icon(row, icon, 56f, ColorRole.Primary);
            var texts = UIFactory.Rect(row, "Texts");
            texts.VStack(2f, null, TextAnchor.MiddleLeft);
            texts.Layout(-1, -1, 1);
            UIFactory.Text(texts, label, TextSize.Micro, FontWeight.Medium, ColorRole.TextSecondary).SingleLine();
            UIFactory.Text(texts, string.IsNullOrEmpty(value) ? "—" : value, TextSize.BodySmall, FontWeight.SemiBold).SingleLine();
            if (divider) UIFactory.Divider(parent);
        }

        void BuildRouteSection(RectTransform c, Destination d)
        {
            var sec = UIFactory.Rect(c, "Route");
            sec.VStack(20f, UIFactory.Pad(Metrics.Margin, Metrics.Margin, 8f, 0));
            UIFactory.Text(sec, "Route options", TextSize.Title, FontWeight.SemiBold);

            var nav = AppManager.Navigation;
            var startRow = UIFactory.Rect(sec, "From");
            startRow.HStack(20f);
            startRow.Layout(96f);
            UIFactory.Icon(startRow, "my_location", 52f, ColorRole.Primary);
            var start = nav.CurrentStartPoint;
            UIFactory.Text(startRow, "From " + (start != null ? start.label : "—"), TextSize.BodySmall, FontWeight.Medium)
                .SingleLine().Layout(-1, -1, 1);
            var change = UIFactory.Text(startRow, "Change", TextSize.Caption, FontWeight.SemiBold, ColorRole.Primary, TextAlignmentOptions.Right);
            change.Layout(80f, 170f, 0);
            UIFactory.MakeClickable(change, () => StartPointPicker.Show(Rebuild), 0.95f);

            var fast = AppManager.Map.Route(start, d, RouteMode.Fast);
            var neutral = AppManager.Map.Route(start, d, RouteMode.Neutral);
            var slow = AppManager.Map.Route(start, d, RouteMode.Slow);
            var stepFree = AppManager.Map.Route(start, d, RouteMode.StepFree);
            if (!neutral.found && !stepFree.found)
            {
                var warn = UIFactory.Card(sec, "NoRoute", ColorRole.Surface, Metrics.CardRadius, false);
                warn.rectTransform.HStack(24f, UIFactory.Pad(36f, 32f));
                UIFactory.Icon(warn.rectTransform, "error_outline", 56f, ColorRole.Warning);
                UIFactory.Text(warn.rectTransform, neutral.failureReason ?? "Route unavailable.", TextSize.BodySmall, FontWeight.Regular,
                    ColorRole.TextSecondary).Layout(-1, -1, 1);
                return;
            }

            UIFactory.Text(sec, "Choose a walking pace", TextSize.Caption, FontWeight.Medium, ColorRole.TextSecondary);
            var row = UIFactory.Rect(sec, "PaceOptions");
            var h = row.HStack(Metrics.Gap);
            h.childForceExpandWidth = true;
            row.Layout(250f);
            RouteOption(row, "Fast", fast, RouteMode.Fast, "directions_run");
            RouteOption(row, "Neutral", neutral, RouteMode.Neutral, "directions_walk");
            var row2 = UIFactory.Rect(sec, "AccessibilityOptions");
            var h2 = row2.HStack(Metrics.Gap);
            h2.childForceExpandWidth = true;
            row2.Layout(250f);
            RouteOption(row2, "Slow", slow, RouteMode.Slow, "directions_walk");
            RouteOption(row2, "Step-free", stepFree, RouteMode.StepFree, "elevator");
        }

        void RouteOption(RectTransform row, string title, RouteResult r, RouteMode mode, string icon)
        {
            bool selected = _mode == mode;
            var card = UIFactory.RoundRect(row, "Option_" + title, selected ? ColorRole.Primary : ColorRole.Surface, Metrics.CardRadius,
                selected ? 0.16f : 1f);
            card.Layout(-1, -1, 1);
            if (selected) UIFactory.Outline(card.transform, ColorRole.Primary, Metrics.CardRadius, 4f);
            card.rectTransform.VStack(6f, UIFactory.Pad(36f, 32f), TextAnchor.UpperLeft);
            var top = UIFactory.Rect(card.rectTransform, "Top");
            top.HStack(14f);
            top.Layout(60f);
            UIFactory.Icon(top, icon, 48f, selected ? ColorRole.Primary : ColorRole.TextSecondary);
            UIFactory.Text(top, title, TextSize.BodySmall, FontWeight.SemiBold, selected ? ColorRole.Primary : ColorRole.TextPrimary)
                .SingleLine().Layout(-1, -1, 1);
            if (r.found)
            {
                UIFactory.Text(card.rectTransform, MapManager.FormatDuration(r.durationSeconds), TextSize.H2, FontWeight.Bold).SingleLine();
                string extra = r.floorChanges > 0 ? (mode == RouteMode.StepFree ? " · lift" : " · " + r.floorChanges + " floor change") : "";
                UIFactory.Text(card.rectTransform, MapManager.FormatDistance(r.distanceMeters) + extra, TextSize.Caption,
                    FontWeight.Regular, ColorRole.TextSecondary).SingleLine();
            }
            else
            {
                UIFactory.Text(card.rectTransform, "Unavailable", TextSize.Title, FontWeight.SemiBold, ColorRole.TextMuted).SingleLine();
                UIFactory.Text(card.rectTransform, r.failureReason ?? "", TextSize.Micro, FontWeight.Regular, ColorRole.TextSecondary);
            }
            if (r.found)
            {
                UIFactory.MakeClickable(card, () =>
                {
                    _mode = mode;
                    Rebuild();
                }, 0.97f);
            }
        }

        void ToggleFavorite()
        {
            if (_dest == null) return;
            bool now = AppManager.Favorites.Toggle(_dest.id);
            UpdateFavorite();
            Overlays.Toast(now ? "Saved to favorites" : "Removed from favorites", now ? "favorite" : "favorite_border");
        }

        void UpdateFavorite()
        {
            bool fav = _dest != null && AppManager.Favorites.IsFavorite(_dest.id);
            _favIcon.sprite = SpriteFactory.Icon(fav ? "favorite" : "favorite_border");
            _favIcon.GetComponent<ThemedGraphic>().Set(fav ? ColorRole.Danger : ColorRole.TextPrimary);
            _favButton.gameObject.SetActive(_dest != null);
        }
    }
}
