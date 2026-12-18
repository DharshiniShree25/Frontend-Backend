using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;
using UnityEngine.SpatialTracking;
using Unity.XR.CoreUtils;
using SCADNav.Core;
using SCADNav.Data;
using SCADNav.Managers;
using SCADNav.Navigation;

namespace SCADNav.CameraPreview
{
    /// <summary>
    /// ARCore camera and world-space route visuals, plus a 3D overlay fallback when ARCore is
    /// unavailable on a device. Renders floating 3D cyan chevron arrows, a floating destination pin,
    /// and an animated Hopper or Eleven guide walking alongside the student.
    /// </summary>
    public sealed class ARWorldGuide : MonoBehaviour
    {
        const float EstimatedEyeHeight = 1.35f;
        const float AutoPlaceDelaySeconds = 1.35f;
        const float FloatingChevronHeight = 0.56f;

        GameObject _rig, _floorRoot, _avatar, _beacon;
        Camera _camera, _previousMainCamera;
        XROrigin _origin;
        ARPlaneManager _planes;
        ARRaycastManager _raycasts;
        ARCameraManager _cameraManager;
        ARCameraBackground _cameraBackground;
        RenderTexture _overlayTexture;

        Shader _guideShader;
        Material _arrowMaterial;
        Material _arrowPulseMaterial;
        Material _beaconMaterial;
        readonly List<Material> _trackedMaterials = new List<Material>();
        readonly List<Transform> _arrowTransforms = new List<Transform>();
        readonly List<Renderer> _arrowRenderers = new List<Renderer>();
        readonly List<Vector3> _arrowBasePos = new List<Vector3>();
        readonly List<Vector3> _walkPath = new List<Vector3>();
        readonly List<int> _walkPathNodeIndices = new List<int>();
        readonly List<float> _walkCumulativeDistances = new List<float>();

        Transform _leftArm, _rightArm, _leftLeg, _rightLeg;
        string _guideName = "Eleven";
        float _startedAt;
        float _trackingStartedAt;
        Vector3 _lastTrackedCameraPosition;
        float _offPathSeconds, _backwardSeconds;
        bool _placed;
        bool _placedFromEstimate;
        bool _error;
        bool _fallbackOverlayMode;
        bool _hasCameraSample, _deviationRaised;
        bool _pathEndsAtFloorChange;
        bool _receivedCameraFrame;
        XRManagerSettings _xrManager;
        bool _startedXrSubsystems;

        bool _gyroEnabled;
        Quaternion _gyroBaseInverse = Quaternion.identity;
        bool _hasGyroBase;

        bool _avatarSmoothInit;
        float _fallbackVirtualProgress;
        int _lastSuggestedStep = -1;

        public bool IsReady { get { return _placed && !_error; } }
        public bool IsFallbackMode { get { return _fallbackOverlayMode; } }
        public Texture FallbackOverlayTexture { get { return _overlayTexture; } }

        public bool IsTracking
        {
            get
            {
                if (_fallbackOverlayMode) return _rig != null && !_error;
                return _rig != null && !_error && _receivedCameraFrame && _cameraBackground != null
                    && _cameraBackground.backgroundRenderingEnabled && ARSession.state == ARSessionState.SessionTracking;
            }
        }

        public bool HasError { get { return _error; } }
        public string Status { get; private set; } = "Starting ARCore…";
        public event Action RouteDeviationDetected;
        public event Action<int> AutoStepIndexChanged;

        public void Begin(string guideName)
        {
            Stop();
            _error = false;
            _placed = false;
            _placedFromEstimate = false;
            _fallbackOverlayMode = false;
            _guideName = guideName == "Hopper" ? "Hopper" : "Eleven";
            _hasCameraSample = false;
            _deviationRaised = false;
            _offPathSeconds = _backwardSeconds = 0f;
            _receivedCameraFrame = false;
            _trackingStartedAt = 0f;
            _lastSuggestedStep = -1;
            _fallbackVirtualProgress = 0f;
            Status = "Starting ARCore…";
            _startedAt = Time.unscaledTime;

            var generalSettings = XRGeneralSettings.Instance;
            _xrManager = generalSettings != null ? generalSettings.Manager : null;
            if (_xrManager == null)
            {
                Fail("ARCore is not configured. Enable the ARCore loader for Android in XR Plug-in Management.");
                return;
            }
            if (_xrManager.activeLoader == null)
                _xrManager.InitializeLoaderSync();
            if (_xrManager.activeLoader == null)
            {
                Fail("ARCore could not start on this device.");
                return;
            }
            _xrManager.StartSubsystems();
            _startedXrSubsystems = true;

            _previousMainCamera = UnityEngine.Camera.main;
            if (_previousMainCamera != null) _previousMainCamera.enabled = false;

            // Construct the AR rig inactive so XROrigin and ARCameraBackground see all references on Awake/OnEnable.
            _rig = new GameObject("ARCore Navigation Rig");
            _rig.SetActive(false);
            _rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            _rig.transform.localScale = Vector3.one;
            _rig.AddComponent<ARSession>();
            _origin = _rig.AddComponent<XROrigin>();

            var offsetGo = new GameObject("Camera Offset");
            offsetGo.transform.SetParent(_rig.transform, false);
            _origin.CameraFloorOffsetObject = offsetGo;
            _origin.RequestedTrackingOriginMode = XROrigin.TrackingOriginMode.Device;

            var cameraObject = new GameObject("AR Tracked Camera");
            cameraObject.transform.SetParent(offsetGo.transform, false);
            cameraObject.tag = "MainCamera";
            _camera = cameraObject.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            _camera.orthographic = false;
            _camera.rect = new Rect(0f, 0f, 1f, 1f);
            _camera.depth = 0f;
            _camera.targetTexture = null;
            _camera.targetDisplay = 0;
            _camera.fieldOfView = 60f;
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 100f;
            _camera.cullingMask = ~0;

            var poseDriver = cameraObject.AddComponent<TrackedPoseDriver>();
            poseDriver.SetPoseSource(TrackedPoseDriver.DeviceType.GenericXRDevice, TrackedPoseDriver.TrackedPose.ColorCamera);
            poseDriver.trackingType = TrackedPoseDriver.TrackingType.RotationAndPosition;
            poseDriver.updateType = TrackedPoseDriver.UpdateType.UpdateAndBeforeRender;

            _cameraManager = cameraObject.AddComponent<ARCameraManager>();
            _cameraManager.requestedFacingDirection = CameraFacingDirection.World;
            _cameraManager.requestedBackgroundRenderingMode = CameraBackgroundRenderingMode.BeforeOpaques;
            _cameraManager.frameReceived += OnCameraFrameReceived;
            _cameraBackground = cameraObject.AddComponent<ARCameraBackground>();
            _origin.Camera = _camera;

            _planes = _rig.AddComponent<ARPlaneManager>();
            _planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            _raycasts = _rig.AddComponent<ARRaycastManager>();
            _rig.AddComponent<ARAnchorManager>();

            CreateRigLight(_rig.transform);
            InitArrowMaterials();
            _rig.SetActive(true);
        }

