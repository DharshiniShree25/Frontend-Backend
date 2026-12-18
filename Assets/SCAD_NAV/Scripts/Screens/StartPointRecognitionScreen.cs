using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using SCADNav.Core;
using SCADNav.Managers;
using SCADNav.CameraPreview;

namespace SCADNav.UI.Screens
{
    /// <summary>
    /// Camera assisted starting landmark suggestion based on sampled frames from the user's
    /// campus videos. This is a suggestion only: low-confidence matches always leave manual choice.
    /// </summary>
    public class StartPointRecognitionScreen : ScreenBase
    {
        public class Args { public string floorId; public Action onChanged; }
        [Serializable] class TemplateSet { public Template[] templates; }
        [Serializable] class Template { public string id; public string hash; }
        class Score { public string id; public int distance = 64; }

        public override ScreenId Id { get { return ScreenId.StartPointRecognition; } }
        Args _args;
        RawImage _preview;
        TextMeshProUGUI _status;
        Button _confirm;
        RenderTexture _small;
        Texture2D _readback;
        Template[] _templates;
        float _nextSample;
        string _suggestedId;
        int _suggestionVotes;
        string _lastVote;

        protected override void Build()
        {
            BuildHeader("Find my start point", true);
            var body = BodyBelowHeader();
            body.VStack(24f, UIFactory.Pad(Metrics.Margin, 40f, Metrics.Margin, 40f), TextAnchor.UpperCenter);
            UIFactory.Text(body, "Point your camera toward the entrance or staircase.", TextSize.Body,
                FontWeight.Medium, ColorRole.TextPrimary, TextAlignmentOptions.Center);
            UIFactory.Text(body, "We compare this view with frames from your campus videos. Keep the landmark in view for a moment.",
                TextSize.Caption, FontWeight.Regular, ColorRole.TextSecondary, TextAlignmentOptions.Center);

            var frame = UIFactory.RoundRect(body, "CameraFrame", ColorRole.Surface, Metrics.CardRadius);
            frame.Layout(-1, 780f, 1);
            frame.rectTransform.gameObject.AddComponent<RectMask2D>();
            _preview = frame.gameObject.AddComponent<RawImage>();
            _preview.raycastTarget = false;
            _preview.color = Color.white;
            _preview.rectTransform.SetAsFirstSibling();
            _preview.rectTransform.Fill();

            _status = UIFactory.Text(body, "Waiting for camera…", TextSize.BodySmall, FontWeight.Medium,
                ColorRole.TextSecondary, TextAlignmentOptions.Center);
            _confirm = UIFactory.Button(body, "Use suggested start point", ButtonStyle.Primary, ConfirmSuggestion, "my_location");
            _confirm.interactable = false;
            UIFactory.Button(body, "Choose start point manually", ButtonStyle.Secondary,
                () => { AppManager.Camera.StopPreview(); AppManager.Screens.Back(); StartPointPicker.Show(_args != null ? _args.onChanged : null); }, "list");
        }

        public override void OnShow(object args)
        {
            _args = args as Args ?? new Args();
            _suggestedId = null; _suggestionVotes = 0; _lastVote = null;
            _confirm.interactable = false;
            var asset = Resources.Load<TextAsset>("Data/start_landmark_hashes");
            if (asset != null)
            {
                try { _templates = JsonUtility.FromJson<TemplateSet>(asset.text).templates; }
                catch (Exception e) { Debug.LogWarning("[SCAD NAV] Landmark templates could not be loaded: " + e.Message); }
            }
            if (_templates == null || _templates.Length == 0)
            {
                _status.text = "Video references are unavailable. Choose your start point manually.";
                return;
            }
            if (!AppManager.Permissions.HasCamera)
            {
                AppManager.Screens.Push(ScreenId.Permission, new PermissionScreen.Args
                {
                    onGranted = () => AppManager.Screens.Replace(ScreenId.StartPointRecognition, _args)
                });
                return;
            }
            StartCamera();
        }

        void StartCamera()
        {
            _status.text = "Opening camera…";
            AppManager.Camera.StartRear();
            _nextSample = Time.unscaledTime + 1f;
        }

        public override void OnHide()
        {
            AppManager.Camera.StopPreview();
            if (_small != null) { _small.Release(); Destroy(_small); _small = null; }
            if (_readback != null) { Destroy(_readback); _readback = null; }
            if (_preview != null) { _preview.texture = null; _preview.material = null; }
        }

