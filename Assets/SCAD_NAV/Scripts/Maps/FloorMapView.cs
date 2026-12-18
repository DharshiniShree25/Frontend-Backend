using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using SCADNav.Data;
using SCADNav.Navigation;
using SCADNav.UI;
using FontWeight = SCADNav.UI.FontWeight;   // TMPro also defines FontWeight

namespace SCADNav.Maps
{
    /// <summary>
    /// Interactive 2D floor plan rendered with UI graphics: rooms, corridors, stairs/lifts, the route
    /// polyline, start/destination markers and floor-change markers. Supports drag to pan,
    /// pinch / mouse-wheel / buttons to zoom, and tapping rooms.
    /// Map space is metres with y growing downward (same as the JSON data).
    /// </summary>
    public class FloorMapView : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
    {
        public event Action<string> RoomTapped;   // destination id

        public const float MinZoom = 0.7f;
        public const float MaxZoom = 4.5f;

        RectTransform _viewport;
        RectTransform _plan;
        Canvas _canvas;
        float _ppm = 14f;          // canvas units per metre at zoom 1
        float _zoom = 1f;
        Rect _bounds;              // floor bounds in metres
        bool _pinching;
        float _pinchStartDist;
        float _pinchStartZoom;
        readonly List<Transform> _counterScaled = new List<Transform>();
        Rect _focusRect;           // area to frame on Fit (metres)
        bool _hasFocus;

        public float Zoom { get { return _zoom; } }

        /// <summary>Viewport space covered by overlays (bottom panel, top notice) - framing avoids it.</summary>
        public float BottomInset { get; set; }
        public float TopInset { get; set; }

        public static FloorMapView Create(RectTransform parent)
        {
            var rt = UIFactory.Rect(parent, "FloorMap");
            rt.Fill();
            var bg = rt.gameObject.AddComponent<Image>();
            bg.raycastTarget = true;
            rt.gameObject.AddComponent<ThemedGraphic>().Set(ColorRole.MapBackground);
            rt.gameObject.AddComponent<RectMask2D>();
            var view = rt.gameObject.AddComponent<FloorMapView>();
            view._viewport = rt;
            view._plan = UIFactory.Rect(rt, "Plan");
            view._plan.anchorMin = view._plan.anchorMax = new Vector2(0, 1);
            view._plan.pivot = new Vector2(0, 1);
            return view;
        }

        void Awake() { _canvas = GetComponentInParent<Canvas>(); }

        // ------------------------------------------------------------------ rendering