        /// <summary>
        /// Renders floating 3D chevron arrows and the 3D Hopper/Eleven guide into a transparent RenderTexture
        /// so they composite cleanly over the Camera2/WebCam live preview when ARCore is unavailable.
        /// </summary>
        public void BeginFallback3DOverlay(string guideName)
        {
            Stop();
            _error = false;
            _placed = false;
            _placedFromEstimate = true;
            _fallbackOverlayMode = true;
            _guideName = guideName == "Hopper" ? "Hopper" : "Eleven";
            _startedAt = Time.unscaledTime;
            _trackingStartedAt = Time.unscaledTime;
            _lastSuggestedStep = -1;
            _fallbackVirtualProgress = 0f;
            Status = "Live Camera · 3D Guide Active";

            int rtW = Mathf.Clamp(Screen.width, 540, 1080);
            int rtH = Mathf.Clamp(Screen.height, 960, 2400);
            _overlayTexture = new RenderTexture(rtW, rtH, 16, RenderTextureFormat.ARGB32);
            _overlayTexture.name = "ARFallbackOverlayRT";
            _overlayTexture.Create();

            _rig = new GameObject("Camera 3D Overlay Rig");
            _rig.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            var cameraObject = new GameObject("3D Overlay Camera");
            cameraObject.transform.SetParent(_rig.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, EstimatedEyeHeight, 0f);
            cameraObject.transform.localRotation = Quaternion.identity;

            _camera = cameraObject.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            _camera.orthographic = false;
            _camera.fieldOfView = 58f;
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 100f;
            _camera.depth = 1f;
            _camera.targetTexture = _overlayTexture;

            if (SystemInfo.supportsGyroscope)
            {
                Input.gyro.enabled = true;
                _gyroEnabled = true;
                _hasGyroBase = false;
            }

            CreateRigLight(_rig.transform);
            InitArrowMaterials();
            PlaceEstimatedRouteAhead();
        }

        public void SetGuide(string guideName)
        {
            string normalized = guideName == "Hopper" ? "Hopper" : "Eleven";
            if (_guideName == normalized) return;
            _guideName = normalized;
            if (_placed && _floorRoot != null)
            {
                if (_avatar != null) Destroy(_avatar);
                _avatar = null;
                _avatarSmoothInit = false;
                _leftArm = _rightArm = _leftLeg = _rightLeg = null;
                CreateGuideAvatar();
            }
        }

        public void RealignRoute()
        {
            if (_rig == null || _camera == null || _error) return;
            ClearPlacedRoute();
            if (_fallbackOverlayMode)
            {
                _hasGyroBase = false;
                _fallbackVirtualProgress = 0f;
                _camera.transform.localPosition = new Vector3(0f, EstimatedEyeHeight, 0f);
                PlaceEstimatedRouteAhead();
            }
            else
            {
                _trackingStartedAt = Time.unscaledTime;
                if (!TryPlaceAtScreenPoints(null))
                    PlaceEstimatedRouteAhead();
            }
        }

        public void SyncToStep(int pathIndex)
        {
            if (!_fallbackOverlayMode || !_placed || _camera == null || _walkPath.Count < 2) return;
            for (int i = 0; i < _walkPathNodeIndices.Count; i++)
            {
                if (_walkPathNodeIndices[i] >= pathIndex)
                {
                    _fallbackVirtualProgress = _walkCumulativeDistances[i];
                    Vector3 dir;
                    Vector3 pos = PointAlongPath(_fallbackVirtualProgress, out dir);
                    _camera.transform.position = new Vector3(pos.x, _floorRoot.transform.position.y + EstimatedEyeHeight, pos.z);
                    return;
                }
            }
        }

        void ClearPlacedRoute()
        {
            if (_floorRoot != null) Destroy(_floorRoot);
            _floorRoot = null;
            _avatar = null;
            _beacon = null;
            _avatarSmoothInit = false;
            _arrowTransforms.Clear();
            _arrowRenderers.Clear();
            _arrowBasePos.Clear();
            _walkPath.Clear();
            _walkPathNodeIndices.Clear();
            _walkCumulativeDistances.Clear();
            _leftArm = _rightArm = _leftLeg = _rightLeg = null;
            _placed = false;
            _placedFromEstimate = false;
            _hasCameraSample = false;
            _deviationRaised = false;
            _offPathSeconds = _backwardSeconds = 0f;
            _lastSuggestedStep = -1;
        }

