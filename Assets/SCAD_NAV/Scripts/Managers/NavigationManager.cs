using System;
using SCADNav.Core;
using SCADNav.Data;
using SCADNav.Navigation;
using SCADNav.UI.Screens;

namespace SCADNav.Managers
{
    /// <summary>The navigation currently being previewed / followed.</summary>
    public class NavigationSession
    {
        public Destination destination;
        public StartPoint start;
        public RouteMode mode;
        public RouteResult route;
        public int currentStep;
        public bool recordedInHistory;

        public bool HasRoute { get { return route != null && route.found; } }

        public RouteStep CurrentStep
        {
            get
            {
                if (!HasRoute || route.steps.Count == 0) return null;
                int i = Math.Max(0, Math.Min(currentStep, route.steps.Count - 1));
                return route.steps[i];
            }
        }
    }

    /// <summary>
    /// Owns the active navigation session and the "Start Navigation" flow:
    /// route -> history entry -> camera permission -> live rear-camera screen.
    /// </summary>
    public class NavigationManager
    {
        readonly MapManager _map;
        readonly SettingsManager _settings;
        readonly HistoryManager _history;

        public NavigationSession Current { get; private set; }
        public event Action SessionChanged;

        public NavigationManager(MapManager map, SettingsManager settings, HistoryManager history)
        {
            _map = map;
            _settings = settings;
            _history = history;
        }

        public StartPoint CurrentStartPoint { get { return _map.GetStartPoint(_settings.StartPointId); } }

        public void SetStartPoint(string startPointId)
        {
            _settings.StartPointId = startPointId;
            if (Current != null && Current.destination != null) Prepare(Current.destination, Current.mode);
        }

        /// <summary>Computes (or re-computes) the route to a destination and makes it the active session.</summary>
        public NavigationSession Prepare(Destination destination, RouteMode mode)
        {
            var start = CurrentStartPoint;
            var session = new NavigationSession
            {
                destination = destination,
                start = start,
                mode = mode,
                route = _map.Route(start, destination, mode)
            };
            // Step-free fallback: if no step-free route exists, keep the result so the UI can explain why.
            Current = session;
            if (SessionChanged != null) SessionChanged();
            return session;
        }

        public NavigationSession Prepare(Destination destination)
        {
            return Prepare(destination, _settings.PreferredRouteMode);
        }

        /// <summary>
        /// "Start AR Navigation": records the navigation in history, then opens the live rear camera
        /// (via the permission screen when the camera permission has not been granted yet).
        /// </summary>
        public void StartCameraNavigation(Destination destination)
        {
            if (destination == null) return;
            if (Current == null || Current.destination != destination) Prepare(destination);
            var s = Current;
            if (!s.recordedInHistory)
            {
                _history.Add(destination.id, s.start != null ? s.start.id : "",
                    s.HasRoute ? s.route.distanceMeters : 0f, s.HasRoute ? s.route.durationSeconds : 0f);
                s.recordedInHistory = true;
            }
            s.currentStep = 0;
            AppManager.Haptics.Tap();

            if (AppManager.Permissions.HasCamera)
                AppManager.Screens.Push(ScreenId.Camera, destination);
            else
                AppManager.Screens.Push(ScreenId.Permission, new PermissionScreen.Args
                {
                    onGranted = () => AppManager.Screens.Replace(ScreenId.Camera, destination)
                });
        }

        public void StepForward()
        {
            if (Current == null || !Current.HasRoute) return;
            Current.currentStep = Math.Min(Current.currentStep + 1, Current.route.steps.Count - 1);
            if (SessionChanged != null) SessionChanged();
        }

        public void StepBack()
        {
            if (Current == null || !Current.HasRoute) return;
            Current.currentStep = Math.Max(Current.currentStep - 1, 0);
            if (SessionChanged != null) SessionChanged();
        }

        public void Clear()
        {
            Current = null;
            if (SessionChanged != null) SessionChanged();
        }
    }
}
