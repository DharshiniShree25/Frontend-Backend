using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Managers;

namespace SCADNav.UI.Screens
{
    /// <summary>Text page with expandable sections (Help, About, Privacy).</summary>
    public abstract class InfoScreen : ScreenBase
    {
        protected struct Section
        {
            public string icon;
            public string title;
            public string body;
            public string actionLabel;
            public System.Action action;
        }

        protected abstract string Title { get; }
        protected virtual string Intro { get { return null; } }
        protected virtual bool Collapsible { get { return true; } }
        protected abstract List<Section> Sections();

        RectTransform _list;
        ScrollRect _scroll;
        int _open = 0;

        protected override void Build()
        {
            BuildHeader(Title, true);
            var body = BodyBelowHeader();
            _scroll = UIFactory.ScrollList(body, out _list, 24f);
            _scroll.GetComponent<RectTransform>().Fill();
        }

        public override void OnShow(object args)
        {
            _open = 0;
            Render();
            _scroll.verticalNormalizedPosition = 1f;
        }

        void Render()
        {
            UIFactory.Clear(_list);
            if (!string.IsNullOrEmpty(Intro))
                UIFactory.Text(_list, Intro, TextSize.Body, FontWeight.Regular, ColorRole.TextSecondary);
            var sections = Sections();
            for (int i = 0; i < sections.Count; i++)
            {
                var s = sections[i];
                int index = i;
                bool open = !Collapsible || _open == i;
                var card = UIFactory.Card(_list, "Section_" + i, ColorRole.Surface, Metrics.CardRadius, false);
                card.rectTransform.VStack(18f, UIFactory.Pad(40f, 40f, 28f, 32f));
                var head = UIFactory.Rect(card.rectTransform, "Head");
                head.HStack(28f);
                head.Layout(100f);
                var tile = Widgets.IconTile(head, s.icon, 84f, ColorRole.Elevated, ColorRole.Primary);
                tile.Layout(84f, 84f, 0);
                UIFactory.Text(head, s.title, TextSize.Body, FontWeight.SemiBold).Layout(-1, -1, 1);
                if (Collapsible) UIFactory.Icon(head, open ? "expand_less" : "expand_more", 56f, ColorRole.TextSecondary);
                if (open)
                {
                    UIFactory.Text(card.rectTransform, s.body, TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary);
                    if (!string.IsNullOrEmpty(s.actionLabel))
                        UIFactory.Button(card.rectTransform, s.actionLabel, ButtonStyle.Secondary, s.action, null, 120f);
                }
                if (Collapsible)
                {
                    var headImg = head.gameObject.AddComponent<Image>();
                    headImg.color = new Color(0, 0, 0, 0);
                    UIFactory.MakeClickable(headImg, () => { _open = _open == index ? -1 : index; Render(); }, 0.99f);
                }
            }
        }
    }

    public class HelpScreen : InfoScreen
    {
        public override ScreenId Id { get { return ScreenId.Help; } }
        protected override string Title { get { return "Help & Support"; } }

        protected override List<Section> Sections()
        {
            return new List<Section>
            {
                new Section { icon = "explore", title = "How to use SCAD NAV",
                    body = "1. Set where you're starting from (Home > Starting from > Change).\n" +
                           "2. Search or browse a category and open a destination.\n" +
                           "3. Tap View on Map to preview the route with distance, walking time and turn-by-turn steps.\n" +
                           "4. Tap Start AR Navigation and allow camera access. Point toward the corridor, then slowly sweep the floor until AR tracking places the route.\n" +
                           "5. Follow the 3D arrows and Eleven or Hopper guide. The route is aligned from your selected start point and facing direction; verify it against signs. At stairs or a lift, open Route map, tap Change beside From, choose that floor's staircase or lift, then start AR again.\n" +
                           "6. Tap End when you reach the room, then confirm with the room sign." },
                new Section { icon = "search", title = "Searching for destinations",
                    body = "Type part of a room name (\"library\"), a room number (\"1-01\" or \"101\") or a department (\"CSE\", \"Physics\"). " +
                           "Results update as you type. Use the category chips to narrow results, and tap a recent search to run it again.",
                    actionLabel = "Open search", action = () => AppManager.Screens.Push(ScreenId.Search) },
                new Section { icon = "qr_code_scanner", title = "QR checkpoints",
                    body = "QR checkpoints are provided only at the SCAD Entrance and SCLAS Entrance. Tap the QR icon on Home and scan the code at either entrance to set your starting point. " +
                           "For staircases and lifts, choose your current location manually from Home > Starting from > Change. Scanning uses Google Play services on supported Android devices." },
                new Section { icon = "photo_camera", title = "Camera troubleshooting",
                    body = "• Camera permission denied: open Android Settings > Apps > SCAD NAV > Permissions > Camera > Allow only while using the app.\n" +
                           "• ARCore does not start: update or install Google Play Services for AR and try again on a supported Android device.\n" +
                           "• Route arrows do not appear: start a destination route first, then slowly aim at a well-lit, textured floor until the app detects it.\n" +
                           "• Check that the selected starting point and your facing direction match where you are standing. Reconfirm them after changing floors.\n" +
                           "• A route alert is an approximate AR movement warning. Check the floor map and nearby signs before changing your route.\n" +
                           "• The camera turns off when you leave the screen or switch apps; it restarts when you return.",
                    actionLabel = "Open app settings", action = () => AppManager.Permissions.OpenAppSettings() },
                new Section { icon = "map", title = "Reading the indoor map",
                    body = "Drag to move around, pinch or use + / − to zoom, and tap the expand button to frame your route. " +
                           "Use the floor selector on the left to switch floors — a dot marks floors your route passes through. " +
                           "Amber markers show where to take the stairs or lift." },
                new Section { icon = "info", title = "About the application",
                    body = "SCAD NAV " + AppManager.Version + " helps students, faculty and visitors explore the SCAD Building at SIMATS University. " +
                           "The room inventory and measured corridor distances are entered from the information supplied so far. Some facility offsets and interior geometry are approximate and should be verified in the building.",
                    actionLabel = "About SCAD NAV", action = () => AppManager.Screens.Push(ScreenId.About) },
            };
        }
    }

