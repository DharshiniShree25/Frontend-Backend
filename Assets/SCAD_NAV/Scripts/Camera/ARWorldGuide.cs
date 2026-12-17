using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;
using Unity.XR.CoreUtils;
using SCADNav.Core;
using SCADNav.Data;
using SCADNav.Managers;
using SCADNav.Navigation;

namespace SCADNav.CameraPreview
{
    /// <summary>
    /// ARCore camera and world-space route visuals. The route is aligned to the direction the user
    /// is facing at the selected start landmark; floor geometry is tracked by ARCore plane tracking.
    /// </summary>
    public sealed class ARWorldGuide : MonoBehaviour
    {
        GameObject _rig, _floorRoot, _avatar;
        Camera _camera, _previousMainCamera;
        XROrigin _origin;
        ARPlaneManager _planes;
        ARRaycastManager _raycasts;
        ARCameraManager _cameraManager;
        ARCameraBackground _cameraBackground;
        Material _arrowMaterial;
        readonly List<Material> _avatarMaterials = new List<Material>();
        List<Vector3> _walkPath = new List<Vector3>();
        Transform _leftArm, _rightArm, _leftLeg, _rightLeg;
        string _guideName;
        float _startedAt;
        Vector3 _lastTrackedCameraPosition;
        float _offPathSeconds, _backwardSeconds;
        bool _placed;
        bool _error;
        bool _hasCameraSample, _deviationRaised;
        bool _pathEndsAtFloorChange;
        bool _receivedCameraFrame;
        float _trackingStartedAt;
        XRManagerSettings _xrManager;
        bool _startedXrSubsystems;

        public bool IsReady { get { return _placed && !_error; } }
        public bool IsTracking { get { return _rig != null && !_error && _receivedCameraFrame && ARSession.state == ARSessionState.SessionTracking; } }
        public bool HasError { get { return _error; } }
        public string Status { get; private set; } = "Starting ARCore…";
        public event Action RouteDeviationDetected;

        public void Begin(string guideName)
        {
            Stop();
            _error = false;
            _placed = false;
            _guideName = guideName == "Hopper" ? "Hopper" : "Eleven";
            _hasCameraSample = false;
            _deviationRaised = false;
            _offPathSeconds = _backwardSeconds = 0f;
            _receivedCameraFrame = false;
            _trackingStartedAt = 0f;
            Status = "Starting ARCore…";
            _startedAt = Time.unscaledTime;

            // XR auto-loading is disabled so the app does not claim the camera until
            // the user opens AR navigation. Start the configured Android loader here.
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
                Fail("ARCore could not start. Check Android XR Plug-in Management and Google Play Services for AR.");
                return;
            }
            _xrManager.StartSubsystems();
            _startedXrSubsystems = true;

            _previousMainCamera = UnityEngine.Camera.main;
            if (_previousMainCamera != null) _previousMainCamera.enabled = false;

            _rig = new GameObject("ARCore Navigation Rig");
            _rig.transform.SetParent(transform, false);
            _rig.AddComponent<ARSession>();
            _origin = _rig.AddComponent<XROrigin>();

            var cameraObject = new GameObject("AR Tracked Camera");
            cameraObject.transform.SetParent(_rig.transform, false);
            cameraObject.tag = "MainCamera";
            _camera = cameraObject.AddComponent<Camera>();
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.black;
            _camera.orthographic = false;
            _camera.fieldOfView = 60f;
            _camera.nearClipPlane = 0.05f;
            _camera.farClipPlane = 100f;
            _camera.cullingMask = ~0;
            _cameraManager = cameraObject.AddComponent<ARCameraManager>();
            _cameraManager.frameReceived += OnCameraFrameReceived;
            _cameraBackground = cameraObject.AddComponent<ARCameraBackground>();
            _origin.Camera = _camera;