        public void Stop()
        {
            if (_cameraManager != null) _cameraManager.frameReceived -= OnCameraFrameReceived;
            if (_rig != null) _rig.SetActive(false);
            if (_rig != null) Destroy(_rig);
            _rig = null;
            _floorRoot = null;
            _avatar = null;
            _beacon = null;
            _camera = null;
            _origin = null;
            _planes = null;
            _raycasts = null;
            _cameraManager = null;
            _cameraBackground = null;
            _arrowTransforms.Clear();
            _arrowRenderers.Clear();
            _arrowBasePos.Clear();
            if (_overlayTexture != null)
            {
                _overlayTexture.Release();
                Destroy(_overlayTexture);
                _overlayTexture = null;
            }
            for (int i = 0; i < _trackedMaterials.Count; i++)
                if (_trackedMaterials[i] != null) Destroy(_trackedMaterials[i]);
            _trackedMaterials.Clear();
            _arrowMaterial = null;
            _arrowPulseMaterial = null;
            _beaconMaterial = null;
            if (_previousMainCamera != null) _previousMainCamera.enabled = true;
            _previousMainCamera = null;
            if (_xrManager != null && _startedXrSubsystems)
                _xrManager.StopSubsystems();
            _startedXrSubsystems = false;
            _xrManager = null;
            _walkPath.Clear();
            _walkPathNodeIndices.Clear();
            _walkCumulativeDistances.Clear();
            _leftArm = _rightArm = _leftLeg = _rightLeg = null;
            _placed = false;
            _placedFromEstimate = false;
            _fallbackOverlayMode = false;
            _receivedCameraFrame = false;
            _hasGyroBase = false;
            _gyroEnabled = false;
            _avatarSmoothInit = false;
        }

        void OnCameraFrameReceived(ARCameraFrameEventArgs args)
        {
            _receivedCameraFrame |= args.textures.Count > 0;
        }

        void OnDestroy() { Stop(); }

        void Update()
        {
            if (_rig == null || _error) return;

            if (_fallbackOverlayMode)
            {
                UpdateFallbackCameraPose();
                AnimateFloatingArrows();
                AnimateBeacon();
                AnimateAvatar();
                return;
            }

            if (ARSession.state == ARSessionState.Unsupported)
            {
                Fail("ARCore is not supported on this device.");
                return;
            }
            if (ARSession.state != ARSessionState.SessionTracking)
            {
                if (ARSession.state == ARSessionState.NeedsInstall)
                    Status = "Install Google Play Services for AR";
                else if (ARSession.state == ARSessionState.SessionInitializing)
                    Status = "Move phone slowly to start AR";
                else
                    Status = Time.unscaledTime - _startedAt > 12f
                        ? "ARCore is taking too long. Check camera permission and AR Services."
                        : "Starting ARCore…";
                if (Time.unscaledTime - _startedAt > 20f) Fail(Status);
                return;
            }
            if (_cameraManager == null || _cameraBackground == null)
            {
                Fail("AR camera feed could not be created.");
                return;
            }
            if (!_receivedCameraFrame || !_cameraBackground.backgroundRenderingEnabled || _cameraManager.cameraMaterial == null)
            {
                if (_trackingStartedAt <= 0f) _trackingStartedAt = Time.unscaledTime;
                if (Time.unscaledTime - _trackingStartedAt > 10f)
                    Fail("ARCore started but its live camera image is unavailable.");
                else
                    Status = "Waiting for the live AR camera image…";
                return;
            }
            if (_trackingStartedAt <= 0f) _trackingStartedAt = Time.unscaledTime;

            if (!_placed)
            {
                Status = "Scanning floor for 3D route…";
                Vector2? tap = null;
                if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
                    tap = Input.GetTouch(0).position;
                else if (Input.GetMouseButtonDown(0))
                    tap = Input.mousePosition;

                if (TryPlaceAtScreenPoints(tap)) return;

                if (tap.HasValue || Time.unscaledTime - _trackingStartedAt >= AutoPlaceDelaySeconds)
                    PlaceEstimatedRouteAhead();
                return;
            }

            if (_placedFromEstimate)
                TrySnapEstimatedFloorToPlane();

            Status = _guideName + " walking with you · AR active";
            AnimateFloatingArrows();
            AnimateBeacon();
            AnimateAvatar();
            UpdateAutoStep();
            DetectRouteDeviation();
        }

        void UpdateFallbackCameraPose()
        {
            if (_camera == null) return;
            if (!_gyroEnabled) return;
            Quaternion raw = Input.gyro.attitude;
            if (raw.x == 0f && raw.y == 0f && raw.z == 0f && raw.w == 0f) return;

            Quaternion converted = new Quaternion(raw.x, raw.y, -raw.z, -raw.w);
            Quaternion worldRot = Quaternion.Euler(90f, 0f, 0f) * converted;
            if (!_hasGyroBase)
            {
                Vector3 fwd = worldRot * Vector3.forward;
                fwd.y = 0f;
                float yaw = fwd.sqrMagnitude > 0.001f ? Quaternion.LookRotation(fwd.normalized, Vector3.up).eulerAngles.y : 0f;
                _gyroBaseInverse = Quaternion.Euler(0f, -yaw, 0f);
                _hasGyroBase = true;
            }
            _camera.transform.localRotation = _gyroBaseInverse * worldRot;
        }

        bool TryPlaceAtScreenPoints(Vector2? tapPoint)
        {
            if (_raycasts == null) return false;
            var hits = new List<ARRaycastHit>();
            const TrackableType types = TrackableType.PlaneWithinPolygon | TrackableType.PlaneEstimated;

            if (tapPoint.HasValue && _raycasts.Raycast(tapPoint.Value, hits, types) && hits.Count > 0)
                return PlaceRouteAtPose(hits[0].pose, hits[0].trackableId, false);

            var probes = new[]
            {
                new Vector2(Screen.width * 0.5f, Screen.height * 0.36f),
                new Vector2(Screen.width * 0.5f, Screen.height * 0.26f),
                new Vector2(Screen.width * 0.5f, Screen.height * 0.46f),
                new Vector2(Screen.width * 0.35f, Screen.height * 0.32f),
                new Vector2(Screen.width * 0.65f, Screen.height * 0.32f),
            };
            for (int i = 0; i < probes.Length; i++)
            {
                if (_raycasts.Raycast(probes[i], hits, types) && hits.Count > 0)
                    return PlaceRouteAtPose(hits[0].pose, hits[0].trackableId, false);
            }
            return false;
        }

