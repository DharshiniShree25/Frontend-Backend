using System;
using System.Collections.Generic;
using UnityEngine;
using SCADNav.Data;
using SCADNav.Navigation;

namespace SCADNav.Managers
{
    /// <summary>Loads the indoor map graph and answers route queries with A*.</summary>
    public class MapManager
    {
        public const string ResourcePath = "Data/scad_map";

        public MapData Data { get; private set; }
        public NavGraph Graph { get; private set; }
        public string LoadError { get; private set; }
        public bool IsLoaded { get { return Graph != null; } }
        public bool IsFixture { get { return Data == null || Data.datasetStatus == "development_fixture"; } }
        public bool IsApproximate { get { return Data == null || Data.datasetStatus != "verified"; } }

        readonly Dictionary<string, RouteResult> _cache = new Dictionary<string, RouteResult>();
        readonly Dictionary<string, MapArea> _areaByDestination = new Dictionary<string, MapArea>();
        readonly List<MapNode> _baseNodes = new List<MapNode>();
        readonly List<MapEdge> _baseEdges = new List<MapEdge>();
        readonly Dictionary<string, int> _baseAreaCounts = new Dictionary<string, int>();

        public void Load()
        {
            LoadError = null;
            _cache.Clear();
            _areaByDestination.Clear();
            _baseNodes.Clear();
            _baseEdges.Clear();
            _baseAreaCounts.Clear();
            var asset = Resources.Load<TextAsset>(ResourcePath);
            if (asset == null)
            {
                LoadError = "Indoor map data is missing (" + ResourcePath + ".json).";
                Debug.LogError("[SCAD NAV] " + LoadError);
                return;
            }
            try
            {
                Data = JsonUtility.FromJson<MapData>(asset.text);
                Data.floors.Sort((a, b) => a.level.CompareTo(b.level));
                _baseNodes.AddRange(Data.nodes);
                _baseEdges.AddRange(Data.edges);
                foreach (var f in Data.floors)
                    _baseAreaCounts[f.id] = f.areas != null ? f.areas.Count : 0;
                RebuildGraphAndAreas();
            }
            catch (Exception e)
            {
                LoadError = "Indoor map could not be read: " + e.Message;
                Debug.LogError("[SCAD NAV] " + LoadError);
                Graph = null;
            }
        }

        public void ClearRouteCache()
        {
            _cache.Clear();
        }

        public void ApplyCustomClassrooms(IList<CustomClassroomRecord> customClassrooms)
        {
            if (Data == null) return;
            _cache.Clear();
            Data.nodes.Clear();
            Data.nodes.AddRange(_baseNodes);
            Data.edges.Clear();
            Data.edges.AddRange(_baseEdges);

            foreach (var f in Data.floors)
            {
                int baseCount;
                if (_baseAreaCounts.TryGetValue(f.id, out baseCount) && f.areas.Count > baseCount)
                    f.areas.RemoveRange(baseCount, f.areas.Count - baseCount);
            }

            if (customClassrooms != null)
            {
                for (int i = 0; i < customClassrooms.Count; i++)
                {
                    var rec = customClassrooms[i];
                    if (rec == null || string.IsNullOrEmpty(rec.id)) continue;
                    FloorData floor = null;
                    foreach (var f in Data.floors)
                        if (f.id == rec.floorId) { floor = f; break; }
                    if (floor == null) continue;

                    MapNode anchor = FindCorridorAnchor(rec.floorId, rec.anchorNodeId);
                    if (anchor == null) continue;

                    string doorId = "custom_door_" + rec.id;
                    float yOffset = ((i % 3) - 1) * 1.1f;
                    float doorX = Mathf.Clamp(anchor.x - 1.55f, 1.8f, floor.width - 1.8f);
                    float doorY = Mathf.Clamp(anchor.y + yOffset, 2.0f, floor.height - 2.0f);

                    Data.nodes.Add(new MapNode
                    {
                        id = doorId,
                        floorId = rec.floorId,
                        x = doorX,
                        y = doorY,
                        kind = "door",
                        label = rec.roomNumber
                    });
                    Data.edges.Add(new MapEdge { a = anchor.id, b = doorId, kind = "walk" });
                    floor.areas.Add(new MapArea
                    {
                        id = "custom_area_" + rec.id,
                        kind = "room",
                        label = rec.roomNumber,
                        x = Mathf.Max(0.2f, doorX - 2.8f),
                        y = Mathf.Max(0.2f, doorY - 1.5f),
                        w = 2.8f,
                        h = 3.0f,
                        destinationId = rec.id
                    });
                }
            }

            RebuildGraphAndAreas();
        }