        public void Show(FloorData floor, NavGraph graph, RouteResult route, Destination destination, Func<string, string> floorName)
        {
            UIFactory.Clear(_plan);
            _counterScaled.Clear();
            _hasFocus = false;
            if (floor == null) return;

            // Bounds of everything drawn on this floor (+ margin)
            float minX = 0, minY = 0, maxX = floor.width, maxY = floor.height;
            foreach (var a in floor.areas)
            {
                minX = Mathf.Min(minX, a.x); minY = Mathf.Min(minY, a.y);
                maxX = Mathf.Max(maxX, a.x + a.w); maxY = Mathf.Max(maxY, a.y + a.h);
            }
            const float margin = 3f;
            _bounds = Rect.MinMaxRect(minX - margin, minY - margin, maxX + margin, maxY + margin);

            Canvas.ForceUpdateCanvases();
            float vw = Mathf.Max(200f, _viewport.rect.width);
            _ppm = vw / _bounds.width;
            _plan.sizeDelta = new Vector2(_bounds.width * _ppm, _bounds.height * _ppm);

            // Areas, in z-order
            foreach (var a in floor.areas) if (a.kind == "outline") DrawOutline(a);
            foreach (var a in floor.areas) if (a.kind == "corridor") DrawRect(a, ColorRole.MapCorridor, 0.6f);
            foreach (var a in floor.areas) if (a.kind == "entrance") DrawEntrance(a);
            foreach (var a in floor.areas)
            {
                if (a.kind == "room") DrawRoom(a, destination != null && a.destinationId == destination.id);
                else if (a.kind == "stairs" || a.kind == "lift") DrawCore(a);
            }

            // Route on this floor
            if (route != null && route.found && graph != null)
            {
                var pts = new List<List<Vector2>>();
                List<Vector2> current = null;
                for (int i = 0; i < route.path.Count; i++)
                {
                    var n = route.path[i];
                    bool onFloor = n.floorId == floor.id;
                    bool walkFromPrev = i > 0 && route.edgeKinds[i - 1] == "walk";
                    if (!onFloor) { current = null; continue; }
                    if (current == null || !walkFromPrev)
                    {
                        current = new List<Vector2>();
                        pts.Add(current);
                    }
                    current.Add(new Vector2(n.x, n.y));
                }
                var focusMin = new Vector2(float.MaxValue, float.MaxValue);
                var focusMax = new Vector2(float.MinValue, float.MinValue);
                foreach (var line in pts)
                {
                    DrawPolyline(line, ColorRole.MapRoute, 30f, 0.22f);
                    DrawPolyline(line, ColorRole.MapRoute, 12f, 1f);
                    foreach (var p in line) { focusMin = Vector2.Min(focusMin, p); focusMax = Vector2.Max(focusMax, p); }
                }
                if (pts.Count > 0)
                {
                    _focusRect = Rect.MinMaxRect(focusMin.x - 4f, focusMin.y - 4f, focusMax.x + 4f, focusMax.y + 4f);
                    _hasFocus = true;
                }

                // Floor-change markers
                for (int i = 0; i + 1 < route.path.Count; i++)
                {
                    var a = route.path[i];
                    var b = route.path[i + 1];
                    if (a.floorId == floor.id && b.floorId != floor.id && route.edgeKinds[i] != "walk")
                        DrawTransition(a, route.edgeKinds[i], "To " + floorName(LastOfRun(route, i + 1)));
                    else if (b.floorId == floor.id && a.floorId != floor.id && route.edgeKinds[i] != "walk" &&
                             (i + 2 >= route.path.Count || route.edgeKinds[i + 1] == "walk"))
                        DrawTransition(b, route.edgeKinds[i], "Arrive " + floorName(b.floorId));
                }

                var start = route.path[0];
                if (start.floorId == floor.id) DrawStart(start);
            }

            if (destination != null)
            {
                MapArea area = null;
                foreach (var a in floor.areas) if (a.destinationId == destination.id) area = a;
                if (area != null)
                {
                    var door = graph != null ? graph.GetNode(destination.nodeId) : null;
                    Vector2 pinAt = new Vector2(area.x + area.w / 2f, area.y + area.h / 2f);
                    DrawDestination(pinAt, destination.name);
                    if (!_hasFocus)
                    {
                        _focusRect = new Rect(area.x - 6f, area.y - 6f, area.w + 12f, area.h + 12f);
                        _hasFocus = true;
                    }
                    else if (door != null)
                    {
                        _focusRect = Rect.MinMaxRect(Mathf.Min(_focusRect.xMin, area.x), Mathf.Min(_focusRect.yMin, area.y),
                            Mathf.Max(_focusRect.xMax, area.x + area.w), Mathf.Max(_focusRect.yMax, area.y + area.h));
                    }
                }
            }

            FitToView(false);
        }

        static string LastOfRun(RouteResult route, int index)
        {
            // floor reached after a run of consecutive vertical edges
            int j = index;
            while (j < route.path.Count - 1 && route.edgeKinds[j] != "walk") j++;
            return route.path[j].floorId;
        }

        Vector2 ToPlan(float x, float y)
        {
            return new Vector2((x - _bounds.xMin) * _ppm, -(y - _bounds.yMin) * _ppm);
        }

        RectTransform AreaRect(MapArea a, string name)
        {
            var rt = UIFactory.Rect(_plan, name);
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0, 1);
            rt.anchoredPosition = ToPlan(a.x, a.y);
            rt.sizeDelta = new Vector2(a.w * _ppm, a.h * _ppm);
            return rt;
        }

