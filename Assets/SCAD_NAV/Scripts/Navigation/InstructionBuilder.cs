using System;
using System.Collections.Generic;
using SCADNav.Data;

namespace SCADNav.Navigation
{
    public enum StepKind { Start, Straight, TurnLeft, TurnRight, SlightLeft, SlightRight, StairsUp, StairsDown, LiftUp, LiftDown, Arrive }

    public class RouteStep
    {
        public StepKind kind;
        public string text;
        public float distance;      // metres covered by this step (0 for turns / vertical moves)
        public string floorId;      // floor on which the step starts
        public int pathIndex;       // index into RouteResult.path where the step starts
    }

    /// <summary>Turns an A* node path into human readable turn-by-turn steps.</summary>
    public static class InstructionBuilder
    {
        const float TurnThresholdDeg = 30f;
        const float SlightThresholdDeg = 60f;

        public static void Build(RouteResult route, NavGraph graph, string startLabel, string destinationName)
        {
            if (route == null) return;
            route.steps.Clear();
            if (!route.found || route.path.Count == 0) return;
            var p = route.path;
            route.steps.Add(new RouteStep
            {
                kind = StepKind.Start,
                text = StartText(string.IsNullOrEmpty(startLabel) ? Label(p[0]) : startLabel, graph.FloorName(p[0].floorId)),
                floorId = p[0].floorId,
                pathIndex = 0
            });
            if (p.Count == 1)
            {
                route.steps.Add(new RouteStep { kind = StepKind.Arrive, text = destinationName + " is right here", floorId = p[0].floorId, pathIndex = 0 });
                return;
            }

            int last = p.Count - 1;
            bool endsAtDoor = p[last].kind == "door" && last >= 2 && route.edgeKinds[last - 1] == "walk"
                              && p[last - 1].floorId == p[last].floorId;

            float walked = 0f;
            int walkStartIndex = 0;
            string corridorName = null;

            int i = 0;
            while (i < last)
            {
                string kind = route.edgeKinds[i];
                if (kind == "stairs" || kind == "lift")
                {
                    FlushWalk(route, ref walked, walkStartIndex, corridorName, p);
                    int j = i;
                    while (j < last && route.edgeKinds[j] == kind) j++;
                    int delta = graph.LevelOf(p[j].floorId) - graph.LevelOf(p[i].floorId);
                    bool up = delta > 0;
                    string target = graph.FloorName(p[j].floorId);
                    route.steps.Add(new RouteStep
                    {
                        kind = kind == "stairs" ? (up ? StepKind.StairsUp : StepKind.StairsDown) : (up ? StepKind.LiftUp : StepKind.LiftDown),
                        text = kind == "stairs"
                            ? "Take the stairs " + (up ? "up" : "down") + " to the " + target
                            : "Take the lift " + (up ? "up" : "down") + " to the " + target,
                        floorId = p[i].floorId,
                        pathIndex = i
                    });
                    i = j;
                    walkStartIndex = i;
                    corridorName = null;
                    continue;
                }

                // Walking edge p[i] -> p[i+1]
                float seg = NavGraph.Planar(p[i], p[i + 1]);
                walked += seg;
                if (corridorName == null && p[i + 1].kind == "corridor" && !string.IsNullOrEmpty(p[i + 1].label))
                    corridorName = p[i + 1].label;
                int next = i + 1;

                // Arrival through a door: announce which side the destination is on instead of a turn.
                if (endsAtDoor && next == last - 1)
                {
                    // continue walking up to the corridor node in front of the door, then arrive
                    i = next;
                    float doorSeg = NavGraph.Planar(p[last - 1], p[last]);
                    walked += doorSeg;
                    string side = null;
                    if (last - 2 >= 0 && route.edgeKinds[last - 2] == "walk")
                    {
                        float cross = Cross(p[last - 2], p[last - 1], p[last]);
                        side = cross > 0 ? "right" : "left";
                    }
                    FlushWalk(route, ref walked, walkStartIndex, corridorName, p);
                    route.steps.Add(new RouteStep
                    {
                        kind = StepKind.Arrive,
                        text = side != null
                            ? destinationName + " will be on your " + side
                            : "Arrive at " + destinationName,
                        floorId = p[last].floorId,
                        pathIndex = last
                    });
                    return;
                }

                if (next < last && route.edgeKinds[next] == "walk")
                {
                    float angle = SignedTurn(p[i], p[next], p[next + 1]);
                    float abs = Math.Abs(angle);
                    if (abs >= TurnThresholdDeg)
                    {
                        FlushWalk(route, ref walked, walkStartIndex, corridorName, p);
                        bool right = angle > 0;
                        StepKind k = abs < SlightThresholdDeg
                            ? (right ? StepKind.SlightRight : StepKind.SlightLeft)
                            : (right ? StepKind.TurnRight : StepKind.TurnLeft);
                        string where = DescribeTowards(p[next + 1]);
                        route.steps.Add(new RouteStep
                        {
                            kind = k,
                            text = (abs < SlightThresholdDeg ? "Bear " : "Turn ") + (right ? "right" : "left") + where,
                            floorId = p[next].floorId,
                            pathIndex = next
                        });
                        walkStartIndex = next;
                        corridorName = null;
                    }
                }
                i = next;
            }

            FlushWalk(route, ref walked, walkStartIndex, corridorName, p);
            route.steps.Add(new RouteStep
            {
                kind = StepKind.Arrive,
                text = "Arrive at " + destinationName,
                floorId = p[last].floorId,
                pathIndex = last
            });
        }

