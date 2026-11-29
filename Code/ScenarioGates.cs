using System.Collections.Generic;
using UnityEngine;

// ===== 三道城墙的城门：开合动画、通行判定、调查队和守军的过门流程。 =====

namespace AotWings
{
    internal static class ScenarioGates
    {
        internal static bool SameEnclosure(Vector2 from, Vector2 to) =>
            !Available || Crossing(Campaign.Save, from, to) < 0;

        internal static int Enclosure(WorldTile tile)
        {
            if (!Available || tile == null) return 0;
            CampaignSave save = Campaign.Save;
            int region = 0;
            Vector2 point = tile.posV3;
            for (int ring = SiegeEvents.FrontRing; ring < 3; ring++)
                if (Inside(save, point, ring)) region |= 1 << ring;
            return region;
        }

        private static readonly float[] ManualUntil = new float[3];
        private static readonly float[] LockdownUntil = new float[3];
        private const float LiftSeconds = 2.1f;
        private const float GateStallSeconds = 6f;

        private const float GateAlignSeconds = .6f;
        private sealed class GateMotion
        {
            internal float Lift;
            internal bool Open;
            internal int Retries;
        }
        internal struct GuardPass
        {
            internal bool Active, FromInside, Crossing;
            internal int Ring;
            internal WorldTile Entry, Exit, StalledEntry;
            internal Vector2 ProgressPosition;
            internal float RetryAt, NextLaneCheck, AlignedSince;
        }
        private static readonly GateMotion[] Motions = new GateMotion[3];
        private static float nextCheck;
        private static bool upgraded;

        internal static bool Available
        { get { return Campaign.Enabled && Campaign.Save.WallRadius >= 24; } }

        internal static int HalfWidth(CampaignSave save, int ring)
        { return (save.WideGates & (1 << ring)) != 0 ? ScenarioLayout.GateHalfWidth : 2; }

        internal static void Reset()
        {
            System.Array.Clear(ManualUntil, 0, ManualUntil.Length);
            System.Array.Clear(LockdownUntil, 0, LockdownUntil.Length);
            System.Array.Clear(Motions, 0, Motions.Length);
            nextCheck = 0;
            upgraded = false;
        }

        internal static void Manual(int ring)
        { ManualUntil[ring] = Main.SimulationTime + 45; }

        private static bool Inside(CampaignSave save, Vector2 point, int ring)
        {
            return WallPlan.Inside(Mathf.FloorToInt(point.x) - save.WallX,
                Mathf.FloorToInt(point.y) - save.WallY, WallPlan.Radius(save.WallRadius, ring));
        }

        internal static bool Outside(CampaignSave save, Vector2 point, int ring)
        {
            return save != null && !Inside(save, point, ring);
        }

        private static int Crossing(CampaignSave save, Vector2 from, Vector2 to)
        {
            for (int ring = 2; ring >= 0; ring--)
                if (Inside(save, from, ring) && !Inside(save, to, ring)) return ring;
            for (int ring = 0; ring < 3; ring++)
                if (!Inside(save, from, ring) && Inside(save, to, ring)) return ring;
            return -1;
        }

        internal static bool Request(int ring, bool open)
        {
            if (!Available || Motions[ring] != null) return false;
            int bit = 1 << ring;
            int before = Campaign.Save.OpenGates;
            int after = open ? before | bit : before & ~bit;
            if (!Walls.SetScenarioGates(after, true, false)) return false;
            Motions[ring] = new GateMotion { Open = open, Lift = open ? 0 : 1 };
            return true;
        }

        internal static void UpdateMotion()
        {
            if (!Available) return;
            for (int ring = 0; ring < Motions.Length; ring++)
            {
                GateMotion move = Motions[ring];
                if (move == null) continue;
                float target = move.Open ? 1 : 0;
                move.Lift = Mathf.MoveTowards(move.Lift, target, Mathf.Min(.1f, Time.unscaledDeltaTime) / LiftSeconds);
                if (move.Lift != target) continue;
                int bit = 1 << ring;
                int before = Campaign.Save.OpenGates;
                int after = move.Open ? before | bit : before & ~bit;
                if (Walls.SetScenarioGates(after, true))
                {
                    Main.Notify(ScenarioLayout.SouthDistricts[ring] + (move.Open ? "城门已升起。" : "城门已落下。"));
                    Motions[ring] = null;
                }
                else
                {
                    if (!move.Open)
                    {

                        Motions[ring] = null;
                        continue;
                    }

                    move.Retries++;
                    if (move.Retries >= 3)
                    {
                        Main.LogInfo("AOT_GATE opening blocked ring=" + ring);
                        Motions[ring] = null;
                        continue;
                    }
                    move.Lift = 0;
                }
            }
        }

