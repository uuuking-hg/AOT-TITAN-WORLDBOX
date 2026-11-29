using System.Collections.Generic;
using EpPathFinding.cs;
using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    internal static class HeadquartersGround
    {
        // Coordinates are relative to the art's ground pivot at (96, 120) in the PNG.
        internal const float ArtPivotY = 72;
        private static readonly Rect MainHall = new Rect(-5.5f, .5f, 9, 4);
        private static readonly Rect SideWing = new Rect(3.5f, .5f, 2, 3);
        private static readonly Rect RearWing = new Rect(-2.5f, 4.5f, 4, 1);
        private static readonly Rect LegacyHall = new Rect(-3.5f, .5f, 6, 3);
        private static readonly Rect LegacyWing = new Rect(2.5f, .5f, 1, 2);

        private static bool HasWalls(Building building)
        {
            return building?.getData() is BuildingData data &&
                CampaignBuildings.IsHeadquartersAsset(data.asset_id) && building.isUsable() && !building.isUnderConstruction();
        }

        internal static bool Blocks(WorldTile tile)
        {
            Building building = tile?.building;
            if (!HasWalls(building)) return false;
            bool expanded = ((BuildingData)building.getData()).asset_id == CampaignBuildings.ExpandedHeadquarters.id;
            var offset = new Vector2(tile.x - building.current_tile.x, tile.y - building.current_tile.y);
            return InSolidFootprint(offset, expanded ? MainHall : LegacyHall, expanded ? SideWing : LegacyWing, expanded);
        }

        private static bool InSolidFootprint(Vector2 point, Rect hall, Rect wing, bool expanded) =>
            hall.Contains(point) || wing.Contains(point) || (expanded && RearWing.Contains(point));

        private static bool ClipAxis(float origin, float delta, float min, float max, ref float entry, ref float exit)
        {
            // Open edges let a path run along a wall or touch its corner.
            if (Mathf.Abs(delta) < .0001f) return origin > min && origin < max;
            float first = (min - origin) / delta;
            float last = (max - origin) / delta;
            entry = Mathf.Max(entry, Mathf.Min(first, last));
            exit = Mathf.Min(exit, Mathf.Max(first, last));
            return entry < exit;
        }

        private static bool HitsWall(Rect wall, Vector2 start, Vector2 step, ref float contact)
        {
            float entry = 0, exit = contact;
            // A moving actor can land a fraction of a pixel off a diagonal
            // path that touched the exact corner of a solid tile.
            const float edgeTolerance = .001f;
            if (!ClipAxis(start.x, step.x, wall.xMin + edgeTolerance, wall.xMax - edgeTolerance, ref entry, ref exit) ||
                !ClipAxis(start.y, step.y, wall.yMin + edgeTolerance, wall.yMax - edgeTolerance, ref entry, ref exit)) return false;
            contact = entry;
            return true;
        }

        internal static bool WallContact(Vector2 from, Vector2 to, out float contact)
        {
            contact = 1;
            Vector2 step = to - from;
            if (step.sqrMagnitude < .000001f) return false;
            bool blocked = HitsAny(CampaignBuildings.LegacyHeadquarters, from, step, ref contact);
            return HitsAny(CampaignBuildings.ExpandedHeadquarters, from, step, ref contact) || blocked;
        }

        private static bool HitsAny(BuildingAsset asset, Vector2 from, Vector2 step, ref float contact)
        {
            if (asset == null) return false;
            bool blocked = false;
            bool expanded = asset == CampaignBuildings.ExpandedHeadquarters;
            foreach (Building building in asset.buildings)
            {
                if (!HasWalls(building) || building.current_tile?.building != building) continue;
                Vector2 local = from - (Vector2)building.current_tile.posV3;
                Rect hall = expanded ? MainHall : LegacyHall;
                Rect wing = expanded ? SideWing : LegacyWing;
                // Actors saved inside a wall can leave it on their next order.
                if (InSolidFootprint(local, hall, wing, expanded)) continue;
                blocked |= HitsWall(hall, local, step, ref contact);
                blocked |= HitsWall(wing, local, step, ref contact);
                if (expanded) blocked |= HitsWall(RearWing, local, step, ref contact);
            }
            return blocked;
        }

        [HarmonyPatch(typeof(PathfinderTools), nameof(PathfinderTools.tryToGetSimplePath))]
        private static class DirectPath
        {
            private static void Postfix(WorldTile pFrom, WorldTile pTargetTile, ref bool __result)
            {
                if (__result && CampaignBuildings.HasHeadquartersInstances &&
                    (Blocks(pTargetTile) || WallContact(pFrom.posV3, pTargetTile.posV3, out _))) __result = false;
            }
        }

        [HarmonyPatch(typeof(AStarFinder), nameof(AStarFinder.FindPath))]
        private static class RoutedPath
        {
            private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
            {
                var typeGetter = AccessTools.PropertyGetter(typeof(WorldTile), nameof(WorldTile.Type));
                var pathTerrain = AccessTools.Method(typeof(RoutedPath), nameof(PathTerrain));
                var obstacles = AccessTools.Method(typeof(AStarFinder), "isObstaclesAround");
                var pathObstacles = AccessTools.Method(typeof(RoutedPath), nameof(PathObstacles));
                return instructions.MethodReplacer(typeGetter, pathTerrain).MethodReplacer(obstacles, pathObstacles);
            }

            // Apply the obstacle only during routing. The world tile itself keeps its original terrain.
            private static TileTypeBase PathTerrain(WorldTile tile) => Blocks(tile) ? TileLibrary.mountains : tile.Type;

            private static bool PathObstacles(WorldTile tile)
            {
                if (tile.hasWallsAround()) return true;
                if (!CampaignBuildings.HasHeadquartersInstances) return false;
                foreach (WorldTile neighbour in tile.neighboursAll)
                    if (Blocks(neighbour)) return true;
                return false;
            }
        }

        [HarmonyPatch(typeof(ActorMove), nameof(ActorMove.goTo))]
        private static class OpenDestination
        {
            private static void Prefix(Actor pActor, ref WorldTile pTileTarget)
            {
                if (!Blocks(pTileTarget) || pActor.asset.flying || pActor.asset.is_boat) return;
                WorldTile nearest = null;
                float best = float.PositiveInfinity;
                for (int y = -5; y <= 5; y++)
                for (int x = -5; x <= 5; x++)
                {
                    WorldTile tile = World.world.GetTile(pTileTarget.x + x, pTileTarget.y + y);
                    if (!Titans.Land(tile) || tile.isOnFire() || Blocks(tile)) continue;
                    float score = 64 * (x * x + y * y) + ((Vector2)tile.posV3 - pActor.current_position).sqrMagnitude;
                    if (score >= best) continue;
                    nearest = tile;
                    best = score;
                }
                if (nearest != null) pTileTarget = nearest;
            }
        }

        private static bool WalksAtWallHeight(Actor actor) =>
            CampaignBuildings.HasHeadquartersInstances && !actor.asset.flying && !actor.asset.is_boat &&
            actor.position_height < 4f && !OdmTerrain.OwnsFlight(actor) && !Titans.OwnsMovement(actor);

        [HarmonyPatch(typeof(Actor), "updateMovement")]
        private static class CachedStep
        {
            private static bool Prefix(Actor __instance)
            {
                if (!WalksAtWallHeight(__instance) ||
                    !WallContact(__instance.current_position, __instance.next_step_position, out _)) return true;
                __instance.stopMovement();
                return false;
            }
        }

        [HarmonyPatch(typeof(Actor), "checkVelocityAgainstBlock")]
        private static class GroundCollision
        {
            private static void Postfix(Actor __instance, ref Vector2 __result)
            {
                Vector2 from = __instance.current_position;
                if (!WalksAtWallHeight(__instance) || !WallContact(from, __result, out float contact)) return;
                Vector2 step = __result - from;
                __result = from + step * Mathf.Max(0, contact - .015f / step.magnitude);
            }
        }

    }
}