        void PlaceEstimatedRouteAhead()
        {
            if (_camera == null) return;
            Vector3 forward = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 floorPos = new Vector3(_camera.transform.position.x, _camera.transform.position.y - EstimatedEyeHeight, _camera.transform.position.z)
                               + forward * 0.35f;
            PlaceRouteAtPose(new Pose(floorPos, Quaternion.LookRotation(forward, Vector3.up)), TrackableId.invalidId, true);
        }

        void TrySnapEstimatedFloorToPlane()
        {
            if (_raycasts == null || _floorRoot == null) return;
            var hits = new List<ARRaycastHit>();
            if (!_raycasts.Raycast(new Vector2(Screen.width * 0.5f, Screen.height * 0.35f), hits, TrackableType.PlaneWithinPolygon) || hits.Count == 0)
                return;

            float targetY = hits[0].pose.position.y + 0.018f;
            float dy = targetY - _floorRoot.transform.position.y;
            if (Mathf.Abs(dy) > 0.02f && Mathf.Abs(dy) < 2.2f)
            {
                _floorRoot.transform.position += new Vector3(0f, dy, 0f);
                for (int i = 0; i < _walkPath.Count; i++)
                    _walkPath[i] += new Vector3(0f, dy, 0f);
                for (int i = 0; i < _arrowBasePos.Count; i++)
                    _arrowBasePos[i] += new Vector3(0f, dy, 0f);
            }
            _placedFromEstimate = false;
        }

        bool PlaceRouteAtPose(Pose hitPose, TrackableId trackableId, bool estimated)
        {
            var session = AppManager.Navigation != null ? AppManager.Navigation.Current : null;
            if (session == null || !session.HasRoute || session.route.path.Count < 2)
            {
                Fail("Start navigation to a room or lab before placing 3D route arrows.");
                return false;
            }

            var route = session.route.path;
            MapNode start = route[0];
            int firstNext = -1;
            for (int i = 1; i < route.Count; i++)
            {
                if (route[i].floorId == start.floorId &&
                    (Mathf.Abs(route[i].x - start.x) > 0.05f || Mathf.Abs(route[i].y - start.y) > 0.05f))
                {
                    firstNext = i;
                    break;
                }
            }

            Vector3 cameraForward = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up);
            if (cameraForward.sqrMagnitude < 0.01f) cameraForward = Vector3.forward;
            cameraForward.Normalize();

            _floorRoot = new GameObject("AR Route On Detected Floor");
            if (!estimated && _planes != null && trackableId != TrackableId.invalidId)
            {
                var plane = _planes.GetPlane(trackableId);
                if (plane != null) _floorRoot.transform.SetParent(plane.transform, true);
            }
            else
            {
                _floorRoot.transform.SetParent(_rig.transform, true);
            }

            _walkPath.Clear();
            _walkPathNodeIndices.Clear();
            _walkCumulativeDistances.Clear();
            _pathEndsAtFloorChange = false;

            if (firstNext < 0)
            {
                _floorRoot.transform.SetPositionAndRotation(hitPose.position + Vector3.up * 0.018f, Quaternion.LookRotation(cameraForward, Vector3.up));
                AddWalkPoint(_floorRoot.transform.position, 0);
                AddWalkPoint(_floorRoot.transform.position + cameraForward * 4.5f, 0);
                _pathEndsAtFloorChange = true;
            }
            else
            {
                Vector3 mapDirection = MapVector(route[firstNext], start).normalized;
                Quaternion mapToWorld = Quaternion.FromToRotation(mapDirection, cameraForward);
                _floorRoot.transform.SetPositionAndRotation(hitPose.position + Vector3.up * 0.018f, mapToWorld);
                AddWalkPoint(_floorRoot.transform.position, 0);
                for (int i = 1; i < route.Count; i++)
                {
                    if (route[i].floorId != start.floorId) { _pathEndsAtFloorChange = true; break; }
                    Vector3 local = MapVector(route[i], start);
                    Vector3 world = _floorRoot.transform.TransformPoint(local);
                    AddWalkPoint(world, i);
                }
            }

            CreateFloatingChevrons();
            CreateDestinationBeacon();
            CreateGuideAvatar();
            _placed = true;
            _placedFromEstimate = estimated;
            return true;
        }

        void AddWalkPoint(Vector3 world, int routeNodeIndex)
        {
            float dist = 0f;
            if (_walkPath.Count > 0)
                dist = _walkCumulativeDistances[_walkCumulativeDistances.Count - 1]
                       + Vector3.ProjectOnPlane(world - _walkPath[_walkPath.Count - 1], Vector3.up).magnitude;
            _walkPath.Add(world);
            _walkPathNodeIndices.Add(routeNodeIndex);
            _walkCumulativeDistances.Add(dist);
        }

        void UpdateAutoStep()
        {
            if (_fallbackOverlayMode || _camera == null || _walkPath.Count < 2) return;
            var session = AppManager.Navigation != null ? AppManager.Navigation.Current : null;
            if (session == null || !session.HasRoute || session.route.steps.Count == 0) return;

            float nearestDistance, totalLength;
            Vector3 expectedDirection;
            float progress = FindNearestPathPosition(_camera.transform.position, out nearestDistance, out expectedDirection, out totalLength);
            if (nearestDistance > 3.0f) return;

            // Map current progress along _walkPath to the highest route pathIndex reached (+0.6m lookahead).
            int reachedNodeIndex = 0;
            for (int i = 0; i < _walkCumulativeDistances.Count; i++)
            {
                if (progress + 0.6f >= _walkCumulativeDistances[i])
                    reachedNodeIndex = _walkPathNodeIndices[i];
            }

            int bestStep = 0;
            for (int s = 0; s < session.route.steps.Count; s++)
            {
                var step = session.route.steps[s];
                if (step.floorId == session.route.path[0].floorId && step.pathIndex <= reachedNodeIndex)
                    bestStep = s;
            }

            if (bestStep > _lastSuggestedStep && bestStep > session.currentStep)
            {
                _lastSuggestedStep = bestStep;
                if (AutoStepIndexChanged != null) AutoStepIndexChanged(bestStep);
            }
        }