        internal static float Lift(int ring)
        {
            GateMotion motion = Motions[ring];
            return motion != null ? motion.Lift : (Campaign.Save.OpenGates & (1 << ring)) != 0 ? 1 : 0;
        }

        internal static Vector2 Gate(CampaignSave save, int ring)
        { return new Vector2(save.WallX + .5f, ScenarioLayout.GateY(save.WallY, save.WallRadius, ring) + .5f); }

        internal static bool InGateArea(WorldTile tile, int ring, int padding = 0)
        {
            if (!Available || tile == null || ring < 0 || ring >= 3) return false;
            CampaignSave save = Campaign.Save;
            return ScenarioLayout.GateArea(tile.x, tile.y, save.WallX, save.WallY,
                save.WallRadius, ring, HalfWidth(save, ring), padding);
        }

        internal static bool Separates(Vector2 from, Vector2 to)
        {
            if (!Available) return false;
            var save = Campaign.Save;
            for (int ring = 0; ring < 3; ring++)
                if ((save.OpenGates & (1 << ring)) == 0 && Inside(save, from, ring) != Inside(save, to, ring))
                    return true;
            return false;
        }

        internal static WorldTile Waypoint(Vector2 from, WorldTile destination, bool alignMounted = false)
        {
            if (!Available) return destination;
            CampaignSave save = Campaign.Save;
            int ring = Crossing(save, from, destination.posV3);
            if (ring < 0) return destination;

            bool inside = Inside(save, from, ring);
            bool open = (save.OpenGates & (1 << ring)) != 0;
            WorldTile breach = BreachLanding(save, ring, from, inside, destination);
            if (breach != null) return breach;
            Vector2 gate = Gate(save, ring);
            if (alignMounted)
            {
                WorldTile approach = MountedGateLanding(save, ring, inside);
                bool linedUp = Mathf.Abs(from.x - gate.x) <= HalfWidth(save, ring) - .5f &&
                    (inside ? from.y <= gate.y + 11 : from.y >= gate.y - 11);
                if (!open || !linedUp) return approach;
                return MountedGateLanding(save, ring, !inside);
            }
            float offset = inside ? (open ? -5 : 6) : (open ? 6 : -5);
            return Events.SafeNear(gate + Vector2.up * offset, 2) ?? destination;
        }

        private static WorldTile BreachLanding(CampaignSave save, int ring, Vector2 from, bool inside,
            WorldTile fallback = null)
        {
            if (ring >= SiegeEvents.FrontRing || (save.OpenGates & (1 << ring)) != 0) return null;
            WorldTile breach = SiegeEvents.BreachOf(ring);
            if (breach == null || Titans.Nearest(breach.posV3, 12) != null ||
                ((Vector2)breach.posV3 - from).sqrMagnitude >= (Gate(save, ring) - from).sqrMagnitude) return null;
            Vector2 cross = ((Vector2)breach.posV3 - new Vector2(save.WallX, save.WallY)).normalized;
            return Events.SafeNear((Vector2)breach.posV3 + cross * (inside ? 11 : -12), 3) ?? fallback;
        }

