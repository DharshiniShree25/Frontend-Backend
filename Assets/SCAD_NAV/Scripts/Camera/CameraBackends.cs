using System;
using Unity.Collections;
using UnityEngine;

namespace SCADNav.CameraPreview
{
#if UNITY_ANDROID
    /// <summary>
    /// Camera2 implementation via the Java bridge com.scadnav.camera.ScadNavCamera.
    /// Unity allocates three NativeArray frame buffers and hands them to Java as direct ByteBuffers
    /// (AndroidJNI.NewDirectByteBuffer). Java writes packed YUV frames into them; Unity uploads the
    /// latest one into an R8 (Y) and an RG16 (interleaved UV) texture with no JNI array copies or GC
    /// allocations, and the SCADNav/YUVCamera shader converts to RGB.
    /// </summary>
    public class NativeCamera2Backend : ICameraBackend
    {
        const string JavaClass = "com.scadnav.camera.ScadNavCamera";
        const int TargetWidth = 1280;
        const int TargetHeight = 720;
        const int SlotCount = 3;

        AndroidJavaObject _plugin;
        readonly NativeArray<byte>[] _frames = new NativeArray<byte>[SlotCount];
        readonly IntPtr[] _javaBuffers = new IntPtr[SlotCount];   // global refs to the Java ByteBuffers
        Texture2D _y;
        Texture2D _uv;
        Material _material;
        long _lastSeq = -1;
        int _w, _h, _rotation, _frameBytes;
        bool _torchSupported;
        bool _buffersReady;
        string _error;
        CameraStatus _status = CameraStatus.Idle;

        public string Name { get { return "Camera2"; } }
        public CameraStatus Status { get { return _status; } }
        public string Error { get { return _error; } }
        public Texture Texture { get { return _y; } }
        public Material Material { get { return _material; } }
        public int RotationDegrees { get { return _rotation; } }
        public bool FlipVertical { get { return true; } }      // camera rows are stored top-down
        public Vector2Int FrameSize { get { return new Vector2Int(_w, _h); } }
        public bool TorchSupported { get { return _torchSupported; } }

        public bool Start()
        {
            try
            {
                using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                {
                    _plugin = new AndroidJavaObject(JavaClass, activity);
                }
                bool ok = _plugin.Call<bool>("start", TargetWidth, TargetHeight);
                _torchSupported = _plugin.Call<bool>("isTorchSupported");
                if (!ok)
                {
                    _error = _plugin.Call<string>("getError");
                    _status = CameraStatus.Error;
                    return false;
                }
                // Size and orientation are known synchronously once start() returns true.
                _w = _plugin.Call<int>("getWidth");
                _h = _plugin.Call<int>("getHeight");
                _rotation = _plugin.Call<int>("getSensorOrientation");
                _frameBytes = _plugin.Call<int>("getFrameBytes");
                if (!AllocateBuffers())
                {
                    _status = CameraStatus.Error;
                    return false;
                }
                _status = CameraStatus.Starting;
                return true;
            }
            catch (Exception e)
            {
                _error = "Camera bridge unavailable: " + e.Message;
                _status = CameraStatus.Error;
                return false;
            }
        }

        bool AllocateBuffers()
        {
            if (_w <= 0 || _h <= 0 || _frameBytes <= 0)
            {
                _error = "Camera reported an invalid preview size.";
                return false;
            }
            IntPtr method = AndroidJNIHelper.GetMethodID(_plugin.GetRawClass(), "setOutputBuffer", "(ILjava/nio/ByteBuffer;)V", false);
            for (int i = 0; i < SlotCount; i++)
            {
                _frames[i] = new NativeArray<byte>(_frameBytes, Allocator.Persistent, NativeArrayOptions.ClearMemory);
                IntPtr local = AndroidJNI.NewDirectByteBuffer(_frames[i]);
                if (local == IntPtr.Zero)
                {
                    _error = "Could not allocate camera frame buffers.";
                    return false;
                }
                _javaBuffers[i] = AndroidJNI.NewGlobalRef(local);
                AndroidJNI.DeleteLocalRef(local);
                var args = new jvalue[2];
                args[0].i = i;
                args[1].l = _javaBuffers[i];
                AndroidJNI.CallVoidMethod(_plugin.GetRawObject(), method, args);
            }

            _y = new Texture2D(_w, _h, TextureFormat.R8, false, true) { name = "CameraY", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            _uv = new Texture2D(_w / 2, _h / 2, TextureFormat.RG16, false, true) { name = "CameraUV", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var shader = Resources.Load<Shader>("Shaders/YUVCamera");
            if (shader == null) shader = Shader.Find("SCADNav/YUVCamera");
            if (shader == null)
            {
                _error = "Camera shader missing (Resources/Shaders/YUVCamera).";
                return false;
            }
            _material = new Material(shader);
            _material.SetTexture("_UVTex", _uv);
            _buffersReady = true;
            return true;
        }

        public void Tick()
        {
            if (_plugin == null) return;
            int state = _plugin.Call<int>("getState");
            switch (state)
            {
                case 1: _status = CameraStatus.Starting; return;
                case 3:
                    _status = CameraStatus.Error;
                    _error = _plugin.Call<string>("getError");
                    return;
                case 0: _status = CameraStatus.Idle; return;
            }
            if (!_buffersReady) return;

            long seq = _plugin.Call<long>("getFrameSeq");
            if (seq == _lastSeq || seq <= 0)
            {
                if (_lastSeq < 0) _status = CameraStatus.Starting;   // session running, first frame pending
                return;
            }
            int index = _plugin.Call<int>("lockLatest");
            try
            {
                if (index < 0 || index >= SlotCount) return;
                var frame = _frames[index];
                int ySize = _w * _h;
                int uvSize = (_w / 2) * (_h / 2) * 2;
                _y.LoadRawTextureData(frame.GetSubArray(0, ySize));
                _uv.LoadRawTextureData(frame.GetSubArray(ySize, uvSize));
                _y.Apply(false, false);
                _uv.Apply(false, false);
                _lastSeq = seq;
                _status = CameraStatus.Running;
            }
            finally
            {
                _plugin.Call("unlock");
            }
        }

        public bool SetTorch(bool on)
        {
            if (_plugin == null || !_torchSupported) return false;
            try { return _plugin.Call<bool>("setTorch", on); }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] Torch failed: " + e.Message);
                return false;
            }
        }

