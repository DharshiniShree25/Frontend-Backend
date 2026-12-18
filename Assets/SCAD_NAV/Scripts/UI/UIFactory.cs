using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;

namespace SCADNav.UI
{
    public enum ButtonStyle { Primary, Secondary, Ghost, Danger }

    /// <summary>
    /// Code-first UI builder. Every screen is assembled from these primitives so styling stays
    /// consistent and theme-aware (all colours go through <see cref="ThemedGraphic"/>).
    /// </summary>
    public static class UIFactory
    {
        // ------------------------------------------------------------------ rect helpers

        public static RectTransform Rect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = 5; // UI
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static RectTransform Fill(this RectTransform rt, float left = 0, float top = 0, float right = 0, float bottom = 0)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Stretch horizontally, pinned to the top with a fixed height.</summary>
        public static RectTransform TopBar(this RectTransform rt, float height, float top = 0, float left = 0, float right = 0)
        {
            rt.anchorMin = new Vector2(0, 1);
            rt.anchorMax = new Vector2(1, 1);
            rt.pivot = new Vector2(0.5f, 1);
            rt.offsetMin = new Vector2(left, -top - height);
            rt.offsetMax = new Vector2(-right, -top);
            return rt;
        }

        /// <summary>Stretch horizontally, pinned to the bottom with a fixed height.</summary>
        public static RectTransform BottomBar(this RectTransform rt, float height, float bottom = 0, float left = 0, float right = 0)
        {
            rt.anchorMin = new Vector2(0, 0);
            rt.anchorMax = new Vector2(1, 0);
            rt.pivot = new Vector2(0.5f, 0);
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, bottom + height);
            return rt;
        }

        public static RectTransform Anchor(this RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = pivot;
            rt.anchoredPosition = position;
            rt.sizeDelta = size;
            return rt;
        }