        internal static WorldTile GuardWaypoint(Vector2 from, WorldTile destination, ref GuardPass pass,
            out bool waiting)
        {
            waiting = false;
            if (!Available || destination == null)
            {
                pass = default;
                return destination;
            }
            CampaignSave save = Campaign.Save;

            if (pass.Active && (Inside(save, destination.posV3, pass.Ring) == pass.FromInside ||
                pass.Crossing && AtGuardLanding(from, pass.Exit))) pass = default;
            if (!pass.Active)
            {
                int ring = Crossing(save, from, destination.posV3);
                if (ring < 0) return destination;
                bool inside = Inside(save, from, ring);
                WorldTile breach = BreachLanding(save, ring, from, inside);
                if (breach != null) return breach;
                pass = new GuardPass { Active = true, Ring = ring, FromInside = inside };
            }

            bool open = (save.OpenGates & (1 << pass.Ring)) != 0;
            if (pass.Crossing)
            {
                if (!open && Inside(save, from, pass.Ring) == pass.FromInside)
                    pass.Crossing = false;
                else
                {
                    if (!GuardGroundRoute.Walkable(pass.Exit))
                        pass.Exit = MountedGateLanding(save, pass.Ring, !pass.FromInside);
                    waiting = pass.Exit == null;
                    return pass.Exit;
                }
            }

            if (!GuardGroundRoute.Walkable(pass.Entry))
                pass.Entry = MountedGateLanding(save, pass.Ring, pass.FromInside);
            if (pass.Entry != null && !AtGuardLanding(from, pass.Entry)) return pass.Entry;

            pass.Exit = open && pass.Entry != null
                ? MountedGateLanding(save, pass.Ring, !pass.FromInside) : null;
            if (pass.Exit != null)
            {
                pass.Crossing = true;
                return pass.Exit;
            }
            waiting = true;
            return pass.Entry;
        }

        internal static WorldTile SurveyWaypoint(Corps.Member rider, WorldTile destination, out bool waiting)
        {
            ref GuardPass pass = ref rider.SurveyGatePass;
            waiting = false;
            if (!Available || destination == null)
            {
                pass = default;
                return destination;
            }

            Vector2 from = rider.Actor.current_position;
            CampaignSave save = Campaign.Save;
            if (pass.Active && (!pass.Crossing && Inside(save, destination.posV3, pass.Ring) == pass.FromInside ||
                pass.Crossing && ClearedSurveyGate(save, from, pass))) pass = default;
            if (!pass.Active)
            {
                int ring = Crossing(save, from, destination.posV3);
                if (ring < 0) return destination;
                bool inside = Inside(save, from, ring);
                WorldTile breach = BreachLanding(save, ring, from, inside);
                if (breach != null) return breach;
                pass = new GuardPass { Active = true, Ring = ring, FromInside = inside };
            }

            Vector2 gate = Gate(save, pass.Ring);
            bool open = (save.OpenGates & (1 << pass.Ring)) != 0 &&
                Motions[pass.Ring] == null && !SiegeEvents.LockGate(pass.Ring);

            bool inPortal = pass.Crossing && (Inside(save, from, pass.Ring) != pass.FromInside ||
                Mathf.Abs(from.x - gate.x) <= HalfWidth(save, pass.Ring) + .5f &&
                from.y >= gate.y - 1.5f && from.y <= gate.y + 6.5f);
            bool stalled = GateStalled(ref pass, from, pass.Crossing ? pass.Exit : pass.Entry);
            if (inPortal)
            {

                bool farSide = pass.FromInside ? from.y <= gate.y - 2f : from.y >= gate.y + 6.5f;
                if (farSide && (stalled || !SurveyGround(pass.Exit)))
                    pass.Exit = SurveyHoldingTile(rider, save, pass, !pass.FromInside, pass.Exit) ?? pass.Exit;
                return pass.Exit;
            }
            if (pass.Exit != null && (!open || stalled || !SurveyGround(pass.Exit) || !SurveyGround(pass.Entry)))
            {
                if (stalled) pass.StalledEntry = pass.Entry;
                pass.Entry = pass.Exit = null;
                pass.Crossing = false;
                pass.AlignedSince = 0;
            }

            if (open && pass.Exit == null && Main.SimulationTime >= pass.NextLaneCheck &&
                (from - gate).sqrMagnitude <= 23 * 23)
            {
                pass.NextLaneCheck = Main.SimulationTime + .35f;
                if (FindSurveyLane(rider, save, pass, out WorldTile entry, out WorldTile exit))
                {
                    pass.Entry = entry;
                    pass.Exit = exit;
                    pass.ProgressPosition = from;
                    pass.RetryAt = Main.SimulationTime + GateStallSeconds;
                }

                pass.StalledEntry = null;
                stalled = false;
            }
            if (pass.Exit != null)
            {
                if (!pass.Crossing && AtSurveyLaneEntry(from, pass.Entry))
                {
                    float now = Main.SimulationTime;
                    if (pass.AlignedSince == 0) pass.AlignedSince = now;

                    if (now - pass.AlignedSince >= GateAlignSeconds || !SurveyExpedition.CanFormGateRow(rider, pass.Ring, pass.FromInside))
                    {
                        pass.Crossing = true;
                        pass.ProgressPosition = from;
                        pass.RetryAt = now + GateStallSeconds;
                    }
                }
                return pass.Crossing ? pass.Exit : pass.Entry;
            }

            waiting = true;
            if (stalled && !AtGuardLanding(from, pass.Entry))
            {
                pass.StalledEntry = pass.Entry;
                pass.Entry = null;
            }
            if (!SurveyGround(pass.Entry) ||
                !AtGuardLanding(from, pass.Entry) && LandingOccupied(rider, pass.Ring, pass.Entry))
                pass.Entry = SurveyHoldingTile(rider, save, pass, pass.FromInside, pass.StalledEntry);
            return pass.Entry;
        }

