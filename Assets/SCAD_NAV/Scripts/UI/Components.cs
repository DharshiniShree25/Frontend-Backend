using System;
using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SCADNav.UI
{
    /// <summary>Fits a RectTransform to Screen.safeArea (notches, status bar, gesture/navigation bar).</summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        public bool applyTop = true;
        public bool applyBottom = true;
        RectTransform _rt;
        Rect _lastSafe;
        Vector2Int _lastScreen;

        void Awake() { _rt = (RectTransform)transform; Apply(); }
        void OnEnable() { Apply(); }
        void Update()
        {
            if (Screen.safeArea != _lastSafe || _lastScreen.x != Screen.width || _lastScreen.y != Screen.height) Apply();
        }

        void Apply()
        {
            if (_rt == null) _rt = (RectTransform)transform;
            var safe = Screen.safeArea;
            _lastSafe = safe;
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            if (Screen.width <= 0 || Screen.height <= 0) return;
            var min = new Vector2(safe.xMin / Screen.width, applyBottom ? safe.yMin / Screen.height : 0f);
            var max = new Vector2(safe.xMax / Screen.width, applyTop ? safe.yMax / Screen.height : 1f);
            _rt.anchorMin = min;
            _rt.anchorMax = max;
            _rt.offsetMin = Vector2.zero;
            _rt.offsetMax = Vector2.zero;
        }

        /// <summary>Bottom inset (navigation bar / gesture area) in canvas units for the given canvas scale.</summary>
        public static float BottomInsetCanvasUnits(float canvasScale)
        {
            return canvasScale > 0f ? Screen.safeArea.yMin / canvasScale : 0f;
        }
    }

    /// <summary>Subtle press feedback (scale-down) for any clickable element.</summary>
    public class PressEffect : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public float pressedScale = 0.96f;
        Vector3 _base = Vector3.one;
        bool _pressed;

        void Awake() { _base = transform.localScale; }
        void OnDisable() { transform.localScale = _base; _pressed = false; }

        public void OnPointerDown(PointerEventData e)
        {
            var sel = GetComponent<Selectable>();
            if (sel != null && !sel.interactable) return;
            _pressed = true;
            transform.localScale = _base * pressedScale;
        }

        public void OnPointerUp(PointerEventData e) { Release(); }
        public void OnPointerExit(PointerEventData e) { Release(); }

        void Release()
        {
            if (!_pressed) return;
            _pressed = false;
            transform.localScale = _base;
        }
    }

    /// <summary>Rotating loading indicator.</summary>
    public class Spinner : MonoBehaviour
    {
        public float degreesPerSecond = 300f;
        void Update() { transform.Rotate(0f, 0f, -degreesPerSecond * Time.unscaledDeltaTime); }
    }

    /// <summary>Pulsing alpha/scale animation (location markers, splash loader dots).</summary>
    public class Pulse : MonoBehaviour
    {
        public float period = 1.6f;
        public float minScale = 0.8f;
        public float maxScale = 1.3f;
        public float phase;
        Graphic _g;
        float _baseAlpha = -1f;

        void Update()
        {
            if (_g == null) _g = GetComponent<Graphic>();
            float t = Mathf.Repeat(Time.unscaledTime / period + phase, 1f);
            float s = Mathf.Lerp(minScale, maxScale, t);
            transform.localScale = new Vector3(s, s, 1f);
            if (_g != null)
            {
                if (_baseAlpha < 0f) _baseAlpha = _g.color.a;
                var c = _g.color;
                c.a = _baseAlpha * (1f - t);
                _g.color = c;
            }
        }
    }

    /// <summary>Material-style on/off switch. Fires onChanged only for user interaction.</summary>
    public class SwitchToggle : MonoBehaviour, IPointerClickHandler
    {
        public event Action<bool> onChanged;
        Image _track, _knob;
        ThemedGraphic _trackTheme, _knobTheme;
        RectTransform _knobRt;
        bool _isOn;
        Coroutine _anim;
        const float TrackW = 132f, TrackH = 76f, Knob = 56f;

        public bool IsOn { get { return _isOn; } }

        public static SwitchToggle Create(Transform parent, bool initial)
        {
            var go = new GameObject("Switch", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(TrackW, TrackH);
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = TrackW;
            le.preferredHeight = TrackH;
            le.flexibleWidth = 0;
            var sw = go.AddComponent<SwitchToggle>();
            sw._track = go.AddComponent<Image>();
            sw._track.sprite = SpriteFactory.RoundedRect(TrackH / 2f);
            sw._track.type = Image.Type.Sliced;
            sw._trackTheme = go.AddComponent<ThemedGraphic>();

            var knobGo = new GameObject("Knob", typeof(RectTransform));
            knobGo.transform.SetParent(go.transform, false);
            sw._knobRt = (RectTransform)knobGo.transform;
            sw._knobRt.anchorMin = sw._knobRt.anchorMax = new Vector2(0f, 0.5f);
            sw._knobRt.sizeDelta = new Vector2(Knob, Knob);
            sw._knob = knobGo.AddComponent<Image>();
            sw._knob.sprite = SpriteFactory.Circle();
            sw._knob.raycastTarget = false;
            sw._knobTheme = knobGo.AddComponent<ThemedGraphic>();
            sw.SetIsOn(initial, false);
            return sw;
        }

        public void SetIsOn(bool value, bool animate)
        {
            _isOn = value;
            _trackTheme.Set(value ? ColorRole.Primary : ColorRole.Elevated);
            _knobTheme.Set(value ? ColorRole.OnPrimary : ColorRole.TextSecondary);
            float target = value ? TrackW - Knob / 2f - 10f : Knob / 2f + 10f;
            if (_anim != null) StopCoroutine(_anim);
            if (animate && isActiveAndEnabled) _anim = StartCoroutine(Slide(target));
            else _knobRt.anchoredPosition = new Vector2(target, 0f);
        }

        IEnumerator Slide(float target)
        {
            float start = _knobRt.anchoredPosition.x;
            float t = 0f;
            while (t < 1f)
            {
                t += Time.unscaledDeltaTime / 0.16f;
                _knobRt.anchoredPosition = new Vector2(Mathf.Lerp(start, target, Ease.OutCubic(t)), 0f);
                yield return null;
            }
            _knobRt.anchoredPosition = new Vector2(target, 0f);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            SetIsOn(!_isOn, true);
            if (onChanged != null) onChanged(_isOn);
        }
    }

    public static class Ease
    {
        public static float OutCubic(float t) { t = Mathf.Clamp01(t); float u = 1f - t; return 1f - u * u * u; }
        public static float InOutCubic(float t)
        {
            t = Mathf.Clamp01(t);
            return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
        }
    }

    /// <summary>Coroutine-based tweening hosted on a single runner object.</summary>
    public class Tween : MonoBehaviour
    {
        static Tween _runner;

        static Tween Runner
        {
            get
            {
                if (_runner == null)
                {
                    var go = new GameObject("TweenRunner");
                    DontDestroyOnLoad(go);
                    _runner = go.AddComponent<Tween>();
                }
                return _runner;
            }
        }

        public static Coroutine Run(float duration, Action<float> step, Action done = null)
        {
            return Runner.StartCoroutine(RunRoutine(duration, step, done));
        }

        public static void Stop(Coroutine c)
        {
            if (c != null && _runner != null) _runner.StopCoroutine(c);
        }

        static IEnumerator RunRoutine(float duration, Action<float> step, Action done)
        {
            float t = 0f;
            if (duration <= 0f) { step(1f); if (done != null) done(); yield break; }
            while (t < 1f)
            {
                t = Mathf.Min(1f, t + Time.unscaledDeltaTime / duration);
                step(t);
                yield return null;
            }
            if (done != null) done();
        }

        public static Coroutine Delay(float seconds, Action action)
        {
            return Runner.StartCoroutine(DelayRoutine(seconds, action));
        }

        static IEnumerator DelayRoutine(float seconds, Action action)
        {
            yield return new WaitForSecondsRealtime(seconds);
            if (action != null) action();
        }
    }
}
