using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Managers;

namespace SCADNav.UI.Screens
{
    /// <summary>
    /// SCREEN 03 — Permissions. Explains why the camera is needed, requests CAMERA (the only runtime
    /// permission the app uses), and handles denied / permanently denied states with Retry and
    /// Open Settings actions. Shown only when the user starts camera navigation without permission.
    /// </summary>
    public class PermissionScreen : ScreenBase
    {
        public class Args
        {
            public Action onGranted;
        }

        public override ScreenId Id { get { return ScreenId.Permission; } }

        Args _args;
        Image _iconBg;
        Image _icon;
        TextMeshProUGUI _title, _body, _note;
        Button _primary, _secondary;
        TextMeshProUGUI _primaryLabel, _secondaryLabel;
        Image _spinner;
        Action _primaryAction, _secondaryAction;
        bool _granted;

        protected override void Build()
        {
            BuildHeader("Camera access", true);
            var body = BodyBelowHeader();
            var col = UIFactory.Rect(body, "Column").Fill(Metrics.Margin, 60f, Metrics.Margin, 520f);
            col.VStack(36f, null, TextAnchor.MiddleCenter);

            var iconRow = UIFactory.Rect(col, "IconRow");
            iconRow.HStack(0, null, TextAnchor.MiddleCenter);
            iconRow.Layout(320f);
            _iconBg = UIFactory.Circle(iconRow, "IconBg", ColorRole.Primary, 300f, 0.14f);
            _iconBg.Layout(300f, 300f, 0);
            _icon = UIFactory.Icon(_iconBg.transform, "photo_camera", 140f, ColorRole.Primary);
            _icon.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 140f));

            _title = UIFactory.Text(col, "", TextSize.H2, FontWeight.Bold, ColorRole.TextPrimary, TextAlignmentOptions.Center);
            _body = UIFactory.Text(col, "", TextSize.Body, FontWeight.Regular, ColorRole.TextSecondary, TextAlignmentOptions.Center);

            var points = UIFactory.Card(col, "Points", ColorRole.Surface, Metrics.CardRadius, false);
            points.rectTransform.VStack(22f, UIFactory.Pad(44f, 40f));
            AddPoint(points.rectTransform, "videocam_off", "Nothing is recorded or uploaded — the preview stays on your phone.");
            AddPoint(points.rectTransform, "lock", "Only the camera permission is requested. No location, contacts or storage access.");
            AddPoint(points.rectTransform, "close", "Close the camera at any time to release it.");

            _note = UIFactory.Text(col, "", TextSize.Caption, FontWeight.Medium, ColorRole.Warning, TextAlignmentOptions.Center);

            var bottom = UIFactory.Rect(Content, "Buttons").BottomBar(Metrics.ButtonHeight * 2 + 28f, 60f, Metrics.Margin, Metrics.Margin);
            bottom.VStack(28f, null, TextAnchor.LowerCenter);
            _primary = UIFactory.Button(bottom, "Continue", ButtonStyle.Primary, () => { if (_primaryAction != null) _primaryAction(); });
            _secondary = UIFactory.Button(bottom, "Not now", ButtonStyle.Ghost, () => { if (_secondaryAction != null) _secondaryAction(); });
            _primaryLabel = _primary.transform.Find("Row/Label").GetComponent<TextMeshProUGUI>();
            _secondaryLabel = _secondary.transform.Find("Row/Label").GetComponent<TextMeshProUGUI>();
            _spinner = UIFactory.SpinnerGraphic(_primary.transform, 64f, ColorRole.OnPrimary);
            _spinner.IgnoreLayout();
            _spinner.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
        }

        static void AddPoint(RectTransform parent, string icon, string text)
        {
            var row = UIFactory.Rect(parent, "Point");
            row.HStack(28f, null, TextAnchor.UpperLeft);
            UIFactory.Icon(row, icon, 52f, ColorRole.Primary);
            UIFactory.Text(row, text, TextSize.BodySmall, FontWeight.Regular, ColorRole.TextPrimary).Layout(-1, -1, 1);
        }

        public override void OnShow(object args)
        {
            _args = args as Args ?? new Args();
            _granted = false;
            var state = AppManager.Permissions.CameraState;
            if (state == PermissionState.Granted) { Granted(); return; }
            if (state == PermissionState.DeniedPermanently) ShowDenied(true);
            else ShowExplain();
        }

        void ShowExplain()
        {
            SetBusy(false);
            _icon.sprite = SpriteFactory.Icon("photo_camera");
            _iconBg.GetComponent<ThemedGraphic>().Set(ColorRole.Primary, 0.14f);
            _icon.GetComponent<ThemedGraphic>().Set(ColorRole.Primary);
            _title.text = "Allow SCAD NAV to use your camera?";
            _body.text = "Start AR Navigation uses your rear camera for ARCore floor tracking, 3D route arrows and your selected guide. Camera access is requested only when you start navigation.";
            _note.text = "";
            _primaryLabel.text = "Continue";
            _primaryAction = Request;
            _secondaryLabel.text = "Not now";
            _secondaryAction = () => AppManager.Screens.Back();
        }

        void ShowDenied(bool permanently)
        {
            SetBusy(false);
            _icon.sprite = SpriteFactory.Icon("videocam_off");
            _iconBg.GetComponent<ThemedGraphic>().Set(ColorRole.Danger, 0.14f);
            _icon.GetComponent<ThemedGraphic>().Set(ColorRole.Danger);
            _title.text = "Camera permission denied";
            if (permanently)
            {
                _body.text = "Camera access is turned off for SCAD NAV. Open Android Settings > Permissions > Camera and choose \"Allow only while using the app\".";
                _note.text = "Android will not show the permission prompt again.";
                _primaryLabel.text = "Open Settings";
                _primaryAction = () => AppManager.Permissions.OpenAppSettings();
                _secondaryLabel.text = "Back to route";
                _secondaryAction = () => AppManager.Screens.Back();
            }
            else
            {
                _body.text = "Without camera access the live view can't open. You can still follow the route on the indoor map.";
                _note.text = "";
                _primaryLabel.text = "Retry";
                _primaryAction = Request;
                _secondaryLabel.text = "Open Settings";
                _secondaryAction = () => AppManager.Permissions.OpenAppSettings();
            }
        }

        void Request()
        {
            SetBusy(true);
            AppManager.Settings.CameraRationaleShown = true;
            AppManager.Permissions.RequestCamera(state =>
            {
                if (this == null || !gameObject.activeInHierarchy) return;
                if (state == PermissionState.Granted) Granted();
                else ShowDenied(state == PermissionState.DeniedPermanently);
            });
        }

        void SetBusy(bool busy)
        {
            _spinner.gameObject.SetActive(busy);
            _primaryLabel.gameObject.SetActive(!busy);
            _primary.interactable = !busy;
        }

        void Granted()
        {
            if (_granted) return;
            _granted = true;
            SetBusy(false);
            if (_args != null && _args.onGranted != null) _args.onGranted();
            else AppManager.Screens.Back();
        }

        public override void OnFocusRegained()
        {
            // User may have granted the permission in Android Settings.
            if (!_granted && AppManager.Permissions.HasCamera) Granted();
        }
    }
}