        void DetectRouteDeviation()
        {
            if (_fallbackOverlayMode || _camera == null || _walkPath.Count < 2 || _deviationRaised) return;
            Vector3 cameraPosition = _camera.transform.position;
            if (!_hasCameraSample)
            {
                _lastTrackedCameraPosition = cameraPosition;
                _hasCameraSample = true;
                return;
            }

            float dt = Mathf.Max(Time.unscaledDeltaTime, 0.001f);
            Vector3 movement = Vector3.ProjectOnPlane(cameraPosition - _lastTrackedCameraPosition, Vector3.up);
            _lastTrackedCameraPosition = cameraPosition;
            float speed = movement.magnitude / dt;
            if (speed < 0.22f)
            {
                _offPathSeconds = Mathf.Max(0f, _offPathSeconds - dt * 1.5f);
                _backwardSeconds = Mathf.Max(0f, _backwardSeconds - dt * 1.5f);
                return;
            }

            float nearestDistance, totalLength;
            Vector3 expectedDirection;
            float progress = FindNearestPathPosition(cameraPosition, out nearestDistance, out expectedDirection, out totalLength);
            if (_pathEndsAtFloorChange && progress >= totalLength - 2.5f)
            {
                _offPathSeconds = _backwardSeconds = 0f;
                return;
            }

            bool movingAwayFromRoute = nearestDistance > 2.8f;
            bool movingBackwards = expectedDirection.sqrMagnitude > 0.5f &&
                                   Vector3.Dot(movement.normalized, expectedDirection) < -0.55f;
            _offPathSeconds = movingAwayFromRoute ? _offPathSeconds + dt : Mathf.Max(0f, _offPathSeconds - dt * 2f);
            _backwardSeconds = movingBackwards ? _backwardSeconds + dt : Mathf.Max(0f, _backwardSeconds - dt * 2f);

            if (_offPathSeconds >= 4.0f || _backwardSeconds >= 3.0f)
            {
                _deviationRaised = true;
                Status = "Route may have changed · check your map";
                if (RouteDeviationDetected != null) RouteDeviationDetected();
            }
        }

        static Vector3 MapVector(MapNode node, MapNode origin)
        {
            return new Vector3(node.x - origin.x, 0f, -(node.y - origin.y));
        }

        void CreateFloatingChevrons()
        {
            _arrowTransforms.Clear();
            _arrowRenderers.Clear();
            _arrowBasePos.Clear();
            if (_walkPath.Count < 2) return;

            Mesh chevronMesh = FloatingChevronMesh();
            for (int segment = 0; segment < _walkPath.Count - 1; segment++)
            {
                Vector3 a = _walkPath[segment], b = _walkPath[segment + 1];
                Vector3 delta = b - a;
                float length = delta.magnitude;
                if (length < 0.15f) continue;
                Vector3 direction = delta / length;
                for (float d = 0.55f; d < length - 0.15f; d += 1.0f)
                    CreateFloatingChevron(a + direction * d, direction, chevronMesh);
            }
        }

        void CreateFloatingChevron(Vector3 groundPos, Vector3 direction, Mesh chevronMesh)
        {
            var chevron = new GameObject("Floating 3D AR Chevron");
            chevron.transform.SetParent(_floorRoot.transform, true);
            Vector3 worldPos = groundPos + Vector3.up * FloatingChevronHeight;
            chevron.transform.position = worldPos;
            // Upright floating chevron slightly tilted forward along the path (like the sample video)
            chevron.transform.rotation = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(22f, 0f, 0f);

            var filter = chevron.AddComponent<MeshFilter>();
            filter.sharedMesh = chevronMesh;
            var renderer = chevron.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = _arrowMaterial;

            _arrowTransforms.Add(chevron.transform);
            _arrowRenderers.Add(renderer);
            _arrowBasePos.Add(worldPos);
        }

        void AnimateFloatingArrows()
        {
            int count = _arrowTransforms.Count;
            if (count == 0 || _arrowMaterial == null || _arrowPulseMaterial == null) return;
            float t = Time.unscaledTime;
            float waveHead = (t * 4.2f) % count;

            for (int i = 0; i < count; i++)
            {
                var tr = _arrowTransforms[i];
                if (tr == null) continue;
                float bob = Mathf.Sin(t * 2.6f - i * 0.45f) * 0.045f;
                tr.position = _arrowBasePos[i] + Vector3.up * bob;

                float diff = Mathf.Abs(i - waveHead);
                if (diff > count * 0.5f) diff = count - diff;
                bool lit = diff <= 1.6f;
                var ren = _arrowRenderers[i];
                if (ren != null) ren.sharedMaterial = lit ? _arrowPulseMaterial : _arrowMaterial;
                float scale = lit ? 1.15f : 1.0f;
                tr.localScale = Vector3.one * scale;
            }
        }

        void CreateDestinationBeacon()
        {
            if (_walkPath.Count < 2) return;
            Vector3 endPos = _walkPath[_walkPath.Count - 1];
            _beacon = new GameObject("Floating Destination Beacon");
            _beacon.transform.SetParent(_floorRoot.transform, true);
            _beacon.transform.position = endPos + Vector3.up * 0.95f;

            var pin = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pin.name = "BeaconDiamond";
            pin.transform.SetParent(_beacon.transform, false);
            pin.transform.localPosition = Vector3.zero;
            pin.transform.localRotation = Quaternion.Euler(45f, 45f, 0f);
            pin.transform.localScale = new Vector3(0.24f, 0.24f, 0.24f);
            ApplyMaterial(pin, _beaconMaterial);

            var halo = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            halo.name = "BeaconFloorRing";
            halo.transform.SetParent(_beacon.transform, false);
            halo.transform.localPosition = new Vector3(0f, -0.92f, 0f);
            halo.transform.localScale = new Vector3(0.60f, 0.01f, 0.60f);
            ApplyMaterial(halo, _arrowPulseMaterial);
        }

