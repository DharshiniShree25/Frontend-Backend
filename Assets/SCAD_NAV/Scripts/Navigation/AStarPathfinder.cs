using System;
using System.Collections.Generic;
using SCADNav.Data;

namespace SCADNav.Navigation
{
    public class RouteResult
    {
        public bool found;
        public string failureReason;
        public string startNodeId;
        public string goalNodeId;
        public RouteMode mode;
        public readonly List<MapNode> path = new List<MapNode>();
        public readonly List<string> edgeKinds = new List<string>();   // edgeKinds[i] connects path[i] -> path[i+1]
        public float distanceMeters;
        public float costMeters;
        public float durationSeconds;
        public int floorChanges;
        public int expandedNodes;
        public readonly List<RouteStep> steps = new List<RouteStep>();

        /// <summary>Floors touched by the route in travel order (no duplicates).</summary>
        public List<string> FloorsInOrder()
        {
            var list = new List<string>();
            foreach (var n in path)
                if (list.Count == 0 || list[list.Count - 1] != n.floorId)
                    if (!list.Contains(n.floorId)) list.Add(n.floorId);
            return list;
        }
    }

    /// <summary>
    /// Graph-based A* over the indoor map. Heuristic = planar straight-line distance, which never
    /// overestimates because every edge cost is >= its planar length (vertical edges add a positive cost).
    /// </summary>
    public static class AStarPathfinder
    {
        public static RouteResult FindPath(NavGraph graph, string startId, string goalId, RouteMode mode)
        {
            var result = new RouteResult { startNodeId = startId, goalNodeId = goalId, mode = mode };
            if (graph == null) { result.failureReason = "Map not loaded."; return result; }
            var start = graph.GetNode(startId);
            var goal = graph.GetNode(goalId);
            if (start == null) { result.failureReason = "Start point is not on the map."; return result; }
            if (goal == null) { result.failureReason = "Destination is not connected to the map."; return result; }

            if (startId == goalId)
            {
                result.found = true;
                result.path.Add(start);
                return result;
            }

            var gScore = new Dictionary<string, float>();
            var cameFrom = new Dictionary<string, string>();
            var cameKind = new Dictionary<string, string>();
            var closed = new HashSet<string>();
            var open = new MinHeap();

            gScore[startId] = 0f;
            open.Push(startId, Heuristic(start, goal));

            while (open.Count > 0)
            {
                string current = open.Pop();
                if (closed.Contains(current)) continue;   // stale heap entry
                if (current == goalId) break;
                closed.Add(current);
                result.expandedNodes++;

                float gCurrent = gScore[current];
                foreach (var link in graph.LinksFrom(current))
                {
                    if (mode == RouteMode.StepFree && link.kind == "stairs") continue;
                    if (closed.Contains(link.to)) continue;
                    float tentative = gCurrent + link.cost;
                    float existing;
                    if (gScore.TryGetValue(link.to, out existing) && tentative >= existing) continue;
                    gScore[link.to] = tentative;
                    cameFrom[link.to] = current;
                    cameKind[link.to] = link.kind;
                    open.Push(link.to, tentative + Heuristic(graph.GetNode(link.to), goal));
                }
            }

            if (!cameFrom.ContainsKey(goalId))
            {
                result.failureReason = mode == RouteMode.StepFree
                    ? "No step-free route found between these points."
                    : "No route found between these points.";
                return result;
            }

            // Reconstruct
            var ids = new List<string>();
            var kinds = new List<string>();
            string cursor = goalId;
            ids.Add(cursor);
            while (cameFrom.ContainsKey(cursor))
            {
                kinds.Add(cameKind[cursor]);
                cursor = cameFrom[cursor];
                ids.Add(cursor);
            }
            ids.Reverse();
            kinds.Reverse();

            result.found = true;
            for (int i = 0; i < ids.Count; i++) result.path.Add(graph.GetNode(ids[i]));
            result.edgeKinds.AddRange(kinds);
            result.costMeters = gScore[goalId];

            // Distance / floor changes
            for (int i = 0; i + 1 < result.path.Count; i++)
            {
                var a = result.path[i];
                var b = result.path[i + 1];
                foreach (var l in graph.LinksFrom(a.id))
                {
                    if (l.to == b.id && l.kind == result.edgeKinds[i])
                    {
                        result.distanceMeters += l.distance;
                        if (l.floorDelta != 0) result.floorChanges++;
                        break;
                    }
                }
            }
            float speed = graph.Data.walkingSpeed > 0.1f ? graph.Data.walkingSpeed : 1.2f;
            if (mode == RouteMode.Fast) speed = 1.5f;
            else if (mode == RouteMode.Slow) speed = 0.8f;
            else if (mode == RouteMode.StepFree) speed = 1.0f;
            result.durationSeconds = result.costMeters / speed;
            return result;
        }

        static float Heuristic(MapNode a, MapNode b)
        {
            return NavGraph.Planar(a, b);
        }

        /// <summary>Minimal binary min-heap keyed by float priority (Unity's .NET profile has no PriorityQueue).</summary>
        class MinHeap
        {
            readonly List<KeyValuePair<float, string>> _items = new List<KeyValuePair<float, string>>();
            public int Count { get { return _items.Count; } }

            public void Push(string id, float priority)
            {
                _items.Add(new KeyValuePair<float, string>(priority, id));
                int i = _items.Count - 1;
                while (i > 0)
                {
                    int parent = (i - 1) / 2;
                    if (_items[parent].Key <= _items[i].Key) break;
                    Swap(i, parent);
                    i = parent;
                }
            }

            public string Pop()
            {
                var top = _items[0].Value;
                int last = _items.Count - 1;
                _items[0] = _items[last];
                _items.RemoveAt(last);
                int i = 0;
                while (true)
                {
                    int l = i * 2 + 1, r = l + 1, smallest = i;
                    if (l < _items.Count && _items[l].Key < _items[smallest].Key) smallest = l;
                    if (r < _items.Count && _items[r].Key < _items[smallest].Key) smallest = r;
                    if (smallest == i) break;
                    Swap(i, smallest);
                    i = smallest;
                }
                return top;
            }

            void Swap(int a, int b)
            {
                var t = _items[a];
                _items[a] = _items[b];
                _items[b] = t;
            }
        }
    }
}
