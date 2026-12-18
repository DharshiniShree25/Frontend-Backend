using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;

namespace SCADNav.UI.Screens
{
    /// <summary>SCREEN 01 — Splash: branding, loading indicator, data validation, then onboarding or home.</summary>
    public class SplashScreen : ScreenBase
    {
        public override ScreenId Id { get { return ScreenId.Splash; } }
        protected override bool PaintBackground { get { return false; } }

        // The splash is always dark (it sits on a dark illustration), independent of the app theme.
        static readonly Color Light = new Color(0.957f, 0.973f, 0.988f);
        static readonly Color Muted = new Color(0.608f, 0.686f, 0.741f);
        static readonly Color Cyan = new Color(0.141f, 0.839f, 0.910f);
        static readonly Color Danger = new Color(1f, 0.42f, 0.42f);

        TextMeshProUGUI _status;
        RectTransform _retryRow;
        Image _spinner;
        Coroutine _timer;

        protected override void Build()
        {
            // Full-bleed stylised background (illustration, not a photograph of the building).
            var bgImg = UIFactory.Picture(Root, "Art/Backgrounds/splash_bg", "SplashBackground");
            bgImg.preserveAspect = false;
            bgImg.rectTransform.Fill();
            bgImg.transform.SetAsFirstSibling();
            var fitter = bgImg.gameObject.AddComponent<AspectRatioFitter>();
            fitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fitter.aspectRatio = 1080f / 2400f;
            var shade = UIFactory.Image(Root, "Shade", ColorRole.Background, 0.25f).Fixed(new Color(0.03f, 0.08f, 0.13f, 0.25f));
            shade.rectTransform.Fill();
            shade.transform.SetSiblingIndex(1);
            shade.raycastTarget = true;

            var col = UIFactory.Rect(Content, "Column").Fill(Metrics.Margin, 120f, Metrics.Margin, 80f);
            col.VStack(20f, null, TextAnchor.UpperCenter);

            // Institution wordmark (text only — the official SIMATS logo file should be supplied separately).
            var inst = UIFactory.Text(col, "<cspace=0.35em>SIMATS UNIVERSITY</cspace>", TextSize.Caption, FontWeight.SemiBold,
                ColorRole.TextPrimary, TextAlignmentOptions.Center).Fixed(Light);
            inst.Layout(60f);
            UIFactory.Text(col, AppManager.Destinations.Building, TextSize.Micro, FontWeight.Regular, ColorRole.TextSecondary,
                TextAlignmentOptions.Center).Fixed(Muted).Layout(40f);

            UIFactory.Spacer(col, 200f);
            var logoRow = UIFactory.Rect(col, "LogoRow");
            logoRow.HStack(0, null, TextAnchor.MiddleCenter);
            logoRow.Layout(360f);
            var logo = UIFactory.Picture(logoRow, "Art/Logos/scadnav_mark", "Logo");
            logo.Layout(360f, 360f, 0);

            var title = UIFactory.Text(col, "SCAD <color=#24D6E8>NAV</color>", TextSize.Display * 1.35f, FontWeight.Bold,
                ColorRole.TextPrimary, TextAlignmentOptions.Center, "Title").Fixed(Light);
            title.Layout(150f);
            UIFactory.Text(col, "Find your way. Experience your campus.", TextSize.Body, FontWeight.Regular,
                ColorRole.TextSecondary, TextAlignmentOptions.Center).Fixed(Muted).Layout(60f);

            // Bottom: loader + status + version
            var bottom = UIFactory.Rect(Content, "Bottom").BottomBar(360f, 40f, Metrics.Margin, Metrics.Margin);
            bottom.VStack(24f, null, TextAnchor.LowerCenter);
            var spinRow = UIFactory.Rect(bottom, "SpinnerRow");
            spinRow.HStack(0, null, TextAnchor.MiddleCenter);
            spinRow.Layout(96f);
            _spinner = UIFactory.SpinnerGraphic(spinRow, 88f).Fixed(Cyan);
            _status = UIFactory.Text(bottom, "Loading campus map…", TextSize.Caption, FontWeight.Regular,
                ColorRole.TextSecondary, TextAlignmentOptions.Center).Fixed(Muted);

            _retryRow = UIFactory.Rect(bottom, "Retry");
            _retryRow.HStack(0, null, TextAnchor.MiddleCenter);
            _retryRow.Layout(128f);
            var retry = UIFactory.Button(_retryRow, "Retry", ButtonStyle.Secondary, Retry, "refresh", 128f);
            retry.GetComponent<LayoutElement>().preferredWidth = 420f;
            retry.GetComponent<LayoutElement>().flexibleWidth = 0f;
            _retryRow.gameObject.SetActive(false);

            UIFactory.Text(bottom, "Version " + AppManager.Version + "  ·  Powered by SCAD", TextSize.Micro, FontWeight.Regular,
                ColorRole.TextMuted, TextAlignmentOptions.Center).Fixed(Muted);
        }

        public override void OnShow(object args)
        {
            Begin();
        }

        public override void OnHide()
        {
            if (_timer != null) { Tween.Stop(_timer); _timer = null; }
        }

        void Begin()
        {
            _retryRow.gameObject.SetActive(false);
            _spinner.gameObject.SetActive(true);
            _status.text = "Loading campus map…";
            _timer = Tween.Delay(1.6f, Continue);
        }

        void Continue()
        {
            _timer = null;
            string error = AppManager.Destinations.LoadError ?? AppManager.Map.LoadError;
            if (error != null)
            {
                _spinner.gameObject.SetActive(false);
                _status.text = "Couldn't load campus data.\n" + error;
                _status.color = Danger;
                _retryRow.gameObject.SetActive(true);
                return;
            }
            if (!AppManager.Settings.OnboardingComplete) AppManager.Screens.SetRoot(ScreenId.Onboarding);
            else if (!AppManager.Settings.FirstRunLoginComplete) AppManager.Screens.SetRoot(ScreenId.Account, true);
            else AppManager.Screens.SetRoot(ScreenId.Home);
        }

        void Retry()
        {
            AppManager.Destinations.Load();
            AppManager.Map.Load();
            AppManager.Map.ApplyCustomClassrooms(AppManager.Destinations.CustomClassrooms);
            AppManager.Schedule.Load();
            _status.color = Muted;
            Begin();
        }

        public override bool OnBack() { return false; }
    }
}