        void Update()
        {
            if (!AppManager.Camera.IsActive) return;
            if (AppManager.Camera.Status == CameraStatus.Error)
            {
                _status.text = "Camera unavailable. Choose your start point manually.";
                return;
            }
            if (AppManager.Camera.Status != CameraStatus.Running) return;
            _preview.texture = AppManager.Camera.Texture;
            _preview.material = AppManager.Camera.Material;
            if (Time.unscaledTime < _nextSample) return;
            _nextSample = Time.unscaledTime + 0.8f;
            try { SampleFrame(); }
            catch (Exception e) { Debug.LogWarning("[SCAD NAV] Start landmark comparison failed: " + e.Message); _status.text = "Could not read camera frame. Choose manually."; }
        }

        void SampleFrame()
        {
            if (_small == null) _small = new RenderTexture(32, 32, 0, RenderTextureFormat.ARGB32);
            if (_readback == null) _readback = new Texture2D(32, 32, TextureFormat.RGB24, false);
            Graphics.Blit(AppManager.Camera.Texture, _small, AppManager.Camera.Material);
            var old = RenderTexture.active;
            RenderTexture.active = _small;
            _readback.ReadPixels(new Rect(0, 0, 32, 32), 0, 0, false);
            _readback.Apply(false, false);
            RenderTexture.active = old;
            ulong hash = PerceptualHash(_readback.GetPixels32());
            Score[] scores = ScoreTemplates(hash);
            if (scores.Length == 0) { _status.text = "No video landmark matches are available for this floor."; return; }
            if (scores[0].distance <= 18 && (scores.Length == 1 || scores[1].distance - scores[0].distance >= 8))
            {
                if (_lastVote == scores[0].id) _suggestionVotes++;
                else { _lastVote = scores[0].id; _suggestionVotes = 1; }
                _status.text = "Possible match: " + AppManager.Map.GetStartPoint(scores[0].id).label + " — confirming view…";
                if (_suggestionVotes >= 2)
                {
                    _suggestedId = scores[0].id;
                    _status.text = "Suggested: " + AppManager.Map.GetStartPoint(_suggestedId).label + ". Check it before using.";
                    _confirm.interactable = true;
                }
            }
            else
            {
                _lastVote = null; _suggestionVotes = 0;
                _status.text = "No clear match yet. Slowly turn toward the entrance or staircase.";
            }
        }

        Score[] ScoreTemplates(ulong hash)
        {
            var byId = new Dictionary<string, Score>();
            foreach (var t in _templates)
            {
                if (t == null || string.IsNullOrEmpty(t.id) || string.IsNullOrEmpty(t.hash)) continue;
                string id = MapToSelectedFloor(t.id);
                if (string.IsNullOrEmpty(id)) continue;
                ulong reference;
                try { reference = Convert.ToUInt64(t.hash, 2); } catch { continue; }
                int distance = BestOrientationDistance(hash, reference);
                Score s;
                if (!byId.TryGetValue(id, out s)) byId[id] = s = new Score { id = id };
                if (distance < s.distance) s.distance = distance;
            }

            // Also score user-captured classrooms & environments synced locally or from AWS/Cloud
            string floor = _args != null ? _args.floorId : "G";
            if (AppManager.Destinations != null && AppManager.Map != null)
            {
                foreach (var rec in AppManager.Destinations.CustomClassrooms)
                {
                    if (rec == null || rec.floorId != floor || rec.hashes == null || rec.hashes.Length == 0) continue;
                    string mappedStart = NearestStartPointForFloor(rec.floorId, rec.anchorNodeId);
                    if (string.IsNullOrEmpty(mappedStart)) continue;
                    foreach (var bin in rec.hashes)
                    {
                        if (string.IsNullOrEmpty(bin)) continue;
                        ulong reference;
                        try { reference = Convert.ToUInt64(bin, 2); } catch { continue; }
                        int distance = BestOrientationDistance(hash, reference);
                        Score s;
                        if (!byId.TryGetValue(mappedStart, out s)) byId[mappedStart] = s = new Score { id = mappedStart };
                        if (distance < s.distance) s.distance = distance;
                    }
                }
            }

            var list = new List<Score>(byId.Values);
            list.Sort((a, b) => a.distance.CompareTo(b.distance));
            return list.ToArray();
        }

        static string NearestStartPointForFloor(string floorId, string anchorNodeId)
        {
            var anchor = !string.IsNullOrEmpty(anchorNodeId) && AppManager.Map.Graph != null
                ? AppManager.Map.Graph.GetNode(anchorNodeId)
                : null;
            string bestId = null;
            float bestDist = float.MaxValue;
            foreach (var sp in AppManager.Map.StartPoints)
            {
                var n = AppManager.Map.Graph != null ? AppManager.Map.Graph.GetNode(sp.nodeId) : null;
                if (n == null || n.floorId != floorId) continue;
                float d = anchor != null ? Mathf.Pow(n.x - anchor.x, 2f) + Mathf.Pow(n.y - anchor.y, 2f) : 0f;
                if (d < bestDist) { bestDist = d; bestId = sp.id; }
            }
            return bestId;
        }