        void AnimateBeacon()
        {
            if (_beacon == null || _walkPath.Count == 0) return;
            Vector3 endPos = _walkPath[_walkPath.Count - 1];
            float t = Time.unscaledTime;
            _beacon.transform.position = endPos + Vector3.up * (0.95f + Mathf.Sin(t * 2.4f) * 0.08f);
            if (_beacon.transform.childCount > 0)
                _beacon.transform.GetChild(0).Rotate(0f, 55f * Time.unscaledDeltaTime, 0f, Space.World);
        }

        void CreateGuideAvatar()
        {
            if (_walkPath.Count < 2) return;
            _avatar = new GameObject(_guideName + " 3D Guide");
            _avatar.transform.SetParent(_floorRoot.transform, true);
            Vector3 direction = (_walkPath[1] - _walkPath[0]).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            float dist = Mathf.Min(2.2f, Vector3.Distance(_walkPath[0], _walkPath[1]) * 0.65f);
            _avatar.transform.position = _walkPath[0] + direction * Mathf.Max(1.4f, dist) + side * 0.52f;
            _avatar.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            _avatarSmoothInit = false;

            if (!TryAttachCustomGuideModel(_avatar.transform, _guideName))
                BuildHumanoid(_avatar.transform, _guideName);
        }

        bool TryAttachCustomGuideModel(Transform root, string character)
        {
            GameObject prefab = Resources.Load<GameObject>("Models/Guides/" + character);
            if (prefab == null) prefab = Resources.Load<GameObject>("Models/Guides/" + character.ToLowerInvariant());
            if (prefab == null) return false;

            var accent = TrackMaterial(MakeMaterial(character == "Eleven"
                ? new Color(1f, 0.22f, 0.32f)
                : new Color(0.95f, 0.74f, 0.22f), true));
            Part(root, "GuideRing", PrimitiveType.Cylinder, new Vector3(0f, 0.008f, 0f), new Vector3(0.68f, 0.008f, 0.68f), accent);

            var model = Instantiate(prefab, root);
            model.name = character + "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            foreach (var col in model.GetComponentsInChildren<Collider>(true))
                Destroy(col);

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                Destroy(model);
                return false;
            }

