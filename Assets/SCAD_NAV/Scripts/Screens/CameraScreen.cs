using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.CameraPreview;
using SCADNav.Data;
using SCADNav.Managers;
using SCADNav.Navigation;
using SCADNav.UI;

namespace SCADNav.UI.Screens
{
    /// <summary>
    /// SCREEN 08 — live AR navigation view. Direction markers and the chosen guide are rendered in
    /// tracked world space; the route step controls remain screen-space UI.
    /// Close button, flashlight, camera status/error states, destination and step instruction panels.
    /// Camera resources are released when the screen is left or the app is paused.
    /// </summary>
    public class CameraScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.Camera; } }
        protected override bool PaintBackground { get { return false; } }

        static readonly Color White = new Color(0.957f, 0.973f, 0.988f);
        static readonly Color Muted = new Color(0.78f, 0.84f, 0.88f);
        static readonly Color Cyan = new Color(1f, 0.20f, 0.30f);
        static readonly Color Glass = new Color(0.035f, 0.012f, 0.025f, 0.86f);
        static readonly Color Red = new Color(1f, 0.20f, 0.30f);

        Destination _dest;
        RectTransform _previewHolder;
        RawImage _preview;
        Image _cameraBackdrop;
        ARWorldGuide _arWorld;
        RectTransform _loading;
        TextMeshProUGUI _loadingText;
        RectTransform _error;
        TextMeshProUGUI _errorTitle, _errorText;
        Button _errorPrimary;
        TextMeshProUGUI _errorPrimaryLabel;
        System.Action _errorAction;
        Image _statusDot;
        TextMeshProUGUI _statusText;
        Button _torch;
        Image _torchIcon;
        TextMeshProUGUI _destName, _destMeta;
        RectTransform _instructions;
        RectTransform _pathCue;
        Image[] _pathArrows;
        RectTransform _guideRoot;
        RectTransform _guideHome;
        RectTransform[] _guideArms = new RectTransform[2];
        RectTransform[] _guideLegs = new RectTransform[2];
        string _guideCharacter;
        TextMeshProUGUI _stepText, _stepCount;
        Image _stepIcon;
        CameraStatus _shownStatus = (CameraStatus)(-1);

        protected override void Build()
        {
            // Black full-bleed backdrop + preview (outside the safe area so it covers the whole display)
            _cameraBackdrop = UIFactory.Image(Root, "Black", ColorRole.Background).Fixed(Color.black);
            _cameraBackdrop.rectTransform.Fill();
            _cameraBackdrop.raycastTarget = false;
            _cameraBackdrop.transform.SetAsFirstSibling();
            _previewHolder = UIFactory.Rect(Root, "PreviewHolder").Fill();
            _previewHolder.SetSiblingIndex(1);
            _previewHolder.gameObject.AddComponent<RectMask2D>();
            var pr = UIFactory.Rect(_previewHolder, "Preview");
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
            pr.pivot = new Vector2(0.5f, 0.5f);
            _preview = pr.gameObject.AddComponent<RawImage>();
            _preview.raycastTarget = false;
            _preview.color = Color.white;

            // Top bar: close, status, torch
            var top = UIFactory.Rect(Content, "Top").TopBar(170f, 0, Metrics.Margin - 8f, Metrics.Margin - 8f);
            UIFactory.IconButton(top, "close", Close, ColorRole.Background, ColorRole.White, 120f, 0.7f)
                .GetComponent<RectTransform>().Anchor(new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(120f, 120f));
            FixButton(top.GetChild(0));

            var status = UIFactory.RoundRect(top, "Status", ColorRole.Background, 40f).Fixed(Glass);
            status.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 88f));
            status.rectTransform.HStack(16f, UIFactory.Pad(30f, 0f), TextAnchor.MiddleCenter);
            var sf = status.gameObject.AddComponent<ContentSizeFitter>();
            sf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            _statusDot = UIFactory.Circle(status.transform, "Dot", ColorRole.Primary, 24f).Fixed(Cyan);
            _statusDot.Layout(24f, 24f, 0);
            _statusText = UIFactory.Text(status.transform, "Starting camera", TextSize.Caption, FontWeight.SemiBold).Fixed(White).SingleLine();

            _torch = UIFactory.IconButton(top, "flashlight_off", ToggleTorch, ColorRole.Background, ColorRole.White, 120f, 0.7f);
            ((RectTransform)_torch.transform).Anchor(new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(120f, 120f));
            FixButton(_torch.transform);
            _torchIcon = _torch.transform.GetChild(0).GetComponent<Image>();

            // Bottom: instruction panel + destination panel
            var bottom = UIFactory.Rect(Content, "Bottom");
            bottom.anchorMin = new Vector2(0, 0);
            bottom.anchorMax = new Vector2(1, 0);
            bottom.pivot = new Vector2(0.5f, 0);
            bottom.offsetMin = new Vector2(Metrics.Margin - 8f, 40f);
            bottom.offsetMax = new Vector2(-(Metrics.Margin - 8f), 40f);
            bottom.VStack(24f, null, TextAnchor.LowerCenter, true);

            _instructions = BuildInstructions(bottom);
            BuildDestinationPanel(bottom);
            BuildPathCue();
            BuildGuideCompanion("Eleven");

            // Loading overlay
            _loading = UIFactory.Rect(Content, "Loading").Fill();
            _loading.VStack(28f, null, TextAnchor.MiddleCenter);
            var spinRow = UIFactory.Rect(_loading, "SpinRow");
            spinRow.HStack(0, null, TextAnchor.MiddleCenter);
            spinRow.Layout(120f);
            UIFactory.SpinnerGraphic(spinRow, 110f).Fixed(Cyan);
            _loadingText = UIFactory.Text(_loading, "Starting AR tracking…", TextSize.Body, FontWeight.Medium, ColorRole.TextPrimary, TextAlignmentOptions.Center).Fixed(White);

            // Error overlay
            var err = UIFactory.RoundRect(Content, "Error", ColorRole.Background, Metrics.CardRadius).Fixed(Glass);
            _error = err.rectTransform;
            _error.anchorMin = new Vector2(0, 0.5f);
            _error.anchorMax = new Vector2(1, 0.5f);
            _error.pivot = new Vector2(0.5f, 0.5f);
            _error.offsetMin = new Vector2(Metrics.Margin, 0);
            _error.offsetMax = new Vector2(-Metrics.Margin, 0);
            _error.VStack(28f, UIFactory.Pad(56f, 60f), TextAnchor.UpperCenter);
            var ef = err.gameObject.AddComponent<ContentSizeFitter>();
            ef.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var iconRow = UIFactory.Rect(_error, "IconRow");
            iconRow.HStack(0, null, TextAnchor.MiddleCenter);
            iconRow.Layout(120f);
            UIFactory.Icon(iconRow, "videocam_off", 110f, ColorRole.Danger).Fixed(Red);
            _errorTitle = UIFactory.Text(_error, "Camera unavailable", TextSize.Title, FontWeight.Bold, ColorRole.TextPrimary, TextAlignmentOptions.Center).Fixed(White);
            _errorText = UIFactory.Text(_error, "", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary, TextAlignmentOptions.Center).Fixed(Muted);
            _errorPrimary = UIFactory.Button(_error, "Retry", ButtonStyle.Primary, () => { if (_errorAction != null) _errorAction(); }, null, 132f);
            _errorPrimaryLabel = _errorPrimary.transform.Find("Row/Label").GetComponent<TextMeshProUGUI>();
            UIFactory.Button(_error, "Close camera", ButtonStyle.Secondary, Close, null, 132f);
        }

        static void FixButton(Transform button)
        {
            var bg = button.GetComponent<Image>();
            if (bg != null) bg.Fixed(Glass);
            var icon = button.childCount > 0 ? button.GetChild(0).GetComponent<Image>() : null;
            if (icon != null) icon.Fixed(White);
        }

        RectTransform BuildInstructions(RectTransform parent)
        {
            var panel = UIFactory.RoundRect(parent, "Instructions", ColorRole.Background, Metrics.CardRadius).Fixed(Glass);
            var rt = panel.rectTransform;
            rt.HStack(24f, UIFactory.Pad(28f, 28f, 26f, 26f));
            panel.Layout(-1, -1, -1, -1, 170f);
            UIFactory.IconButton(rt, "chevron_left", () => { AppManager.Navigation.StepBack(); RenderStep(); }, ColorRole.Background, ColorRole.White, 96f, 0f);
            FixButton(rt.GetChild(rt.childCount - 1));
            var tile = UIFactory.RoundRect(rt, "StepTile", ColorRole.Primary, 30f).Fixed(Cyan);
            tile.Layout(104f, 104f, 0);
            _stepIcon = UIFactory.Icon(tile.transform, "straight", 64f, ColorRole.OnPrimary).Fixed(new Color(0.027f, 0.078f, 0.129f));
            _stepIcon.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(64f, 64f));
            var texts = UIFactory.Rect(rt, "Texts");
            texts.VStack(4f, null, TextAnchor.MiddleLeft);
            texts.Layout(-1, -1, 1);
            _stepCount = UIFactory.Text(texts, "", TextSize.Micro, FontWeight.SemiBold, ColorRole.Primary).Fixed(Cyan).SingleLine();
            _stepText = UIFactory.Text(texts, "", TextSize.Body, FontWeight.SemiBold).Fixed(White);
            UIFactory.IconButton(rt, "chevron_right", () => { AppManager.Navigation.StepForward(); RenderStep(); }, ColorRole.Background, ColorRole.White, 96f, 0f);
            FixButton(rt.GetChild(rt.childCount - 1));
            return rt;
        }

        void BuildDestinationPanel(RectTransform parent)
        {
            var panel = UIFactory.RoundRect(parent, "Destination", ColorRole.Background, Metrics.CardRadius).Fixed(Glass);
            var rt = panel.rectTransform;
            rt.VStack(22f, UIFactory.Pad(40f, 40f, 34f, 36f));
            var row = UIFactory.Rect(rt, "Row");
            row.HStack(28f);
            row.Layout(120f);
            var pin = UIFactory.Circle(row, "Pin", ColorRole.Primary, 104f).Fixed(new Color(0.141f, 0.839f, 0.910f, 0.18f));
            pin.Layout(104f, 104f, 0);
            var pinIcon = UIFactory.Icon(pin.transform, "place", 60f, ColorRole.Primary).Fixed(Cyan);
            pinIcon.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(60f, 60f));
            var texts = UIFactory.Rect(row, "Texts");
            texts.VStack(2f, null, TextAnchor.MiddleLeft);
            texts.Layout(-1, -1, 1);
            UIFactory.Text(texts, "Destination", TextSize.Micro, FontWeight.Medium).Fixed(Muted).SingleLine();
            _destName = UIFactory.Text(texts, "", TextSize.Title, FontWeight.Bold).Fixed(White).SingleLine();
            _destMeta = UIFactory.Text(texts, "", TextSize.Caption, FontWeight.Regular).Fixed(Muted).SingleLine();

            var buttons = UIFactory.Rect(rt, "Buttons");
            buttons.HStack(24f);
            buttons.Layout(128f);
            UIFactory.Button(buttons, "Route map", ButtonStyle.Secondary, OpenMap, "map", 128f);
            UIFactory.Button(buttons, "Wrong turn?", ButtonStyle.Secondary, ReportWrongTurn, "error_outline", 128f);
            UIFactory.Button(buttons, "End", ButtonStyle.Primary, Finish, "flag", 128f);
        }

        public override void OnShow(object args)
        {
            BuildGuideCompanion(AppManager.Settings.GuideCharacter);
            _dest = args as Destination;
            if (_dest == null && args is string) _dest = AppManager.Destinations.Get((string)args);
            if (_dest == null && AppManager.Navigation.Current != null) _dest = AppManager.Navigation.Current.destination;

            _destName.text = _dest != null ? _dest.name : "No destination";
            _destMeta.text = _dest != null
                ? _dest.roomNumber + "  ·  " + AppManager.Map.FloorName(_dest.floorId) + "  ·  " + AppManager.Destinations.Building
                : "";
            _instructions.gameObject.SetActive(AppManager.Settings.CameraDirections && AppManager.Navigation.Current != null
                                               && AppManager.Navigation.Current.HasRoute);
            if (_pathCue != null) _pathCue.gameObject.SetActive(false);
            RenderStep();
            _preview.texture = null;
            _preview.enabled = false;
            _shownStatus = (CameraStatus)(-1);

            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (!AppManager.Permissions.HasCamera)
            {
                ShowPermissionError();
                return;
            }
            StartAR();
        }

        public override void OnHide()
        {
            GuideSpeech.Stop();
            AppManager.Camera.StopPreview();
            if (_arWorld != null) _arWorld.RouteDeviationDetected -= ReportWrongTurn;
            if (_arWorld != null) _arWorld.Stop();
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            if (_cameraBackdrop != null) _cameraBackdrop.color = Color.black;
            if (_previewHolder != null) _previewHolder.gameObject.SetActive(true);
            _preview.texture = null;
            _preview.material = null;
        }

        public override void OnFocusRegained()
        {
            // Returning from Android Settings after granting the permission.
            if ((_arWorld == null || _arWorld.HasError) && AppManager.Permissions.HasCamera) StartAR();
        }

        void Update()
        {
            if (_arWorld != null)
            {
                _statusText.text = CampusLocalization.T(_arWorld.Status);
                _statusDot.color = _arWorld.IsTracking ? new Color(0.24f, 0.86f, 0.59f) : Cyan;
                // Keep the live camera visible while ARCore searches for a floor plane.
                // The full-screen loader is only for provider/session startup.
                _loading.gameObject.SetActive(!_arWorld.IsTracking && !_arWorld.HasError);
                if (_loadingText != null)
                    _loadingText.text = CampusLocalization.T("Starting AR tracking…");
                _error.gameObject.SetActive(_arWorld.HasError);
                _pathCue.gameObject.SetActive(false);
                bool showFallbackGuide = _arWorld.IsTracking && !_arWorld.IsReady
                    && AppManager.Navigation.Current != null && AppManager.Navigation.Current.HasRoute;
                if (_guideRoot != null) _guideRoot.gameObject.SetActive(showFallbackGuide);
                if (showFallbackGuide) AnimateGuide();
                if (_arWorld.HasError)
                {
                    _errorTitle.text = "AR tracking unavailable";
                    _errorText.text = CampusLocalization.T(_arWorld.Status);
                    _errorPrimaryLabel.text = "Retry AR";
                    _errorAction = StartAR;
                }
                return;
            }
            AnimateGuide();
            if (!AppManager.Camera.IsActive) return;
            RefreshStatus(false);
            if (AppManager.Camera.Status == CameraStatus.Running) FitPreview();
        }

        void StartAR()
        {
            if (!AppManager.Permissions.HasCamera) { ShowPermissionError(); return; }
            AppManager.Camera.StopPreview();
            _cameraBackdrop.color = new Color(0f, 0f, 0f, 0f);
            _previewHolder.gameObject.SetActive(false);
            _pathCue.gameObject.SetActive(false);
            if (_guideRoot != null) _guideRoot.gameObject.SetActive(false);
            _torch.gameObject.SetActive(false);
            _error.gameObject.SetActive(false);
            _loading.gameObject.SetActive(true);
            _statusText.text = CampusLocalization.T("Starting ARCore…");
            if (_arWorld == null) _arWorld = GetComponent<ARWorldGuide>() ?? gameObject.AddComponent<ARWorldGuide>();
            _arWorld.RouteDeviationDetected -= ReportWrongTurn;
            _arWorld.RouteDeviationDetected += ReportWrongTurn;
            _arWorld.Begin(AppManager.Settings.GuideCharacter);
        }

        void RefreshStatus(bool force)
        {
            var s = AppManager.Camera.Status;
            if (!force && s == _shownStatus) return;
            _shownStatus = s;
            _loading.gameObject.SetActive(s == CameraStatus.Starting || s == CameraStatus.Idle);
            _error.gameObject.SetActive(s == CameraStatus.Error);
            if (_pathCue != null)
                _pathCue.gameObject.SetActive(s == CameraStatus.Running
                    && AppManager.Navigation.Current != null && AppManager.Navigation.Current.HasRoute);
            if (_guideRoot != null)
                _guideRoot.gameObject.SetActive(s == CameraStatus.Running
                    && AppManager.Navigation.Current != null && AppManager.Navigation.Current.HasRoute);
            switch (s)
            {
                case CameraStatus.Running:
                    _statusText.text = "Camera Active";
                    _statusDot.color = new Color(0.24f, 0.86f, 0.59f);
                    _preview.texture = AppManager.Camera.Texture;
                    _preview.material = AppManager.Camera.Material;
                    _preview.enabled = true;
                    AppManager.Haptics.Tap();
                    break;
                case CameraStatus.Error:
                    _statusText.text = "Camera error";
                    _statusDot.color = Red;
                    _preview.enabled = false;
                    _errorTitle.text = "Camera unavailable";
                    _errorText.text = AppManager.Camera.Error ?? "The camera could not be started.";
                    _errorPrimaryLabel.text = "Retry";
                    _errorAction = () => { AppManager.Camera.StartRear(); RefreshStatus(true); };
                    break;
                default:
                    // Starting, or released while the app was in the background: hide the stale frame.
                    _statusText.text = "Starting camera";
                    _statusDot.color = Cyan;
                    _preview.enabled = false;
                    _preview.texture = null;
                    break;
            }
            bool torch = s == CameraStatus.Running && AppManager.Camera.TorchSupported;
            _torch.gameObject.SetActive(torch);
            UpdateTorchIcon();
        }

        void ShowPermissionError()
        {
            _shownStatus = CameraStatus.Error;
            _loading.gameObject.SetActive(false);
            _error.gameObject.SetActive(true);
            _torch.gameObject.SetActive(false);
            _statusText.text = "Permission needed";
            _statusDot.color = Red;
            _errorTitle.text = "Camera permission denied";
            _errorText.text = "SCAD NAV needs camera access to show the live view. Allow it in Android Settings > Apps > SCAD NAV > Permissions.";
            _errorPrimaryLabel.text = "Open Settings";
            _errorAction = () => AppManager.Permissions.OpenAppSettings();
        }

        /// <summary>Aspect-fill the rotated camera frame over the whole screen.</summary>
        void FitPreview()
        {
            var size = AppManager.Camera.FrameSize;
            if (size.x <= 0 || size.y <= 0) return;
            int rot = ((AppManager.Camera.RotationDegrees % 360) + 360) % 360;
            bool swap = rot == 90 || rot == 270;
            var container = _previewHolder.rect;
            float fw = swap ? size.y : size.x;
            float fh = swap ? size.x : size.y;
            float scale = Mathf.Max(container.width / fw, container.height / fh);
            var rt = _preview.rectTransform;
            rt.sizeDelta = new Vector2(size.x * scale, size.y * scale);
            rt.localEulerAngles = new Vector3(0, 0, -rot);
            _preview.uvRect = AppManager.Camera.FlipVertical ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1);
        }

        void ToggleTorch()
        {
            bool target = !AppManager.Camera.TorchOn;
            if (!AppManager.Camera.SetTorch(target))
            {
                Overlays.Toast("Flashlight isn't available on this camera", "flashlight_off");
                return;
            }
            UpdateTorchIcon();
        }

        void UpdateTorchIcon()
        {
            bool on = AppManager.Camera.TorchOn;
            _torchIcon.sprite = SpriteFactory.Icon(on ? "flashlight_on" : "flashlight_off");
            _torchIcon.color = on ? Cyan : White;
        }

        void RenderStep()
        {
            var s = AppManager.Navigation.Current;
            var step = s != null ? s.CurrentStep : null;
            if (step == null) return;
            _stepText.text = step.text;
            _stepCount.text = AppManager.Settings.GuideCharacter.ToUpperInvariant() + " · STEP " + (s.currentStep + 1) + " OF " + s.route.steps.Count;
            _stepIcon.sprite = SpriteFactory.Icon(RouteMapScreen.StepIcon(step.kind));
            UpdatePathCue(step.kind);
            GuideSpeech.Speak(step.text);
        }

        void BuildPathCue()
        {
            _pathCue = UIFactory.Rect(Content, "ScreenDirectionCue");
            _pathCue.anchorMin = _pathCue.anchorMax = new Vector2(0.5f, 0.5f);
            _pathCue.pivot = new Vector2(0.5f, 0.5f);
            _pathCue.anchoredPosition = new Vector2(0f, 90f);
            _pathCue.sizeDelta = new Vector2(196f, 352f);
            _pathCue.VStack(-26f, null, TextAnchor.MiddleCenter);
            _pathArrows = new Image[4];
            for (int i = 0; i < _pathArrows.Length; i++)
            {
                var arrow = UIFactory.Icon(_pathCue, "arrow_upward", 96f, ColorRole.Primary);
                arrow.Layout(104f - i * 8f, 104f - i * 8f, 0f, 0f);
                arrow.raycastTarget = false;
                arrow.color = new Color(1f, 0.16f, 0.25f, Mathf.Lerp(0.38f, 0.92f, 1f - i / 4f));
                _pathArrows[i] = arrow;
            }
            _pathCue.gameObject.SetActive(false);
        }

        void UpdatePathCue(StepKind kind)
        {
            if (_pathArrows == null) return;
            string icon = "arrow_upward";
            switch (kind)
            {
                case StepKind.TurnLeft:
                case StepKind.SlightLeft: icon = "turn_left"; break;
                case StepKind.TurnRight:
                case StepKind.SlightRight: icon = "turn_right"; break;
                case StepKind.StairsUp:
                case StepKind.StairsDown: icon = "stairs"; break;
                case StepKind.LiftUp:
                case StepKind.LiftDown: icon = "elevator"; break;
                case StepKind.Arrive: icon = "flag"; break;
            }
            var sprite = SpriteFactory.Icon(icon);
            for (int i = 0; i < _pathArrows.Length; i++)
            {
                _pathArrows[i].sprite = sprite;
                _pathArrows[i].transform.localScale = Vector3.one * (1f - i * 0.08f);
            }
        }

        void BuildGuideCompanion(string character)
        {
            character = character == "Hopper" ? "Hopper" : "Eleven";
            if (_guideRoot != null && _guideCharacter == character) return;
            if (_guideRoot != null) Destroy(_guideRoot.gameObject);
            _guideCharacter = character;

            _guideRoot = UIFactory.Rect(Content, "WalkingGuide_" + character);
            _guideRoot.anchorMin = _guideRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _guideRoot.pivot = new Vector2(0.5f, 0.5f);
            _guideRoot.sizeDelta = new Vector2(176f, 300f);
            _guideRoot.anchoredPosition = new Vector2(-205f, -115f);
            _guideRootHomePosition = _guideRoot.anchoredPosition;

            Color skin = new Color(0.91f, 0.65f, 0.49f, 1f);
            Color hair = new Color(0.16f, 0.075f, 0.055f, 1f);
            Color jacket = character == "Eleven"
                ? new Color(0.70f, 0.08f, 0.12f, 1f)
                : new Color(0.31f, 0.34f, 0.19f, 1f);
            Color pants = character == "Eleven"
                ? new Color(0.12f, 0.19f, 0.30f, 1f)
                : new Color(0.17f, 0.16f, 0.14f, 1f);
            Color shoes = new Color(0.075f, 0.055f, 0.055f, 1f);

            // Draw from the feet upward so the original, stylised guide reads clearly over the live scene.
            _guideLegs[0] = GuidePart("LeftLeg", new Vector2(31f, 68f), new Vector2(-19f, -83f), pants, false).rectTransform;
            _guideLegs[1] = GuidePart("RightLeg", new Vector2(31f, 68f), new Vector2(19f, -83f), pants, false).rectTransform;
            GuidePart("LeftShoe", new Vector2(38f, 18f), new Vector2(-24f, -122f), shoes, false);
            GuidePart("RightShoe", new Vector2(38f, 18f), new Vector2(24f, -122f), shoes, false);

            GuidePart("Coat", new Vector2(90f, 104f), new Vector2(0f, 0f), jacket, false);
            GuidePart("Shirt", new Vector2(26f, 66f), new Vector2(0f, -3f),
                character == "Eleven" ? new Color(0.91f, 0.52f, 0.48f, 1f) : new Color(0.68f, 0.62f, 0.42f, 1f), false);
            _guideArms[0] = GuidePart("LeftArm", new Vector2(26f, 76f), new Vector2(-57f, 10f), jacket, false).rectTransform;
            _guideArms[1] = GuidePart("RightArm", new Vector2(26f, 76f), new Vector2(57f, 10f), jacket, false).rectTransform;
            GuidePart("LeftHand", new Vector2(23f, 23f), new Vector2(-59f, -30f), skin, true);
            GuidePart("RightHand", new Vector2(23f, 23f), new Vector2(59f, -30f), skin, true);

            if (character == "Eleven")
            {
                GuidePart("HairBack", new Vector2(78f, 78f), new Vector2(0f, 100f), hair, true);
                GuidePart("Face", new Vector2(56f, 60f), new Vector2(0f, 99f), skin, true);
                GuidePart("HairFringe", new Vector2(68f, 22f), new Vector2(0f, 126f), hair, false);
                GuidePart("HairLeft", new Vector2(15f, 38f), new Vector2(-31f, 97f), hair, false);
                GuidePart("HairRight", new Vector2(15f, 38f), new Vector2(31f, 97f), hair, false);
            }
            else
            {
                GuidePart("Face", new Vector2(59f, 61f), new Vector2(0f, 100f), skin, true);
                GuidePart("Mustache", new Vector2(34f, 10f), new Vector2(0f, 82f), hair, false);
                GuidePart("HatCrown", new Vector2(58f, 25f), new Vector2(0f, 139f), new Color(0.37f, 0.32f, 0.18f, 1f), false);
                GuidePart("HatBrim", new Vector2(88f, 13f), new Vector2(0f, 127f), new Color(0.24f, 0.21f, 0.13f, 1f), false);
                GuidePart("Badge", new Vector2(16f, 16f), new Vector2(27f, 20f), new Color(0.95f, 0.70f, 0.19f, 1f), true);
            }

            _guideRoot.SetAsLastSibling();
            _guideRoot.gameObject.SetActive(false);
        }

        Image GuidePart(string partName, Vector2 size, Vector2 position, Color color, bool circle)
        {
            Image part = circle
                ? UIFactory.Circle(_guideRoot, partName, ColorRole.White, Mathf.Max(size.x, size.y))
                : UIFactory.RoundRect(_guideRoot, partName, ColorRole.White, Mathf.Min(size.x, size.y) * 0.35f);
            part.color = color;
            part.raycastTarget = false;
            var rt = part.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = position;
            rt.IgnoreLayout();
            return part;
        }

        Vector2 _guideRootHomePosition;

        void AnimateGuide()
        {
            if (_guideRoot == null || !_guideRoot.gameObject.activeSelf) return;
            float phase = Time.unscaledTime * 8f;
            float stride = Mathf.Sin(phase);
            _guideRoot.anchoredPosition = _guideRootHomePosition + new Vector2(Mathf.Sin(phase * 0.5f) * 5f, Mathf.Abs(stride) * 5f);
            for (int i = 0; i < _guideArms.Length; i++)
                if (_guideArms[i] != null) _guideArms[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? 1f : -1f) * stride * 18f);
            for (int i = 0; i < _guideLegs.Length; i++)
                if (_guideLegs[i] != null) _guideLegs[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? -1f : 1f) * stride * 15f);
        }

        void OpenMap()
        {
            if (_dest == null) return;
            if (AppManager.Screens.Previous == ScreenId.Map) AppManager.Screens.Back();
            else AppManager.Screens.Replace(ScreenId.Map, new RouteMapScreen.Args { destinationId = _dest.id });
        }

        void ReportWrongTurn()
        {
            bool spooky = AppManager.Settings.SpookyEffects;
            string title = CampusLocalization.T(spooky ? "Vecna shifted the route" : "Check your route alignment");
            string message = CampusLocalization.T(spooky
                ? "Vecna’s signal changed. Check the floor map and nearby signs; reset your start point if needed."
                : "AR movement suggests you may be off route. Check the map and signs; alignment may be approximate.");
            if (spooky) GuideSpeech.Speak(CampusLocalization.Speech("The route signal shifted. Check the map and choose a landmark you can see."));
            Overlays.Confirm(title, message, CampusLocalization.T("Open floor map"), OpenMap, CampusLocalization.T("Dismiss"));
        }

        void Close()
        {
            AppManager.Screens.Back();
        }

        void Finish()
        {
            if (_dest == null) { Close(); return; }
            AppManager.Screens.Replace(ScreenId.Arrival, _dest.id);
        }
    }
}