        private static readonly int[] WideLanes = { -3, 0, 3, -2, 2, -4, 4, -1, 1 };
        private static readonly int[] NarrowLanes = { -1, 1, -2, 2, 0 };

        internal static bool AtSurveyLaneEntry(Vector2 from, WorldTile entry) =>
            entry != null && ((Vector2)entry.posV3 - from).sqrMagnitude <= .04f;

        private static bool FindSurveyLane(Corps.Member rider, CampaignSave save, GuardPass pass,
            out WorldTile entry, out WorldTile exit)
        {
            entry = exit = null;
            int ring = pass.Ring;
            int gateY = ScenarioLayout.GateY(save.WallY, save.WallRadius, ring);
            bool wide = HalfWidth(save, ring) > 2;
            int[] offsets = wide ? WideLanes : NarrowLanes;

            int preferredCount = wide ? WideLanes.Length : NarrowLanes.Length;
            float best = float.PositiveInfinity;
            for (int lane = 0; lane < offsets.Length; lane++)
            {
                int x = save.WallX + offsets[lane];
                if (!SurveyExpedition.SurveyLaneFree(rider, ring, pass.FromInside, x, preferredCount)) continue;
                WorldTile inside = World.world.GetTile(x, gateY + 8);
                WorldTile outside = World.world.GetTile(x, gateY - 8);
                WorldTile start = pass.FromInside ? inside : outside;
                WorldTile end = pass.FromInside ? outside : inside;
                if (start == pass.StalledEntry || !SurveyGround(start) || !SurveyGround(end) ||
                    Inside(save, inside.posV3, ring) == Inside(save, outside.posV3, ring) ||
                    LandingOccupied(rider, ring, start) || LandingOccupied(rider, ring, end)) continue;
                float score = ((Vector2)start.posV3 - rider.Actor.current_position).sqrMagnitude;
                if (score >= best) continue;
                bool clear = true;
                for (int y = outside.y; y <= inside.y; y++)
                {
                    WorldTile tile = World.world.GetTile(x, y);
                    if (SurveyGround(tile) && Corps.SurveySpaceOpen(rider.Actor, tile.posV3, tile.posV3)) continue;
                    clear = false;
                    break;
                }
                if (!clear) continue;
                entry = start;
                exit = end;
                best = score;
            }
            return entry != null;
        }