        public void Stop()
        {
            if (_plugin != null)
            {
                // Java stop() joins the camera thread and drops its buffer references before returning,
                // so the native memory below can be released safely afterwards.
                try { _plugin.Call("stop"); }
                catch (Exception e) { Debug.LogWarning("[SCAD NAV] Camera stop: " + e.Message); }
            }
            for (int i = 0; i < SlotCount; i++)
            {
                if (_javaBuffers[i] != IntPtr.Zero) AndroidJNI.DeleteGlobalRef(_javaBuffers[i]);
                _javaBuffers[i] = IntPtr.Zero;
                if (_frames[i].IsCreated) _frames[i].Dispose();
            }
            _buffersReady = false;
            if (_plugin != null) { _plugin.Dispose(); _plugin = null; }
            if (_y != null) UnityEngine.Object.Destroy(_y);
            if (_uv != null) UnityEngine.Object.Destroy(_uv);
            if (_material != null) UnityEngine.Object.Destroy(_material);
            _y = null;
            _uv = null;
            _material = null;
            _lastSeq = -1;
            if (_status != CameraStatus.Error) _status = CameraStatus.Idle;
        }
    }
#endif

    /// <summary>
    /// Fallback using Unity's WebCamTexture (editor / non-Android, or if the Camera2 bridge fails).
    /// Explicitly picks a non-front-facing device and applies the reported rotation / mirroring.
    /// No torch support.
    /// </summary>
    public class WebCamBackend : ICameraBackend
    {
        WebCamTexture _tex;
        string _error;
        CameraStatus _status = CameraStatus.Idle;

        public string Name { get { return "WebCamTexture"; } }
        public CameraStatus Status { get { return _status; } }
        public string Error { get { return _error; } }
        public Texture Texture { get { return _tex; } }
        public Material Material { get { return null; } }
        public int RotationDegrees { get { return _tex != null ? _tex.videoRotationAngle : 0; } }
        public bool FlipVertical { get { return _tex != null && _tex.videoVerticallyMirrored; } }
        public Vector2Int FrameSize { get { return _tex != null ? new Vector2Int(_tex.width, _tex.height) : Vector2Int.zero; } }
        public bool TorchSupported { get { return false; } }

        public bool Start()
        {
            try
            {
                var devices = WebCamTexture.devices;
                if (devices == null || devices.Length == 0)
                {
                    _error = "No camera was found on this device.";
                    _status = CameraStatus.Error;
                    return false;
                }
                string name = null;
                foreach (var d in devices)
                {
                    if (!d.isFrontFacing) { name = d.name; break; }
                }
#if UNITY_EDITOR || UNITY_STANDALONE
                if (name == null) name = devices[0].name;   // desktop webcams report front-facing
#endif
                if (name == null)
                {
                    _error = "No rear camera was found on this device.";
                    _status = CameraStatus.Error;
                    return false;
                }
                _tex = new WebCamTexture(name, 1280, 720, 30);
                _tex.Play();
                _status = CameraStatus.Starting;
                return true;
            }
            catch (Exception e)
            {
                _error = "Camera failed to start: " + e.Message;
                _status = CameraStatus.Error;
                return false;
            }
        }

        public void Tick()
        {
            if (_tex == null) return;
            if (_status == CameraStatus.Starting && _tex.isPlaying && _tex.width > 16 && _tex.didUpdateThisFrame)
                _status = CameraStatus.Running;
        }

        public bool SetTorch(bool on) { return false; }

        public void Stop()
        {
            if (_tex != null)
            {
                if (_tex.isPlaying) _tex.Stop();
                UnityEngine.Object.Destroy(_tex);
                _tex = null;
            }
            if (_status != CameraStatus.Error) _status = CameraStatus.Idle;
        }
    }
}
