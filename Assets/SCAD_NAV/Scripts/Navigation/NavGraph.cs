using System;
using System.Collections.Generic;
using SCADNav.Data;

namespace SCADNav.Navigation
{
    public enum RouteMode
    {
        Standard,   // legacy balanced route
        StepFree,   // lifts only
        Fast,
        Neutral,
        Slow
    }

    /// <summary>Directed adjacency entry (edges in the JSON are bidirectional).</summary>
    public class NavLink
    {
        public string to;
        public string kind;        // walk | stairs | lift
        public float cost;         // metre-equivalent cost used by A*
        public float distance;     // physical walking distance in metres
        public int floorDelta;     // signed change in floor level
    }

    /// <summary>
    /// Routable graph built from <see cref="MapData"/>. Pure C# so it can be unit tested outside Unity.
    /// </summary>
    public class NavGraph
    {
        public readonly MapData Data;
        readonly Dictionary<string, MapNode> _nodes = new Dictionary<string, MapNode>();
        readonly Dictionary<string, List<NavLink>> _adj = new Dictionary<string, List<NavLink>>();
        readonly Dictionary<string, FloorData> _floors = new Dictionary<string, FloorData>();

        public NavGraph(MapData data)
        {
            if (data == null) throw new ArgumentNullException("data");
            Data = data;
            foreach (var f in data.floors) _floors[f.id] = f;
            foreach (var n in data.nodes)
            {
                _nodes[n.id] = n;
                _adj[n.id] = new List<NavLink>();
            }
            foreach (var e in data.edges)
            {
                MapNode a, b;
                if (!_nodes.TryGetValue(e.a, out a) || !_nodes.TryGetValue(e.b, out b))
                {
                    ValidationErrors.Add("Edge references unknown node: " + e.a + " -> " + e.b);
                    continue;
                }
                AddLink(a, b, e.kind);
                AddLink(b, a, e.kind);
            }
        }

        /// <summary>Problems found while building the graph (unknown node references etc.).</summary>
        public readonly List<string> ValidationErrors = new List<string>();

        void AddLink(MapNode from, MapNode to, string kind)
        {
            int dl = LevelOf(to.floorId) - LevelOf(from.floorId);
            float planar = Planar(from, to);
            var link = new NavLink { to = to.id, kind = string.IsNullOrEmpty(kind) ? "walk" : kind, floorDelta = dl };
            int floors = Math.Abs(dl);
            switch (link.kind)
            {
                case "stairs":
                    link.cost = planar + Data.stairsCostPerFloor * Math.Max(1, floors);
                    link.distance = planar + Data.stairsCostPerFloor * Math.Max(1, floors);
                    break;
                case "lift":
                    link.cost = Data.liftWaitCost + Data.liftCostPerFloor * Math.Max(1, floors);
                    link.distance = 0f;
                    break;
                default:
                    link.cost = planar;
                    link.distance = planar;
                    break;
            }
            _adj[from.id].Add(link);
        }

        public static float Planar(MapNode a, MapNode b)
        {
            float dx = a.x - b.x, dy = a.y - b.y;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        public bool HasNode(string id) { return id != null && _nodes.ContainsKey(id); }

        public MapNode GetNode(string id)
        {
            MapNode n;
            return id != null && _nodes.TryGetValue(id, out n) ? n : null;
        }

        public IList<NavLink> LinksFrom(string id)
        {
            List<NavLink> l;
            return id != null && _adj.TryGetValue(id, out l) ? (IList<NavLink>)l : new NavLink[0];
        }

        public FloorData GetFloor(string id)
        {
            FloorData f;
            return id != null && _floors.TryGetValue(id, out f) ? f : null;
        }

        public int LevelOf(string floorId)
        {
            var f = GetFloor(floorId);
            return f != null ? f.level : 0;
        }

        public string FloorName(string floorId)
        {
            var f = GetFloor(floorId);
            return f != null ? f.name : floorId;
        }

        public IEnumerable<MapNode> Nodes { get { return _nodes.Values; } }
    }
}