        private static WorldTile SurveyHoldingTile(Corps.Member rider, CampaignSave save,
            GuardPass pass, bool inside, WorldTile skip)
        {
            int width = HalfWidth(save, pass.Ring);
            int gateY = ScenarioLayout.GateY(save.WallY, save.WallRadius, pass.Ring);
            WorldTile best = null;
            float bestScore = float.PositiveInfinity;

            for (int depth = 10; depth <= 17; depth += 2)
            for (int offset = -width - 3; offset <= width + 3; offset++)
            {
                if (Mathf.Abs(offset) <= width) continue;
                WorldTile tile = World.world.GetTile(save.WallX + offset, gateY + (inside ? depth : -depth));
                if (!SurveyGround(tile) || tile == skip || Inside(save, tile.posV3, pass.Ring) != inside ||
                    LandingOccupied(rider, pass.Ring, tile)) continue;
                float score = ((Vector2)tile.posV3 - rider.Actor.current_position).sqrMagnitude;
                if (score >= bestScore) continue;
                best = tile;
                bestScore = score;
            }
            return best ?? MountedGateLanding(save, pass.Ring, inside, rider, skip);
        }

        private static bool GateStalled(ref GuardPass pass, Vector2 from, WorldTile landing)
        {
            float now = Main.SimulationTime;
            if (landing == null || pass.RetryAt == 0 || (from - pass.ProgressPosition).sqrMagnitude >= .75f * .75f)
            {
                pass.ProgressPosition = from;
                pass.RetryAt = now + GateStallSeconds;
                return false;
            }
            if (now < pass.RetryAt) return false;
            pass.RetryAt = now + GateStallSeconds;
            return true;
        }

        private static bool LandingOccupied(Corps.Member rider, int ring, WorldTile tile) =>
            rider != null && tile != null &&
            (SurveyExpedition.GateLandingReserved(rider, ring, tile) ||
                !Corps.SurveySpaceOpen(rider.Actor, tile.posV3, tile.posV3));

        internal static bool ClearedSurveyGate(CampaignSave save, Vector2 position, GuardPass pass)
        {
            if (pass.Exit == null || Inside(save, position, pass.Ring) == pass.FromInside) return false;
            if (AtGuardLanding(position, pass.Exit)) return true;

            float exitY = pass.Exit.posV3.y;
            return pass.FromInside ? position.y < exitY - 1f : position.y > exitY + 1f;
        }

        private static bool AtGuardLanding(Vector2 from, WorldTile landing) =>
            landing != null && ((Vector2)landing.posV3 - from).sqrMagnitude <= .36f;

        internal static float PlannedDistance(Vector2 from, Vector2 destination)
        {
            if (!Available) return Vector2.Distance(from, destination);
            CampaignSave save = Campaign.Save;
            float distance = 0;
            for (int ring = 2; ring >= 0; ring--)
            {
                if (!Inside(save, from, ring) || Inside(save, destination, ring)) continue;
                Vector2 gate = Gate(save, ring);
                distance += Vector2.Distance(from, gate);
                from = gate;
            }
            return distance + Vector2.Distance(from, destination);
        }

        internal static int SurveyExit(Vector2 from, Vector2 to)
        {
            if (!Available || SiegeEvents.Fallen) return -1;
            int ring = SiegeEvents.FrontRing;
            return Inside(Campaign.Save, from, ring) && !Inside(Campaign.Save, to, ring) ? ring : -1;
        }

        private static WorldTile MountedGateLanding(CampaignSave save, int ring, bool inside,
            Corps.Member rider = null, WorldTile skip = null)
        {
            int gateY = ScenarioLayout.GateY(save.WallY, save.WallRadius, ring);
            int width = HalfWidth(save, ring);
            for (int depth = 7; depth <= (rider == null ? 10 : 16); depth++)
            for (int offset = 0; offset <= width; offset++)
            {
                int y = gateY + (inside ? depth : -depth);
                WorldTile tile = World.world.GetTile(save.WallX + offset, y);
                if (tile != skip && SurveyGround(tile) && Inside(save, tile.posV3, ring) == inside &&
                    !LandingOccupied(rider, ring, tile)) return tile;
                if (offset == 0) continue;
                tile = World.world.GetTile(save.WallX - offset, y);
                if (tile != skip && SurveyGround(tile) && Inside(save, tile.posV3, ring) == inside &&
                    !LandingOccupied(rider, ring, tile)) return tile;
            }
            return SurveyGround(skip) && Inside(save, skip.posV3, ring) == inside &&
                !LandingOccupied(rider, ring, skip) ? skip : null;
        }

