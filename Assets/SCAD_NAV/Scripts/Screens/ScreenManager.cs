using System;
using System.Collections.Generic;
using UnityEngine;

namespace SCADNav.UI.Screens
{
    /// <summary>
    /// Stack-based screen navigation with animated push / pop / tab transitions.
    /// Screens are created lazily (one instance per <see cref="ScreenId"/>) and re-shown with the
    /// arguments stored in their stack entry, so Back always restores the previous state.
    /// </summary>
    public class ScreenManager
    {
        class Entry
        {
            public ScreenId id;
            public object args;
        }

        const float PushDuration = 0.28f;
        const float FadeDuration = 0.22f;

        readonly UIRoot _root;
        readonly Dictionary<ScreenId, ScreenBase> _screens = new Dictionary<ScreenId, ScreenBase>();
        readonly List<Entry> _stack = new List<Entry>();
        readonly BottomNav _nav;
        bool _transitioning;
        Action _pending;   // programmatic navigation requested mid-transition (runs when it ends)

        public event Action<ScreenId> ScreenChanged;

        public ScreenManager(UIRoot root)
        {
            _root = root;
            _nav = BottomNav.Create(root.NavLayer, this);
            _nav.SetVisible(false, false);
        }

        public ScreenId? Current { get { return _stack.Count > 0 ? _stack[_stack.Count - 1].id : (ScreenId?)null; } }
        public int Depth { get { return _stack.Count; } }

        /// <summary>The screen below the current one in the stack, if any.</summary>
        public ScreenId? Previous { get { return _stack.Count > 1 ? _stack[_stack.Count - 2].id : (ScreenId?)null; } }
        public bool IsTransitioning { get { return _transitioning; } }

        ScreenBase Get(ScreenId id)
        {
            ScreenBase s;
            if (_screens.TryGetValue(id, out s) && s != null) return s;
            var go = new GameObject(id + "Screen", typeof(RectTransform), typeof(CanvasGroup));
            go.layer = 5;
            go.transform.SetParent(_root.ScreensLayer, false);
            s = Create(id, go);
            s.Init();
            go.SetActive(false);
            _screens[id] = s;
            return s;
        }

        static ScreenBase Create(ScreenId id, GameObject go)
        {
            switch (id)
            {
                case ScreenId.Splash: return go.AddComponent<SplashScreen>();
                case ScreenId.Onboarding: return go.AddComponent<OnboardingScreen>();
                case ScreenId.Permission: return go.AddComponent<PermissionScreen>();
                case ScreenId.Home: return go.AddComponent<HomeScreen>();
                case ScreenId.Search: return go.AddComponent<SearchScreen>();
                case ScreenId.Assistant: return go.AddComponent<AssistantScreen>();
                case ScreenId.Details: return go.AddComponent<DestinationDetailsScreen>();
                case ScreenId.Map: return go.AddComponent<RouteMapScreen>();
                case ScreenId.Camera: return go.AddComponent<CameraScreen>();
                case ScreenId.Arrival: return go.AddComponent<ArrivalScreen>();
                case ScreenId.Favorites: return go.AddComponent<FavoritesScreen>();
                case ScreenId.History: return go.AddComponent<HistoryScreen>();
                case ScreenId.Settings: return go.AddComponent<SettingsScreen>();
                case ScreenId.Account: return go.AddComponent<CloudAccountScreen>();
                case ScreenId.Help: return go.AddComponent<HelpScreen>();
                case ScreenId.About: return go.AddComponent<AboutScreen>();
                case ScreenId.Privacy: return go.AddComponent<PrivacyScreen>();
                case ScreenId.Schedule: return go.AddComponent<ScheduleScreen>();
                case ScreenId.Feedback: return go.AddComponent<FeedbackScreen>();
                case ScreenId.QRScanner: return go.AddComponent<QRScannerScreen>();
                case ScreenId.StartPointRecognition: return go.AddComponent<StartPointRecognitionScreen>();
                case ScreenId.CapturePlace: return go.AddComponent<CapturePlaceScreen>();
                default: throw new ArgumentOutOfRangeException("id", id, null);
            }
        }

        // ------------------------------------------------------------------ public navigation API

        /// <summary>Open a screen on top of the current one.</summary>
        public void Push(ScreenId id, object args = null)
        {
            if (_transitioning) return;
            var from = TopScreen();
            _stack.Add(new Entry { id = id, args = args });
            Transition(from, Get(id), args, TransitionKind.Push);
        }

        /// <summary>Replace the top screen (e.g. Permission -> Camera, Camera -> Arrival).</summary>
        public void Replace(ScreenId id, object args = null)
        {
            if (_transitioning) { _pending = () => Replace(id, args); return; }
            var from = TopScreen();
            if (_stack.Count > 0) _stack.RemoveAt(_stack.Count - 1);
            _stack.Add(new Entry { id = id, args = args });
            Transition(from, Get(id), args, TransitionKind.Push);
        }

        /// <summary>Go back one screen. Returns false when already at the root.</summary>
        public bool Back()
        {
            if (_transitioning) return true;
            if (_stack.Count <= 1) return false;
            var from = TopScreen();
            _stack.RemoveAt(_stack.Count - 1);
            var top = _stack[_stack.Count - 1];
            Transition(from, Get(top.id), top.args, TransitionKind.Pop);
            return true;
        }

        /// <summary>Clear the stack and show a new root screen.</summary>
        public void SetRoot(ScreenId id, object args = null)
        {
            if (_transitioning) { _pending = () => SetRoot(id, args); return; }
            var from = TopScreen();
            _stack.Clear();
            _stack.Add(new Entry { id = id, args = args });
            Transition(from, Get(id), args, TransitionKind.Fade);
        }