        static void FlushWalk(RouteResult route, ref float walked, int startIndex, string corridor, List<MapNode> p)
        {
            if (walked < 0.5f) { walked = 0f; return; }
            int metres = Math.Max(1, (int)Math.Round(walked));
            string startId = p[startIndex].id ?? "";
            string text;
            if (startId.EndsWith("_slide", StringComparison.Ordinal))
                text = "Walk " + metres + " m up the entrance slide (ramp)";
            else if (startId.EndsWith("_steps", StringComparison.Ordinal))
                text = "Walk " + metres + " m up the entrance steps";
            else
                text = "Walk " + metres + " m" + (string.IsNullOrEmpty(corridor) ? "" : " along the " + corridor.ToLowerInvariant());

            route.steps.Add(new RouteStep
            {
                kind = StepKind.Straight,
                text = text,
                distance = walked,
                floorId = p[startIndex].floorId,
                pathIndex = startIndex
            });
            walked = 0f;
        }

        static string StartText(string label, string floorName)
        {
            // Avoid "Lift Lobby (Second Floor) (Second Floor)" when the label already names the floor.
            bool mentionsFloor = label.IndexOf(floorName, StringComparison.OrdinalIgnoreCase) >= 0
                                 || label.IndexOf("floor", StringComparison.OrdinalIgnoreCase) >= 0;
            return "Start at " + label + (mentionsFloor ? "" : " (" + floorName + ")");
        }

        static string DescribeTowards(MapNode n)
        {
            switch (n.kind)
            {
                case "stairs": return " towards the stairs";
                case "lift": return " towards the lift";
                case "entrance": return " towards " + Label(n);
                case "door": return " towards " + Label(n);
                case "corridor":
                    if (n.id != null && n.id.EndsWith("_hall", StringComparison.Ordinal))
                        return " into the open hall";
                    if (n.label != null && n.label.IndexOf("Main corridor", StringComparison.OrdinalIgnoreCase) >= 0)
                        return " onto the main corridor";
                    return string.IsNullOrEmpty(n.label) ? "" : " towards " + n.label;
                default: return "";
            }
        }

        static string Label(MapNode n)
        {
            return string.IsNullOrEmpty(n.label) ? n.id : n.label;
        }

        /// <summary>
        /// Map space has y growing downward, so a positive 2D cross product means a clockwise
        /// (right-hand) turn as seen on the map.
        /// </summary>
        static float Cross(MapNode a, MapNode b, MapNode c)
        {
            float ux = b.x - a.x, uy = b.y - a.y;
            float vx = c.x - b.x, vy = c.y - b.y;
            return ux * vy - uy * vx;
        }

        /// <summary>Signed turn angle in degrees at b (positive = right turn on the map).</summary>
        static float SignedTurn(MapNode a, MapNode b, MapNode c)
        {
            float ux = b.x - a.x, uy = b.y - a.y;
            float vx = c.x - b.x, vy = c.y - b.y;
            double ang = Math.Atan2(ux * vy - uy * vx, ux * vx + uy * vy);
            return (float)(ang * 180.0 / Math.PI);
        }
    }
}