        private static readonly int[] LineupStepX = { 1, -1, 0, 0 };
        private static readonly int[] LineupStepY = { 0, 0, 1, -1 };

        internal static bool SurveyGround(WorldTile tile) => Horses.Safe(tile) && tile.building == null;

        internal sealed class GateLineup
        {
            internal readonly WorldTile[] Slots;
            internal readonly HashSet<WorldTile> Ground = new HashSet<WorldTile>();
            private readonly Dictionary<WorldTile, WorldTile>[] routes;

            internal GateLineup(int size)
            {
                Slots = new WorldTile[size];
                routes = new Dictionary<WorldTile, WorldTile>[size];
            }

            internal WorldTile Approach(Vector2 from, int slot)
            {
                WorldTile destination = Slots[slot];
                if (destination == null || ClearLeg(from, destination)) return destination;
                WorldTile start = World.world.GetTile(Mathf.FloorToInt(from.x), Mathf.FloorToInt(from.y));

                if (!Ground.Contains(start)) return OuterApproach(from, destination);
                var route = routes[slot] ?? (routes[slot] = Trace(destination));
                if (route.TryGetValue(start, out WorldTile next) && next != null && !SurveyGround(next))
                {
                    route = routes[slot] = Trace(destination);
                    route.TryGetValue(start, out next);
                }

                if (next == null)
                    return ClearLeg(from, destination) ? destination : OuterApproach(from, destination);

                for (int i = 0; i < 4 && route.TryGetValue(next, out WorldTile farther) &&
                    farther != null && ClearLeg(from, farther); i++) next = farther;
                return SurveyGround(next) ? next : destination;
            }

            internal WorldTile OuterApproach(Vector2 from, WorldTile destination)
            {
                CampaignSave save = Campaign.Save;
                for (int ring = 0; ring < 3; ring++)
                {
                    if (!Inside(save, from, ring)) continue;
                    if (Inside(save, destination.posV3, ring)) break;
                    Vector2 gate = Gate(save, ring);
                    WorldTile tile = World.world.GetTile(Mathf.RoundToInt(gate.x), Mathf.RoundToInt(gate.y));
                    if (tile == null) continue;

                    return tile;
                }
                return destination;
            }

            private Dictionary<WorldTile, WorldTile> Trace(WorldTile destination)
            {
                var route = new Dictionary<WorldTile, WorldTile> { [destination] = null };
                var pending = new List<WorldTile> { destination };
                for (int index = 0; index < pending.Count; index++)
                {
                    WorldTile from = pending[index];
                    for (int direction = 0; direction < LineupStepX.Length; direction++)
                    {
                        WorldTile tile = World.world.GetTile(from.x + LineupStepX[direction], from.y + LineupStepY[direction]);
                        if (!Ground.Contains(tile) || route.ContainsKey(tile) || !SurveyGround(tile)) continue;
                        route.Add(tile, from);
                        pending.Add(tile);
                    }
                }
                return route;
            }

            private bool ClearLeg(Vector2 from, WorldTile destination)
            {
                Vector2 delta = (Vector2)destination.posV3 - from;
                if (delta.sqrMagnitude > 8 * 8) return false;
                int steps = Mathf.CeilToInt(delta.magnitude * 4);
                for (int i = 1; i <= steps; i++)
                {
                    Vector2 sample = from + delta * ((float)i / steps);
                    WorldTile tile = World.world.GetTile(Mathf.FloorToInt(sample.x), Mathf.FloorToInt(sample.y));
                    if (!Ground.Contains(tile) || !SurveyGround(tile)) return false;
                }
                return true;
            }
        }

