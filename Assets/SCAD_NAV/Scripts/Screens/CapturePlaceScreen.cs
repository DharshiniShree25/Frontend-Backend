using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.CameraPreview;
using SCADNav.Data;
using SCADNav.Managers;
using SCADNav.Utilities;

namespace SCADNav.UI.Screens
{
    /// <summary>
    /// Live mobile camera capture screen where students & admins can photograph or scan a video
    /// walkthrough of a new classroom, lab, or environment, generate visual landmark hashes, and
    /// publish it immediately to the campus map & AWS / Cloud storage.
    /// </summary>
    public class CapturePlaceScreen : ScreenBase
    {
        public class Args
        {
            public string floorId;
        }

        public override ScreenId Id { get { return ScreenId.CapturePlace; } }

        Args _args;
        ScrollRect _scroll;
        RectTransform _list;
        RectTransform _previewHolder;
        RawImage _preview;
        TextMeshProUGUI _cameraStatus;
        TextMeshProUGUI _captureSummary;
        Button _videoBtn;
        TextMeshProUGUI _videoBtnLabel;
        RawImage _thumbImage;

        TMP_InputField _roomInput;
        TMP_InputField _subjectInput;
        TextMeshProUGUI _anchorLabel;
        RectTransform _typeRow;
        RectTransform _floorHolder;

        string _placeKind = "Classroom";
        string _floorId = "G";
        string _anchorNodeId = "";

        RenderTexture _hashRt;
        Texture2D _hashReadback;
        RenderTexture _snapRt;
        Texture2D _snapReadback;
        byte[] _latestPng;
        readonly List<string> _capturedHashes = new List<string>();
        string _mediaType = "";
        bool _recordingVideo;
        float _videoEndAt;
        float _nextVideoSampleAt;
        int _videoFrames;
        bool _saving;

        protected override void Build()
        {
            BuildHeader("Capture & Add Place", true);
            var body = BodyBelowHeader();
            _scroll = UIFactory.ScrollList(body, out _list, 20f);
            _scroll.GetComponent<RectTransform>().Fill();
        }

        public override void OnShow(object args)
        {
            _args = args as Args;
            if (_args != null && !string.IsNullOrEmpty(_args.floorId))
                _floorId = _args.floorId;
            if (AppManager.Map.Floor(_floorId) == null && AppManager.Map.Floors.Count > 0)
                _floorId = AppManager.Map.Floors[0].id;

            _capturedHashes.Clear();
            _latestPng = null;
            _mediaType = "";
            _recordingVideo = false;
            _videoFrames = 0;
            _saving = false;

            BuildUi();

            if (!AppManager.Permissions.HasCamera)
            {
                AppManager.Screens.Push(ScreenId.Permission, new PermissionScreen.Args
                {
                    onGranted = () => AppManager.Screens.Replace(ScreenId.CapturePlace, _args)
                });
                return;
            }
            AppManager.Camera.StartRear();
        }

        public override void OnHide()
        {
            _recordingVideo = false;
            AppManager.Camera.StopPreview();
            if (_hashRt != null) { _hashRt.Release(); Destroy(_hashRt); _hashRt = null; }
            if (_hashReadback != null) { Destroy(_hashReadback); _hashReadback = null; }
            if (_snapRt != null) { _snapRt.Release(); Destroy(_snapRt); _snapRt = null; }
            if (_snapReadback != null) { Destroy(_snapReadback); _snapReadback = null; }
            if (_preview != null) { _preview.texture = null; _preview.material = null; }
        }