            Bounds bounds = renderers[0].bounds;
            for (int i = 0; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
                var mats = renderers[i].sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null || mats[m].shader == null || !mats[m].shader.isSupported)
                        mats[m] = TrackMaterial(MakeMaterial(Color.white, false));
                }
                renderers[i].sharedMaterials = mats;
            }

            float height = Mathf.Max(bounds.size.y, 0.01f);
            float scale = 1.60f / height;
            model.transform.localScale = Vector3.one * scale;

            bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            Vector3 offset = new Vector3(
                root.position.x - bounds.center.x,
                root.position.y - bounds.min.y + 0.015f,
                root.position.z - bounds.center.z);
            model.transform.position += offset;
            return true;
        }

        void AnimateAvatar()
        {
            if (_avatar == null || _walkPath.Count < 2) return;
            float progress;
            float totalLength = 0f;
            if (_fallbackOverlayMode)
            {
                progress = _fallbackVirtualProgress;
                totalLength = _walkCumulativeDistances.Count > 0 ? _walkCumulativeDistances[_walkCumulativeDistances.Count - 1] : 0f;
            }
            else
            {
                float nearestDistance;
                Vector3 currentDirection;
                progress = FindNearestPathPosition(_camera.transform.position, out nearestDistance, out currentDirection, out totalLength);
            }

            Vector3 direction;
            float targetProgress = Mathf.Min(totalLength, progress + 2.2f);
            Vector3 ahead = PointAlongPath(targetProgress, out direction);
            if (direction.sqrMagnitude < 0.001f) direction = Vector3.forward;

            float t = Time.unscaledTime;
            float stride = Mathf.Sin(t * 6.5f);
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            Vector3 targetPos = ahead + side * 0.52f + Vector3.up * (0.02f + Mathf.Abs(stride) * 0.035f);
            Quaternion targetRot = Quaternion.LookRotation(direction, Vector3.up) * Quaternion.Euler(0f, 0f, stride * 2.2f);

            if (!_avatarSmoothInit)
            {
                _avatar.transform.position = targetPos;
                _avatar.transform.rotation = targetRot;
                _avatarSmoothInit = true;
            }
            else
            {
                float smooth = 1f - Mathf.Exp(-7f * Time.unscaledDeltaTime);
                _avatar.transform.position = Vector3.Lerp(_avatar.transform.position, targetPos, smooth);
                _avatar.transform.rotation = Quaternion.Slerp(_avatar.transform.rotation, targetRot, smooth);
            }

            if (_leftArm != null) _leftArm.localRotation = Quaternion.Euler(stride * 26f, 0, -10f);
            if (_rightArm != null) _rightArm.localRotation = Quaternion.Euler(-stride * 26f, 0, 10f);
            if (_leftLeg != null) _leftLeg.localRotation = Quaternion.Euler(-stride * 20f, 0, 0);
            if (_rightLeg != null) _rightLeg.localRotation = Quaternion.Euler(stride * 20f, 0, 0);
        }

        float FindNearestPathPosition(Vector3 worldPosition, out float nearestDistance, out Vector3 nearestDirection, out float totalLength)
        {
            float bestProgress = 0f;
            float walked = 0f;
            nearestDistance = float.MaxValue;
            nearestDirection = Vector3.forward;
            totalLength = 0f;
            Vector3 flatPosition = Vector3.ProjectOnPlane(worldPosition, Vector3.up);
            for (int i = 0; i < _walkPath.Count - 1; i++)
            {
                Vector3 a = _walkPath[i], b = _walkPath[i + 1];
                Vector3 segment = Vector3.ProjectOnPlane(b - a, Vector3.up);
                float length = segment.magnitude;
                if (length < 0.001f) continue;
                Vector3 direction = segment / length;
                float t = Mathf.Clamp01(Vector3.Dot(flatPosition - Vector3.ProjectOnPlane(a, Vector3.up), direction) / length);
                Vector3 nearest = a + direction * (length * t);
                float distance = Vector3.ProjectOnPlane(worldPosition - nearest, Vector3.up).magnitude;
                if (distance < nearestDistance)
                {
                    nearestDistance = distance;
                    nearestDirection = direction;
                    bestProgress = walked + length * t;
                }
                walked += length;
            }
            totalLength = walked;
            return bestProgress;
        }

        Vector3 PointAlongPath(float distance, out Vector3 direction)
        {
            direction = Vector3.forward;
            if (_walkPath.Count == 0) return Vector3.zero;
            for (int i = 0; i < _walkPath.Count - 1; i++)
            {
                Vector3 delta = Vector3.ProjectOnPlane(_walkPath[i + 1] - _walkPath[i], Vector3.up);
                float length = delta.magnitude;
                if (length < 0.001f) continue;
                direction = delta / length;
                if (distance <= length) return _walkPath[i] + direction * distance;
                distance -= length;
            }
            if (_walkPath.Count > 1)
                direction = Vector3.ProjectOnPlane(_walkPath[_walkPath.Count - 1] - _walkPath[_walkPath.Count - 2], Vector3.up).normalized;
            return _walkPath[_walkPath.Count - 1];
        }

        void BuildHumanoid(Transform root, string character)
        {
            bool eleven = character == "Eleven";
            var skin = TrackMaterial(MakeMaterial(new Color(0.88f, 0.64f, 0.49f), false));
            var coat = TrackMaterial(MakeMaterial(eleven ? new Color(0.82f, 0.12f, 0.22f) : new Color(0.32f, 0.40f, 0.24f), false));
            var pants = TrackMaterial(MakeMaterial(eleven ? new Color(0.14f, 0.22f, 0.38f) : new Color(0.18f, 0.16f, 0.14f), false));
            var hair = TrackMaterial(MakeMaterial(new Color(0.11f, 0.06f, 0.04f), false));
            var shirt = TrackMaterial(MakeMaterial(eleven ? new Color(0.95f, 0.66f, 0.68f) : new Color(0.76f, 0.68f, 0.44f), false));
            var shoe = TrackMaterial(MakeMaterial(new Color(0.08f, 0.07f, 0.07f), false));
            var accent = TrackMaterial(MakeMaterial(eleven ? new Color(1f, 0.22f, 0.32f) : new Color(0.95f, 0.74f, 0.22f), true));

            Part(root, "GuideRing", PrimitiveType.Cylinder, new Vector3(0f, 0.008f, 0f), new Vector3(0.68f, 0.008f, 0.68f), accent);
            _leftLeg = Part(root, "Left leg", PrimitiveType.Capsule, new Vector3(-0.12f, 0.36f, 0f), new Vector3(0.13f, 0.36f, 0.13f), pants);
            _rightLeg = Part(root, "Right leg", PrimitiveType.Capsule, new Vector3(0.12f, 0.36f, 0f), new Vector3(0.13f, 0.36f, 0.13f), pants);
            Part(root, "Left shoe", PrimitiveType.Cube, new Vector3(-0.12f, 0.05f, 0.05f), new Vector3(0.17f, 0.09f, 0.26f), shoe);
            Part(root, "Right shoe", PrimitiveType.Cube, new Vector3(0.12f, 0.05f, 0.05f), new Vector3(0.17f, 0.09f, 0.26f), shoe);
            Part(root, "Coat", PrimitiveType.Capsule, new Vector3(0f, 0.92f, 0f), new Vector3(0.44f, 0.46f, 0.26f), coat);
            Part(root, "Shirt", PrimitiveType.Capsule, new Vector3(0f, 0.96f, 0.12f), new Vector3(0.24f, 0.35f, 0.09f), shirt);
            _leftArm = Part(root, "Left arm", PrimitiveType.Capsule, new Vector3(-0.29f, 0.94f, 0f), new Vector3(0.12f, 0.33f, 0.12f), coat, new Vector3(0, 0, -10));
            _rightArm = Part(root, "Right arm", PrimitiveType.Capsule, new Vector3(0.29f, 0.94f, 0f), new Vector3(0.12f, 0.33f, 0.12f), coat, new Vector3(0, 0, 10));
            Part(_leftArm, "Left hand", PrimitiveType.Sphere, new Vector3(0f, -0.88f, 0f), new Vector3(0.82f, 0.32f, 0.82f), skin);
            Part(_rightArm, "Right hand", PrimitiveType.Sphere, new Vector3(0f, -0.88f, 0f), new Vector3(0.82f, 0.32f, 0.82f), skin);
            Part(root, "Head", PrimitiveType.Sphere, new Vector3(0f, 1.56f, 0f), new Vector3(0.28f, 0.30f, 0.26f), skin);
            Part(root, "EyeL", PrimitiveType.Sphere, new Vector3(-0.055f, 1.58f, 0.125f), new Vector3(0.036f, 0.036f, 0.025f), hair);
            Part(root, "EyeR", PrimitiveType.Sphere, new Vector3(0.055f, 1.58f, 0.125f), new Vector3(0.036f, 0.036f, 0.025f), hair);

            if (eleven)
            {
                Part(root, "HairCrown", PrimitiveType.Sphere, new Vector3(0f, 1.66f, -0.02f), new Vector3(0.32f, 0.24f, 0.30f), hair);
                Part(root, "HairLeft", PrimitiveType.Capsule, new Vector3(-0.14f, 1.54f, -0.01f), new Vector3(0.10f, 0.16f, 0.14f), hair);
                Part(root, "HairRight", PrimitiveType.Capsule, new Vector3(0.14f, 1.54f, -0.01f), new Vector3(0.10f, 0.16f, 0.14f), hair);
                Part(root, "DressHem", PrimitiveType.Cylinder, new Vector3(0f, 0.60f, 0f), new Vector3(0.46f, 0.07f, 0.32f), shirt);
            }
            else
            {
                Part(root, "Hair", PrimitiveType.Sphere, new Vector3(0f, 1.67f, -0.02f), new Vector3(0.29f, 0.14f, 0.26f), hair);
                Part(root, "Mustache", PrimitiveType.Cube, new Vector3(0f, 1.50f, 0.130f), new Vector3(0.11f, 0.03f, 0.03f), hair);
                var hatBrim = TrackMaterial(MakeMaterial(new Color(0.28f, 0.24f, 0.14f), false));
                var hatCrown = TrackMaterial(MakeMaterial(new Color(0.40f, 0.34f, 0.20f), false));
                Part(root, "HopperHatBrim", PrimitiveType.Cylinder, new Vector3(0f, 1.72f, 0f), new Vector3(0.44f, 0.015f, 0.44f), hatBrim);
                Part(root, "HopperHatCrown", PrimitiveType.Cylinder, new Vector3(0f, 1.79f, 0f), new Vector3(0.26f, 0.07f, 0.26f), hatCrown);
                Part(root, "SheriffBadge", PrimitiveType.Cube, new Vector3(0.11f, 1.06f, 0.14f), new Vector3(0.06f, 0.07f, 0.025f), accent);
            }
        }

        void InitArrowMaterials()
        {
            _arrowMaterial = TrackMaterial(MakeMaterial(new Color(0.08f, 0.78f, 1f, 1f), true, 0.38f));
            _arrowPulseMaterial = TrackMaterial(MakeMaterial(new Color(0.45f, 0.94f, 1f, 1f), true, 0.65f));
            _beaconMaterial = TrackMaterial(MakeMaterial(new Color(0.12f, 0.85f, 1f, 1f), true, 0.55f));
        }

        static void CreateRigLight(Transform parent)
        {
            var lightGo = new GameObject("AR Guide Light");
            lightGo.transform.SetParent(parent, false);
            lightGo.transform.rotation = Quaternion.Euler(48f, -25f, 0f);
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.05f;
            light.color = Color.white;
        }

        Material TrackMaterial(Material material)
        {
            if (material != null) _trackedMaterials.Add(material);
            return material;
        }

        static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localScale = scale;
            if (euler.HasValue) part.transform.localEulerAngles = euler.Value;
            var collider = part.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = part.GetComponent<Renderer>();
            if (renderer != null && mat != null) renderer.sharedMaterial = mat;
            return part.transform;
        }

        /// <summary>
        /// Extruded upright 3D chevron arrow pointing along +Z (inspired by floating AR navigation chevrons).
        /// </summary>
        static Mesh FloatingChevronMesh()
        {
            var mesh = new Mesh { name = "Floating 3D Chevron" };
            const float halfW = 0.24f;
            const float halfH = 0.14f;
            const float thick = 0.055f;
            const float tipZ = 0.13f;
            const float tailZ = -0.09f;
            const float innerZ = 0.02f;

            // Front (6 verts) and back (6 verts) of a V-chevron lying vertically in XY with tip forward (+Z)
            var v = new Vector3[]
            {
                // Front face (+thick/2 along Z) -> 0..5
                new Vector3(0f,      halfH,        tipZ),          // 0 top-outer tip
                new Vector3(halfW,  -halfH * 0.3f, tailZ),         // 1 right wing outer
                new Vector3(halfW * 0.68f, -halfH, tailZ - 0.03f), // 2 right wing bottom
                new Vector3(0f,      0.01f,        innerZ),        // 3 inner apex
                new Vector3(-halfW * 0.68f,-halfH, tailZ - 0.03f), // 4 left wing bottom
                new Vector3(-halfW, -halfH * 0.3f, tailZ),         // 5 left wing outer

                // Back face (-thick along Z) -> 6..11
                new Vector3(0f,      halfH,        tipZ - thick),
                new Vector3(halfW,  -halfH * 0.3f, tailZ - thick),
                new Vector3(halfW * 0.68f, -halfH, tailZ - 0.03f - thick),
                new Vector3(0f,      0.01f,        innerZ - thick),
                new Vector3(-halfW * 0.68f,-halfH, tailZ - 0.03f - thick),
                new Vector3(-halfW, -halfH * 0.3f, tailZ - thick),
            };

            var tris = new List<int>
            {
                // Front
                0, 1, 2,  0, 2, 3,  0, 3, 4,  0, 4, 5,
                // Back
                6, 8, 7,  6, 9, 8,  6, 10, 9, 6, 11, 10
            };
            // Perimeter side walls
            for (int i = 0; i < 6; i++)
            {
                int ni = (i + 1) % 6;
                tris.Add(i); tris.Add(ni); tris.Add(ni + 6);
                tris.Add(i); tris.Add(ni + 6); tris.Add(i + 6);
            }

            mesh.vertices = v;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            return mesh;
        }

        Material MakeMaterial(Color color, bool glow, float glowStrength = 0.45f)
        {
            if (_guideShader == null)
            {
                _guideShader = Resources.Load<Shader>("Shaders/ARGuide");
                if (_guideShader == null) _guideShader = Shader.Find("SCADNav/ARGuide");
                if (_guideShader == null) _guideShader = Shader.Find("Legacy Shaders/Diffuse");
                if (_guideShader == null) _guideShader = Shader.Find("Sprites/Default");
            }
            var material = new Material(_guideShader) { color = color };
            if (material.HasProperty("_EmissionColor"))
                material.SetColor("_EmissionColor", glow ? color * glowStrength : color * 0.08f);
            return material;
        }

        static void ApplyMaterial(GameObject go, Material material)
        {
            var collider = go.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
        }

        void Fail(string message)
        {
            _error = true;
            Status = message;
        }
    }
}