            _planes = _rig.AddComponent<ARPlaneManager>();
            _planes.requestedDetectionMode = PlaneDetectionMode.Horizontal;
            _raycasts = _rig.AddComponent<ARRaycastManager>();
            _rig.AddComponent<ARAnchorManager>();
            _arrowMaterial = MakeMaterial(new Color(0.10f, 0.78f, 1f, 0.96f), true);
        }

        public void Stop()
        {
            // Disable AR Foundation managers before stopping their provider so their
            // OnDisable callbacks never try to stop an uninitialized subsystem.
            if (_cameraManager != null) _cameraManager.frameReceived -= OnCameraFrameReceived;
            if (_rig != null) _rig.SetActive(false);
            if (_rig != null) Destroy(_rig);
            _rig = null;
            _floorRoot = null;
            _avatar = null;
            _camera = null;
            _origin = null;
            _planes = null;
            _raycasts = null;
            _cameraManager = null;
            _cameraBackground = null;
            if (_arrowMaterial != null) Destroy(_arrowMaterial);
            _arrowMaterial = null;
            for (int i = 0; i < _avatarMaterials.Count; i++)
                if (_avatarMaterials[i] != null) Destroy(_avatarMaterials[i]);
            _avatarMaterials.Clear();
            if (_previousMainCamera != null) _previousMainCamera.enabled = true;
            _previousMainCamera = null;
            if (_xrManager != null && _startedXrSubsystems)
                _xrManager.StopSubsystems();
            _startedXrSubsystems = false;
            _xrManager = null;
            _walkPath.Clear();
            _leftArm = _rightArm = _leftLeg = _rightLeg = null;
            _placed = false;
            _receivedCameraFrame = false;
        }

        void OnCameraFrameReceived(ARCameraFrameEventArgs args)
        {
            _receivedCameraFrame = true;
        }

        void OnDestroy() { Stop(); }

        void Update()
        {
            if (_rig == null || _error) return;
            if (ARSession.state == ARSessionState.Unsupported)
            {
                Fail("ARCore is unavailable. Check camera permission and Google Play Services for AR.");
                return;
            }
            if (ARSession.state != ARSessionState.SessionTracking)
            {
                if (ARSession.state == ARSessionState.NeedsInstall)
                    Status = "Install Google Play Services for AR";
                else if (ARSession.state == ARSessionState.SessionInitializing)
                    Status = "Move phone slowly to start AR";
                else
                    Status = Time.unscaledTime - _startedAt > 18f
                        ? "ARCore is taking too long. Check its installation and camera permission."
                        : "Starting ARCore…";
                if (Time.unscaledTime - _startedAt > 35f) Fail(Status);
                return;
            }
            if (_cameraManager == null || _cameraBackground == null)
            {
                Fail("AR camera feed could not be created. Check camera permission and ARCore installation.");
                return;
            }
            if (!_receivedCameraFrame)
            {
                if (_trackingStartedAt <= 0f) _trackingStartedAt = Time.unscaledTime;
                if (Time.unscaledTime - _trackingStartedAt > 15f)
                    Fail("ARCore is tracking but no camera frames are arriving. Check Android camera permission and close other camera apps.");
                else
                    Status = "Waiting for AR camera feed…";
                return;
            }
            _trackingStartedAt = Time.unscaledTime;
            if (!_placed)
            {
                Status = "Sweep the floor slowly to place route";
                TryPlaceRouteOnFloor();
                return;
            }
            Status = "AR tracking · route placed";
            AnimateAvatar();
            DetectRouteDeviation();
        }

        void DetectRouteDeviation()
        {
            if (_camera == null || _walkPath.Count < 2 || _deviationRaised) return;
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
                return; // Don't call the stair/lift transition itself a wrong turn.
            }