        void DrawOutline(MapArea a)
        {
            var rt = AreaRect(a, "Outline");
            var fill = rt.gameObject.AddComponent<Image>();
            fill.sprite = SpriteFactory.RoundedRect(24f);
            fill.type = Image.Type.Sliced;
            fill.raycastTarget = false;
            rt.gameObject.AddComponent<ThemedGraphic>().Set(ColorRole.Surface, 0.55f);
            var o = UIFactory.Outline(rt, ColorRole.MapOutline, 24f, 3f);
            o.raycastTarget = false;
        }

        void DrawRect(MapArea a, ColorRole role, float alpha)
        {
            var rt = AreaRect(a, a.kind);
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            rt.gameObject.AddComponent<ThemedGraphic>().Set(role, alpha);
        }

        void DrawEntrance(MapArea a)
        {
            var rt = AreaRect(a, "Entrance");
            var img = rt.gameObject.AddComponent<Image>();
            img.raycastTarget = false;
            rt.gameObject.AddComponent<ThemedGraphic>().Set(ColorRole.Success, 0.35f);
            var label = UIFactory.Text(_plan, a.label, TextSize.Micro * 0.8f, FontWeight.SemiBold, ColorRole.Success, TextAlignmentOptions.Center);
            label.SingleLine();
            var lr = label.rectTransform;
            lr.anchorMin = lr.anchorMax = new Vector2(0, 1);
            lr.pivot = new Vector2(0.5f, 0f);
            lr.sizeDelta = new Vector2(260f, 36f);
            lr.anchoredPosition = ToPlan(a.x + a.w / 2f, a.y) + new Vector2(0, 6f);
        }

        void DrawRoom(MapArea a, bool highlighted)
        {
            var rt = AreaRect(a, "Room_" + a.label);
            const float inset = 3f;
            rt.sizeDelta -= new Vector2(inset * 2, inset * 2);
            rt.anchoredPosition += new Vector2(inset, -inset);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = SpriteFactory.RoundedRect(14f);
            img.type = Image.Type.Sliced;
            rt.gameObject.AddComponent<ThemedGraphic>().Set(highlighted ? ColorRole.MapRoomHighlight : ColorRole.MapRoom);
            if (highlighted) UIFactory.Outline(rt, ColorRole.MapRoute, 14f, 4f);
            var label = UIFactory.Text(rt, a.label, Mathf.Clamp(rt.sizeDelta.x * 0.16f, 14f, 30f), FontWeight.SemiBold,
                highlighted ? ColorRole.TextPrimary : ColorRole.MapLabel, TextAlignmentOptions.Center);
            label.rectTransform.Fill(4f, 4f, 4f, 4f);
            label.enableWordWrapping = false;
            if (!string.IsNullOrEmpty(a.destinationId))
            {
                string id = a.destinationId;
                img.raycastTarget = true;
                var btn = rt.gameObject.AddComponent<Button>();
                btn.targetGraphic = img;
                btn.transition = Selectable.Transition.None;
                btn.onClick.AddListener(() => { if (RoomTapped != null) RoomTapped(id); });
            }
            else img.raycastTarget = false;
        }

        void DrawCore(MapArea a)
        {
            var rt = AreaRect(a, a.kind);
            const float inset = 3f;
            rt.sizeDelta -= new Vector2(inset * 2, inset * 2);
            rt.anchoredPosition += new Vector2(inset, -inset);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = SpriteFactory.RoundedRect(10f);
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
            rt.gameObject.AddComponent<ThemedGraphic>().Set(ColorRole.MapCore);
            float s = Mathf.Min(rt.sizeDelta.x, rt.sizeDelta.y) * 0.6f;
            var ic = UIFactory.Icon(rt, a.kind == "lift" ? "elevator" : "stairs", s, ColorRole.MapLabel);
            ic.rectTransform.Anchor(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(s, s));
        }

