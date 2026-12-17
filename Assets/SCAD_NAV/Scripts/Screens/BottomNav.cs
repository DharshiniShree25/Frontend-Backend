using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;

namespace SCADNav.UI.Screens
{
    /// <summary>Persistent bottom navigation: Home / Favorites / History / Settings.</summary>
    public class BottomNav : MonoBehaviour
    {
        class Tab
        {
            public ScreenId id;
            public Image icon;
            public TextMeshProUGUI label;
            public Image indicator;
            public string iconOn, iconOff;
        }

        readonly List<Tab> _tabs = new List<Tab>();
        CanvasGroup _group;
        RectTransform _rt;
        Coroutine _anim;
        bool _visible = true;

        public static BottomNav Create(RectTransform layer, ScreenManager screens)
        {
            // Full-width container that extends below the safe area so the bar colour reaches the screen edge.
            var outer = UIFactory.Rect(layer, "BottomNav");
            outer.Fill();
            var nav = outer.gameObject.AddComponent<BottomNav>();
            nav._group = outer.gameObject.AddComponent<CanvasGroup>();
            nav._rt = outer;

            var safe = UIFactory.Rect(outer, "Safe");
            safe.gameObject.AddComponent<SafeArea>();

            var bar = UIFactory.Image(safe, "Bar", ColorRole.NavBar);
            bar.raycastTarget = true;
            bar.rectTransform.BottomBar(Metrics.BottomNavHeight);
            // extend the bar colour under the system navigation area
            var under = UIFactory.Image(bar.transform, "Underlay", ColorRole.NavBar);
            under.rectTransform.anchorMin = new Vector2(0, 0);
            under.rectTransform.anchorMax = new Vector2(1, 0);
            under.rectTransform.pivot = new Vector2(0.5f, 1);
            under.rectTransform.offsetMin = new Vector2(0, -400f);
            under.rectTransform.offsetMax = new Vector2(0, 0);
            var top = UIFactory.Image(bar.transform, "TopBorder", ColorRole.Divider);
            top.rectTransform.TopBar(2f);

            var row = UIFactory.Rect(bar.transform, "Tabs").Fill(24f, 8f, 24f, 8f);
            var h = row.HStack(0f, null, TextAnchor.MiddleCenter);
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;

            nav.AddTab(row, ScreenId.Home, "Home", "home", "home", screens);
            nav.AddTab(row, ScreenId.Favorites, "Favorites", "favorite", "favorite_border", screens);
            nav.AddTab(row, ScreenId.History, "History", "history", "history", screens);
            nav.AddTab(row, ScreenId.Settings, "Settings", "settings", "settings", screens);
            return nav;
        }

        void AddTab(RectTransform row, ScreenId id, string label, string iconOn, string iconOff, ScreenManager screens)
        {
            var cell = UIFactory.Image(row, "Tab_" + label, ColorRole.Transparent);
            cell.raycastTarget = true;
            cell.Layout(-1, -1, 1, 1);
            var stack = UIFactory.Rect(cell.transform, "Stack").Fill();
            stack.VStack(6f, UIFactory.Pad(0, 0, 18f, 10f), TextAnchor.MiddleCenter);
            var v = stack.GetComponent<VerticalLayoutGroup>();
            v.childControlWidth = false;
            v.childForceExpandWidth = false;

            var indicator = UIFactory.RoundRect(stack, "Indicator", ColorRole.Primary, 32f, 0.16f);
            indicator.rectTransform.sizeDelta = new Vector2(150f, 76f);
            indicator.Layout(76f, 150f, 0);
            var icon = UIFactory.Icon(indicator.transform, iconOff, 58f, ColorRole.TextSecondary);
            icon.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(58f, 58f));
            var text = UIFactory.Text(stack, label, TextSize.Micro, FontWeight.Medium, ColorRole.TextSecondary, TextAlignmentOptions.Center);
            text.SingleLine();
            text.rectTransform.sizeDelta = new Vector2(240f, 40f);
            text.Layout(40f, 240f, 0);

            var tab = new Tab { id = id, icon = icon, label = text, indicator = indicator, iconOn = iconOn, iconOff = iconOff };
            _tabs.Add(tab);
            UIFactory.MakeClickable(cell, () => screens.SwitchTab(id), 0.94f);
        }

        public void Select(ScreenId tab)
        {
            foreach (var t in _tabs)
            {
                bool on = t.id == tab;
                t.icon.sprite = SpriteFactory.Icon(on ? t.iconOn : t.iconOff);
                t.icon.GetComponent<ThemedGraphic>().Set(on ? ColorRole.Primary : ColorRole.TextSecondary);
                t.label.GetComponent<ThemedGraphic>().Set(on ? ColorRole.Primary : ColorRole.TextSecondary);
                t.label.font = Fonts.Get(on ? FontWeight.SemiBold : FontWeight.Medium);
                t.indicator.GetComponent<ThemedGraphic>().Set(on ? ColorRole.Primary : ColorRole.Transparent, on ? 0.16f : 0f);
            }
        }

        public void SetVisible(bool visible, bool animate)
        {
            if (_visible == visible && _rt.gameObject.activeSelf == visible) return;
            _visible = visible;
            if (_anim != null) { Tween.Stop(_anim); _anim = null; }
            _rt.SetAsLastSibling();
            if (!animate)
            {
                _group.alpha = visible ? 1f : 0f;
                _group.blocksRaycasts = visible;
                _rt.gameObject.SetActive(visible);
                return;
            }
            _rt.gameObject.SetActive(true);
            _group.blocksRaycasts = visible;
            float start = _group.alpha;
            _anim = Tween.Run(0.18f, t => _group.alpha = Mathf.Lerp(start, visible ? 1f : 0f, t), () =>
            {
                _anim = null;
                if (!_visible) _rt.gameObject.SetActive(false);
            });
        }
    }
}