        public static LayoutElement Layout(this Component c, float preferredHeight = -1, float preferredWidth = -1,
                                           float flexibleWidth = -1, float flexibleHeight = -1, float minHeight = -1)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            if (preferredHeight >= 0) le.preferredHeight = preferredHeight;
            if (preferredWidth >= 0) le.preferredWidth = preferredWidth;
            if (flexibleWidth >= 0) le.flexibleWidth = flexibleWidth;
            if (flexibleHeight >= 0) le.flexibleHeight = flexibleHeight;
            if (minHeight >= 0) le.minHeight = minHeight;
            return le;
        }

        public static void IgnoreLayout(this Component c)
        {
            var le = c.GetComponent<LayoutElement>();
            if (le == null) le = c.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
        }

        public static VerticalLayoutGroup VStack(this RectTransform rt, float spacing, RectOffset padding = null,
                                                 TextAnchor align = TextAnchor.UpperLeft, bool fitHeight = false)
        {
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.padding = padding ?? new RectOffset();
            v.childAlignment = align;
            v.childControlWidth = true;
            v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            if (fitHeight)
            {
                var f = rt.gameObject.AddComponent<ContentSizeFitter>();
                f.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            }
            return v;
        }

        public static HorizontalLayoutGroup HStack(this RectTransform rt, float spacing, RectOffset padding = null,
                                                   TextAnchor align = TextAnchor.MiddleLeft)
        {
            var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = spacing;
            h.padding = padding ?? new RectOffset();
            h.childAlignment = align;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = false;
            return h;
        }

        public static RectOffset Pad(float all) { int a = Mathf.RoundToInt(all); return new RectOffset(a, a, a, a); }
        public static RectOffset Pad(float h, float v)
        {
            int x = Mathf.RoundToInt(h), y = Mathf.RoundToInt(v);
            return new RectOffset(x, x, y, y);
        }
        public static RectOffset Pad(float left, float right, float top, float bottom)
        {
            return new RectOffset(Mathf.RoundToInt(left), Mathf.RoundToInt(right), Mathf.RoundToInt(top), Mathf.RoundToInt(bottom));
        }

        // ------------------------------------------------------------------ graphics

        public static Image Image(Transform parent, string name, ColorRole role, float alpha = 1f, Sprite sprite = null)
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            if (sprite != null && sprite.border != Vector4.zero) img.type = UnityEngine.UI.Image.Type.Sliced;
            img.raycastTarget = false;
            rt.gameObject.AddComponent<ThemedGraphic>().Set(role, alpha);
            return img;
        }

        public static Image RoundRect(Transform parent, string name, ColorRole role, float radius, float alpha = 1f)
        {
            var img = Image(parent, name, role, alpha, SpriteFactory.RoundedRect(radius));
            img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        public static Image Outline(Transform parent, ColorRole role, float radius, float thickness = 3f, float alpha = 1f)
        {
            var img = Image(parent, "Outline", role, alpha, SpriteFactory.RoundedOutline(radius, thickness));
            img.type = UnityEngine.UI.Image.Type.Sliced;
            img.rectTransform.Fill();
            img.IgnoreLayout();
            return img;
        }

        public static Image Circle(Transform parent, string name, ColorRole role, float size, float alpha = 1f)
        {
            var img = Image(parent, name, role, alpha, SpriteFactory.Circle());
            img.type = UnityEngine.UI.Image.Type.Simple;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            return img;
        }

        public static Image Icon(Transform parent, string icon, float size, ColorRole role, float alpha = 1f)
        {
            var img = Image(parent, "Icon_" + icon, role, alpha, SpriteFactory.Icon(icon));
            img.type = UnityEngine.UI.Image.Type.Simple;
            img.preserveAspect = true;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.Layout(size, size, 0, 0);
            return img;
        }

        /// <summary>Illustration / photo sprite from Resources with preserved aspect.</summary>
        public static Image Picture(Transform parent, string resourcePath, string name = "Picture")
        {
            var rt = Rect(parent, name);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = SpriteFactory.Load(resourcePath);
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (img.sprite == null) img.color = new Color(0, 0, 0, 0);
            return img;
        }

        /// <summary>
        /// Card: a soft shadow plus a rounded surface. Returns the surface ("Body"); add content to it.
        /// Size the card through its holder (<see cref="Holder"/>): give the holder a fixed height, or
        /// put a layout group on the body and the card will size to its content.
        /// </summary>
        public static Image Card(Transform parent, string name, ColorRole role = ColorRole.Surface, float radius = Metrics.CardRadius, bool shadow = true)
        {
            var holder = Rect(parent, name);
            var v = holder.VStack(0f);
            v.childForceExpandHeight = true;
            if (shadow)
            {
                var sh = Image(holder, "Shadow", ColorRole.Shadow, 1f, SpriteFactory.SoftShadow(radius, 28f));
                sh.type = UnityEngine.UI.Image.Type.Sliced;
                sh.rectTransform.Fill(-28f, -20f, -28f, -36f);
                sh.IgnoreLayout();
            }
            var body = RoundRect(holder, "Body", role, radius);
            body.raycastTarget = true;
            return body;
        }

        /// <summary>The layout holder of a card created by <see cref="Card"/>.</summary>
        public static RectTransform Holder(this Image cardBody)
        {
            return (RectTransform)cardBody.transform.parent;
        }

        // ------------------------------------------------------------------ text

        public static TextMeshProUGUI Text(Transform parent, string text, float size, FontWeight weight = FontWeight.Regular,
                                           ColorRole role = ColorRole.TextPrimary, TextAlignmentOptions align = TextAlignmentOptions.Left,
                                           string name = "Text")
        {
            var rt = Rect(parent, name);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            var font = Fonts.Get(weight);
            if (font != null) t.font = font;
            t.text = text;
            if (!string.IsNullOrEmpty(text)) t.gameObject.AddComponent<LocalizedTMPText>().SetSource(text);
            t.fontSize = size;
            t.alignment = align;
            t.enableWordWrapping = true;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.raycastTarget = false;
            t.richText = true;
            t.lineSpacing = 4f;
            rt.gameObject.AddComponent<ThemedGraphic>().Set(role);
            return t;
        }

        /// <summary>Detach a graphic from theming and give it a fixed colour (camera overlay, splash).</summary>
        public static T Fixed<T>(this T g, Color c) where T : Graphic
        {
            var tg = g.GetComponent<ThemedGraphic>();
            if (tg != null)
            {
                tg.enabled = false;
                UnityEngine.Object.Destroy(tg);
            }
            g.color = c;
            return g;
        }

        public static TextMeshProUGUI SingleLine(this TextMeshProUGUI t)
        {
            t.enableWordWrapping = false;
            t.overflowMode = TextOverflowModes.Ellipsis;
            return t;
        }

        // ------------------------------------------------------------------ buttons

        public static Button Button(Transform parent, string label, ButtonStyle style, Action onClick, string icon = null,
                                    float height = Metrics.ButtonHeight)
        {
            ColorRole bg, fg;
            switch (style)
            {
                case ButtonStyle.Secondary: bg = ColorRole.Elevated; fg = ColorRole.TextPrimary; break;
                case ButtonStyle.Ghost: bg = ColorRole.Transparent; fg = ColorRole.Primary; break;
                case ButtonStyle.Danger: bg = ColorRole.Danger; fg = ColorRole.White; break;
                default: bg = ColorRole.Primary; fg = ColorRole.OnPrimary; break;
            }
            var img = RoundRect(parent, "Button_" + label, bg, height / 2f);
            img.raycastTarget = true;
            var rt = img.rectTransform;
            rt.sizeDelta = new Vector2(rt.sizeDelta.x, height);
            img.Layout(height, -1, 1);
            if (style == ButtonStyle.Ghost) Outline(img.transform, ColorRole.Primary, height / 2f, 3f, 0.6f);

            var row = Rect(img.transform, "Row");
            row.Fill();
            row.HStack(20f, Pad(40f, 0f), TextAnchor.MiddleCenter);
            if (!string.IsNullOrEmpty(icon)) Icon(row, icon, 56f, fg);
            var t = Text(row, label, TextSize.Body, FontWeight.SemiBold, fg, TextAlignmentOptions.Center, "Label");
            t.SingleLine();

            var btn = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                AppManager.Haptics.Tap();
                if (onClick != null) onClick();
            });
            img.gameObject.AddComponent<PressEffect>();
            return btn;
        }

        /// <summary>Round icon-only button (back, close, flashlight, zoom...).</summary>
        public static Button IconButton(Transform parent, string icon, Action onClick, ColorRole bg = ColorRole.Surface,
                                        ColorRole fg = ColorRole.TextPrimary, float size = 120f, float bgAlpha = 1f)
        {
            var img = Circle(parent, "IconButton_" + icon, bg, size, bgAlpha);
            img.raycastTarget = true;
            img.Layout(size, size, 0, 0);
            var ic = Icon(img.transform, icon, size * 0.5f, fg);
            ic.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size * 0.5f, size * 0.5f));
            var btn = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = img;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                AppManager.Haptics.Tap();
                if (onClick != null) onClick();
            });
            img.gameObject.AddComponent<PressEffect>().pressedScale = 0.9f;
            return btn;
        }

        /// <summary>Makes an existing graphic clickable.</summary>
        public static Button MakeClickable(Graphic target, Action onClick, float pressedScale = 0.98f)
        {
            target.raycastTarget = true;
            var btn = target.gameObject.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = target;
            btn.transition = Selectable.Transition.None;
            btn.onClick.AddListener(() =>
            {
                AppManager.Haptics.Tap();
                if (onClick != null) onClick();
            });
            target.gameObject.AddComponent<PressEffect>().pressedScale = pressedScale;
            return btn;
        }

        /// <summary>Pill-shaped selectable chip (category filters, route options).</summary>
        public static Button Chip(Transform parent, string label, bool selected, Action onClick, string icon = null)
        {
            var img = RoundRect(parent, "Chip_" + label, selected ? ColorRole.ChipSelected : ColorRole.Chip, 48f);
            img.raycastTarget = true;
            var row = img.rectTransform;
            row.HStack(14f, Pad(36f, 20f), TextAnchor.MiddleCenter);
            img.Layout(96f);
            var fg = selected ? ColorRole.OnPrimary : ColorRole.TextSecondary;
            if (!string.IsNullOrEmpty(icon)) Icon(row, icon, 44f, fg);
            Text(row, label, TextSize.Caption, FontWeight.Medium, fg, TextAlignmentOptions.Center).SingleLine();
            return MakeClickable(img, onClick, 0.95f);
        }

        // ------------------------------------------------------------------ containers

        /// <summary>Vertical scroll view; returns the ScrollRect and the content container (VStack).</summary>
        public static ScrollRect ScrollList(Transform parent, out RectTransform content, float spacing = Metrics.Gap,
                                            RectOffset padding = null, string name = "Scroll")
        {
            var rt = Rect(parent, name);
            var scroll = rt.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.elasticity = 0.08f;
            scroll.inertia = true;
            scroll.decelerationRate = 0.12f;
            scroll.scrollSensitivity = 40f;

            var viewport = Rect(rt, "Viewport");
            viewport.Fill();
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();   // raycast catcher for drag on empty space
            hit.color = new Color(0, 0, 0, 0);

            content = Rect(viewport, "Content");
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.offsetMin = Vector2.zero;
            content.offsetMax = Vector2.zero;
            content.VStack(spacing, padding ?? Pad(Metrics.Margin, Metrics.Margin, 8f, 64f), TextAnchor.UpperLeft, true);

            scroll.viewport = viewport;
            scroll.content = content;
            return scroll;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i).gameObject;
                child.SetActive(false);
                UnityEngine.Object.Destroy(child);
            }
        }

        public static RectTransform Spacer(Transform parent, float height)
        {
            var rt = Rect(parent, "Spacer");
            rt.Layout(height);
            return rt;
        }

        public static Image Divider(Transform parent)
        {
            var d = Image(parent, "Divider", ColorRole.Divider);
            d.Layout(2f);
            return d;
        }

        public static Image SpinnerGraphic(Transform parent, float size, ColorRole role = ColorRole.Primary)
        {
            var img = Image(parent, "Spinner", role, 1f, SpriteFactory.SpinnerArc());
            img.type = UnityEngine.UI.Image.Type.Simple;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.Layout(size, size, 0, 0);
            img.gameObject.AddComponent<Spinner>();
            return img;
        }

        /// <summary>Section title row ("Popular destinations" + optional action link).</summary>
        public static RectTransform SectionHeader(Transform parent, string title, string action = null, Action onAction = null)
        {
            var row = Rect(parent, "Section_" + title);
            row.HStack(16f, Pad(0, 0, 18f, 0));
            row.Layout(92f);
            var t = Text(row, title, TextSize.Title, FontWeight.SemiBold);
            t.SingleLine();
            t.Layout(-1, -1, 1);
            if (!string.IsNullOrEmpty(action))
            {
                var a = Text(row, action, TextSize.Caption, FontWeight.SemiBold, ColorRole.Primary, TextAlignmentOptions.Right);
                a.SingleLine();
                a.Layout(80f, 260f, 0);
                MakeClickable(a, onAction, 0.95f);
            }
            return row;
        }

        /// <summary>Small rounded status/badge label.</summary>
        public static Image Badge(Transform parent, string text, ColorRole bg, ColorRole fg, float bgAlpha = 1f, string icon = null)
        {
            var img = RoundRect(parent, "Badge", bg, 30f, bgAlpha);
            var rt = img.rectTransform;
            rt.HStack(10f, Pad(24f, 10f), TextAnchor.MiddleCenter);
            var fitter = img.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            if (!string.IsNullOrEmpty(icon)) Icon(rt, icon, 34f, fg);
            Text(rt, text, TextSize.Micro, FontWeight.SemiBold, fg, TextAlignmentOptions.Center).SingleLine();
            return img;
        }
    }
}