        internal static GateLineup SurveyLineup(int ring, int size)
        {
            var lineup = new GateLineup(size);
            CampaignSave save = Campaign.Save;
            int gateY = ScenarioLayout.GateY(save.WallY, save.WallRadius, ring);
            WorldTile entrance = MountedGateLanding(save, ring, true);
            if (entrance == null) return lineup;

            const int lateralLimit = 32, nearDepth = 1, farDepth = 52;
            int left = save.WallX - lateralLimit, bottom = gateY + nearDepth;
            var visited = new bool[lateralLimit * 2 + 1, farDepth - nearDepth + 1];
            visited[entrance.x - left, entrance.y - bottom] = true;
            var connected = new List<WorldTile> { entrance };
            lineup.Ground.Add(entrance);
            for (int next = 0; next < connected.Count; next++)
            {
                WorldTile current = connected[next];
                for (int direction = 0; direction < LineupStepX.Length; direction++)
                {
                    int x = current.x + LineupStepX[direction];
                    int y = current.y + LineupStepY[direction];
                    if (Mathf.Abs(x - save.WallX) > lateralLimit || y < bottom || y > gateY + farDepth ||
                        visited[x - left, y - bottom]) continue;
                    visited[x - left, y - bottom] = true;
                    WorldTile tile = World.world.GetTile(x, y);

                    if (!SurveyGround(tile) || Separates(current.posV3, tile.posV3)) continue;
                    connected.Add(tile);
                    lineup.Ground.Add(tile);
                }
            }

            for (int slot = 0; slot < size; slot++)
            {
                Vector2 ideal = Gate(save, ring) +
                    new Vector2((slot % 3 - 1) * 4, 8 + slot / 3 * 3);

                for (int spacing = 2; spacing >= 1 && lineup.Slots[slot] == null; spacing--)
                {
                    float best = float.PositiveInfinity;
                    foreach (WorldTile tile in connected)
                    {
                        if (tile.y < gateY + 7 ||
                            !Corps.SurveySpaceOpen(null, tile.posV3, tile.posV3, ignoreRiders: true)) continue;
                        float score = ((Vector2)tile.posV3 - ideal).sqrMagnitude;
                        if (score >= best) continue;
                        bool occupied = false;
                        for (int i = 0; i < slot; i++)
                            if (lineup.Slots[i] != null && ((Vector2)lineup.Slots[i].posV3 - (Vector2)tile.posV3).sqrMagnitude < spacing * spacing)
                            { occupied = true; break; }
                        if (occupied) continue;
                        best = score;
                        lineup.Slots[slot] = tile;
                    }
                }
            }
            return lineup;
        }

        internal static bool ReadyToCross(int ring) =>
            Motions[ring] == null && (Campaign.Save.OpenGates & (1 << ring)) != 0 &&
            !SiegeEvents.LockGate(ring) &&

            Titans.Nearest(Gate(Campaign.Save, ring),
                SurveyExpedition.Returning
                    ? (SurveyExpedition.PursuitAlive ? HoldingRadius : 14)
                    : 22) == null;

        private const float HoldingRadius = 30f;

        internal static int NearbyTraffic(Vector2 from, Vector2 to)
        {
            if (!Available) return 0;
            CampaignSave save = Campaign.Save;
            int ring = Crossing(save, from, to);
            if (ring >= 0) return (from - Gate(save, ring)).sqrMagnitude <= 40 * 40 ? 1 << ring : 0;

            for (int candidate = 0; candidate < 3; candidate++)
            {
                Vector2 gate = Gate(save, candidate);
                if ((from - gate).sqrMagnitude > 22f * 22f) continue;

                if (Inside(save, to, candidate) != Inside(save, from, candidate)) return 1 << candidate;

                return 1 << candidate;
            }
            return 0;
        }

        internal static int GuardTraffic(Vector2 from, GuardPass pass) =>
            Available && pass.Active && (from - Gate(Campaign.Save, pass.Ring)).sqrMagnitude <= 32 * 32
                ? 1 << pass.Ring : 0;

