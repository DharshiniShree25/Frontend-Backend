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

        public void Load()
        {
            LoadError = null;
            _cache.Clear();
            _areaByDestination.Clear();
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
                Graph = new NavGraph(Data);
                foreach (var err in Graph.ValidationErrors) Debug.LogWarning("[SCAD NAV] Map: " + err);
                foreach (var f in Data.floors)
                    foreach (var a in f.areas)
                        if (!string.IsNullOrEmpty(a.destinationId)) _areaByDestination[a.destinationId] = a;
            }
            catch (Exception e)
            {
                LoadError = "Indoor map could not be read: " + e.Message;
                Debug.LogError("[SCAD NAV] " + LoadError);
                Graph = null;
            }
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