        void DrawPolyline(List<Vector2> pts, ColorRole role, float width, float alpha)
        {
            if (pts.Count == 0) return;
            for (int i = 0; i + 1 < pts.Count; i++)
            {
                var a = ToPlan(pts[i].x, pts[i].y);
                var b = ToPlan(pts[i + 1].x, pts[i + 1].y);
                var d = b - a;
                float len = d.magnitude;
                if (len < 0.01f) continue;
                var rt = UIFactory.Rect(_plan, "Seg");
                rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
                rt.pivot = new Vector2(0, 0.5f);
                rt.anchoredPosition = a;
                rt.sizeDelta = new Vector2(len, width);
                rt.localRotation = Quaternion.Euler(0, 0, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
                var img = rt.gameObject.AddComponent<Image>();
                img.raycastTarget = false;
                rt.gameObject.AddComponent<ThemedGraphic>().Set(role, alpha);
            }
            foreach (var p in pts)
            {
                var j = UIFactory.Circle(_plan, "Joint", role, width, alpha);
                Place(j.rectTransform, p);
            }
        }

        void Place(RectTransform rt, Vector2 metres)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = ToPlan(metres.x, metres.y);
        }

        RectTransform Marker(Vector2 metres, string name)
        {
            var rt = UIFactory.Rect(_plan, name);
            Place(rt, metres);
            rt.sizeDelta = Vector2.zero;
            _counterScaled.Add(rt);
            return rt;
        }

        void DrawStart(MapNode n)
        {
            var m = Marker(new Vector2(n.x, n.y), "StartMarker");
            var pulse = UIFactory.Circle(m, "Pulse", ColorRole.Primary, 110f, 0.45f);
            pulse.gameObject.AddComponent<Pulse>();
            UIFactory.Circle(m, "Ring", ColorRole.White, 56f);
            UIFactory.Circle(m, "Dot", ColorRole.Primary, 38f);
            Label(m, "Start", new Vector2(0, -52f), false);
        }

        void DrawDestination(Vector2 metres, string name)
        {
            var m = Marker(metres, "DestinationMarker");
            var glow = UIFactory.Image(m, "Glow", ColorRole.Primary, 0.5f, SpriteFactory.Glow());
            glow.rectTransform.sizeDelta = new Vector2(180f, 180f);
            var pin = UIFactory.Icon(m, "place", 104f, ColorRole.Primary);
            pin.rectTransform.anchoredPosition = new Vector2(0, 40f);
            Label(m, name, new Vector2(0, 120f), true);
        }

        void DrawTransition(MapNode n, string kind, string text)
        {
            var m = Marker(new Vector2(n.x, n.y), "FloorChange");
            UIFactory.Circle(m, "Bg", ColorRole.Warning, 84f);
            var ic = UIFactory.Icon(m, kind == "lift" ? "elevator" : "stairs", 50f, ColorRole.Background);
            ic.rectTransform.anchoredPosition = Vector2.zero;
            Label(m, text, new Vector2(0, 74f), false);
        }

        void Label(RectTransform parent, string text, Vector2 offset, bool strong)
        {
            var bg = UIFactory.RoundRect(parent, "Label", strong ? ColorRole.Primary : ColorRole.Background, 26f, strong ? 1f : 0.9f);
            var rt = bg.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = offset;
            rt.HStack(0, UIFactory.Pad(22f, 10f), TextAnchor.MiddleCenter);
            var fit = bg.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            UIFactory.Text(rt, text, TextSize.Micro, FontWeight.SemiBold, strong ? ColorRole.OnPrimary : ColorRole.TextPrimary,
                TextAlignmentOptions.Center).SingleLine();
        }

        // ------------------------------------------------------------------ camera (pan / zoom)

        /// <summary>Frames the route / destination (or the whole floor when there is none).</summary>
        public void FitToView(bool animate)
        {
            var target = _hasFocus ? _focusRect : _bounds;
            var vr = _viewport.rect;
            float visibleH = Mathf.Max(200f, vr.height - BottomInset - TopInset);
            float zx = vr.width * 0.92f / (target.width * _ppm);
            float zy = visibleH * 0.92f / (target.height * _ppm);
            float z = Mathf.Clamp(Mathf.Min(zx, zy), MinZoom, _hasFocus ? 2.4f : MaxZoom);
            Vector2 center = ToPlan(target.center.x, target.center.y);
            Vector2 viewCenter = new Vector2(vr.width / 2f, -TopInset - visibleH / 2f);
            Vector2 pos = viewCenter - center * z;
            if (!animate)
            {
                SetTransform(z, pos);
                return;
            }
            float z0 = _zoom;
            Vector2 p0 = _plan.anchoredPosition;
            Tween.Run(0.3f, t =>
            {
                if (this == null) return;
                float e = Ease.OutCubic(t);
                SetTransform(Mathf.Lerp(z0, z, e), Vector2.Lerp(p0, pos, e));
            });
        }

