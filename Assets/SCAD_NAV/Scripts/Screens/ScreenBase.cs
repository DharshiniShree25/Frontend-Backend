using System;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;

namespace SCADNav.UI.Screens
{
    public enum ScreenId
    {
        Splash, Onboarding, Permission, Home, Search, Assistant, Details, Map, Camera, Arrival,
        Favorites, History, Settings, Account, Help, About, Privacy, Schedule, Feedback, QRScanner, StartPointRecognition, CapturePlace
    }

    /// <summary>
    /// Base class for every screen. A screen is built once (lazily) and then refreshed from its
    /// arguments every time it becomes visible, so the same instance can appear several times in
    /// the navigation stack with different arguments.
    /// </summary>
    [RequireComponent(typeof(CanvasGroup))]
    public abstract class ScreenBase : MonoBehaviour
    {
        public abstract ScreenId Id { get; }
        public virtual bool ShowsBottomNav { get { return false; } }
        /// <summary>The bottom-nav tab highlighted while this screen is visible.</summary>
        public virtual ScreenId Tab { get { return ScreenId.Home; } }
        /// <summary>Whether the screen paints its own full-bleed background (camera, splash).</summary>
        protected virtual bool PaintBackground { get { return true; } }
        public bool HasOpaqueBackground { get { return PaintBackground; } }

        public RectTransform Root { get; private set; }
        public CanvasGroup Group { get; private set; }
        /// <summary>Area inside the safe area (and above the bottom nav when shown).</summary>
        protected RectTransform Content { get; private set; }
        protected RectTransform SafeRoot { get; private set; }
        protected Image Background { get; private set; }

        bool _built;

        public void Init()
        {
            Root = (RectTransform)transform;
            Root.Fill();
            Group = GetComponent<CanvasGroup>();
        }

        public void EnsureBuilt()
        {
            if (_built) return;
            _built = true;
            if (PaintBackground)
            {
                Background = UIFactory.Image(Root, "Background", ColorRole.Background);
                Background.rectTransform.Fill();
                Background.raycastTarget = true;   // swallow taps so screens underneath never receive them
            }
            SafeRoot = UIFactory.Rect(Root, "SafeArea");
            SafeRoot.gameObject.AddComponent<SafeArea>();
            Content = UIFactory.Rect(SafeRoot, "Content").Fill(0, 0, 0, ShowsBottomNav ? Metrics.BottomNavHeight : 0);
            Build();
        }

        protected abstract void Build();

        /// <summary>Called every time the screen becomes the top of the stack.</summary>
        public virtual void OnShow(object args) { }

        /// <summary>Called when the screen stops being visible.</summary>
        public virtual void OnHide() { }

        /// <summary>Return true to consume the Android back press.</summary>
        public virtual bool OnBack() { return false; }

        /// <summary>The app regained focus (e.g. returning from Android Settings).</summary>
        public virtual void OnFocusRegained() { }

        // ------------------------------------------------------------------ shared building blocks

        /// <summary>Standard header: optional back button, title and optional trailing actions.</summary>
        protected RectTransform BuildHeader(string title, bool back, out TextMeshProUGUI titleText, string subtitle = null)
        {
            var header = UIFactory.Rect(Content, "Header").TopBar(Metrics.HeaderHeight);
            header.HStack(24f, UIFactory.Pad(Metrics.Margin - (back ? 16f : 0f), Metrics.Margin, 24f, 8f));
            if (back)
            {
                UIFactory.IconButton(header, "arrow_back", () => AppManager.Screens.Back(), ColorRole.Surface, ColorRole.TextPrimary, 112f);
            }
            var titles = UIFactory.Rect(header, "Titles");
            titles.VStack(2f, null, TextAnchor.MiddleLeft);
            titles.Layout(-1, -1, 1);
            titleText = UIFactory.Text(titles, title, TextSize.H2, FontWeight.Bold).SingleLine();
            if (!string.IsNullOrEmpty(subtitle))
                UIFactory.Text(titles, subtitle, TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary).SingleLine();
            return header;
        }

        protected RectTransform BuildHeader(string title, bool back)
        {
            TextMeshProUGUI ignored;
            return BuildHeader(title, back, out ignored);
        }

        /// <summary>Area below a standard header.</summary>
        protected RectTransform BodyBelowHeader(float extraTop = 0f)
        {
            return UIFactory.Rect(Content, "Body").Fill(0, Metrics.HeaderHeight + extraTop, 0, 0);
        }

        /// <summary>Friendly empty / error state block.</summary>
        public static RectTransform EmptyState(Transform parent, string icon, string title, string message,
                                               string action = null, Action onAction = null)
        {
            var box = UIFactory.Rect(parent, "EmptyState");
            box.VStack(24f, UIFactory.Pad(64f, 80f), TextAnchor.MiddleCenter);
            var circle = UIFactory.Circle(box, "IconBg", ColorRole.Elevated, 200f);
            circle.Layout(200f, 200f, 0);
            var ic = UIFactory.Icon(circle.transform, icon, 96f, ColorRole.Primary);
            ic.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
            var holder = UIFactory.Rect(box, "IconRow");
            holder.HStack(0, null, TextAnchor.MiddleCenter);
            holder.Layout(200f);
            circle.transform.SetParent(holder, false);
            UIFactory.Text(box, title, TextSize.Title, FontWeight.SemiBold, ColorRole.TextPrimary, TextAlignmentOptions.Center);
            UIFactory.Text(box, message, TextSize.BodySmall, FontWeight.Regular, ColorRole.TextSecondary, TextAlignmentOptions.Center);
            if (!string.IsNullOrEmpty(action))
            {
                UIFactory.Spacer(box, 12f);
                UIFactory.Button(box, action, ButtonStyle.Secondary, onAction, null, 128f);
            }
            return box;
        }
    }
}