            bool movingAwayFromRoute = nearestDistance > 2.8f;
            bool movingBackwards = expectedDirection.sqrMagnitude > 0.5f &&
                                   Vector3.Dot(movement.normalized, expectedDirection) < -0.55f;
            _offPathSeconds = movingAwayFromRoute ? _offPathSeconds + dt : Mathf.Max(0f, _offPathSeconds - dt * 2f);
            _backwardSeconds = movingBackwards ? _backwardSeconds + dt : Mathf.Max(0f, _backwardSeconds - dt * 2f);

            // This is a local AR pose estimate against the supplied schematic, not campus-wide positioning.
            // Require sustained movement to avoid reacting to a user simply looking around.
            if (_offPathSeconds >= 4.0f || _backwardSeconds >= 3.0f)
            {
                _deviationRaised = true;
                Status = "Route may have changed · check your map";
                if (RouteDeviationDetected != null) RouteDeviationDetected();
            }
        }

        void TryPlaceRouteOnFloor()
        {
            var hits = new List<ARRaycastHit>();
            var point = new Vector2(Screen.width * 0.5f, Screen.height * 0.38f);
            if (!_raycasts.Raycast(point, hits, TrackableType.PlaneWithinPolygon) || hits.Count == 0) return;

            var session = SCADNav.Core.AppManager.Navigation != null ? SCADNav.Core.AppManager.Navigation.Current : null;
            if (session == null || !session.HasRoute || session.route.path.Count < 2)
            {
                Fail("Start navigation to a room or lab before placing 3D route arrows.");
                return;
            }

            var route = session.route.path;
            MapNode start = route[0];
            int firstNext = -1;
            for (int i = 1; i < session.route.path.Count; i++)
            {
                if (route[i].floorId == start.floorId &&
                    (Mathf.Abs(route[i].x - start.x) > 0.05f || Mathf.Abs(route[i].y - start.y) > 0.05f))
                { firstNext = i; break; }
            }
            if (firstNext < 0)
            {
                Fail("The route starts on another floor. Re-select your current floor and start landmark.");
                return;
            }

            Vector3 mapDirection = MapVector(route[firstNext], start).normalized;
            Vector3 cameraForward = Vector3.ProjectOnPlane(_camera.transform.forward, Vector3.up).normalized;
            if (cameraForward.sqrMagnitude < 0.01f) cameraForward = Vector3.forward;
            Quaternion mapToWorld = Quaternion.FromToRotation(mapDirection, cameraForward);
            Pose hitPose = hits[0].pose;
            _floorRoot = new GameObject("AR Route On Detected Floor");
            var plane = _planes.GetPlane(hits[0].trackableId);
            if (plane != null) _floorRoot.transform.SetParent(plane.transform, true);
            _floorRoot.transform.SetPositionAndRotation(hitPose.position + Vector3.up * 0.018f, mapToWorld);

            _walkPath.Clear();
            _pathEndsAtFloorChange = false;
            float walked = 0f;
            _walkPath.Add(_floorRoot.transform.position);
            for (int i = 1; i < session.route.path.Count; i++)
            {
                if (route[i].floorId != start.floorId) { _pathEndsAtFloorChange = true; break; }
                Vector3 local = MapVector(route[i], start);
                Vector3 world = _floorRoot.transform.TransformPoint(local);
                if (_walkPath.Count > 0) walked += Vector3.Distance(_walkPath[_walkPath.Count - 1], world);
                _walkPath.Add(world);
            }
            CreateFloorArrows();
            CreateGuideAvatar();
            _placed = true;
        }

        static Vector3 MapVector(MapNode node, MapNode origin)
        {
            return new Vector3(node.x - origin.x, 0f, -(node.y - origin.y));
        }

        void CreateFloorArrows()
        {
            if (_walkPath.Count < 2) return;
            for (int segment = 0; segment < _walkPath.Count - 1; segment++)
            {
                Vector3 a = _walkPath[segment], b = _walkPath[segment + 1];
                Vector3 delta = b - a;
                float length = delta.magnitude;
                if (length < 0.1f) continue;
                Vector3 direction = delta / length;
                for (float d = 0.7f; d < length; d += 1.25f)
                    CreateArrow(a + direction * d, direction);
            }
        }

        void CreateArrow(Vector3 position, Vector3 direction)
        {
            var arrow = new GameObject("3D Floor Direction Arrow");
            arrow.transform.SetParent(_floorRoot.transform, true);
            arrow.transform.position = position + Vector3.up * 0.012f;
            arrow.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);

            var shaft = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shaft.name = "Arrow shaft";
            shaft.transform.SetParent(arrow.transform, false);
            shaft.transform.localPosition = new Vector3(0, 0, 0.20f);
            shaft.transform.localScale = new Vector3(0.13f, 0.025f, 0.45f);
            ApplyGlow(shaft, _arrowMaterial);

            var tip = new GameObject("Arrow head");
            tip.transform.SetParent(arrow.transform, false);
            var filter = tip.AddComponent<MeshFilter>();
            var renderer = tip.AddComponent<MeshRenderer>();
            filter.mesh = TriangleArrowHead();
            renderer.sharedMaterial = _arrowMaterial;
            tip.transform.localPosition = new Vector3(0, 0.018f, 0.12f);
        }

        void CreateGuideAvatar()
        {
            if (_walkPath.Count < 2) return;
            _avatar = new GameObject(_guideName + " 3D Guide");
            _avatar.transform.SetParent(_floorRoot.transform, true);
            Vector3 direction = (_walkPath[1] - _walkPath[0]).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            _avatar.transform.position = _walkPath[0] + direction * 2.1f + side * 0.48f;
            _avatar.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            BuildHumanoid(_avatar.transform, _guideName);
        }

        void AnimateAvatar()
        {
            if (_avatar == null || _walkPath.Count < 2) return;
            float progress, nearestDistance, totalLength;
            Vector3 currentDirection;
            progress = FindNearestPathPosition(_camera.transform.position, out nearestDistance, out currentDirection, out totalLength);
            Vector3 direction;
            // Keep the guide a couple of metres ahead of the tracked camera and follow route bends.
            Vector3 ahead = PointAlongPath(Mathf.Min(totalLength, progress + 2.0f), out direction);
            float stride = Mathf.Sin(Time.unscaledTime * 6.5f);
            Vector3 side = Vector3.Cross(Vector3.up, direction).normalized;
            _avatar.transform.position = ahead + side * 0.48f + Vector3.up * 0.025f;
            _avatar.transform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            if (_leftArm != null) _leftArm.localRotation = Quaternion.Euler(stride * 24f, 0, 0);
            if (_rightArm != null) _rightArm.localRotation = Quaternion.Euler(-stride * 24f, 0, 0);
            if (_leftLeg != null) _leftLeg.localRotation = Quaternion.Euler(-stride * 18f, 0, 0);
            if (_rightLeg != null) _rightLeg.localRotation = Quaternion.Euler(stride * 18f, 0, 0);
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
            var skin = TrackMaterial(MakeMaterial(new Color(0.83f, 0.58f, 0.43f), false));
            var coat = TrackMaterial(MakeMaterial(eleven ? new Color(0.67f, 0.08f, 0.13f) : new Color(0.25f, 0.34f, 0.21f), false));
            var pants = TrackMaterial(MakeMaterial(eleven ? new Color(0.12f, 0.19f, 0.32f) : new Color(0.16f, 0.15f, 0.14f), false));
            var hair = TrackMaterial(MakeMaterial(new Color(0.10f, 0.055f, 0.04f), false));
            var shirt = TrackMaterial(MakeMaterial(eleven ? new Color(0.85f, 0.63f, 0.56f) : new Color(0.68f, 0.62f, 0.42f), false));
            Part(root, "Coat", PrimitiveType.Capsule, new Vector3(0, 0.92f, 0), new Vector3(0.43f, 0.47f, 0.25f), coat);
            Part(root, "Shirt", PrimitiveType.Capsule, new Vector3(0, 0.96f, 0.13f), new Vector3(0.24f, 0.36f, 0.08f), shirt);
            Part(root, "Head", PrimitiveType.Sphere, new Vector3(0, 1.58f, 0), new Vector3(0.27f, 0.30f, 0.25f), skin);
            _leftLeg = Part(root, "Left leg", PrimitiveType.Capsule, new Vector3(-0.12f, 0.36f, 0), new Vector3(0.12f, 0.37f, 0.13f), pants);
            _rightLeg = Part(root, "Right leg", PrimitiveType.Capsule, new Vector3(0.12f, 0.36f, 0), new Vector3(0.12f, 0.37f, 0.13f), pants);
            _leftArm = Part(root, "Left arm", PrimitiveType.Capsule, new Vector3(-0.29f, 0.95f, 0), new Vector3(0.11f, 0.34f, 0.12f), coat, new Vector3(0, 0, -12));
            _rightArm = Part(root, "Right arm", PrimitiveType.Capsule, new Vector3(0.29f, 0.95f, 0), new Vector3(0.11f, 0.34f, 0.12f), coat, new Vector3(0, 0, 12));
            Part(root, "Left shoe", PrimitiveType.Cube, new Vector3(-0.12f, 0.04f, 0.06f), new Vector3(0.17f, 0.08f, 0.25f), hair);
            Part(root, "Right shoe", PrimitiveType.Cube, new Vector3(0.12f, 0.04f, 0.06f), new Vector3(0.17f, 0.08f, 0.25f), hair);
            if (eleven)
                Part(root, "Hair", PrimitiveType.Sphere, new Vector3(0, 1.75f, -0.015f), new Vector3(0.31f, 0.20f, 0.28f), hair);
            else
            {
                Part(root, "Hair", PrimitiveType.Sphere, new Vector3(0, 1.73f, -0.02f), new Vector3(0.29f, 0.12f, 0.24f), hair);
                Part(root, "Hopper hat", PrimitiveType.Cylinder, new Vector3(0, 1.86f, 0), new Vector3(0.38f, 0.08f, 0.34f), coat);
            }
        }

        Material TrackMaterial(Material material) { _avatarMaterials.Add(material); return material; }

        static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Vector3? euler = null)
        {
            var part = GameObject.CreatePrimitive(type);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = pos;
            part.transform.localScale = scale;
            if (euler.HasValue) part.transform.localEulerAngles = euler.Value;
            var collider = part.GetComponent<Collider>(); if (collider != null) Destroy(collider);
            var renderer = part.GetComponent<Renderer>(); renderer.sharedMaterial = mat;
            return part.transform;
        }

        static Mesh TriangleArrowHead()
        {
            var mesh = new Mesh { name = "Extruded Direction Arrow Head" };
            mesh.vertices = new[]
            {
                new Vector3(-0.27f, 0, 0.26f), new Vector3(0, 0, 0.67f), new Vector3(0.27f, 0, 0.26f),
                new Vector3(-0.27f, -0.025f, 0.26f), new Vector3(0, -0.025f, 0.67f), new Vector3(0.27f, -0.025f, 0.26f)
            };
            mesh.triangles = new[] { 0, 1, 2, 3, 5, 4, 0, 3, 4, 0, 4, 1, 1, 4, 5, 1, 5, 2, 2, 5, 3, 2, 3, 0 };
            mesh.RecalculateNormals();
            return mesh;
        }

        static Material MakeMaterial(Color color, bool glow)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Standard");
            var material = new Material(shader) { color = color };
            if (glow && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 0.7f);
            }
            return material;
        }

        static void ApplyGlow(GameObject go, Material material)
        {
            var collider = go.GetComponent<Collider>(); if (collider != null) Destroy(collider);
            var renderer = go.GetComponent<Renderer>(); renderer.sharedMaterial = material;
        }

        void Fail(string message)
        {
            _error = true;
            Status = message;
        }
    }
}