        internal static void Tick()
        {
            if (!Available || Main.SimulationTime < nextCheck) return;
            float now = Main.SimulationTime;
            nextCheck = now + 1.5f;
            CampaignSave save = Campaign.Save;
            if (!upgraded)
            {
                upgraded = true;
                Walls.UpgradeScenarioGates();
            }
            int traffic = Horses.RecoveryTraffic() | SiegeEvacuation.GateTraffic;
            bool hasSoldiers = false;
            foreach (Corps.Member member in Corps.Squad)
            {
                Actor actor = member.Actor;

                if (actor == null || !actor.exists || !actor.isAlive()) continue;
                hasSoldiers = true;
                if (member.Flying || member.PlayerOwned || actor == ControllableUnit.getControllableUnit() || Ramparts.Owns(actor) || WallCannons.Owns(actor) ||
                    TitanGrab.Owns(actor) || Shifters.Owns(actor)) continue;
                Vector2 from = actor.current_position;
                int retreatRing = SiegeEvents.GuardRetreatRing(member);
                if (SiegeEvents.Withdrawing) retreatRing = Mathf.Max(retreatRing, SiegeEvents.FrontRing);
                Vector2 order = retreatRing >= 0 ? SiegeEvacuation.Refuge(retreatRing, actor.id) :
                    SurveyExpedition.Includes(actor) ? SurveyExpedition.Duty(actor) :
                    CorpsOrders.Ready(member) && !member.Refitting ?
                    (member.GuardApproach != null && HumanRoles.Of(actor) == 1 ?
                        (Vector2)member.GuardApproach.posV3 : Campaign.OrderFor(actor)) : Campaign.Home;
                bool onWallDuty = retreatRing < 0 && HumanRoles.Of(actor) == 1 &&
                    member.GuardApproach != null && CorpsOrders.Ready(member);
                if (onWallDuty && member.GuardGatePass.Active)
                    traffic |= GuardTraffic(from, member.GuardGatePass);
                else if (retreatRing < 0 && SurveyExpedition.Includes(actor) && member.SurveyGatePass.Active)
                    traffic |= GuardTraffic(from, member.SurveyGatePass);
                else
                    traffic |= NearbyTraffic(from, order);
            }
            if (!hasSoldiers && traffic == 0 && !SiegeEvents.Engaged) return;
            if (Campaign.MissionActive && save.Cargo && Campaign.Data.MissionKind == 3)
            {
                foreach (long id in save.Survivors)
                {
                    Actor survivor = World.world.units.get(id);
                    if (!Titans.HumanPrey(survivor) || Titans.IsScout(survivor)) continue;
                    Vector2 from = survivor.current_position;
                    traffic |= NearbyTraffic(from, Campaign.Home);
                }
            }
            for (int ring = 0; ring < 3; ring++)
            {
                if (now < ManualUntil[ring]) continue;
                int bit = 1 << ring;

                bool surveyHome = SurveyExpedition.Returning && SurveyExpedition.ContainsRing(ring) && !SiegeEvents.Engaged;
                bool surveyGate = (SurveyExpedition.ReservesGate(ring) || surveyHome) && !SiegeEvents.Engaged;
                bool autoGate = save.AutoEnabled || surveyGate || (traffic & bit) != 0 ||
                    SiegeEvents.Engaged || SiegeEvacuation.Count > 0 || SiegeEvents.Rebuilding;

                if (!autoGate)
                {
                    if ((save.OpenGates & bit) == 0 || Motions[ring] != null) continue;
                    Request(ring, false);
                    continue;
                }
                bool open = (save.OpenGates & bit) != 0;

                bool returning = surveyGate && SurveyExpedition.Returning;
                int danger = returning ? (open ? 14 : 18) : (open ? 20 : 22);
                if (Titans.Nearest(Gate(save, ring), danger) != null)
                    LockdownUntil[ring] = now + (returning ? 4 : 9);
                bool evacuation = (SiegeEvacuation.GateTraffic & bit) != 0 || SiegeEvents.Withdrawing && ring > SiegeEvents.FrontRing;

                bool requestOpen = surveyGate
                    ? (SurveyExpedition.Returning
                        ? SurveyExpedition.CrowdingGate(ring)
                        : SurveyExpedition.GateReady)
                    : ring > SiegeEvents.FrontRing || (traffic & bit) != 0;

                bool pressed = returning && SurveyExpedition.CrowdingGate(ring) &&
                    !SurveyExpedition.PursuitAlive;
                bool desired = (now >= LockdownUntil[ring] || pressed ||
                        evacuation && Titans.Nearest(Gate(save, ring), 10) == null) &&
                    !SiegeEvents.LockGate(ring) && requestOpen;
                if (open == desired) continue;
                Request(ring, desired);
            }
        }
    }
}
