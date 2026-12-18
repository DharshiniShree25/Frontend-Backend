using System;
using System.Collections.Generic;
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
    /// SCREEN 08 — live AR navigation view. Begins with entrance recognition & slide-or-steps
    /// confirmation at SCAD/SCLAS entrances, then renders floating 3D chevron arrows, a floating
    /// destination pin, and Eleven or Hopper walking alongside the student.
    /// </summary>
    public class CameraScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.Camera; } }
        protected override bool PaintBackground { get { return false; } }

        static readonly Color White = new Color(0.957f, 0.973f, 0.988f);
        static readonly Color Muted = new Color(0.78f, 0.84f, 0.88f);
        static readonly Color Cyan = new Color(1f, 0.20f, 0.30f);
        static readonly Color Teal = new Color(0.08f, 0.80f, 1f);
        static readonly Color Glass = new Color(0.035f, 0.012f, 0.025f, 0.88f);
        static readonly Color Red = new Color(1f, 0.20f, 0.30f);

        [Serializable] class TemplateSet { public Template[] templates; }
        [Serializable] class Template { public string id; public string hash; }

        Destination _dest;
        RectTransform _previewHolder;
        RawImage _preview;
        RawImage _arOverlay;
        Image _cameraBackdrop;
        ARWorldGuide _arWorld;
        bool _usingFallbackCamera;

        // Entrance check-in & slide-vs-steps selection state
        bool _entrancePromptActive;
        string _selectedEntrance = "start_scad_entrance";
        TextMeshProUGUI _entranceDetectStatus;
        Button _btnScadEnt, _btnSclasEnt;
        RectTransform _entranceCard;
        RectTransform _quickRow;
        Template[] _entranceTemplates;
        RenderTexture _sampleRt;
        Texture2D _sampleReadback;
        float _nextEntranceSampleAt;
        string _lastVoteEntrance;
        int _entranceVotes;
        bool _entranceAutoLocked;

        RectTransform _loading;
        TextMeshProUGUI _loadingText;
        RectTransform _error;
        TextMeshProUGUI _errorTitle, _errorText;
        Button _errorPrimary;
        TextMeshProUGUI _errorPrimaryLabel;
        Action _errorAction;
        Image _statusDot;
        TextMeshProUGUI _statusText;
        Button _torch;
        Image _torchIcon;
        TextMeshProUGUI _guidePillLabel;
        TextMeshProUGUI _destName, _destMeta;
        RectTransform _instructions;
        RectTransform _pathCue;
        Image[] _pathArrows;
        RectTransform _guideRoot;
        RectTransform[] _guideArms = new RectTransform[2];
        RectTransform[] _guideLegs = new RectTransform[2];
        string _guideCharacter;
        TextMeshProUGUI _stepText, _stepCount;
        Image _stepIcon;
        CameraStatus _shownStatus = (CameraStatus)(-1);

        // Upside Down wrong-route overlay state
        RectTransform _upsideDownLayer;
        Image _upsideDownWash;
        Image _upsideDownLightning;
        readonly List<RectTransform> _upsideDownMotes = new List<RectTransform>();
        readonly List<Vector2> _upsideDownMoteSeeds = new List<Vector2>();
        RectTransform _upsideDownBanner;
        TextMeshProUGUI _upsideDownBannerTitle;
        TextMeshProUGUI _upsideDownBannerSubtitle;
        bool _upsideDownActive;
        float _nextLightningAt;

        protected override void Build()
        {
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

            var overlayRt = UIFactory.Rect(Root, "AR3DOverlay").Fill();
            overlayRt.SetSiblingIndex(2);
            _arOverlay = overlayRt.gameObject.AddComponent<RawImage>();
            _arOverlay.raycastTarget = false;
            _arOverlay.color = Color.white;
            _arOverlay.gameObject.SetActive(false);

            BuildUpsideDownOverlay();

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

            // Quick AR controls row below top bar
            _quickRow = UIFactory.Rect(Content, "QuickARControls").TopBar(92f, 176f, Metrics.Margin - 8f, Metrics.Margin - 8f);
            _quickRow.HStack(14f, null, TextAnchor.MiddleCenter);
            _guidePillLabel = BuildQuickPill(_quickRow, "person", "Guide: Eleven", ToggleGuide);
            BuildQuickPill(_quickRow, "refresh", "Re-align 3D", RealignRoute);
            BuildQuickPill(_quickRow, "stairs", "Slide / Steps", OpenEntranceCheckIn);

            // Entrance check-in & Slide vs Steps card (shown at entrance start)
            BuildEntranceCard();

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
            BuildUpsideDownBanner();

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

        void BuildUpsideDownOverlay()
        {
            _upsideDownLayer = UIFactory.Rect(Root, "UpsideDownWorldLayer").Fill();
            _upsideDownLayer.SetSiblingIndex(3);

            _upsideDownWash = UIFactory.Image(_upsideDownLayer, "CrimsonWash", ColorRole.Background).Fixed(new Color(0.24f, 0.01f, 0.04f, 0.42f));
            _upsideDownWash.rectTransform.Fill();
            _upsideDownWash.raycastTarget = false;

            // Dark crimson vignette edges framing the Upside Down atmosphere
            Color edgeCol = new Color(0.04f, 0.005f, 0.015f, 0.72f);
            AddVignetteEdge(_upsideDownLayer, "VignetteTop", new Vector2(0f, 0.84f), Vector2.one, edgeCol);
            AddVignetteEdge(_upsideDownLayer, "VignetteBottom", Vector2.zero, new Vector2(1f, 0.16f), edgeCol);
            AddVignetteEdge(_upsideDownLayer, "VignetteLeft", Vector2.zero, new Vector2(0.09f, 1f), edgeCol);
            AddVignetteEdge(_upsideDownLayer, "VignetteRight", new Vector2(0.91f, 0f), Vector2.one, edgeCol);

            _upsideDownLightning = UIFactory.Image(_upsideDownLayer, "VecnaLightning", ColorRole.White).Fixed(new Color(1f, 0.16f, 0.24f, 0f));
            _upsideDownLightning.rectTransform.Fill();
            _upsideDownLightning.raycastTarget = false;

            _upsideDownMotes.Clear();
            _upsideDownMoteSeeds.Clear();
            for (int i = 0; i < 24; i++)
            {
                float size = 10f + (i % 4) * 5f;
                var mote = UIFactory.Circle(_upsideDownLayer, "AshMote_" + i, ColorRole.White, size);
                mote.Fixed(i % 3 == 0 ? new Color(1f, 0.30f, 0.36f, 0.75f) : new Color(0.84f, 0.78f, 0.82f, 0.55f));
                mote.raycastTarget = false;
                var rt = mote.rectTransform;
                float xFrac = ((i * 37 + 11) % 94 + 3) / 100f;
                float yFrac = ((i * 53 + 17) % 94 + 3) / 100f;
                rt.anchorMin = rt.anchorMax = new Vector2(xFrac, yFrac);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(size, size);
                _upsideDownMotes.Add(rt);
                _upsideDownMoteSeeds.Add(new Vector2(xFrac, yFrac));
            }
            _upsideDownLayer.gameObject.SetActive(false);
        }

        static void AddVignetteEdge(Transform parent, string name, Vector2 min, Vector2 max, Color color)
        {
            var img = UIFactory.Image(parent, name, ColorRole.Background).Fixed(color);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = min;
            rt.anchorMax = max;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        void BuildUpsideDownBanner()
        {
            var card = UIFactory.RoundRect(Content, "UpsideDownBanner", ColorRole.Background, Metrics.CardRadius)
                .Fixed(new Color(0.14f, 0.015f, 0.04f, 0.94f));
            _upsideDownBanner = card.rectTransform;
            _upsideDownBanner.anchorMin = new Vector2(0f, 1f);
            _upsideDownBanner.anchorMax = new Vector2(1f, 1f);
            _upsideDownBanner.pivot = new Vector2(0.5f, 1f);
            _upsideDownBanner.offsetMin = new Vector2(Metrics.Margin - 8f, 0f);
            _upsideDownBanner.offsetMax = new Vector2(-(Metrics.Margin - 8f), 0f);
            _upsideDownBanner.anchoredPosition = new Vector2(0f, -280f);
            _upsideDownBanner.VStack(14f, UIFactory.Pad(30f, 30f, 24f, 24f), TextAnchor.UpperCenter);
            var fit = card.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var badgeRow = UIFactory.Rect(_upsideDownBanner, "BadgeRow");
            badgeRow.HStack(12f, null, TextAnchor.MiddleCenter);
            badgeRow.Layout(48f);
            var warnIcon = UIFactory.Icon(badgeRow, "error_outline", 40f, ColorRole.Danger).Fixed(Red);
            warnIcon.Layout(40f, 40f, 0);
            _upsideDownBannerTitle = UIFactory.Text(badgeRow, "WRONG ROUTE · THE UPSIDE DOWN", TextSize.Caption, FontWeight.Bold).Fixed(Red).SingleLine();

            _upsideDownBannerSubtitle = UIFactory.Text(_upsideDownBanner,
                "You stepped off the glowing path. Follow the inverted red chevrons back or check the floor map.",
                TextSize.Caption, FontWeight.Medium, ColorRole.TextPrimary, TextAlignmentOptions.Center).Fixed(White);

            var btnRow = UIFactory.Rect(_upsideDownBanner, "BannerButtons");
            var bh = btnRow.HStack(14f);
            bh.childForceExpandWidth = true;
            btnRow.Layout(96f);
            UIFactory.Button(btnRow, "Return to Route", ButtonStyle.Primary, () =>
            {
                SetUpsideDownActive(false, false);
                RealignRoute();
            }, "refresh", 92f);
            UIFactory.Button(btnRow, "Floor Map", ButtonStyle.Secondary, OpenMap, "map", 92f);

            _upsideDownBanner.gameObject.SetActive(false);
        }

        void BuildEntranceCard()
        {
            var card = UIFactory.RoundRect(Content, "EntranceCheckInCard", ColorRole.Background, Metrics.CardRadius).Fixed(Glass);
            _entranceCard = card.rectTransform;
            _entranceCard.anchorMin = new Vector2(0f, 0.52f);
            _entranceCard.anchorMax = new Vector2(1f, 0.52f);
            _entranceCard.pivot = new Vector2(0.5f, 0.5f);
            _entranceCard.offsetMin = new Vector2(Metrics.Margin - 8f, 0f);
            _entranceCard.offsetMax = new Vector2(-(Metrics.Margin - 8f), 0f);
            _entranceCard.VStack(20f, UIFactory.Pad(42f, 42f, 38f, 38f), TextAnchor.UpperCenter);
            var csf = card.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            UIFactory.Text(_entranceCard, "ENTRANCE CHECK-IN", TextSize.Micro, FontWeight.Bold, ColorRole.Primary, TextAlignmentOptions.Center).Fixed(Teal).SingleLine();
            UIFactory.Text(_entranceCard, "Point camera at the entrance slide / steps, then choose your entry path:",
                TextSize.BodySmall, FontWeight.Medium, ColorRole.TextPrimary, TextAlignmentOptions.Center).Fixed(White);
            _entranceDetectStatus = UIFactory.Text(_entranceCard, "Scanning entrance view…",
                TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary, TextAlignmentOptions.Center).Fixed(Muted);

            var entRow = UIFactory.Rect(_entranceCard, "EntranceRow");
            var eh = entRow.HStack(16f);
            eh.childForceExpandWidth = true;
            entRow.Layout(104f);
            _btnScadEnt = UIFactory.Button(entRow, "SCAD Entrance", ButtonStyle.Secondary, () => SelectEntrance("start_scad_entrance", true), "door_front", 100f);
            _btnSclasEnt = UIFactory.Button(entRow, "SCLAS Entrance", ButtonStyle.Secondary, () => SelectEntrance("start_sclas_entrance", true), "door_front", 100f);

            UIFactory.Divider(_entranceCard);
            UIFactory.Text(_entranceCard, "Are you taking the entrance slide or steps?",
                TextSize.Body, FontWeight.SemiBold, ColorRole.TextPrimary, TextAlignmentOptions.Center).Fixed(White);

            UIFactory.Button(_entranceCard, "Entrance Slide (Ramp · 4.85 m)", ButtonStyle.Primary, () => ChooseSlideOrSteps(true), "arrow_forward", 124f);
            UIFactory.Button(_entranceCard, "Entrance Steps (1.6 m)", ButtonStyle.Secondary, () => ChooseSlideOrSteps(false), "stairs", 124f);
            _entranceCard.gameObject.SetActive(false);
        }

        static TextMeshProUGUI BuildQuickPill(RectTransform parent, string icon, string text, Action onClick)
        {
            var pill = UIFactory.RoundRect(parent, "Pill_" + text, ColorRole.Background, 40f).Fixed(Glass);
            pill.rectTransform.HStack(10f, UIFactory.Pad(22f, 22f, 0f, 0f), TextAnchor.MiddleCenter);
            pill.Layout(84f);
            var csf = pill.gameObject.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            var ic = UIFactory.Icon(pill.transform, icon, 36f, ColorRole.Primary).Fixed(Cyan);
            ic.Layout(36f, 36f, 0);
            var label = UIFactory.Text(pill.transform, text, TextSize.Caption, FontWeight.SemiBold).Fixed(White).SingleLine();
            UIFactory.MakeClickable(pill, onClick, 0.94f);
            return label;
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
            UIFactory.IconButton(rt, "chevron_left", () =>
            {
                AppManager.Navigation.StepBack();
                SyncGuideToCurrentStep();
                RenderStep();
            }, ColorRole.Background, ColorRole.White, 96f, 0f);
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
            UIFactory.IconButton(rt, "chevron_right", () =>
            {
                AppManager.Navigation.StepForward();
                SyncGuideToCurrentStep();
                RenderStep();
            }, ColorRole.Background, ColorRole.White, 96f, 0f);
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
            UpdateGuidePill();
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
            _arOverlay.texture = null;
            _arOverlay.gameObject.SetActive(false);
            _shownStatus = (CameraStatus)(-1);
            _usingFallbackCamera = false;
            _entrancePromptActive = false;

            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            if (!AppManager.Permissions.HasCamera)
            {
                ShowPermissionError();
                return;
            }

            if (ShouldAskEntranceSlideOrSteps())
                OpenEntranceCheckIn();
            else
                StartAR();
        }

        bool ShouldAskEntranceSlideOrSteps()
        {
            var sp = AppManager.Navigation != null ? AppManager.Navigation.CurrentStartPoint : null;
            if (sp == null) return true;
            return sp.id == "start_scad_entrance" || sp.id == "start_sclas_entrance";
        }

        void OpenEntranceCheckIn()
        {
            _entrancePromptActive = true;
            _usingFallbackCamera = false;
            _entranceAutoLocked = false;
            _entranceVotes = 0;
            _lastVoteEntrance = null;
            if (_arWorld != null) _arWorld.Stop();

            var sp = AppManager.Navigation != null ? AppManager.Navigation.CurrentStartPoint : null;
            string currentId = sp != null ? sp.id : "start_scad_entrance";
            _selectedEntrance = currentId.StartsWith("start_sclas", StringComparison.Ordinal)
                ? "start_sclas_entrance"
                : "start_scad_entrance";
            SelectEntrance(_selectedEntrance, false);

            LoadEntranceTemplates();
            _cameraBackdrop.color = Color.black;
            _previewHolder.gameObject.SetActive(true);
            _arOverlay.texture = null;
            _arOverlay.gameObject.SetActive(false);
            _entranceCard.gameObject.SetActive(true);
            if (_quickRow != null) _quickRow.gameObject.SetActive(false);
            _error.gameObject.SetActive(false);
            _loading.gameObject.SetActive(false);
            _statusText.text = CampusLocalization.T("Recognising entrance…");
            _statusDot.color = Teal;

            AppManager.Camera.StartRear();
            _nextEntranceSampleAt = Time.unscaledTime + 0.6f;
        }

        void LoadEntranceTemplates()
        {
            if (_entranceTemplates != null) return;
            var asset = Resources.Load<TextAsset>("Data/start_landmark_hashes");
            if (asset == null) return;
            try
            {
                var set = JsonUtility.FromJson<TemplateSet>(asset.text);
                if (set != null && set.templates != null)
                {
                    var list = new List<Template>();
                    foreach (var t in set.templates)
                    {
                        if (t != null && (t.id == "start_scad_entrance" || t.id == "start_sclas_entrance"))
                            list.Add(t);
                    }
                    _entranceTemplates = list.ToArray();
                }
            }
            catch (Exception e) { Debug.LogWarning("[SCAD NAV] Entrance templates load failed: " + e.Message); }
        }

        void SelectEntrance(string entranceId, bool manual)
        {
            _selectedEntrance = entranceId == "start_sclas_entrance" ? "start_sclas_entrance" : "start_scad_entrance";
            if (manual) _entranceAutoLocked = true;
            if (_entranceDetectStatus != null)
            {
                string label = _selectedEntrance == "start_sclas_entrance" ? "SCLAS Entrance" : "SCAD Entrance";
                _entranceDetectStatus.text = manual
                    ? "Selected: " + label + " · choose slide or steps below"
                    : "Detected / active: " + label;
            }
            HighlightEntranceButton(_btnScadEnt, _selectedEntrance == "start_scad_entrance");
            HighlightEntranceButton(_btnSclasEnt, _selectedEntrance == "start_sclas_entrance");
        }

        static void HighlightEntranceButton(Button btn, bool active)
        {
            if (btn == null) return;
            var bg = btn.GetComponent<Image>();
            if (bg != null) bg.color = active ? new Color(0.08f, 0.72f, 0.95f, 0.35f) : new Color(0.16f, 0.16f, 0.20f, 0.85f);
        }

        void ChooseSlideOrSteps(bool useSlide)
        {
            string prefix = _selectedEntrance == "start_sclas_entrance" ? "start_sclas" : "start_scad";
            string chosenId = prefix + (useSlide ? "_slide" : "_steps");

            _entrancePromptActive = false;
            _entranceCard.gameObject.SetActive(false);
            if (_quickRow != null) _quickRow.gameObject.SetActive(true);

            AppManager.Navigation.SetStartPoint(chosenId);
            if (AppManager.Navigation.Current != null)
                AppManager.Navigation.Current.currentStep = 0;

            _instructions.gameObject.SetActive(AppManager.Settings.CameraDirections && AppManager.Navigation.Current != null
                                               && AppManager.Navigation.Current.HasRoute);
            RenderStep();

            var sp = AppManager.Map.GetStartPoint(chosenId);
            if (sp != null) Overlays.Toast("Starting from " + sp.label, "my_location");
            StartAR();
        }

        void TrySampleEntranceFrame()
        {
            if (_entranceAutoLocked || _entranceTemplates == null || _entranceTemplates.Length == 0) return;
            if (AppManager.Camera.Status != CameraStatus.Running || AppManager.Camera.Texture == null) return;
            if (Time.unscaledTime < _nextEntranceSampleAt) return;
            _nextEntranceSampleAt = Time.unscaledTime + 0.75f;

            try
            {
                if (_sampleRt == null) _sampleRt = new RenderTexture(32, 32, 0, RenderTextureFormat.ARGB32);
                if (_sampleReadback == null) _sampleReadback = new Texture2D(32, 32, TextureFormat.RGB24, false);
                Graphics.Blit(AppManager.Camera.Texture, _sampleRt, AppManager.Camera.Material);
                var prev = RenderTexture.active;
                RenderTexture.active = _sampleRt;
                _sampleReadback.ReadPixels(new Rect(0, 0, 32, 32), 0, 0, false);
                _sampleReadback.Apply(false, false);
                RenderTexture.active = prev;

                ulong hash = StartPointRecognitionScreen.PerceptualHash(_sampleReadback.GetPixels32());
                int bestScad = 64, bestSclas = 64;
                for (int i = 0; i < _entranceTemplates.Length; i++)
                {
                    var t = _entranceTemplates[i];
                    ulong reference;
                    try { reference = Convert.ToUInt64(t.hash, 2); } catch { continue; }
                    int dist = StartPointRecognitionScreen.BestOrientationDistance(hash, reference);
                    if (t.id == "start_scad_entrance" && dist < bestScad) bestScad = dist;
                    else if (t.id == "start_sclas_entrance" && dist < bestSclas) bestSclas = dist;
                }

                int minDist = Mathf.Min(bestScad, bestSclas);
                int gap = Mathf.Abs(bestScad - bestSclas);
                if (minDist <= 20 && gap >= 6)
                {
                    string match = bestScad < bestSclas ? "start_scad_entrance" : "start_sclas_entrance";
                    if (_lastVoteEntrance == match) _entranceVotes++;
                    else { _lastVoteEntrance = match; _entranceVotes = 1; }

                    if (_entranceVotes >= 2)
                    {
                        SelectEntrance(match, false);
                        if (_entranceDetectStatus != null)
                        {
                            _entranceDetectStatus.text = "Recognised: " + (match == "start_sclas_entrance" ? "SCLAS Entrance" : "SCAD Entrance") + " (camera match)";
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] Entrance check-in sampling failed: " + e.Message);
            }
        }

        public override void OnHide()
        {
            GuideSpeech.Stop();
            AppManager.Camera.StopPreview();
            if (_arWorld != null)
            {
                _arWorld.RouteDeviationDetected -= OnArRouteDeviation;
                _arWorld.RouteRecovered -= OnRouteRecovered;
                _arWorld.AutoStepIndexChanged -= OnAutoStepIndex;
                _arWorld.Stop();
            }
            SetUpsideDownActive(false, false);
            if (_sampleRt != null) { _sampleRt.Release(); Destroy(_sampleRt); _sampleRt = null; }
            if (_sampleReadback != null) { Destroy(_sampleReadback); _sampleReadback = null; }
            _entrancePromptActive = false;
            _usingFallbackCamera = false;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            if (_cameraBackdrop != null) _cameraBackdrop.color = Color.black;
            if (_previewHolder != null) _previewHolder.gameObject.SetActive(true);
            if (_arOverlay != null) { _arOverlay.texture = null; _arOverlay.gameObject.SetActive(false); }
            _preview.texture = null;
            _preview.material = null;
        }

        public override void OnFocusRegained()
        {
            if (AppManager.Permissions.HasCamera && !_entrancePromptActive &&
                ((_arWorld == null && !_usingFallbackCamera) || (_arWorld != null && _arWorld.HasError)))
            {
                if (ShouldAskEntranceSlideOrSteps()) OpenEntranceCheckIn();
                else StartAR();
            }
        }

        void Update()
        {
            AnimateUpsideDownScreen();
            if (_entrancePromptActive)
            {
                if (AppManager.Camera.IsActive)
                {
                    RefreshStatus(false);
                    if (AppManager.Camera.Status == CameraStatus.Running)
                    {
                        FitPreview();
                        TrySampleEntranceFrame();
                    }
                }
                _loading.gameObject.SetActive(false);
                _error.gameObject.SetActive(false);
                if (_pathCue != null) _pathCue.gameObject.SetActive(false);
                if (_guideRoot != null) _guideRoot.gameObject.SetActive(false);
                return;
            }

            if (!_usingFallbackCamera && _arWorld != null)
            {
                if (_arWorld.HasError)
                {
                    Debug.LogWarning("[SCAD NAV] ARCore unavailable (" + _arWorld.Status + "), switching to Camera2 + 3D overlay fallback.");
                    StartFallbackCameraWith3D();
                    return;
                }
                _statusText.text = _upsideDownActive
                    ? CampusLocalization.T("UPSIDE DOWN · Wrong route")
                    : CampusLocalization.T(_arWorld.Status);
                _statusDot.color = _upsideDownActive ? Red : (_arWorld.IsTracking ? new Color(0.24f, 0.86f, 0.59f) : Cyan);
                _loading.gameObject.SetActive(!_arWorld.IsTracking);
                if (_loadingText != null)
                    _loadingText.text = CampusLocalization.T(_arWorld.Status);
                _error.gameObject.SetActive(false);
                if (_pathCue != null) _pathCue.gameObject.SetActive(false);
                if (_guideRoot != null) _guideRoot.gameObject.SetActive(false);
                return;
            }

            if (_usingFallbackCamera)
            {
                if (!AppManager.Camera.IsActive) return;
                RefreshStatus(false);
                if (AppManager.Camera.Status == CameraStatus.Running)
                {
                    FitPreview();
                    if (_arWorld != null && _arWorld.FallbackOverlayTexture != null)
                    {
                        _arOverlay.texture = _arWorld.FallbackOverlayTexture;
                        if (!_arOverlay.gameObject.activeSelf) _arOverlay.gameObject.SetActive(true);
                    }
                    else
                    {
                        AnimateGuide();
                    }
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
            _entrancePromptActive = false;
            if (_entranceCard != null) _entranceCard.gameObject.SetActive(false);
            if (_quickRow != null) _quickRow.gameObject.SetActive(true);
            _usingFallbackCamera = false;
            AppManager.Camera.StopPreview();
            _cameraBackdrop.color = new Color(0f, 0f, 0f, 0f);
            _previewHolder.gameObject.SetActive(false);
            _arOverlay.texture = null;
            _arOverlay.gameObject.SetActive(false);
            _pathCue.gameObject.SetActive(false);
            if (_guideRoot != null) _guideRoot.gameObject.SetActive(false);
            _torch.gameObject.SetActive(false);
            _error.gameObject.SetActive(false);
            _loading.gameObject.SetActive(true);
            _statusText.text = CampusLocalization.T("Starting ARCore…");
            if (_arWorld == null) _arWorld = GetComponent<ARWorldGuide>() ?? gameObject.AddComponent<ARWorldGuide>();
            _arWorld.RouteDeviationDetected -= OnArRouteDeviation;
            _arWorld.RouteDeviationDetected += OnArRouteDeviation;
            _arWorld.RouteRecovered -= OnRouteRecovered;
            _arWorld.RouteRecovered += OnRouteRecovered;
            _arWorld.AutoStepIndexChanged -= OnAutoStepIndex;
            _arWorld.AutoStepIndexChanged += OnAutoStepIndex;
            SetUpsideDownActive(false, false);
            _arWorld.Begin(AppManager.Settings.GuideCharacter);
        }

        void StartFallbackCameraWith3D()
        {
            _usingFallbackCamera = true;
            _shownStatus = (CameraStatus)(-1);
            if (_arWorld != null)
            {
                _arWorld.Stop();
                _arWorld.BeginFallback3DOverlay(AppManager.Settings.GuideCharacter);
            }
            _cameraBackdrop.color = Color.black;
            _previewHolder.gameObject.SetActive(true);
            _error.gameObject.SetActive(false);
            AppManager.Camera.StartRear();
            RefreshStatus(true);
        }

        void OnAutoStepIndex(int stepIndex)
        {
            var s = AppManager.Navigation != null ? AppManager.Navigation.Current : null;
            if (s == null || !s.HasRoute || stepIndex <= s.currentStep) return;
            s.currentStep = Mathf.Clamp(stepIndex, 0, s.route.steps.Count - 1);
            RenderStep();
            AppManager.Haptics.Tap();
        }

        void SyncGuideToCurrentStep()
        {
            var s = AppManager.Navigation != null ? AppManager.Navigation.Current : null;
            var step = s != null ? s.CurrentStep : null;
            if (step != null && _arWorld != null)
                _arWorld.SyncToStep(step.pathIndex);
        }

        void ToggleGuide()
        {
            string next = AppManager.Settings.GuideCharacter == "Hopper" ? "Eleven" : "Hopper";
            AppManager.Settings.GuideCharacter = next;
            BuildGuideCompanion(next);
            UpdateGuidePill();
            if (_arWorld != null) _arWorld.SetGuide(next);
            RenderStep();
            Overlays.Toast(next + " is now walking with you", "person");
        }

        void UpdateGuidePill()
        {
            if (_guidePillLabel != null)
                _guidePillLabel.text = "Guide: " + (AppManager.Settings.GuideCharacter == "Hopper" ? "Hopper" : "Eleven");
        }

        void RealignRoute()
        {
            if (_arWorld != null)
            {
                _arWorld.RealignRoute();
                Overlays.Toast("3D route re-aligned ahead", "refresh");
            }
        }

        void RefreshStatus(bool force)
        {
            var s = AppManager.Camera.Status;
            if (!force && s == _shownStatus) return;
            _shownStatus = s;
            _loading.gameObject.SetActive(!_entrancePromptActive && (s == CameraStatus.Starting || s == CameraStatus.Idle));
            _error.gameObject.SetActive(!_entrancePromptActive && s == CameraStatus.Error);
            bool has3DOverlay = !_entrancePromptActive && _usingFallbackCamera && _arWorld != null && _arWorld.FallbackOverlayTexture != null;
            if (_arOverlay != null)
                _arOverlay.gameObject.SetActive(s == CameraStatus.Running && has3DOverlay);
            if (_pathCue != null)
                _pathCue.gameObject.SetActive(!_entrancePromptActive && !has3DOverlay && s == CameraStatus.Running
                    && AppManager.Navigation.Current != null && AppManager.Navigation.Current.HasRoute);
            if (_guideRoot != null)
                _guideRoot.gameObject.SetActive(!_entrancePromptActive && !has3DOverlay && s == CameraStatus.Running
                    && AppManager.Navigation.Current != null && AppManager.Navigation.Current.HasRoute);
            switch (s)
            {
                case CameraStatus.Running:
                    _statusText.text = _entrancePromptActive
                        ? "Recognising entrance…"
                        : (has3DOverlay ? (AppManager.Settings.GuideCharacter + " guiding · Live Camera") : "Camera Active");
                    _statusDot.color = _entrancePromptActive ? Teal : new Color(0.24f, 0.86f, 0.59f);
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
                    _errorAction = StartAR;
                    break;
                default:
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
            if (!_entrancePromptActive) GuideSpeech.Speak(step.text);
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

        void OnArRouteDeviation()
        {
            SetUpsideDownActive(true, true);
        }

        void OnRouteRecovered()
        {
            if (!_upsideDownActive) return;
            SetUpsideDownActive(false, false);
            AppManager.Haptics.Success();
            Overlays.Toast("Back on route! Exited the Upside Down.", "check_circle");
        }

        void SetUpsideDownActive(bool active, bool autoDetected)
        {
            bool spooky = AppManager.Settings.SpookyEffects;
            _upsideDownActive = active;
            if (_arWorld != null) _arWorld.SetUpsideDownMode(active);

            if (_upsideDownLayer != null) _upsideDownLayer.gameObject.SetActive(active);
            if (_upsideDownBanner != null)
            {
                _upsideDownBanner.gameObject.SetActive(active);
                if (active) _upsideDownBanner.SetAsLastSibling();
            }

            if (active && _upsideDownBannerTitle != null && _upsideDownBannerSubtitle != null)
            {
                _upsideDownBannerTitle.text = CampusLocalization.T(spooky
                    ? "WRONG ROUTE · ENTERED THE UPSIDE DOWN"
                    : "WRONG ROUTE DETECTED");
                _upsideDownBannerSubtitle.text = CampusLocalization.T(spooky
                    ? (autoDetected
                        ? "You walked off the path into Vecna's Upside Down. Turn back toward the glowing route or tap Floor Map."
                        : "Upside Down World active. Follow the inverted red chevrons back or tap Floor Map.")
                    : "Movement suggests you are off route. Follow the corridor back or open the floor map.");
            }

            if (active)
            {
                _nextLightningAt = Time.unscaledTime + 0.1f;
                AppManager.Haptics.Tap();
                if (spooky)
                    GuideSpeech.Speak(CampusLocalization.Speech("Warning. You took a wrong turn and entered the Upside Down. Turn back toward the corridor route or check the floor map."));
            }
        }

        void AnimateUpsideDownScreen()
        {
            if (!_upsideDownActive || _upsideDownLayer == null || !_upsideDownLayer.gameObject.activeSelf) return;
            float t = Time.unscaledTime;
            bool spooky = AppManager.Settings.SpookyEffects;

            if (_upsideDownWash != null)
            {
                float baseAlpha = spooky ? 0.42f : 0.24f;
                float pulse = Mathf.Sin(t * 2.2f) * 0.06f;
                _upsideDownWash.color = new Color(0.24f, 0.01f, 0.04f, baseAlpha + pulse);
            }

            if (_upsideDownLightning != null)
            {
                if (spooky && t >= _nextLightningAt)
                    _nextLightningAt = t + 2.6f + (Mathf.Abs(Mathf.Sin(t * 7.1f)) * 2.0f);
                float sinceFlash = _nextLightningAt - t;
                float flashAlpha = (spooky && sinceFlash > 2.35f) ? Mathf.PingPong((t * 18f), 0.26f) : 0f;
                _upsideDownLightning.color = new Color(1f, 0.14f, 0.24f, flashAlpha);
            }

            for (int i = 0; i < _upsideDownMotes.Count; i++)
            {
                var rt = _upsideDownMotes[i];
                if (rt == null) continue;
                Vector2 seed = _upsideDownMoteSeeds[i];
                float y = (seed.y + t * (0.045f + (i % 4) * 0.015f)) % 1.0f;
                float x = Mathf.Clamp01(seed.x + Mathf.Sin(t * 1.1f + i * 0.8f) * 0.03f);
                rt.anchorMin = rt.anchorMax = new Vector2(x, y);
            }
        }

        void ReportWrongTurn()
        {
            SetUpsideDownActive(!_upsideDownActive, false);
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