        string MapToSelectedFloor(string templateId)
        {
            string floor = _args != null ? _args.floorId : "G";
            if (floor == "G") return templateId.StartsWith("start_G_") || templateId.EndsWith("_entrance") ? templateId : null;
            if (floor == "F1") return templateId.StartsWith("start_F1_") ? templateId : null;
            if (floor.Length == 2 && floor[0] == 'F' && templateId.StartsWith("start_F1_"))
                return "start_" + floor + templateId.Substring("start_F1".Length);
            return null;
        }

        void ConfirmSuggestion()
        {
            if (string.IsNullOrEmpty(_suggestedId)) return;
            if (_suggestedId == "start_scad_entrance" || _suggestedId == "start_sclas_entrance")
            {
                string prefix = _suggestedId == "start_scad_entrance" ? "start_scad" : "start_sclas";
                string title = _suggestedId == "start_scad_entrance" ? "SCAD Entrance detected" : "SCLAS Entrance detected";
                var items = new List<Overlays.SheetItem>
                {
                    new Overlays.SheetItem { icon = "arrow_forward", title = "Entrance Slide (Ramp · 4.85 m)", subtitle = "Start navigation up the entrance ramp",
                        onPick = () => ApplyStartAndClose(prefix + "_slide") },
                    new Overlays.SheetItem { icon = "stairs", title = "Entrance Steps (1.6 m)", subtitle = "Start navigation up the entrance steps",
                        onPick = () => ApplyStartAndClose(prefix + "_steps") },
                    new Overlays.SheetItem { icon = "door_front", title = "Entrance Doorway", subtitle = "Use the main entrance centre point",
                        onPick = () => ApplyStartAndClose(_suggestedId) },
                };
                Overlays.Sheet(title, items, "Choose whether you are taking the entrance slide or steps.");
                return;
            }
            ApplyStartAndClose(_suggestedId);
        }

        void ApplyStartAndClose(string id)
        {
            AppManager.Navigation.SetStartPoint(id);
            if (_args != null && _args.onChanged != null) _args.onChanged();
            Overlays.Toast("Start point set to " + AppManager.Map.GetStartPoint(id).label, "my_location");
            AppManager.Screens.Back();
        }

        public static ulong PerceptualHash(Color32[] pixels)
        {
            var gray = new double[32 * 32];
            for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
            {
                Color32 p = pixels[y * 32 + x];
                gray[y * 32 + x] = 0.299 * p.r + 0.587 * p.g + 0.114 * p.b;
            }
            var coeff = new double[64]; int n = 0;
            for (int v = 0; v < 8; v++) for (int u = 0; u < 8; u++)
            {
                double sum = 0;
                for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++)
                    sum += gray[y * 32 + x] * Math.Cos((2 * x + 1) * u * Math.PI / 64.0) * Math.Cos((2 * y + 1) * v * Math.PI / 64.0);
                coeff[n++] = sum;
            }
            var sorted = new double[63]; Array.Copy(coeff, 1, sorted, 0, 63); Array.Sort(sorted);
            double median = sorted[31]; ulong hash = 0;
            for (int i = 0; i < 64; i++) if (coeff[i] > median) hash |= 1UL << (63 - i);
            return hash;
        }

        public static int BestOrientationDistance(ulong a, ulong b)
        {
            int best = 64;
            for (int flip = 0; flip < 2; flip++) for (int rot = 0; rot < 4; rot++)
            {
                ulong transformed = Transform(b, rot, flip != 0);
                int d = PopCount(a ^ transformed); if (d < best) best = d;
            }
            return best;
        }

        static ulong Transform(ulong hash, int rotations, bool flip)
        {
            ulong result = 0;
            for (int y = 0; y < 8; y++) for (int x = 0; x < 8; x++)
            {
                int sx = flip ? 7 - x : x, sy = y;
                for (int r = 0; r < rotations; r++) { int t = sx; sx = 7 - sy; sy = t; }
                int src = sy * 8 + sx;
                if (((hash >> (63 - src)) & 1UL) != 0) result |= 1UL << (63 - (y * 8 + x));
            }
            return result;
        }

        static int PopCount(ulong value)
        {
            int n = 0; while (value != 0) { value &= value - 1; n++; } return n;
        }
    }
}
