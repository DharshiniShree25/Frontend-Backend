using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Managers;

namespace SCADNav.UI.Screens
{
    /// <summary>Modal dialogs, bottom sheets and toasts.</summary>
    public static class Overlays
    {
        public class SheetItem
        {
            public string icon;
            public string title;
            public string subtitle;
            public bool selected;
            public bool destructive;
            public Action onPick;
        }

        static readonly List<GameObject> Open = new List<GameObject>();
        static GameObject _toast;
        static Coroutine _toastTimer;

        public static bool IsOpen { get { return Open.Count > 0; } }

        public static bool CloseTop()
        {
            if (Open.Count == 0) return false;
            var top = Open[Open.Count - 1];
            Close(top);
            return true;
        }

        public static void CloseAll()
        {
            for (int i = Open.Count - 1; i >= 0; i--) Close(Open[i]);
        }

        static void Close(GameObject go)
        {
            if (go == null) { Open.Remove(go); return; }
            Open.Remove(go);
            var group = go.GetComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var panel = go.transform.Find("Panel") as RectTransform;
            Vector2 start = panel != null ? panel.anchoredPosition : Vector2.zero;
            Tween.Run(0.16f, t =>
            {
                if (go == null) return;
                group.alpha = 1f - t;
                if (panel != null && panel.pivot.y == 0f) panel.anchoredPosition = start + new Vector2(0, -160f * t);
            }, () => { if (go != null) UnityEngine.Object.Destroy(go); });
        }

        static RectTransform Scrim(string name)
        {
            var layer = UIRoot.Instance.ModalLayer;
            var rt = UIFactory.Rect(layer, name).Fill();
            var group = rt.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            var dim = UIFactory.Image(rt, "Scrim", ColorRole.Overlay);
            dim.rectTransform.Fill();
            UIFactory.MakeClickable(dim, () => CloseTop(), 1f);
            Open.Add(rt.gameObject);
            Tween.Run(0.18f, t => { if (group != null) group.alpha = t; });
            return rt;
        }

