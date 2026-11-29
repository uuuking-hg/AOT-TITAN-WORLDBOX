using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static class WallPatrolRoute
    {
        private const int MaxSteps = 12;
        private static readonly int[] StepX = { 0, 1, 0, -1 };
        private static readonly int[] StepY = { 1, 0, -1, 0 };
        private static readonly List<Node> Search = new List<Node>();
        private static readonly HashSet<WorldTile> Seen = new HashSet<WorldTile>();
        private static readonly List<WorldTile> Probe = new List<WorldTile>();

        private struct Node
        {
            internal WorldTile Tile;
            internal int Parent, Steps;
        }

        internal static bool Walkable(WorldTile tile, int ring) =>
            Walls.Custom(tile) && Walls.RingOf(tile) == ring && !tile.isOnFire();

        internal static float AngleTo(Vector2 radial, float targetAngle)
        {
            var heading = new Vector2(Mathf.Cos(targetAngle), Mathf.Sin(targetAngle));
            return Mathf.Atan2(radial.x * heading.y - radial.y * heading.x, Vector2.Dot(radial, heading));
        }

        internal static bool InSector(Vector2 radial, float offset, float halfWidth) =>
            Mathf.Abs(offset) <= halfWidth + 1.1f / Mathf.Max(1, radial.magnitude);

        internal static bool HasPatrol(WorldTile start, Vector2 center) =>
            Plan(start, center, 1, Probe) || Plan(start, center, -1, Probe);

        internal static bool Plan(WorldTile start, Vector2 center, int direction, List<WorldTile> route,
            float? limitAngle = null, bool requireProgress = false)
        {
            route.Clear();
            if (!Walls.Custom(start)) return false;
            int ring = Walls.RingOf(start);
            Vector2 radial = (Vector2)start.posV3 - center;
            float radius = radial.magnitude;
            if (radius < 1) return false;
            float remaining = limitAngle.HasValue ? AngleTo(radial, limitAngle.Value) * direction * radius :
                float.PositiveInfinity;
            if (remaining <= .5f) return false;

            Search.Clear();
            Seen.Clear();
            Seen.Add(start);
            Search.Add(new Node { Tile = start, Parent = -1 });
            int best = -1;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < Search.Count; i++)
            {
                Node node = Search[i];
                if (node.Steps == MaxSteps) continue;
                for (int side = 0; side < 4; side++)
                {
                    WorldTile tile = World.world.GetTile(node.Tile.x + StepX[side], node.Tile.y + StepY[side]);
                    if (!Walkable(tile, ring) || !Seen.Add(tile)) continue;
                    Search.Add(new Node { Tile = tile, Parent = i, Steps = node.Steps + 1 });
                    Vector2 offset = (Vector2)tile.posV3 - center;
                    float cross = radial.x * offset.y - radial.y * offset.x;
                    float progress = Mathf.Atan2(cross, Vector2.Dot(radial, offset)) * radius * direction;
                    if (progress > remaining + .8f) continue;
                    // Never step backwards round the ring. With no lower bound the
                    // scorer accepted a negative-progress neighbour as long as it
                    // was the best of a bad set, so a trooper could walk away from
                    // his sector instead of patrolling it.
                    if (progress < (requireProgress ? .15f : -.5f)) continue;
                    // Prefer angular progress over hugging the nominal radius.
                    // The fixed 0.45 cut-off assumed a circular wall, but the
                    // districts bulge five to twelve tiles past it, and the
                    // radius penalty there outweighed a step's entire angular
                    // gain: the score went negative and no step was ever
                    // accepted, so corner and district troops could not plan a
                    // patrol at all. Only a gross deviation is penalised now.
                    float drift = Mathf.Abs(offset.magnitude - radius);
                    float penalty = drift > 6f ? (drift - 6f) * .35f : 0f;
                    float score = progress - penalty - (node.Steps + 1) * .05f;
                    if (score <= bestScore) continue;
                    best = Search.Count - 1;
                    bestScore = score;
                }
            }
            for (int i = best; i > 0; i = Search[i].Parent) route.Add(Search[i].Tile);
            route.Reverse();
            return route.Count > 0;
        }
    }
}
