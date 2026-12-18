using UnityEngine;
using UnityEngine.UI;

namespace SCADNav.UI
{
    /// <summary>
    /// The single Screen Space - Overlay canvas (1080x2400 reference, match 0.5) and its layers:
    /// screens, bottom navigation, modals, toasts and an input blocker used during transitions.
    /// </summary>
    public class UIRoot : MonoBehaviour
    {
        public Canvas Canvas { get; private set; }
        public RectTransform CanvasRect { get; private set; }
        public RectTransform ScreensLayer { get; private set; }
        public RectTransform NavLayer { get; private set; }
        public RectTransform ModalLayer { get; private set; }
        public RectTransform ToastLayer { get; private set; }
        public Image InputBlocker { get; private set; }
        public Image AppBackground { get; private set; }

        public static UIRoot Instance { get; private set; }

        public static UIRoot Create(Transform parent)
        {
            var go = new GameObject("UI Root", typeof(RectTransform));
            go.layer = 5;
            go.transform.SetParent(parent, false);
            var root = go.AddComponent<UIRoot>();
            Instance = root;

            root.Canvas = go.AddComponent<Canvas>();
            root.Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            root.Canvas.pixelPerfect = false;
            root.Canvas.sortingOrder = 0;
            root.Canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.TexCoord1
                                                   | AdditionalCanvasShaderChannels.Normal
                                                   | AdditionalCanvasShaderChannels.Tangent;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 2400f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            scaler.referencePixelsPerUnit = 100f;
            go.AddComponent<GraphicRaycaster>();
            root.CanvasRect = (RectTransform)go.transform;

            // App background (behind everything, full bleed; hidden when a transparent camera/AR screen is active)
            var bg = UIFactory.Image(go.transform, "AppBackground", ColorRole.Background);
            bg.rectTransform.Fill();
            root.AppBackground = bg;

            root.ScreensLayer = UIFactory.Rect(go.transform, "Screens").Fill();
            root.NavLayer = UIFactory.Rect(go.transform, "Navigation").Fill();
            root.ModalLayer = UIFactory.Rect(go.transform, "Modals").Fill();
            root.ToastLayer = UIFactory.Rect(go.transform, "Toasts").Fill();

            var blockerRt = UIFactory.Rect(go.transform, "InputBlocker").Fill();
            root.InputBlocker = blockerRt.gameObject.AddComponent<Image>();
            root.InputBlocker.color = new Color(0, 0, 0, 0);
            root.InputBlocker.raycastTarget = true;
            blockerRt.gameObject.SetActive(false);
            return root;
        }

        /// <summary>Canvas units per screen pixel (for converting safe-area insets).</summary>
        public float ScaleFactor { get { return Canvas != null ? Canvas.scaleFactor : 1f; } }

        public void BlockInput(bool block)
        {
            InputBlocker.gameObject.SetActive(block);
            InputBlocker.transform.SetAsLastSibling();
        }

        public void SetAppBackgroundVisible(bool visible)
        {
            if (AppBackground != null) AppBackground.gameObject.SetActive(visible);
        }
    }
}