        /// <summary>Centered confirmation dialog.</summary>
        public static void Confirm(string title, string message, string confirmLabel, Action onConfirm,
                                   string cancelLabel = "Cancel", bool destructive = false)
        {
            var root = Scrim("Dialog");
            var panel = UIFactory.RoundRect(root, "Panel", ColorRole.Surface, Metrics.CardRadius);
            panel.raycastTarget = true;
            var prt = panel.rectTransform;
            prt.anchorMin = new Vector2(0, 0.5f);
            prt.anchorMax = new Vector2(1, 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.offsetMin = new Vector2(Metrics.Margin, 0);
            prt.offsetMax = new Vector2(-Metrics.Margin, 0);
            prt.VStack(28f, UIFactory.Pad(56f, 56f), TextAnchor.UpperLeft);
            var fit = panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            UIFactory.Text(prt, title, TextSize.Title, FontWeight.Bold);
            UIFactory.Text(prt, message, TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary);
            UIFactory.Spacer(prt, 8f);
            var row = UIFactory.Rect(prt, "Buttons");
            row.HStack(24f);
            row.Layout(132f);
            UIFactory.Button(row, cancelLabel, ButtonStyle.Secondary, () => CloseTop(), null, 132f);
            UIFactory.Button(row, confirmLabel, destructive ? ButtonStyle.Danger : ButtonStyle.Primary, () =>
            {
                CloseTop();
                if (onConfirm != null) onConfirm();
            }, null, 132f);
        }

        /// <summary>Bottom sheet with a list of choices.</summary>
        public static void Sheet(string title, IList<SheetItem> items, string footnote = null)
        {
            var root = Scrim("Sheet");
            var panel = UIFactory.RoundRect(root, "Panel", ColorRole.Surface, 56f);
            panel.raycastTarget = true;
            var prt = panel.rectTransform;
            prt.anchorMin = new Vector2(0, 0);
            prt.anchorMax = new Vector2(1, 0);
            prt.pivot = new Vector2(0.5f, 0f);
            prt.offsetMin = new Vector2(0, -56f);
            prt.offsetMax = new Vector2(0, 0);
            float bottomInset = SafeArea.BottomInsetCanvasUnits(UIRoot.Instance.ScaleFactor);
            prt.VStack(8f, UIFactory.Pad(Metrics.Margin, Metrics.Margin, 28f, 56f + 40f + bottomInset), TextAnchor.UpperLeft);
            var fit = panel.gameObject.AddComponent<ContentSizeFitter>();
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var handleRow = UIFactory.Rect(prt, "HandleRow");
            handleRow.HStack(0, null, TextAnchor.MiddleCenter);
            handleRow.Layout(24f);
            var handle = UIFactory.RoundRect(handleRow, "Handle", ColorRole.TextSecondary, 6f, 0.4f);
            handle.Layout(12f, 120f, 0);

            UIFactory.Text(prt, title, TextSize.Title, FontWeight.Bold).Layout(96f);
            foreach (var item in items)
            {
                var it = item;
                var rowImg = UIFactory.RoundRect(prt, "Item", it.selected ? ColorRole.Primary : ColorRole.Transparent, 32f, it.selected ? 0.14f : 0f);
                var row = rowImg.rectTransform;
                row.HStack(32f, UIFactory.Pad(28f, 20f));
                rowImg.Layout(string.IsNullOrEmpty(it.subtitle) ? 132f : 160f);
                var fg = it.destructive ? ColorRole.Danger : (it.selected ? ColorRole.Primary : ColorRole.TextPrimary);
                if (!string.IsNullOrEmpty(it.icon)) UIFactory.Icon(row, it.icon, 60f, fg);
                var texts = UIFactory.Rect(row, "Texts");
                texts.VStack(4f, null, TextAnchor.MiddleLeft);
                texts.Layout(-1, -1, 1);
                UIFactory.Text(texts, it.title, TextSize.Body, FontWeight.Medium, fg).SingleLine();
                if (!string.IsNullOrEmpty(it.subtitle))
                    UIFactory.Text(texts, it.subtitle, TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary).SingleLine();
                if (it.selected) UIFactory.Icon(row, "check_circle", 56f, ColorRole.Primary);
                UIFactory.MakeClickable(rowImg, () =>
                {
                    CloseTop();
                    if (it.onPick != null) it.onPick();
                });
            }
            if (!string.IsNullOrEmpty(footnote))
            {
                UIFactory.Spacer(prt, 8f);
                UIFactory.Text(prt, footnote, TextSize.Micro, FontWeight.Regular, ColorRole.TextSecondary);
            }

            Vector2 target = Vector2.zero;
            prt.anchoredPosition = new Vector2(0, -200f);
            Tween.Run(0.24f, t => { if (prt != null) prt.anchoredPosition = Vector2.Lerp(new Vector2(0, -200f), target, Ease.OutCubic(t)); });
        }

        /// <summary>Scrollable centered modal form/list card with a close button.</summary>
        public static RectTransform ScrollModal(string title, out RectTransform content, float maxHeightRatio = 0.80f)
        {
            var root = Scrim("ScrollModal");
            var panel = UIFactory.RoundRect(root, "Panel", ColorRole.Surface, Metrics.CardRadius);
            panel.raycastTarget = true;
            var prt = panel.rectTransform;
            prt.anchorMin = new Vector2(0.05f, 0.5f - maxHeightRatio * 0.5f);
            prt.anchorMax = new Vector2(0.95f, 0.5f + maxHeightRatio * 0.5f);
            prt.pivot = new Vector2(0.5f, 0.5f);
            prt.offsetMin = Vector2.zero;
            prt.offsetMax = Vector2.zero;
            prt.VStack(18f, UIFactory.Pad(40f, 40f, 34f, 34f));

            var header = UIFactory.Rect(prt, "Header");
            header.HStack(16f, null, TextAnchor.MiddleCenter);
            header.Layout(96f);
            var titleTmp = UIFactory.Text(header, title, TextSize.Title, FontWeight.Bold);
            titleTmp.Layout(-1, -1, 1);
            titleTmp.SingleLine();
            UIFactory.IconButton(header, "close", () => CloseTop(), ColorRole.Elevated, ColorRole.TextPrimary, 88f);
            UIFactory.Divider(prt);

            var scroll = UIFactory.ScrollList(prt, out content, 20f, UIFactory.Pad(0f, 0f, 6f, 16f));
            scroll.Layout(-1, -1, 1);
            return prt;
        }

        /// <summary>Styled single-line TMP_InputField for modals (inactive during setup so TMP initializes text & keyboard cleanly on Android).</summary>
        public static TMP_InputField ModalInput(Transform parent, string hint, string initialValue = "", float height = 108f)
        {
            var field = UIFactory.RoundRect(parent, "InputField", ColorRole.InputField, 28f);
            field.raycastTarget = true;
            field.Layout(height);
            field.gameObject.SetActive(false);

            var area = UIFactory.Rect(field.transform, "TextArea").Fill(26f, 10f, 26f, 10f);
            area.gameObject.AddComponent<RectMask2D>();
            var placeholder = UIFactory.Text(area, hint, TextSize.BodySmall, FontWeight.Regular, ColorRole.TextMuted,
                TextAlignmentOptions.MidlineLeft, "Placeholder");
            placeholder.rectTransform.Fill();
            placeholder.SingleLine();
            placeholder.raycastTarget = false;
            var text = UIFactory.Text(area, "", TextSize.BodySmall, FontWeight.Regular, ColorRole.TextPrimary,
                TextAlignmentOptions.MidlineLeft, "Text");
            text.rectTransform.Fill();
            text.enableWordWrapping = false;
            text.overflowMode = TextOverflowModes.Overflow;
            text.raycastTarget = false;

            var input = field.gameObject.AddComponent<TMP_InputField>();
            input.targetGraphic = field;
            input.textViewport = area;
            input.textComponent = text;
            input.placeholder = placeholder;
            input.fontAsset = Fonts.Get(FontWeight.Regular);
            input.pointSize = TextSize.BodySmall;
            input.lineType = TMP_InputField.LineType.SingleLine;
            input.contentType = TMP_InputField.ContentType.Standard;
            input.customCaretColor = true;
            input.caretColor = ThemeManager.Color(ColorRole.Primary);
            input.caretWidth = 4;
            input.selectionColor = ThemeManager.Color(ColorRole.Primary) * new Color(1, 1, 1, 0.35f);
            input.onFocusSelectAll = false;
            input.shouldHideMobileInput = false;
            input.interactable = true;
            input.characterLimit = 120;
            field.gameObject.SetActive(true);
            if (!string.IsNullOrEmpty(initialValue)) input.SetTextWithoutNotify(initialValue);
            return input;
        }

        /// <summary>Short message near the bottom of the screen.</summary>
        public static void Toast(string message, string icon = "check_circle")
        {
            if (_toast != null) UnityEngine.Object.Destroy(_toast);
            if (_toastTimer != null) Tween.Stop(_toastTimer);
            var layer = UIRoot.Instance.ToastLayer;
            var safe = UIFactory.Rect(layer, "ToastSafe");
            safe.gameObject.AddComponent<SafeArea>();
            _toast = safe.gameObject;
            var group = safe.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            var pill = UIFactory.RoundRect(safe, "Toast", ColorRole.TextPrimary, 48f);
            var rt = pill.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, Metrics.BottomNavHeight + 48f);
            rt.HStack(20f, UIFactory.Pad(44f, 30f), TextAnchor.MiddleCenter);
            var fit = pill.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (!string.IsNullOrEmpty(icon)) UIFactory.Icon(rt, icon, 52f, ColorRole.Background);
            var text = UIFactory.Text(rt, message, TextSize.BodySmall, FontWeight.Medium, ColorRole.Background);
            text.SingleLine();
            group.alpha = 0f;
            var mine = _toast;
            Tween.Run(0.18f, t => { if (group != null) group.alpha = t; });
            _toastTimer = Tween.Delay(2.2f, () =>
            {
                if (mine == null) return;
                Tween.Run(0.25f, t => { if (group != null) group.alpha = 1f - t; }, () => { if (mine != null) UnityEngine.Object.Destroy(mine); });
            });
        }
    }
}