        public void ShowWholeFloor()
        {
            _hasFocus = false;
            FitToView(true);
        }

        public void ZoomBy(float factor)
        {
            var vr = _viewport.rect;
            float visibleH = Mathf.Max(200f, vr.height - BottomInset - TopInset);
            ZoomAt(_zoom * factor, new Vector2(vr.width / 2f, -TopInset - visibleH / 2f), true);
        }

        void ZoomAt(float newZoom, Vector2 anchor, bool animate)
        {
            newZoom = Mathf.Clamp(newZoom, MinZoom, MaxZoom);
            Vector2 q = (anchor - _plan.anchoredPosition) / _zoom;
            Vector2 pos = anchor - q * newZoom;
            if (!animate) { SetTransform(newZoom, pos); return; }
            float z0 = _zoom;
            Vector2 p0 = _plan.anchoredPosition;
            Tween.Run(0.18f, t =>
            {
                if (this == null) return;
                float e = Ease.OutCubic(t);
                SetTransform(Mathf.Lerp(z0, newZoom, e), Vector2.Lerp(p0, pos, e));
            });
        }

        void SetTransform(float zoom, Vector2 pos)
        {
            _zoom = zoom;
            _plan.localScale = new Vector3(zoom, zoom, 1f);
            _plan.anchoredPosition = Clamp(pos);
            float inv = 1f / Mathf.Max(0.01f, zoom);
            foreach (var t in _counterScaled) if (t != null) t.localScale = new Vector3(inv, inv, 1f);
        }

        Vector2 Clamp(Vector2 pos)
        {
            // Keep at least a quarter of the viewport covered by the plan.
            var vr = _viewport.rect;
            float w = _plan.sizeDelta.x * _zoom, h = _plan.sizeDelta.y * _zoom;
            float slackX = vr.width * 0.75f, slackY = vr.height * 0.75f;
            pos.x = Mathf.Clamp(pos.x, vr.width - w - slackX, slackX);
            pos.y = Mathf.Clamp(pos.y, -slackY, -vr.height + h + slackY);
            return pos;
        }

        Vector2 ScreenToViewport(Vector2 screen)
        {
            Vector2 local;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewport, screen, null, out local);
            var r = _viewport.rect;
            return new Vector2(local.x - r.xMin, local.y - r.yMax);
        }

        float CanvasScale { get { return _canvas != null ? _canvas.scaleFactor : 1f; } }

        public void OnBeginDrag(PointerEventData e) { }

        public void OnDrag(PointerEventData e)
        {
            if (_pinching || Input.touchCount > 1) return;
            SetTransform(_zoom, _plan.anchoredPosition + e.delta / CanvasScale);
        }

        public void OnEndDrag(PointerEventData e) { }

        public void OnScroll(PointerEventData e)
        {
            float factor = e.scrollDelta.y > 0 ? 1.15f : 1f / 1.15f;
            ZoomAt(_zoom * factor, ScreenToViewport(e.position), false);
        }

        void Update()
        {
            if (Input.touchCount == 2)
            {
                var t0 = Input.GetTouch(0);
                var t1 = Input.GetTouch(1);
                float dist = Vector2.Distance(t0.position, t1.position);
                Vector2 mid = (t0.position + t1.position) / 2f;
                if (!_pinching)
                {
                    if (!RectTransformUtility.RectangleContainsScreenPoint(_viewport, mid, null)) return;
                    _pinching = true;
                    _pinchStartDist = Mathf.Max(1f, dist);
                    _pinchStartZoom = _zoom;
                    return;
                }
                ZoomAt(_pinchStartZoom * dist / _pinchStartDist, ScreenToViewport(mid), false);
                // pan with the pinch midpoint
                Vector2 delta = (t0.deltaPosition + t1.deltaPosition) / 2f / CanvasScale;
                SetTransform(_zoom, _plan.anchoredPosition + delta);
            }
            else if (_pinching && Input.touchCount == 0)
            {
                _pinching = false;
            }
        }
    }
}
