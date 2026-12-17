using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Data;
using SCADNav.Managers;

namespace SCADNav.UI.Screens
{
    /// <summary>
    /// SCREEN 09 — Navigation complete. Indoor positioning is not implemented, so this screen never
    /// claims the user physically arrived; it confirms the navigation was ended and asks the user to
    /// check the room sign. Argument: destination id.
    /// </summary>
    public class ArrivalScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.Arrival; } }

        Destination _dest;
        TextMeshProUGUI _title, _body;
        TextMeshProUGUI _name, _building, _floor, _room;
        RectTransform _ratingCard;
        RectTransform _stars;
        TextMeshProUGUI _ratingCopy;
        int _selectedRating;
        const string RatingKey = "scadnav.app_rating";

        protected override void Build()
        {
            var col = UIFactory.Rect(Content, "Column").Fill(Metrics.Margin, 80f, Metrics.Margin, Metrics.ButtonHeight * 3 + 160f);
            col.VStack(30f, null, TextAnchor.MiddleCenter);

            var artRow = UIFactory.Rect(col, "ArtRow");
            artRow.HStack(0, null, TextAnchor.MiddleCenter);
            artRow.Layout(380f);
            var art = UIFactory.Picture(artRow, "Art/Illustrations/arrival_check", "Art");
            art.Layout(380f, 380f, 0);
            var pulse = UIFactory.Image(art.transform, "Pulse", ColorRole.Primary, 0.3f, SpriteFactory.Glow());
            pulse.rectTransform.Fill();
            pulse.transform.SetAsFirstSibling();
            var p = pulse.gameObject.AddComponent<Pulse>();
            p.minScale = 0.9f;
            p.maxScale = 1.25f;
            p.period = 2.2f;

            _title = UIFactory.Text(col, "Navigation complete", TextSize.H1, FontWeight.Bold, ColorRole.TextPrimary, TextAlignmentOptions.Center);
            _body = UIFactory.Text(col, "", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary, TextAlignmentOptions.Center);

            var card = UIFactory.Card(col, "Summary");
            card.rectTransform.VStack(10f, UIFactory.Pad(44f, 40f));
            _name = UIFactory.Text(card.rectTransform, "", TextSize.Title, FontWeight.Bold);
            _building = Row(card.rectTransform, "apartment");
            _floor = Row(card.rectTransform, "layers");
            _room = Row(card.rectTransform, "door_front");

            var rating = UIFactory.Card(col, "RatingPrompt", ColorRole.Elevated, Metrics.CardRadius, false);
            _ratingCard = rating.rectTransform;
            _ratingCard.VStack(16f, UIFactory.Pad(32f, 32f, 24f, 24f));
            _ratingCopy = UIFactory.Text(_ratingCard, "How was SCAD NAV today?", TextSize.BodySmall, FontWeight.SemiBold,
                ColorRole.TextPrimary, TextAlignmentOptions.Center);
            _stars = UIFactory.Rect(_ratingCard, "RatingStars");
            _stars.HStack(10f, null, TextAnchor.MiddleCenter);
            _stars.Layout(88f);
            for (int i = 1; i <= 5; i++)
            {
                int ratingValue = i;
                var star = UIFactory.Circle(_stars, "Star_" + i, ColorRole.Surface, 78f);
                star.Layout(78f, 78f, 0, 0);
                var glyph = UIFactory.Text(star.transform, "☆", 56f, FontWeight.Bold, ColorRole.Primary, TextAlignmentOptions.Center);
                glyph.rectTransform.Fill();
                UIFactory.MakeClickable(star, () => SelectRating(ratingValue));
            }
            UIFactory.Button(_ratingCard, "Send rating by email", ButtonStyle.Primary, SubmitRating, "star", 108f);

            var buttons = UIFactory.Rect(Content, "Buttons").BottomBar(Metrics.ButtonHeight * 3 + 56f, 60f, Metrics.Margin, Metrics.Margin);
            buttons.VStack(28f, null, TextAnchor.LowerCenter);
            UIFactory.Button(buttons, "View Destination", ButtonStyle.Primary, () =>
            {
                if (_dest != null) AppManager.Screens.ResetToHomeThen(ScreenId.Details, _dest.id);
                else AppManager.Screens.SetRoot(ScreenId.Home);
            }, "info");
            UIFactory.Button(buttons, "Navigate to Another Location", ButtonStyle.Secondary, () =>
            {
                AppManager.Navigation.Clear();
                AppManager.Screens.ResetToHomeThen(ScreenId.Search, null);
            }, "search");
            UIFactory.Button(buttons, "Back to Home", ButtonStyle.Ghost, () =>
            {
                AppManager.Navigation.Clear();
                AppManager.Screens.SetRoot(ScreenId.Home);
            }, "home");
        }

        static TextMeshProUGUI Row(RectTransform parent, string icon)
        {
            var row = UIFactory.Rect(parent, "Row_" + icon);
            row.HStack(20f);
            row.Layout(64f);
            UIFactory.Icon(row, icon, 44f, ColorRole.Primary);
            var t = UIFactory.Text(row, "", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary).SingleLine();
            t.Layout(-1, -1, 1);
            return t;
        }

        public override void OnShow(object args)
        {
            _selectedRating = PlayerPrefs.GetInt(RatingKey, 0);
            _ratingCard.gameObject.SetActive(_selectedRating == 0);
            UpdateStars();
            _dest = AppManager.Destinations.Get(args as string);
            AppManager.Haptics.Success();
            if (_dest == null)
            {
                _body.text = "Navigation ended.";
                _name.text = "—";
                _building.text = _floor.text = _room.text = "";
                return;
            }
            _body.text = "You ended navigation to " + _dest.name + ". SCAD NAV doesn't track indoor position yet, "
                         + "so please confirm with the room sign (" + _dest.roomNumber + ").";
            _name.text = _dest.name;
            _building.text = AppManager.Destinations.Building + ", " + AppManager.Destinations.Institution;
            _floor.text = AppManager.Map.FloorName(_dest.floorId);
            _room.text = _dest.roomNumber + "  ·  " + _dest.department;
        }

        void SelectRating(int value)
        {
            _selectedRating = Mathf.Clamp(value, 1, 5);
            UpdateStars();
        }

        void UpdateStars()
        {
            if (_stars == null) return;
            for (int i = 0; i < _stars.childCount; i++)
            {
                var text = _stars.GetChild(i).GetComponentInChildren<TextMeshProUGUI>();
                if (text != null) text.text = i < _selectedRating ? "★" : "☆";
            }
        }

        void SubmitRating()
        {
            if (_selectedRating < 1) { Overlays.Toast("Choose 1 to 5 stars first", "star"); return; }
            PlayerPrefs.SetInt(RatingKey, _selectedRating);
            PlayerPrefs.Save();
            string subject = Uri.EscapeDataString("SCAD NAV app rating");
            string body = Uri.EscapeDataString("Student rating: " + _selectedRating + "/5 stars\nSCAD NAV version " + AppManager.Version);
            Application.OpenURL("mailto:" + FeedbackSupport.Email + "?subject=" + subject + "&body=" + body);
            _ratingCard.gameObject.SetActive(false);
            Overlays.Toast("Thanks for rating SCAD NAV. Tap Send in your email app.", "star");
        }

        public override bool OnBack()
        {
            AppManager.Screens.SetRoot(ScreenId.Home);
            return true;
        }
    }
}
