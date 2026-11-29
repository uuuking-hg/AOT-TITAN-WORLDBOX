using System.Collections.Generic;
using UnityEngine;

// ===== 驻屯兵的地面寻路。BFS，会绕开建筑和被占用的格子。 =====

namespace AotWings
{
    internal static class GuardGroundRoute
    {

        private const int SearchLimit = 6144;
        private const int LegLength = 32;
        private static readonly int[] StepX = { 1, 0, -1, 0 };
        private static readonly int[] StepY = { 0, 1, 0, -1 };
        private static readonly SortedSet<Node> Open = new SortedSet<Node>();
        private static readonly Dictionary<WorldTile, Node> Best = new Dictionary<WorldTile, Node>();

        private sealed class Node : System.IComparable<Node>
        {
            internal WorldTile Tile;
            internal Node Parent;
            internal int Steps, Remaining, Order;

            public int CompareTo(Node other)
            {
                int score = (Steps + Remaining).CompareTo(other.Steps + other.Remaining);
                if (score != 0) return score;
                int distance = Remaining.CompareTo(other.Remaining);
                return distance != 0 ? distance : Order.CompareTo(other.Order);
            }
        }

        internal static bool Walkable(WorldTile tile) => Corps.SafeGround(tile) && tile.building == null;

        internal static bool Adjacent(WorldTile from, WorldTile to) => from != null && Distance(from, to) <= 1;

        internal static bool Plan(WorldTile start, WorldTile goal, List<WorldTile> route, bool survey = false,
            System.Predicate<WorldTile> safeStep = null)
        {
            route.Clear();
            if (start == null || !CanWalk(goal, survey) || start == goal) return false;
            int origin = ScenarioGates.Enclosure(start), destination = ScenarioGates.Enclosure(goal);

            int fixedRings = ~(origin ^ destination);
            Open.Clear();
            Best.Clear();
            var first = new Node { Tile = start, Remaining = Distance(start, goal) };
            Open.Add(first);
            Best.Add(start, first);
            Node closest = first;
            int order = 0;
            for (int expanded = 0; expanded < SearchLimit && Open.Count > 0; expanded++)
            {
                Node node = Open.Min;
                Open.Remove(node);
                if (Best[node.Tile] != node) continue;
                if (node.Remaining < closest.Remaining) closest = node;
                if (node.Tile == goal || first.Remaining - node.Remaining >= LegLength) break;
                for (int direction = 0; direction < StepX.Length; direction++)
                {
                    WorldTile tile = World.world.GetTile(node.Tile.x + StepX[direction], node.Tile.y + StepY[direction]);
                    if (!CanWalk(tile, survey) || ((ScenarioGates.Enclosure(tile) ^ origin) & fixedRings) != 0 ||
                        Best.TryGetValue(tile, out Node prior) && prior.Steps <= node.Steps + 1 ||
                        safeStep != null && !safeStep(tile)) continue;
                    var neighbor = new Node {
                        Tile = tile, Parent = node, Steps = node.Steps + 1,
                        Remaining = Distance(tile, goal), Order = ++order
                    };
                    Best[tile] = neighbor;
                    Open.Add(neighbor);
                }
            }

            float gained = first.Remaining - closest.Remaining;
            bool useful = closest.Tile == goal || closest.Steps >= 6 || gained >= 8;
            if (useful)
                for (Node n = closest; n.Parent != null; n = n.Parent) route.Add(n.Tile);
            Open.Clear();
            Best.Clear();

            return route.Count != 0;
        }

        private static bool CanWalk(WorldTile tile, bool survey) =>
            survey ? ScenarioGates.SurveyGround(tile) : Walkable(tile);

        private static int Distance(WorldTile from, WorldTile to) =>
            Mathf.Abs(from.x - to.x) + Mathf.Abs(from.y - to.y);
    }
}
