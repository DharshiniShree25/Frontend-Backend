using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Managers;

namespace SCADNav.UI.Screens
{
    /// <summary>SCREEN 02 — Onboarding: three swipeable pages with Skip / Previous / Next / Get Started.</summary>
    public class OnboardingScreen : ScreenBase, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        public override ScreenId Id { get { return ScreenId.Onboarding; } }

        struct Page
        {
            public string art;
            public string title;
            public string body;
        }

        readonly List<Page> _pages = new List<Page>
        {
            new Page { art = "building", title = "Welcome to SCAD NAV",
                body = "Find classrooms, laboratories, faculty rooms and facilities inside the SCAD Building at SIMATS University." },
            new Page { art = "Art/Illustrations/onboarding_route", title = "Indoor routes, step by step",
                body = "Search any room, then preview the route on the indoor floor map with distance, walking time and turn-by-turn directions." },
            new Page { art = "Art/Illustrations/onboarding_camera", title = "Follow the AR route",
                body = "Start AR Navigation, then slowly scan the floor to place 3D arrows and Eleven or Hopper. Check your start point and direction; confirm them again after changing floors." },
        };

        int _index;
        Image _art;
        TextMeshProUGUI _title, _body;
        CanvasGroup _pageGroup;
        RectTransform _pageRt;
        readonly List<Image> _dots = new List<Image>();
        Button _prev;
        TextMeshProUGUI _nextLabel;
        Button _skip;
        float _dragStartX;

        protected override void Build()
        {
            // Top bar: Skip
            var top = UIFactory.Rect(Content, "Top").TopBar(150f, 0, Metrics.Margin, Metrics.Margin);
            top.HStack(0, null, TextAnchor.MiddleRight);
            var skipText = UIFactory.Text(top, "Skip", TextSize.Body, FontWeight.SemiBold, ColorRole.TextSecondary, TextAlignmentOptions.Right);
            skipText.Layout(110f, 200f, 0);
            _skip = UIFactory.MakeClickable(skipText, Finish, 0.94f);

            // Page content
            _pageRt = UIFactory.Rect(Content, "Page").Fill(Metrics.Margin, 150f, Metrics.Margin, 420f);
            _pageGroup = _pageRt.gameObject.AddComponent<CanvasGroup>();
            _pageRt.VStack(36f, null, TextAnchor.MiddleCenter);
            var artHolder = UIFactory.Rect(_pageRt, "ArtHolder");
            artHolder.Layout(860f);
            _art = UIFactory.Picture(artHolder, "Art/Illustrations/onboarding_route", "Art");
            _art.rectTransform.Fill();
            _title = UIFactory.Text(_pageRt, "", TextSize.H1, FontWeight.Bold, ColorRole.TextPrimary, TextAlignmentOptions.Center);
            _body = UIFactory.Text(_pageRt, "", TextSize.Body, FontWeight.Regular, ColorRole.TextSecondary, TextAlignmentOptions.Center);

            // Dots
            var dotsRow = UIFactory.Rect(Content, "Dots").BottomBar(40f, 300f, 0, 0);
            var dh = dotsRow.HStack(18f, null, TextAnchor.MiddleCenter);
            dh.childControlWidth = false;
            dh.childControlHeight = false;
            for (int i = 0; i < _pages.Count; i++)
            {
                var dot = UIFactory.RoundRect(dotsRow, "Dot" + i, ColorRole.TextMuted, 12f);
                dot.rectTransform.sizeDelta = new Vector2(24f, 24f);
                _dots.Add(dot);
            }

            // Bottom controls: Previous + Next/Get Started
            var controls = UIFactory.Rect(Content, "Controls").BottomBar(Metrics.ButtonHeight, 90f, Metrics.Margin, Metrics.Margin);
            controls.HStack(28f, null, TextAnchor.MiddleCenter);
            _prev = UIFactory.IconButton(controls, "arrow_back", Previous, ColorRole.Elevated, ColorRole.TextPrimary, Metrics.ButtonHeight);
            var next = UIFactory.Button(controls, "Next", ButtonStyle.Primary, Next, null);
            _nextLabel = next.transform.Find("Row/Label").GetComponent<TextMeshProUGUI>();
        }

        public override void OnShow(object args)
        {
            _index = 0;
            Render(false, 0);
        }

        void Render(bool animate, int direction)
        {
            var p = _pages[_index];
            if (animate)
            {
                Tween.Run(0.26f, t =>
                {
                    _pageGroup.alpha = Mathf.Clamp01(t * 1.4f);
                    _pageRt.anchoredPosition = new Vector2(Mathf.Lerp(80f * direction, 0f, Ease.OutCubic(t)), _pageRt.anchoredPosition.y);
                });
            }
            string art = p.art == "building"
                ? (ThemeManager.IsDark ? "Art/Illustrations/building_iso_dark" : "Art/Illustrations/building_iso_light")
                : p.art;
            _art.sprite = SpriteFactory.Load(art);
            _title.text = p.title;
            _body.text = p.body;
            for (int i = 0; i < _dots.Count; i++)
            {
                bool on = i == _index;
                _dots[i].rectTransform.sizeDelta = new Vector2(on ? 64f : 24f, 24f);
                _dots[i].GetComponent<ThemedGraphic>().Set(on ? ColorRole.Primary : ColorRole.TextMuted);
            }
            bool last = _index == _pages.Count - 1;
            _nextLabel.text = last ? "Get Started" : "Next";
            _prev.gameObject.SetActive(_index > 0);
            _skip.gameObject.SetActive(!last);
        }

        void Next()
        {
            if (_index >= _pages.Count - 1) { Finish(); return; }
            _index++;
            Render(true, 1);
        }

        void Previous()
        {
            if (_index == 0) return;
            _index--;
            Render(true, -1);
        }

        void Finish()
        {
            AppManager.Settings.OnboardingComplete = true;
            AppManager.Screens.SetRoot(ScreenId.Account, true);
        }

        public override bool OnBack()
        {
            if (_index > 0) { Previous(); return true; }
            return false;
        }

        // Swipe between pages
        public void OnBeginDrag(PointerEventData e) { _dragStartX = e.position.x; }
        public void OnDrag(PointerEventData e) { }
        public void OnEndDrag(PointerEventData e)
        {
            float dx = e.position.x - _dragStartX;
            if (Mathf.Abs(dx) < Screen.width * 0.12f) return;
            if (dx < 0) Next(); else Previous();
        }
    }
}
