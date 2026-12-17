using System;
using UnityEngine;
using SCADNav.Core;

namespace SCADNav.CameraPreview
{
    public enum CameraStatus { Idle, Starting, Running, Error }

    /// <summary>Common surface of the two camera implementations.</summary>
    public interface ICameraBackend
    {
        string Name { get; }
        CameraStatus Status { get; }
        string Error { get; }
        /// <summary>Texture to show (Y plane for the native backend, RGB for WebCamTexture).</summary>
        Texture Texture { get; }
        /// <summary>Material for the RawImage (YUV->RGB) or null for plain RGB textures.</summary>
        Material Material { get; }
        /// <summary>Clockwise rotation (degrees) needed to show the frame upright in portrait.</summary>
        int RotationDegrees { get; }
        /// <summary>True when the texture rows are stored top-down and must be flipped for display.</summary>
        bool FlipVertical { get; }
        Vector2Int FrameSize { get; }
        bool TorchSupported { get; }
        bool Start();
        void Tick();
        bool SetTorch(bool on);
        void Stop();
    }

    /// <summary>
    /// Opens the device's rear camera for the live preview screen. On Android it uses the native
    /// Camera2 bridge (Plugins/Android/ScadNavCamera.java) which selects LENS_FACING_BACK explicitly,
    /// reports sensor orientation and supports the torch; if that bridge is unavailable it falls back
    /// to Unity's WebCamTexture choosing a non-front-facing device. Camera resources are released
    /// whenever the preview stops or the app is paused.
    /// </summary>
    public class CameraManager : MonoBehaviour
    {
        const float StartTimeoutSeconds = 10f;

        ICameraBackend _backend;
        float _startedAt;
        bool _wanted;          // preview requested by the camera screen
        bool _pausedWhileOn;   // to resume after the app returns to foreground
        bool _torchWanted;
        string _timeoutError;

        public event Action StatusChanged;
        CameraStatus _lastStatus = CameraStatus.Idle;

        public CameraStatus Status
        {
            get
            {
                if (_timeoutError != null) return CameraStatus.Error;
                return _backend != null ? _backend.Status : CameraStatus.Idle;
            }
        }

        public string Error { get { return _timeoutError ?? (_backend != null ? _backend.Error : null); } }
        public Texture Texture { get { return _backend != null ? _backend.Texture : null; } }
        public Material Material { get { return _backend != null ? _backend.Material : null; } }
        public int RotationDegrees { get { return _backend != null ? _backend.RotationDegrees : 0; } }
        public bool FlipVertical { get { return _backend != null && _backend.FlipVertical; } }
        public Vector2Int FrameSize { get { return _backend != null ? _backend.FrameSize : Vector2Int.zero; } }
        public bool TorchSupported { get { return _backend != null && _backend.TorchSupported; } }
        public bool TorchOn { get { return _torchWanted && TorchSupported; } }
        public string BackendName { get { return _backend != null ? _backend.Name : "none"; } }
        public bool IsActive { get { return _wanted; } }

        void OnEnable() { AppManager.PauseChanged += OnPause; }
        void OnDisable() { AppManager.PauseChanged -= OnPause; }

        /// <summary>Starts the rear camera preview (permission must already be granted).</summary>
        public void StartRear()
        {
            _wanted = true;
            _torchWanted = false;
            Open();
        }

        void Open()
        {
            Close();
            _timeoutError = null;
            _startedAt = Time.unscaledTime;
#if UNITY_ANDROID && !UNITY_EDITOR
            var native = new NativeCamera2Backend();
            if (native.Start())
            {
                _backend = native;
                Notify();
                return;
            }
            Debug.LogWarning("[SCAD NAV] Camera2 bridge failed (" + native.Error + "), falling back to WebCamTexture.");
            native.Stop();
            if (native.Error != null && native.Error.Contains("permission"))
            {
                _backend = native;   // keep the permission error instead of masking it
                Notify();
                return;
            }
#endif
            var webcam = new WebCamBackend();
            webcam.Start();
            _backend = webcam;
            Notify();
        }

        /// <summary>Stops the preview and releases the camera.</summary>
        public void StopPreview()
        {
            _wanted = false;
            _pausedWhileOn = false;
            Close();
            Notify();
        }

        void Close()
        {
            if (_backend != null)
            {
                try
                {
                    if (_torchWanted && _backend.TorchSupported) _backend.SetTorch(false);
                    _backend.Stop();
                }
                catch (Exception e) { Debug.LogException(e); }
                _backend = null;
            }
        }

        public bool SetTorch(bool on)
        {
            if (_backend == null || !_backend.TorchSupported) return false;
            if (!_backend.SetTorch(on)) return false;
            _torchWanted = on;
            return true;
        }

        void Update()
        {
            if (_backend == null) return;
            try { _backend.Tick(); }
            catch (Exception e)
            {
                Debug.LogException(e);
                _timeoutError = "Camera preview stopped unexpectedly.";
            }
            if (_backend != null && _backend.Status == CameraStatus.Starting && _timeoutError == null &&
                Time.unscaledTime - _startedAt > StartTimeoutSeconds)
            {
                _timeoutError = "The camera took too long to start. Close other camera apps and try again.";
                Close();
            }
            Notify();
        }

        void Notify()
        {
            var s = Status;
            if (s == _lastStatus) return;
            _lastStatus = s;
            if (StatusChanged != null) StatusChanged();
        }

        void OnPause(bool paused)
        {
            if (paused)
            {
                if (_wanted)
                {
                    _pausedWhileOn = true;
                    Close();      // release the camera for other apps while we're in the background
                    Notify();
                }
            }
            else if (_pausedWhileOn && _wanted)
            {
                _pausedWhileOn = false;
                bool torch = _torchWanted;
                Open();
                // The native bridge remembers the torch flag and applies it when the session starts.
                if (torch) SetTorch(true);
            }
        }

        void OnDestroy() { Close(); }
    }
}