        void BuildUi()
        {
            UIFactory.Clear(_list);

            UIFactory.Text(_list, "Point your camera at the new classroom, lab, or environment and capture a photo or short video scan.",
                TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary).Layout(68f);

            // Live Camera Viewport card
            var camCard = UIFactory.Card(_list, "LiveCameraCard", ColorRole.Surface);
            camCard.Holder().Layout(520f);
            _previewHolder = UIFactory.Rect(camCard.transform, "Holder").Fill();
            _previewHolder.gameObject.AddComponent<RectMask2D>();
            var pr = UIFactory.Rect(_previewHolder, "Preview");
            pr.anchorMin = pr.anchorMax = new Vector2(0.5f, 0.5f);
            pr.pivot = new Vector2(0.5f, 0.5f);
            _preview = pr.gameObject.AddComponent<RawImage>();
            _preview.raycastTarget = false;
            _preview.color = Color.white;

            // Captured thumbnail badge in top-right of camera card
            var thumbCard = UIFactory.RoundRect(camCard.transform, "Thumb", ColorRole.Background, 20f, 0.9f);
            thumbCard.rectTransform.Anchor(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -18f), new Vector2(148f, 110f));
            var thumbInner = UIFactory.Rect(thumbCard.transform, "Inner").Fill(4f, 4f, 4f, 4f);
            _thumbImage = thumbInner.gameObject.AddComponent<RawImage>();
            _thumbImage.color = new Color(1f, 1f, 1f, 0f);
            _thumbImage.raycastTarget = false;

            _cameraStatus = UIFactory.Text(_list, "Starting camera…", TextSize.Micro, FontWeight.Medium, ColorRole.TextSecondary);
            _cameraStatus.Layout(40f);

            // Photo & Video scan controls
            var capRow = UIFactory.Rect(_list, "CaptureControls");
            var ch = capRow.HStack(14f);
            ch.childForceExpandWidth = true;
            capRow.Layout(114f);
            UIFactory.Button(capRow, "Capture Photo", ButtonStyle.Primary, CaptureSinglePhoto, "photo_camera", 110f);
            _videoBtn = UIFactory.Button(capRow, "Scan Video (5s)", ButtonStyle.Secondary, ToggleVideoScan, "touch_app", 110f);
            _videoBtnLabel = _videoBtn.transform.Find("Row/Label").GetComponent<TextMeshProUGUI>();

            var sumRow = UIFactory.Rect(_list, "CaptureSummaryRow");
            var sh = sumRow.HStack(14f);
            sumRow.Layout(56f);
            _captureSummary = UIFactory.Text(sumRow, "No photo or video frames captured yet", TextSize.Caption, FontWeight.SemiBold, ColorRole.Primary);
            _captureSummary.Layout(-1, -1, 1);
            UIFactory.Button(sumRow, "Clear", ButtonStyle.Ghost, ClearCaptures, "delete", 56f);

            UIFactory.Divider(_list);