        public List<MapNode> CorridorStopsForFloor(string floorId)
        {
            var list = new List<MapNode>();
            foreach (var n in _baseNodes)
                if (n.floorId == floorId && (n.kind == "corridor" || n.kind == "stairs" || n.kind == "entrance"))
                    list.Add(n);
            list.Sort((a, b) => b.y.CompareTo(a.y));
            return list;
        }

        MapNode FindCorridorAnchor(string floorId, string preferredNodeId)
        {
            MapNode preferred = null;
            MapNode firstCorridor = null;
            foreach (var n in _baseNodes)
            {
                if (n.floorId != floorId) continue;
                if (n.id == preferredNodeId) preferred = n;
                if (firstCorridor == null && n.kind == "corridor") firstCorridor = n;
            }
            if (preferred != null && preferred.kind != "door") return preferred;
            if (preferred != null)
            {
                foreach (var e in _baseEdges)
                {
                    string otherId = e.a == preferred.id ? e.b : (e.b == preferred.id ? e.a : null);
                    if (otherId == null) continue;
                    foreach (var n in _baseNodes)
                        if (n.id == otherId && n.floorId == floorId && n.kind == "corridor") return n;
                }
                return preferred;
            }
            return firstCorridor;
        }

        void RebuildGraphAndAreas()
        {
            _areaByDestination.Clear();
            Graph = new NavGraph(Data);
            foreach (var err in Graph.ValidationErrors) Debug.LogWarning("[SCAD NAV] Map: " + err);
            foreach (var f in Data.floors)
                foreach (var a in f.areas)
                    if (!string.IsNullOrEmpty(a.destinationId)) _areaByDestination[a.destinationId] = a;
        }

        public IList<FloorData> Floors { get { return Data != null ? (IList<FloorData>)Data.floors : new FloorData[0]; } }
        public bool HasMultipleFloors { get { return Floors.Count > 1; } }

        public FloorData Floor(string id) { return Graph != null ? Graph.GetFloor(id) : null; }
        public string FloorName(string id) { return Graph != null ? Graph.FloorName(id) : id; }

        public MapArea AreaFor(string destinationId)
        {
            MapArea a;
            return destinationId != null && _areaByDestination.TryGetValue(destinationId, out a) ? a : null;
        }

        public IList<StartPoint> StartPoints
        {
            get { return Data != null ? (IList<StartPoint>)Data.startPoints : new StartPoint[0]; }
        }

        public StartPoint GetStartPoint(string id)
        {
            if (Data == null) return null;
            StartPoint fallback = null;
            foreach (var s in Data.startPoints)
            {
                if (s.id == id) return s;
                if (s.isDefault && fallback == null) fallback = s;
            }
            return fallback ?? (Data.startPoints.Count > 0 ? Data.startPoints[0] : null);
        }

        public RouteResult Route(StartPoint from, Destination to, RouteMode mode)
        {
            if (Graph == null)
                return new RouteResult { failureReason = LoadError ?? "Map not loaded." };
            if (from == null)
                return new RouteResult { failureReason = "No start point available." };
            if (to == null || string.IsNullOrEmpty(to.nodeId) || !Graph.HasNode(to.nodeId))
                return new RouteResult { failureReason = "This destination has no verified map position yet." };

            string key = from.nodeId + "|" + to.id + "|" + mode;
            RouteResult cached;
            if (_cache.TryGetValue(key, out cached)) return cached;

            var route = AStarPathfinder.FindPath(Graph, from.nodeId, to.nodeId, mode);
            if (route.found) InstructionBuilder.Build(route, Graph, from.label, to.name);
            _cache[key] = route;
            return route;
        }

        public static string FormatDistance(float metres)
        {
            if (metres < 1000f) return Mathf.Max(1, Mathf.RoundToInt(metres)) + " m";
            return (metres / 1000f).ToString("0.0") + " km";
        }

        public static string FormatDuration(float seconds)
        {
            int mins = Mathf.Max(1, Mathf.CeilToInt(seconds / 60f));
            return mins + " min";
        }
    }
}