        /// <summary>Bottom navigation tab switch.</summary>
        public void SwitchTab(ScreenId tab)
        {
            if (_transitioning) return;
            if (_stack.Count == 1 && _stack[0].id == tab) return;
            SetRoot(tab, null);
        }

        /// <summary>Clear to Home and then open another screen above it.</summary>
        public void ResetToHomeThen(ScreenId id, object args = null)
        {
            if (_transitioning) { _pending = () => ResetToHomeThen(id, args); return; }
            var from = TopScreen();
            _stack.Clear();
            _stack.Add(new Entry { id = ScreenId.Home });
            _stack.Add(new Entry { id = id, args = args });
            Transition(from, Get(id), args, TransitionKind.Fade);
        }

        /// <summary>Android back press: modal -> screen override -> pop -> home tab. False = at the app root.</summary>
        public bool HandleBack()
        {
            if (Overlays.CloseTop()) return true;
            if (_transitioning) return true;
            var top = TopScreen();
            if (top != null && top.OnBack()) return true;
            if (Back()) return true;
            if (Current.HasValue && Current.Value != ScreenId.Home && Current.Value != ScreenId.Splash && Current.Value != ScreenId.Onboarding)
            {
                SwitchTab(ScreenId.Home);
                return true;
            }
            return false;
        }

        public void NotifyFocusRegained()
        {
            var top = TopScreen();
            if (top != null && top.gameObject.activeSelf) top.OnFocusRegained();
        }

        public void RefreshBottomNav()
        {
            var top = TopScreen();
            if (top != null) _nav.Select(top.Tab);
        }

        // ------------------------------------------------------------------ transitions

        enum TransitionKind { Push, Pop, Fade }

        ScreenBase TopScreen()
        {
            if (_stack.Count == 0) return null;
            ScreenBase s;
            return _screens.TryGetValue(_stack[_stack.Count - 1].id, out s) ? s : null;
        }

        void Transition(ScreenBase from, ScreenBase to, object args, TransitionKind kind)
        {
            // Mark busy before OnShow so navigation requested from inside OnShow is queued, not nested.
            _transitioning = true;
            Overlays.CloseAll();
            to.EnsureBuilt();
            to.gameObject.SetActive(true);
            to.transform.SetAsLastSibling();
            if (!to.HasOpaqueBackground) _root.SetAppBackgroundVisible(false);
            try { to.OnShow(args); }
            catch (Exception e) { Debug.LogException(e); }

            _nav.Select(to.Tab);
            _nav.SetVisible(to.ShowsBottomNav, true);
            if (ScreenChanged != null) ScreenChanged(to.Id);

            if (from == to)
            {
                // Same instance with new arguments: quick refresh animation only.
                to.Group.alpha = 0f;
                Animate(to, null, kind == TransitionKind.Pop ? -1f : 1f, true);
                return;
            }
            if (from != null)
            {
                try { from.OnHide(); }
                catch (Exception e) { Debug.LogException(e); }
            }
            if (kind == TransitionKind.Pop && from != null) from.transform.SetAsLastSibling();
            Animate(to, from, kind == TransitionKind.Push ? 1f : (kind == TransitionKind.Pop ? -1f : 0f), false);
        }

        void Animate(ScreenBase to, ScreenBase from, float direction, bool fadeOnly)
        {
            _transitioning = true;
            _root.BlockInput(true);
            float width = _root.CanvasRect.rect.width;
            var toRt = to.Root;
            var fromRt = from != null ? from.Root : null;
            bool slide = !fadeOnly && direction != 0f;
            float duration = slide ? PushDuration : FadeDuration;

            Tween.Run(duration, t =>
            {
                float e = Ease.OutCubic(t);
                if (slide)
                {
                    if (direction > 0f)
                    {
                        // push: new screen slides in from the right over the old one
                        toRt.anchoredPosition = new Vector2(Mathf.Lerp(width * 0.35f, 0f, e), 0f);
                        to.Group.alpha = Mathf.Clamp01(e * 1.6f);
                        if (fromRt != null) fromRt.anchoredPosition = new Vector2(Mathf.Lerp(0f, -width * 0.12f, e), 0f);
                    }
                    else
                    {
                        // pop: old screen slides out to the right revealing the previous one
                        toRt.anchoredPosition = new Vector2(Mathf.Lerp(-width * 0.12f, 0f, e), 0f);
                        to.Group.alpha = 1f;
                        if (fromRt != null)
                        {
                            fromRt.anchoredPosition = new Vector2(Mathf.Lerp(0f, width * 0.35f, e), 0f);
                            from.Group.alpha = 1f - Mathf.Clamp01(e * 1.4f);
                        }
                    }
                }
                else
                {
                    toRt.anchoredPosition = Vector2.zero;
                    to.Group.alpha = e;
                    if (fromRt != null) from.Group.alpha = 1f - e;
                }
            }, () =>
            {
                toRt.anchoredPosition = Vector2.zero;
                to.Group.alpha = 1f;
                if (from != null)
                {
                    from.Root.anchoredPosition = Vector2.zero;
                    from.Group.alpha = 1f;
                    from.gameObject.SetActive(false);
                }
                to.transform.SetAsLastSibling();
                _root.SetAppBackgroundVisible(to.HasOpaqueBackground);
                _transitioning = false;
                _root.BlockInput(false);
                if (_pending != null)
                {
                    var next = _pending;
                    _pending = null;
                    next();
                }
            });
        }
    }
}