    public class AboutScreen : InfoScreen
    {
        public override ScreenId Id { get { return ScreenId.About; } }
        protected override string Title { get { return "About SCAD NAV"; } }
        protected override bool Collapsible { get { return false; } }
        protected override string Intro { get { return "Find your way. Experience your campus."; } }

        protected override List<Section> Sections()
        {
            var d = AppManager.Destinations;
            var m = AppManager.Map;
            return new List<Section>
            {
                new Section { icon = "apartment", title = "SCAD NAV " + AppManager.Version,
                    body = "Indoor campus navigation for the " + d.Building + ", " + d.Institution + ". Search " + d.All.Count +
                           " destinations across " + m.Floors.Count + " floors, preview routes calculated with A* over the building's corridor graph, " +
                           "and open AR guidance with tracked floor arrows and a 3D guide prototype." },
                new Section { icon = "layers", title = "Map & destination data",
                    body = (d.IsFixture
                        ? "This build uses a DEVELOPMENT SAMPLE dataset. Room names, numbers and coordinates are placeholders. "
                        : d.IsApproximate
                            ? "Room counts, door distances and corridor measurements use the information supplied so far. Some facilities and room footprints are schematic and should be confirmed on site. "
                            : "This build uses the verified SCAD Building dataset. ")
                        + "Data files: Resources/Data/scad_destinations.json and scad_map.json." },
                new Section { icon = "photo_camera", title = "Camera view",
                    body = "Start AR Navigation opens the rear camera with ARCore floor tracking. Slowly point the phone at the floor to place 3D route arrows and your selected Eleven or Hopper guide. " +
                           "The route is aligned from your selected start point and the direction you face; confirm the floor and start point again after changing floors. The guide figures are simple 3D prototypes." },
                new Section { icon = "palette", title = "Credits",
                    body = "Built with Unity, AR Foundation, Google ARCore and TextMeshPro. Typeface: Inter (SIL Open Font License). " +
                           "Icons: Material Symbols (Apache License 2.0)." },
            };
        }
    }

    public class PrivacyScreen : InfoScreen
    {
        public override ScreenId Id { get { return ScreenId.Privacy; } }
        protected override string Title { get { return "Privacy"; } }
        protected override bool Collapsible { get { return false; } }

        protected override List<Section> Sections()
        {
            return new List<Section>
            {
                new Section { icon = "lock", title = "Your data and account backup",
                    body = "Favorites, navigation history, recent searches and settings stay on this device unless you sign in; signed-in users can back them up to their private Firebase account. " +
                           "Feedback is saved locally and opens your email app addressed to " + FeedbackSupport.Email + ". Signed-in feedback is also stored in the private account history so the verified support account can reply in the app. " +
                           "The app does not send email silently; you review and send it from your email app." },
                new Section { icon = "photo_camera", title = "Camera",
                    body = "The camera permission is requested only when you start camera navigation. Frames are shown on screen and discarded — " +
                           "nothing is recorded, saved or uploaded. The camera is released when you leave the camera screen or the app goes to the background." },
                new Section { icon = "my_location", title = "Location",
                    body = "SCAD NAV does not request location access. Your starting point is the entrance or lobby you choose manually." },
                new Section { icon = "delete", title = "Deleting your data",
                    body = "Clear history from the History tab, remove favorites from the Favorites tab, or clear the app's storage in Android Settings to remove everything.",
                    actionLabel = "Open History", action = () => AppManager.Screens.SwitchTab(ScreenId.History) },
            };
        }
    }
}