            // Place metadata form
            UIFactory.Text(_list, "Place category", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(40f);
            _typeRow = UIFactory.Rect(_list, "PlaceTypeRow");
            var th = _typeRow.HStack(10f);
            th.childForceExpandWidth = true;
            _typeRow.Layout(96f);

            UIFactory.Text(_list, "Room / Environment name", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(40f);
            _roomInput = Overlays.ModalInput(_list, "e.g. Room 209 or Robotics Arena");

            UIFactory.Text(_list, "Subject / Description", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(40f);
            _subjectInput = Overlays.ModalInput(_list, "e.g. Edge AI & IoT Studio");

            UIFactory.Text(_list, "Floor", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(40f);
            _floorHolder = UIFactory.Rect(_list, "FloorGrid");
            _floorHolder.VStack(10f);

            UIFactory.Text(_list, "Nearest corridor position on floor", TextSize.Caption, FontWeight.SemiBold, ColorRole.TextSecondary).Layout(40f);
            var anchorBtn = UIFactory.Button(_list, "Corridor anchor", ButtonStyle.Secondary, PickCorridorAnchor, "place", 104f);
            _anchorLabel = anchorBtn.transform.Find("Row/Label").GetComponent<TextMeshProUGUI>();

            RenderSelectors();
            UpdateDefaultAnchor();

            UIFactory.Spacer(_list, 8f);
            string cloudHint = AppManager.CloudPlaces != null && AppManager.CloudPlaces.HasAwsEndpoint
                ? "Save & Upload to AWS (S3 + DynamoDB)"
                : "Save & Sync Online";
            UIFactory.Button(_list, cloudHint, ButtonStyle.Primary, SaveAndUploadPlace, "check_circle", 124f);
            _scroll.verticalNormalizedPosition = 1f;
        }

        void RenderSelectors()
        {
            if (_typeRow != null)
            {
                UIFactory.Clear(_typeRow);
                foreach (var kind in new[] { "Classroom", "Lab", "Environment" })
                {
                    string k = kind;
                    string icon = k == "Lab" ? "science" : (k == "Environment" ? "apartment" : "school");
                    UIFactory.Button(_typeRow, k, _placeKind == k ? ButtonStyle.Primary : ButtonStyle.Secondary,
                        () => { _placeKind = k; RenderSelectors(); }, icon, 92f);
                }
            }
            if (_floorHolder != null)
            {
                UIFactory.Clear(_floorHolder);
                var floors = AppManager.Map.Floors;
                for (int r = 0; r < floors.Count; r += 3)
                {
                    var row = UIFactory.Rect(_floorHolder, "CapFloor_" + r);
                    var h = row.HStack(10f);
                    h.childForceExpandWidth = true;
                    row.Layout(92f);
                    for (int i = r; i < Mathf.Min(r + 3, floors.Count); i++)
                    {
                        var fl = floors[i];
                        string fid = fl.id;
                        UIFactory.Button(row, fl.shortName == "G" ? "Ground" : "F" + fl.shortName,
                            fid == _floorId ? ButtonStyle.Primary : ButtonStyle.Secondary,
                            () => { _floorId = fid; UpdateDefaultAnchor(); RenderSelectors(); }, null, 88f);
                    }
                }
            }
        }

        void UpdateDefaultAnchor()
        {
            var stops = AppManager.Map.CorridorStopsForFloor(_floorId);
            _anchorNodeId = stops.Count > 0 ? stops[0].id : "";
            if (_anchorLabel != null)
            {
                _anchorLabel.text = stops.Count > 0 && !string.IsNullOrEmpty(stops[0].label)
                    ? "Near " + stops[0].label
                    : "SCAD side corridor (" + AppManager.Map.FloorName(_floorId) + ")";
            }
        }

        void PickCorridorAnchor()
        {
            var stops = AppManager.Map.CorridorStopsForFloor(_floorId);
            var items = new List<Overlays.SheetItem>();
            foreach (var st in stops)
            {
                var captured = st;
                string title = string.IsNullOrEmpty(captured.label) ? captured.id : captured.label;
                items.Add(new Overlays.SheetItem
                {
                    icon = "place",
                    title = title,
                    subtitle = Mathf.RoundToInt(captured.y) + " m from SCLAS entrance",
                    selected = captured.id == _anchorNodeId,
                    onPick = () =>
                    {
                        _anchorNodeId = captured.id;
                        if (_anchorLabel != null) _anchorLabel.text = "Near " + title;
                    }
                });
            }
            if (items.Count > 12) items.RemoveRange(12, items.Count - 12);
            Overlays.Sheet("Select corridor anchor", items);
        }

        void Update()
        {
            if (!AppManager.Camera.IsActive) return;
            if (AppManager.Camera.Status == CameraStatus.Error)
            {
                if (_cameraStatus != null) _cameraStatus.text = "Camera unavailable — you can still add details manually.";
                return;
            }
            if (AppManager.Camera.Status != CameraStatus.Running) return;

            _preview.texture = AppManager.Camera.Texture;
            _preview.material = AppManager.Camera.Material;
            FitPreview();
            if (_cameraStatus != null)
                _cameraStatus.text = _recordingVideo
                    ? ("Scanning environment video… " + Mathf.Max(0f, _videoEndAt - Time.unscaledTime).ToString("0.0") + "s left")
                    : "Camera live · ready to capture";

            if (_recordingVideo)
            {
                if (Time.unscaledTime >= _videoEndAt)
                {
                    StopVideoScan();
                }
                else if (Time.unscaledTime >= _nextVideoSampleAt)
                {
                    _nextVideoSampleAt = Time.unscaledTime + 0.42f;
                    GrabFrame(captureThumbnail: _videoFrames == 0);
                    _videoFrames++;
                    UpdateCaptureSummary();
                }
            }
        }

        void FitPreview()
        {
            var size = AppManager.Camera.FrameSize;
            if (size.x <= 0 || size.y <= 0 || _previewHolder == null) return;
            int rot = ((AppManager.Camera.RotationDegrees % 360) + 360) % 360;
            bool swap = rot == 90 || rot == 270;
            var container = _previewHolder.rect;
            float fw = swap ? size.y : size.x;
            float fh = swap ? size.x : size.y;
            float scale = Mathf.Max(container.width / fw, container.height / fh);
            var rt = _preview.rectTransform;
            rt.sizeDelta = new Vector2(size.x * scale, size.y * scale);
            rt.localEulerAngles = new Vector3(0, 0, -rot);
            _preview.uvRect = AppManager.Camera.FlipVertical ? new Rect(0, 1, 1, -1) : new Rect(0, 0, 1, 1);
        }

        void CaptureSinglePhoto()
        {
            if (AppManager.Camera.Status != CameraStatus.Running || AppManager.Camera.Texture == null)
            {
                Overlays.Toast("Wait for camera preview to start", "error_outline");
                return;
            }
            GrabFrame(captureThumbnail: true);
            if (string.IsNullOrEmpty(_mediaType)) _mediaType = "photo";
            AppManager.Haptics.Tap();
            UpdateCaptureSummary();
        }

        void ToggleVideoScan()
        {
            if (_recordingVideo)
            {
                StopVideoScan();
                return;
            }
            if (AppManager.Camera.Status != CameraStatus.Running || AppManager.Camera.Texture == null)
            {
                Overlays.Toast("Wait for camera preview to start", "error_outline");
                return;
            }
            _recordingVideo = true;
            _mediaType = "video";
            _videoEndAt = Time.unscaledTime + 5.0f;
            _nextVideoSampleAt = Time.unscaledTime;
            if (_videoBtnLabel != null) _videoBtnLabel.text = "Stop Scan";
            AppManager.Haptics.Tap();
        }

        void StopVideoScan()
        {
            _recordingVideo = false;
            if (_videoBtnLabel != null) _videoBtnLabel.text = "Scan Video (5s)";
            AppManager.Haptics.Success();
            UpdateCaptureSummary();
        }

        void ClearCaptures()
        {
            _recordingVideo = false;
            if (_videoBtnLabel != null) _videoBtnLabel.text = "Scan Video (5s)";
            _capturedHashes.Clear();
            _latestPng = null;
            _mediaType = "";
            _videoFrames = 0;
            if (_thumbImage != null)
            {
                if (_thumbImage.texture != null) Destroy(_thumbImage.texture);
                _thumbImage.texture = null;
                _thumbImage.color = new Color(1f, 1f, 1f, 0f);
            }
            UpdateCaptureSummary();
        }

        void UpdateCaptureSummary()
        {
            if (_captureSummary == null) return;
            if (_capturedHashes.Count == 0)
                _captureSummary.text = "No photo or video frames captured yet";
            else
                _captureSummary.text = (_mediaType == "video" ? "Video scan: " : "Photo: ")
                    + _capturedHashes.Count + " visual frame" + (_capturedHashes.Count == 1 ? "" : "s") + " ready";
        }

        void GrabFrame(bool captureThumbnail)
        {
            try
            {
                if (_hashRt == null) _hashRt = new RenderTexture(32, 32, 0, RenderTextureFormat.ARGB32);
                if (_hashReadback == null) _hashReadback = new Texture2D(32, 32, TextureFormat.RGB24, false);
                Graphics.Blit(AppManager.Camera.Texture, _hashRt, AppManager.Camera.Material);
                var prev = RenderTexture.active;
                RenderTexture.active = _hashRt;
                _hashReadback.ReadPixels(new Rect(0, 0, 32, 32), 0, 0, false);
                _hashReadback.Apply(false, false);
                RenderTexture.active = prev;

                ulong h = StartPointRecognitionScreen.PerceptualHash(_hashReadback.GetPixels32());
                string bin = Convert.ToString((long)h, 2).PadLeft(64, '0');
                if (_capturedHashes.Count < 16)
                    _capturedHashes.Add(bin);

                if (captureThumbnail)
                {
                    if (_snapRt == null) _snapRt = new RenderTexture(240, 180, 0, RenderTextureFormat.ARGB32);
                    if (_snapReadback == null) _snapReadback = new Texture2D(240, 180, TextureFormat.RGB24, false);
                    Graphics.Blit(AppManager.Camera.Texture, _snapRt, AppManager.Camera.Material);
                    RenderTexture.active = _snapRt;
                    _snapReadback.ReadPixels(new Rect(0, 0, 240, 180), 0, 0, false);
                    _snapReadback.Apply(false, false);
                    RenderTexture.active = prev;

                    Color32[] pixels = _snapReadback.GetPixels32();
                    _latestPng = SimplePngEncoder.EncodeRgba32ToPng(pixels, 240, 180, true);

                    if (_thumbImage != null)
                    {
                        var disp = new Texture2D(240, 180, TextureFormat.RGB24, false);
                        disp.SetPixels32(pixels);
                        disp.Apply(false, false);
                        if (_thumbImage.texture != null) Destroy(_thumbImage.texture);
                        _thumbImage.texture = disp;
                        _thumbImage.color = Color.white;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning("[SCAD NAV] Frame capture failed: " + e.Message);
            }
        }

        void SaveAndUploadPlace()
        {
            if (_saving) return;
            string room = (_roomInput != null ? _roomInput.text : "").Trim();
            string subj = (_subjectInput != null ? _subjectInput.text : "").Trim();
            if (string.IsNullOrEmpty(room) && string.IsNullOrEmpty(subj))
            {
                Overlays.Toast("Enter a classroom or environment name", "error_outline");
                return;
            }
            if (string.IsNullOrEmpty(room)) room = subj;
            if (string.IsNullOrEmpty(subj)) subj = room;

            if (_capturedHashes.Count == 0 && AppManager.Camera.Status == CameraStatus.Running && AppManager.Camera.Texture != null)
            {
                GrabFrame(captureThumbnail: true);
                if (string.IsNullOrEmpty(_mediaType)) _mediaType = "photo";
            }

            _saving = true;
            string category = _placeKind == "Lab" ? "laboratory" : (_placeKind == "Environment" ? "facility" : "classroom");
            string id = "custom_" + DateTime.UtcNow.Ticks.ToString("x");
            string localPath = AppManager.CloudPlaces != null ? AppManager.CloudPlaces.SaveLocalThumbnail(id, _latestPng) : "";

            AppManager.Destinations.AddCustomClassroom(
                room, subj, category, _floorId, _anchorNodeId,
                _placeKind, _capturedHashes.ToArray(),
                string.IsNullOrEmpty(_mediaType) ? "photo" : _mediaType,
                localPath, "", _videoFrames > 0 ? _videoFrames : _capturedHashes.Count, id);

            var rec = AppManager.Destinations.GetCustomRecord(id);
            if (AppManager.CloudPlaces != null && rec != null)
            {
                AppManager.CloudPlaces.PublishCapturedPlace(rec, _latestPng, (ok, msg) =>
                {
                    _saving = false;
                    AppManager.Haptics.Success();
                    Overlays.Toast(room + " added! " + msg, "check_circle");
                    AppManager.Screens.Back();
                });
            }
            else
            {
                _saving = false;
                AppManager.Haptics.Success();
                Overlays.Toast(room + " added to map & search!", "check_circle");
                AppManager.Screens.Back();
            }
        }
    }
}
