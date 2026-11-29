using UnityEngine;

namespace AotWings
{
    internal static class CorpsOrders
    {
        internal static bool FieldMember(Actor actor)
        {
            return Titans.IsScout(actor) && (SurveyExpedition.Active ? SurveyExpedition.Includes(actor) :
                HumanRoles.Of(actor) == 0 || Campaign.IsSurvivor(actor));
        }

        internal static bool Ready(Corps.Member m)
        { return !m.SquadWithdrawing && CorpsDoctrine.Ready(m.Actor.getHealthRatio(), m.Gas * 100 / Main.Options.GasCapacity, m.Blades, m.Refitting); }

        internal static bool Retreat(Corps.Member m, bool finishingStrike = false)
        {
            return m.SquadWithdrawing || CorpsDoctrine.Retreat(m.Actor.getHealthRatio(),
                m.Gas * 100 / Main.Options.GasCapacity, m.Blades, finishingStrike);
        }

        private static bool CanRescue(Corps.Member member, TitanState captor)
        {
            if (member.Flying)
            {
                return member.Phase != Corps.FlightPhase.Return && !Retreat(member) &&
                    Corps.CombatHookInRange(member, captor);
            }

            float capacity = Main.Options.GasCapacity;
            return !member.Refitting && Main.SimulationTime >= member.NextLaunch &&
                member.Gas >= capacity * .4f && member.Gas - Corps.CombatLaunchGas > capacity * .18f &&
                !Retreat(member);
        }

        internal static Vector2 Home(Corps.Member m)
        { return Campaign.Enabled ? Campaign.Home : Events.Enabled ? Events.Center : m.SafeLanding; }

        internal static float DefenseRadius(Vector2 home)
        { Walls.Wall wall = OuterWall(home); return wall == null ? 22 : wall.Half; }

        internal static Walls.Wall OuterWall(Vector2 home)
        {
            Walls.Wall best = null;
            foreach (Walls.Wall w in Walls.Built)
                if ((!SiegeEvents.Enabled || w.Ring >= SiegeEvents.FrontRing) &&
                    Walls.WithinBoundary(w, home) && (best == null || w.Half > best.Half)) best = w;
            return best;
        }

        private static readonly Walls.Wall[] GuardWalls = new Walls.Wall[3];
        private static readonly int[] GuardCounts = new int[3], DesiredGuards = new int[3];
        private static readonly System.Collections.Generic.List<float> PatrolAngles = new System.Collections.Generic.List<float>();
        private const float BoardingRange = 7f;
        private static float nextDeployment;

        internal static void Clear()
        {
            System.Array.Clear(GuardWalls, 0, GuardWalls.Length);
            nextDeployment = 0;
        }

        private static void AssignWallDuties()
        {
            if (Main.SimulationTime < nextDeployment) return;
            nextDeployment = Main.SimulationTime + 2;
            System.Array.Clear(GuardWalls, 0, GuardWalls.Length);
            System.Array.Clear(GuardCounts, 0, GuardCounts.Length);
            if (!Campaign.Enabled && !Events.Enabled) return;
            Vector2 home = Campaign.Enabled ? Campaign.Home : Events.Center;
            Walls.Wall outer = OuterWall(home);
            if (outer == null) return;
            foreach (Walls.Wall wall in Walls.Built)
            {
                if (wall.Ring < (SiegeEvents.Enabled ? SiegeEvents.FrontRing : 0) || wall.Ring >= GuardWalls.Length) continue;
                // Centres have to match in spirit, not to the tile. `Built` rebuilds
                // its boundary from the actual tile bounds on load, so the centre can
                // land half a tile off the planned one; requiring an exact match
                // silently emptied the whole guard table, and with it every wall
                // assignment and every muster order.
                if (Mathf.Abs(wall.CenterX - outer.CenterX) > 2 || Mathf.Abs(wall.CenterY - outer.CenterY) > 2) continue;
                GuardWalls[wall.Ring] = wall;
            }
            // Fall back to the planned boundary if the masonry scan found nothing.
            // The three rings exist in the save whether or not their tiles could be
            // matched, and a wall with no entry here cannot be defended.
            for (int ring = 0; ring < GuardWalls.Length; ring++)
            {
                if (GuardWalls[ring] != null) continue;
                if (ring < (SiegeEvents.Enabled ? SiegeEvents.FrontRing : 0)) continue;
                GuardWalls[ring] = Walls.SiegeBoundary(ring);
            }
            foreach (Corps.Member member in Corps.Squad)
                if (ActiveMember(member) && HumanRoles.Of(member.Actor) == 1 && GuardWall(member) != null)
                    GuardCounts[member.GuardRing]++;
            // Keep soldiers already on a deck or at its foot on that wall.
            foreach (Corps.Member guard in Corps.Squad)
            {
                if (!ActiveMember(guard) || HumanRoles.Of(guard.Actor) != 1 || GuardWall(guard) != null) continue;
                Vector2 position = guard.Actor.current_position;
                int ring = Walls.RingOf(Ramparts.TileAt(position));
                if (ring >= 0 && ring < GuardWalls.Length && GuardWalls[ring] != null) Assign(guard, ring);
            }

            Actor player = ControllableUnit.getControllableUnit();
            System.Array.Clear(DesiredGuards, 0, DesiredGuards.Length);
            int total = 0;
            foreach (Corps.Member guard in Corps.Squad)
                if (ActiveMember(guard) && HumanRoles.Of(guard.Actor) == 1) total++;
            for (int i = 0; i < total; i++)
            {
                int ring = -1;
                float largest = 0;
                for (int slot = 0; slot < GuardWalls.Length; slot++)
                {
                    Walls.Wall wall = GuardWalls[slot];
                    if (wall == null) continue;
                    float area = wall.Circular ? wall.Radius : 1.27f * wall.Half;
                    float weight = area * (1.25f - slot * .12f);
                    float priority = weight / (DesiredGuards[slot] + 1);
                    if (priority <= largest) continue;
                    largest = priority;
                    ring = slot;
                }
                if (ring >= 0) DesiredGuards[ring]++;
            }

            for (int ring = 0; ring < GuardWalls.Length; ring++)
            {
                while (GuardCounts[ring] < DesiredGuards[ring])
                {
                    Corps.Member best = null;
                    float distance = float.PositiveInfinity;
                    foreach (Corps.Member guard in Corps.Squad)
                    {
                        if (!Autonomous(guard, player) || HumanRoles.Of(guard.Actor) != 1 ||
                            guard.Flying || WallCannons.Owns(guard.Actor) ||
                            SiegeEvents.GuardRetreatRing(guard) >= 0 ||
                            FrontGuard(guard) ||
                            SiegeEvents.Engaged && GuardWall(guard) != null ||
                            (GuardWall(guard) != null && GuardCounts[guard.GuardRing] <= DesiredGuards[guard.GuardRing])) continue;
                        float candidate = DistanceToWall(guard.Actor.current_position, GuardWalls[ring]);
                        if (Ramparts.Owns(guard.Actor)) candidate += 40;
                        if (candidate >= distance) continue;
                        best = guard;
                        distance = candidate;
                    }
                    if (best == null) break;
                    Assign(best, ring);
                }
            }

            foreach (Walls.Wall wall in GuardWalls)
            {
                if (wall == null || GuardCounts[wall.Ring] == 0) continue;
                AssignPatrolSectors(wall);
            }
        }

        private static void AssignPatrolSectors(Walls.Wall wall)
        {
            PatrolAngles.Clear();
            foreach (Corps.Member guard in Corps.Squad)
                if (ActiveMember(guard) && HumanRoles.Of(guard.Actor) == 1 &&
                    guard.GuardRing == wall.Ring && guard.HasPatrolSector) PatrolAngles.Add(guard.PatrolAngle);
            PatrolAngles.Sort();
            int count = GuardCounts[wall.Ring], existing = PatrolAngles.Count, next = 0;
            Vector2 center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            foreach (Corps.Member guard in Corps.Squad)
            {
                if (!ActiveMember(guard) || HumanRoles.Of(guard.Actor) != 1 || guard.GuardRing != wall.Ring) continue;
                if (!guard.HasPatrolSector)
                {
                    Vector2 offset = guard.Actor.current_position - center;
                    float angle = existing == 0
                        ? (count == 1 && offset.sqrMagnitude > 1
                            ? Mathf.Atan2(offset.y, offset.x) : .65f + 2 * Mathf.PI * next++ / count)
                        : LargestPatrolGap();
                    if (angle < 0) angle += 2 * Mathf.PI;
                    if (angle >= 2 * Mathf.PI) angle -= 2 * Mathf.PI;
                    int index = PatrolAngles.BinarySearch(angle);
                    PatrolAngles.Insert(index < 0 ? ~index : index, angle);
                    guard.PatrolAngle = angle;
                    guard.HasPatrolSector = true;
                    ResetGuardRoute(guard);
                }
            }
            foreach (Corps.Member guard in Corps.Squad)
            {
                if (!ActiveMember(guard) || HumanRoles.Of(guard.Actor) != 1 || guard.GuardRing != wall.Ring) continue;
                int index = PatrolAngles.BinarySearch(guard.PatrolAngle);
                float before = index > 0 ? PatrolAngles[index - 1] : PatrolAngles[count - 1] - 2 * Mathf.PI;
                float after = index < count - 1 ? PatrolAngles[index + 1] : PatrolAngles[0] + 2 * Mathf.PI;
                guard.PatrolHalfWidth = Mathf.Min(19f / Mathf.Max(1, wall.Radius),
                    .45f * Mathf.Min(guard.PatrolAngle - before, after - guard.PatrolAngle));
            }
        }

        private static float LargestPatrolGap()
        {
            float largest = 0, angle = 0;
            for (int i = 0; i < PatrolAngles.Count; i++)
            {
                float left = PatrolAngles[i];
                float right = i + 1 < PatrolAngles.Count ? PatrolAngles[i + 1] : PatrolAngles[0] + 2 * Mathf.PI;
                if (right - left <= largest) continue;
                largest = right - left;
                angle = left + largest * .5f;
            }
            return angle >= 2 * Mathf.PI ? angle - 2 * Mathf.PI : angle;
        }

        private static void Assign(Corps.Member guard, int ring)
        {
            if (GuardWall(guard) != null) GuardCounts[guard.GuardRing]--;
            guard.GuardRing = ring;
            guard.HasPatrolSector = false;
            GuardCounts[ring]++;
            ResetGuardRoute(guard);
        }

        private static void ResetGuardRoute(Corps.Member guard)
        {
            guard.AvoidOldPatrol = guard.WaitingAtGuardGate = false;
            guard.GuardGatePass = default;
            guard.GuardPost = guard.GuardApproach = guard.BlockedGuardApproach = guard.PreviousGuardApproach = null;
            guard.GuardLeg = guard.GroundOrder = null;
            guard.GuardGroundPath.Clear();
            guard.GuardFailedUntil = 0;
            guard.NextOrderCheck = guard.NextPostCheck = guard.NextBoardingCheck = 0;
        }

        private static float DistanceToWall(Vector2 point, Walls.Wall wall)
        { return Vector2.Distance(point, WallPoint(wall, point)); }

        private static Vector2 WallPoint(Walls.Wall wall, Vector2 position)
        {
            Vector2 center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            Vector2 ray = (position - center).normalized;
            if (ray.sqrMagnitude < .01f) ray = Vector2.down;
            float inside = 0, outside = wall.Half * 1.5f + 2;
            while (outside - inside > .5f)
            {
                float middle = (inside + outside) * .5f;
                if (Walls.WithinBoundary(wall, center + ray * middle)) inside = middle;
                else outside = middle;
            }
            return center + ray * inside;
        }

        private static Walls.Wall GuardWall(Corps.Member member)
        { return member != null && member.GuardRing >= 0 && member.GuardRing < GuardWalls.Length ? GuardWalls[member.GuardRing] : null; }

        /// <summary>The wall this trooper is assigned to, for other systems.</summary>
        internal static Walls.Wall WallOf(Corps.Member member) { return GuardWall(member); }

        internal static bool HasGuardWall(Corps.Member member) => GuardWall(member) != null;

        internal static bool SameWall(Corps.Member member, WorldTile tile)
        { return GuardWall(member) == null || Walls.RingOf(tile) == member.GuardRing; }

        internal static Vector2 PatrolWallCenter(Actor actor, WorldTile tile)
        {
            Walls.Wall wall = GuardWall(Corps.StateOf(actor));
            if (wall == null || wall.Ring != Walls.RingOf(tile))
                wall = Walls.SiegeBoundary(Walls.RingOf(tile));
            return wall == null ? (Campaign.Enabled ? Campaign.Home : Events.Center) : new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
        }

        internal static bool FrontGuard(Corps.Member member)
        {
            return SiegeEvents.GuardAlert(member, out _, out _);
        }

        internal static bool PatrolSector(Corps.Member member, out float angle, out float halfWidth)
        {
            angle = member == null ? 0 : member.PatrolAngle;
            halfWidth = member == null ? 0 : member.PatrolHalfWidth;
            Walls.Wall wall = GuardWall(member);
            if (wall == null) return false;
            if (!SiegeEvents.GuardAlert(member, out Vector2 point, out bool intrusion)) return member.HasPatrolSector;
            Vector2 offset = point - new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            angle = Mathf.Atan2(offset.y, offset.x);
            // The whole rampart answers a breach, so a support file must be able
            // to come at the gap from its own side instead of jostling into the
            // nine-tile slot reserved for the sector that was actually hit.
            // Radius scales the arc, so a wider share keeps the same tile width.
            float share = intrusion ? 9f : 26f;
            halfWidth = share / Mathf.Max(1, wall.Radius);
            return true;
        }

        internal static WorldTile MovePastPatrolGap(Corps.Member member, WorldTile current)
        {
            Walls.Wall wall = GuardWall(member);
            if (wall == null || !Autonomous(member, ControllableUnit.getControllableUnit())) return null;
            Vector2 center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            // Start the detour inside the assigned wall, where both patrol sections share ground.
            WorldTile landing = ApproachToPost(member, current, wall, center, requireSameSide: true, reach: 7);
            if (landing == null) return null;
            ResetGuardRoute(member);
            member.OldPatrolEdge = current.posV3;
            member.AvoidOldPatrol = true;
            return landing;
        }

        internal static WorldTile RelocateStalledPatrol(Corps.Member member, WorldTile current)
        {
            Walls.Wall wall = GuardWall(member);
            if (wall == null || !Autonomous(member, ControllableUnit.getControllableUnit())) return null;
            Vector2 center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            WorldTile landing = ApproachToPost(member, current, wall, center, requireSameSide: true, reach: 7);
            if (landing == null) return null;

            // Stay on duty until there is another boardable section of this wall.
            if (!FindGuardApproach(member, wall, Duty(member.Actor), landing.posV3, 18, current)) return null;
            WorldTile post = member.GuardPost;
            WorldTile approach = member.GuardApproach;
            ResetGuardRoute(member);
            member.GuardPost = post;
            member.GuardApproach = approach;
            member.GuardSector = Duty(member.Actor);
            member.NextPostCheck = Main.SimulationTime + 2f;
            return landing;
        }

        internal static bool GuardOrder(Corps.Member member)
        {
            if (HumanRoles.Of(member.Actor) != 1 || (GuardWall(member) == null && OuterWall(Home(member)) == null))
                return false;
            Vector2 position = member.Actor.current_position;
            bool valid = WallPatrolRoute.Walkable(member.GuardPost, member.GuardRing) &&
                OpenGround(member.GuardApproach);
            if (valid && Main.SimulationTime < member.NextPostCheck) return true;
            if (Main.SimulationTime < member.NextPostCheck) return false;
            member.NextPostCheck = Main.SimulationTime + 2f;
            Vector2 sector = Duty(member.Actor);
            if (valid && (sector - member.GuardSector).sqrMagnitude < 36) return true;
            member.GuardSector = sector;
            WorldTile previousPost = member.GuardPost, previousApproach = member.GuardApproach;
            member.GuardPost = member.GuardApproach = null;
            if (Main.SimulationTime >= member.GuardFailedUntil)
                member.BlockedGuardApproach = member.PreviousGuardApproach = null;

            Walls.Wall wall = GuardWall(member) ?? OuterWall(Home(member));
            if (member.BlockedGuardApproach != null && !member.AvoidOldPatrol && !FrontGuard(member))
                FindGuardApproach(member, wall, WallPoint(wall, position), position, 14);
            if (member.GuardPost == null) FindGuardApproach(member, wall, sector, position, 12);
            if (member.GuardPost == null) FindGuardApproach(member, wall, sector, position, 24);
            if (member.GuardPost == null)
            {
                // Keep the sector while trying a nearer boarding point on a difficult map.
                FindGuardApproach(member, wall, WallPoint(wall, position), position, 24);
            }
            if (previousPost != member.GuardPost || previousApproach != member.GuardApproach)
            {
                member.NextOrderCheck = 0;
                member.GuardLeg = null;
                member.GuardGroundPath.Clear();
            }
            return member.GuardPost != null;
        }

        internal static bool GuardMarchLeg(Corps.Member member)
        {
            float now = Main.SimulationTime;
            if (now < member.NextOrderCheck && (member.WaitingAtGuardGate || OpenGround(member.GuardLeg)))
                return !member.WaitingAtGuardGate;
            member.NextOrderCheck = now + .6f;
            Vector2 position = member.Actor.current_position;
            WorldTile waypoint = ScenarioGates.GuardWaypoint(position, member.GuardApproach, ref member.GuardGatePass, out bool waitingAtGate);
            member.WaitingAtGuardGate = waitingAtGate;
            if (waypoint != member.GuardLeg)
            {
                member.GuardLeg = waypoint;
                member.GuardGroundPath.Clear();
            }
            if (waitingAtGate)
            {
                member.GroundOrder = null;
                member.Actor.stopMovement();
                return false;
            }
            if (OpenGround(waypoint)) return true;
            GuardRouteBlocked(member);
            return false;
        }

        internal static void GuardRouteBlocked(Corps.Member member)
        {
            member.PreviousGuardApproach = member.BlockedGuardApproach;
            member.BlockedGuardApproach = member.GuardApproach;
            member.GuardFailedUntil = Main.SimulationTime + 20;
            member.GuardPost = member.GuardApproach = member.GuardLeg = member.GroundOrder = null;
            member.GuardGatePass = default;
            member.WaitingAtGuardGate = false;
            member.GuardGroundPath.Clear();
            member.NextPostCheck = Main.SimulationTime + 1.5f + (member.Id % 5) * .15f;
            member.NextOrderCheck = 0;
            member.Actor.stopMovement();
        }

        private static bool OpenGround(WorldTile tile) => GuardGroundRoute.Walkable(tile);

        private static WorldTile NearbyBoardingPost(Corps.Member member, Vector2 position)
        {
            WorldTile best = null;
            float distance = BoardingRange * BoardingRange + .01f;
            int x = Mathf.FloorToInt(position.x), y = Mathf.FloorToInt(position.y);
            int reach = Mathf.CeilToInt(BoardingRange);
            for (int dx = -reach; dx <= reach; dx++)
            for (int dy = -reach; dy <= reach; dy++)
            {
                WorldTile tile = World.world.GetTile(x + dx, y + dy);
                if (!Walls.Custom(tile) || !SameWall(member, tile) || Walls.GateType(tile) ||
                    !ReboardAllowed(member, tile))
                    continue;
                float candidate = ((Vector2)tile.posV3 - position).sqrMagnitude;
                if (candidate >= distance || !CanBoard(position, tile) || !AvailablePost(member, tile)) continue;
                best = tile;
                distance = candidate;
            }
            return best;
        }

        private static bool FindGuardApproach(Corps.Member member, Walls.Wall wall, Vector2 sector, Vector2 from,
            int reach, WorldTile stalledPost = null)
        {
            float best = float.PositiveInfinity;
            Vector2 center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            int x = Mathf.FloorToInt(sector.x), y = Mathf.FloorToInt(sector.y);
            for (int dx = -reach; dx <= reach; dx++)
            for (int dy = -reach; dy <= reach; dy++)
            {
                float score = dx * dx + dy * dy;
                if (score >= best) continue;
                WorldTile tile = World.world.GetTile(x + dx, y + dy);
                if (!WallPatrolRoute.Walkable(tile, wall.Ring) || Walls.GateType(tile) || !ReboardAllowed(member, tile))
                    continue;
                if (stalledPost != null && ((Vector2)tile.posV3 - (Vector2)stalledPost.posV3).sqrMagnitude <= 9)
                    continue;
                WorldTile approach = ApproachToPost(member, tile, wall, from);
                if (approach == null || !AvailablePost(member, tile) ||
                    (stalledPost != null && !WallPatrolRoute.HasPatrol(tile, center))) continue;
                member.GuardPost = tile;
                member.GuardApproach = approach;
                best = score;
            }
            return best < float.PositiveInfinity;
        }

        private static bool AvailablePost(Corps.Member member, WorldTile tile)
        {
            if (!Walls.Custom(tile) || !SameWall(member, tile) || tile.isOnFire()) return false;
            foreach (Corps.Member other in Corps.Squad)
            {
                if (other == member || !ActiveMember(other)) continue;
                if (other.GuardPost == tile || (Ramparts.Owns(other.Actor) &&
                    ((Vector2)other.Actor.current_position - (Vector2)tile.posV3).sqrMagnitude < 1.1f)) return false;
            }
            return true;
        }

        private static bool CanBoard(Vector2 position, WorldTile tile)
        {
            Vector2 delta = (Vector2)tile.posV3 - position;
            if (delta.sqrMagnitude > BoardingRange * BoardingRange) return false;
            int ring = Walls.RingOf(tile);
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude * 2));
            for (int step = 0; step < steps; step++)
            {
                WorldTile footing = Ramparts.TileAt(position + delta * ((float)step / steps));
                if (Corps.SafeGround(footing) && footing.building == null) continue;
                if (!Walls.Custom(footing) || Walls.RingOf(footing) != ring || footing.isOnFire()) return false;
            }
            return true;
        }

        private static WorldTile ApproachToPost(Corps.Member member, WorldTile post, Walls.Wall wall, Vector2 from,
            bool requireSameSide = false, int reach = 5)
        {
            WorldTile best = null;
            float bestScore = float.PositiveInfinity;
            bool inside = Walls.WithinBoundary(wall, from, -(wall.Circular ? 3 : 1));
            for (int dx = -reach; dx <= reach; dx++)
            for (int dy = -reach; dy <= reach; dy++)
            {
                float distance = dx * dx + dy * dy;
                if (distance > reach * reach || distance >= bestScore) continue;
                WorldTile tile = World.world.GetTile(post.x + dx, post.y + dy);
                if (!OpenGround(tile) || tile == member.BlockedGuardApproach ||
                    tile == member.PreviousGuardApproach) continue;
                Vector2 point = tile.posV3;
                if (!CanBoard(point, post)) continue;
                bool sameSide = Walls.WithinBoundary(wall, point, -(wall.Circular ? 3 : 1)) == inside;
                if (requireSameSide && !sameSide) continue;
                float score = distance + (sameSide ? 0 : 60) + (ScenarioGates.SameEnclosure(from, point) ? 0 : 100);
                if (score >= bestScore) continue;
                best = tile;
                bestScore = score;
            }
            return best;
        }

        internal static Vector2 Duty(Actor actor)
        {
            Vector2 home = Campaign.Enabled ? Campaign.Home : Events.Center;
            if (!Campaign.Enabled && !Events.Enabled) return actor.current_position;
            if (SiegeEvents.Withdrawing) return SiegeEvacuation.Refuge(SiegeEvents.FrontRing, actor.id);
            if (SurveyExpedition.Includes(actor)) return SurveyExpedition.Duty(actor);
            if (Campaign.MissionActive && !SurveyExpedition.Active && FieldMember(actor))
                return Campaign.Save.Cargo ? home : Campaign.Goal;
            int role = HumanRoles.Of(actor);
            Corps.Member member = Corps.StateOf(actor);
            // The garrison only answers once something is actually inside the wall.
            // Holding the rampart against a titan still outside is the ordinary
            // patrol's job; pulling every file to a muster point for it emptied the
            // rest of the wall for a threat that had not got in yet.
            if (SiegeEvents.InsideWalls)
            {
                Vector2 muster;
                if (SiegeEvents.MusterPoint(GuardWall(member), actor.id, out muster)) return muster;
                // Military police answer too, but only for the ring under attack:
                // they hold the streets inside that wall rather than a rampart.
                if (SiegeEvents.GuardsThreatenedRing(member) &&
                    SiegeEvents.MusterPoint(null, actor.id + 1000, out muster)) return muster;
            }
            if (role == 1 && SiegeEvents.GuardAlert(member, out Vector2 alert, out _))
            {
                Walls.Wall defense = GuardWall(member);
                if (defense != null)
                {
                    Vector2 wallCenter = new Vector2(defense.CenterX + .5f, defense.CenterY + .5f);
                    Vector2 rayToAlert = (alert - wallCenter).normalized;
                    Vector2 tangent = new Vector2(-rayToAlert.y, rayToAlert.x);
                    return WallPoint(defense, alert + tangent * (actor.id % 7 - 3) * 2);
                }
            }
            if (SiegeEvents.Engaged && role == 0)
            {
                var front = Walls.SiegeBoundary(SiegeEvents.FrontRing);
                if (front != null)
                {
                    Vector2 outside = SiegeEvents.Target;
                    Vector2 wallCenter = new Vector2(front.CenterX, front.CenterY);
                    Vector2 inward = (wallCenter - outside).normalized;
                    Vector2 lateral = new Vector2(-inward.y, inward.x);
                    float depth = role == 1 ? 8 : 17 + actor.id % 6;
                    return outside + inward * depth + lateral * ((actor.id % 9 - 4) * (role == 1 ? 3 : 6));
                }
            }
            float angle = (actor.id % 360) * 2.399963f;
            Vector2 ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            if (role == 0) return SurveyTrainingGround(out Vector2 headquarters) ? headquarters : home + ray * 5;
            if (role == 2) return MilitaryPatrol(actor, member, home, ray);
            Walls.Wall wall = GuardWall(member) ?? OuterWall(home);
            if (wall == null) return home + ray * 12;
            if (member != null && member.HasPatrolSector) return PatrolPoint(wall, member.PatrolAngle);
            Vector2 center = new Vector2(wall.CenterX, wall.CenterY);
            TitanState urgent = null;
            float nearest = float.MaxValue;
            foreach (TitanState target in Titans.Active)
            {
                if (!Titans.Valid(target) || !Titans.Hostile(target.Actor) ||
                    !NearWall(wall, target.Actor.current_position)) continue;
                float distance = ((Vector2)target.Actor.current_position - actor.current_position).sqrMagnitude;
                if (distance < nearest) { nearest = distance; urgent = target; }
            }
            if (urgent != null)
            {
                Vector2 direction = ((Vector2)urgent.Actor.current_position - center).normalized;
                if (Walls.WithinBoundary(wall, urgent.Actor.current_position, -8))
                    return (Vector2)urgent.Actor.current_position - direction * 8;
                angle = Mathf.Atan2(direction.y, direction.x) + (actor.id % 3 - 1) * .14f;
                ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            else if (member != null && member.HasPatrolSector)
                return PatrolPoint(wall, member.PatrolAngle);
            float radius = wall.Circular ? wall.Radius - 2 :
                (wall.Half - 2) / Mathf.Max(Mathf.Abs(ray.x), Mathf.Abs(ray.y));
            return center + ray * radius;
        }

        private static Vector2 PatrolPoint(Walls.Wall wall, float angle)
        {
            Vector2 center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            return WallPoint(wall, center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * wall.Radius);
        }

        internal static bool SurveyTrainingGround(out Vector2 headquarters)
        {
            headquarters = Vector2.zero;
            if (!Campaign.Enabled || Campaign.MissionActive || Titans.PracticeActive ||
                Events.Phase == DefensePhase.Assault) return false;
            Building building = CampaignBuildings.SurveyHeadquarters();
            if (building == null) return false;
            headquarters = building.current_position;
            return true;
        }

        private static bool NearWall(Walls.Wall wall, Vector2 point)
        { return Walls.WithinBoundary(wall, point, 18) && !Walls.WithinBoundary(wall, point, -19); }

        internal static bool InSurveyPatrolArea(Vector2 point)
        {
            if (SiegeEvents.Fallen) return false;
            Walls.Wall boundary = SiegeEvents.Enabled ? Walls.SiegeBoundary(SiegeEvents.FrontRing) :
                OuterWall(Campaign.Home);
            return boundary == null ? (point - Campaign.Home).sqrMagnitude <= 60 * 60 :
                Walls.WithinBoundary(boundary, point, -3);
        }

        /// <summary>
        /// Military Police patrol route.
        ///
        /// The old version pinned each trooper to one tile derived from their
        /// actor id, so a policeman walked out of the barracks once and then
        /// stood still for the rest of the campaign. The post now drifts around
        /// the town: the bearing advances with simulation time so each officer
        /// walks a slow circuit, and their fixed phase offset keeps several of
        /// them spread over the ring instead of bunching up.
        ///
        /// The point is quantised to a coarse grid before it is returned. The
        /// ground patrol helper only keeps its current waypoint while the
        /// requested centre stays put, so handing it a position that moves every
        /// frame made it re-plan constantly and the trooper jittered in place.
        /// </summary>
        private static Vector2 MilitaryPatrol(Actor actor, Corps.Member member, Vector2 home, Vector2 ray)
        {
            WorldTile city = actor.city == null ? null : actor.city.getTile();
            Walls.Wall perimeter = OuterWall(home);
            Vector2 patrol = city == null ? home : (Vector2)city.posV3;
            // A town that sits outside the walls (or a wall-less world) patrols
            // the camp instead, so the order is never "walk somewhere invalid".
            if (perimeter != null && !Walls.WithinBoundary(perimeter, patrol, -10)) patrol = home;

            // Full lap in roughly two minutes; each officer holds a fixed phase.
            float phase = (actor.id % 360) * 2.399963f;
            float angle = phase + Main.SimulationTime * .052f;
            // Alternate the walking radius so the ring is covered in depth
            // rather than by a single file of men.
            float radius = 7f + ((actor.id % 3) - 1) * 4f;
            Vector2 point = patrol + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;

            // Snap to a 3-tile lattice: the ground patrol helper only holds its
            // waypoint while the goal is steady, so the centre must stay put for
            // a while between laps.
            const float step = 3f;
            point = new Vector2(Mathf.Round(point.x / step) * step, Mathf.Round(point.y / step) * step);

            if (perimeter == null) return point;
            // Keep the post inside the wall and off the wall face itself.
            if (Walls.WithinBoundary(perimeter, point, -4)) return point;
            return patrol;
        }

        internal static bool PatrolTile(Corps.Member member, WorldTile tile)
        {
            if (!Campaign.Enabled && !Events.Enabled) return true;
            int role = HumanRoles.Of(member.Actor);
            if (role == 0 && Campaign.Enabled) return InSurveyPatrolArea(tile.posV3);
            if (role != 2) return true;
            Walls.Wall outer = OuterWall(Home(member));
            return outer == null || Walls.WithinBoundary(outer, tile.posV3);
        }

        private static bool InDutyArea(Corps.Member member, TitanState target)
        {
            if (!Campaign.Enabled && !Events.Enabled) return true;
            int role = HumanRoles.Of(member.Actor);
            Vector2 point = target.Actor.current_position;
            if (role == 2)
            {
                Walls.Wall outer = OuterWall(Home(member));
                return outer == null || Walls.WithinBoundary(outer, point);
            }
            Walls.Wall wall = GuardWall(member);
            if (role == 1 && SiegeEvents.GuardAlert(member, out Vector2 alert, out _) &&
                (point - alert).sqrMagnitude < 55 * 55) return true;
            return role != 1 || wall == null || NearWall(wall, point);
        }

        internal static bool ImmediateThreat(Corps.Member member, TitanState target)
        {
            Vector2 actorPosition = member.Actor.current_position;
            Vector2 titanPosition = target.Actor.current_position;
            float distance = (actorPosition - titanPosition).sqrMagnitude;
            bool carryingCargo = Campaign.MissionActive && Campaign.Save.Cargo;
            bool inDanger = target.Prey == member.Actor ? distance <= 12 * 12 :
                !carryingCargo && distance <= 6 * 6;
            return inDanger && Titans.ClearStrike(titanPosition, actorPosition);
        }

        private static bool AvoidPursuit(Actor actor)
        {
            return Campaign.MissionActive && FieldMember(actor) &&
                (Campaign.Save.Cargo || Campaign.Save.AutoMission && Campaign.Data.MissionKind == 0);
        }

        internal static bool CanContinueEngagement(Corps.Member member, TitanState target)
        {
            if (SteamActive(target) || !InDutyArea(member, target)) return false;
            if (SurveyExpedition.Includes(member.Actor))
                return member.SurveyThreatId == target.Id &&
                    SurveyExpedition.CanIntercept(member, target, engaged: true);

            // An investigation order filters new targets. Securing cargo is
            // an explicit withdrawal order that still yields to self-defense.
            if (!AvoidPursuit(member.Actor))
            {
                member.DefendingCargo = false;
                return true;
            }
            if (ImmediateThreat(member, target))
            {
                member.DefendingCargo = true;
                return true;
            }
            // Keep a wider release radius than the interception radius so an
            // evasive pass or a brief change in the titan's prey doesn't drop the hooks.
            Vector2 position = member.Actor.current_position, enemy = target.Actor.current_position;
            return member.DefendingCargo && (position - enemy).sqrMagnitude <= 18 * 18 &&
                Titans.ClearStrike(enemy, position);
        }

        internal static bool SteamActive(TitanState target)
        { return target.Colossal && (target.SteamWindupUntil > Main.SimulationTime || target.SteamUntil > Main.SimulationTime); }

        internal static float TargetScore(Corps.Member m, TitanState target, int assigned)
        {
            if (!InDutyArea(m, target) || SurveyExpedition.Includes(m.Actor)) return float.PositiveInfinity;
            bool immediate = ImmediateThreat(m, target);
            if (!immediate && AvoidPursuit(m.Actor)) return float.PositiveInfinity;
            Vector2 home = Home(m), p = target.Actor.current_position;
            Actor victim = target.Captive ?? target.Prey;
            bool civilian = Titans.HumanPrey(victim) && (target.Captive!=null || !Titans.IsScout(victim)) && !Shifters.IsForm(victim) &&
                Vector2.Distance(victim.current_position, p) < 16 && Vector2.Distance(victim.current_position, home) <= DefenseRadius(home);
            WorldTile wall = target.SiegeTarget;
            bool atWall = wall != null && Walls.Custom(wall) && Vector2.Distance(p, wall.posV3) < 14 &&
                Vector2.Distance(wall.posV3, home) <= DefenseRadius(home) + 14;
            bool field = FieldMember(m.Actor);
            return CorpsDoctrine.Score(new CorpsDoctrine.Threat {
                Role = HumanRoles.Of(m.Actor), Field = field, Mission = Campaign.MissionActive,
                Cargo = Campaign.MissionActive && Campaign.Save.Cargo, Assigned = assigned,
                Distance = Vector2.Distance(m.Actor.current_position, p), HomeDistance = Vector2.Distance(p, home),
                DutyDistance = Campaign.MissionActive && field ? RouteDistance(p, home, Campaign.Goal) : Vector2.Distance(p, home),
                DefenseRadius = DefenseRadius(home), Civilian = civilian, AtWall = atWall,
                Abnormal = target.Abnormal, Boss = target.Armored || target.Colossal, Immediate = immediate,
                Exposed = target.ExposedUntil > Main.SimulationTime,
                Heat = SteamActive(target)
            });
        }

        internal static bool ActiveMember(Corps.Member member)
        {
            if (member == null) return false;
            Actor actor = member.Actor;
            return Titans.IsScout(actor) && actor.id == member.Id && actor.hasHealth();
        }

        internal static bool Autonomous(Corps.Member member, Actor player)
        {
            return ActiveMember(member) && member.Actor != player &&
                !TitanGrab.Owns(member.Actor) && !Shifters.Owns(member.Actor);
        }

        internal static void UpdateTactics()
        {
            AssignWallDuties();
            Actor player = ControllableUnit.getControllableUnit();
            int alive = 0, wounded = 0;
            bool critical = false, regrouping = false, away = false;
            bool hasCamp = Campaign.Enabled || Events.Enabled;
            Corps.Member survivor = null;
            foreach (Corps.Member member in Corps.Squad)
            {
                member.RescueTarget = null;
                if (!ActiveMember(member)) continue;
                alive++;
                bool badlyHurt = CorpsDoctrine.CriticalHealth(member.Actor.getHealthRatio());
                if (badlyHurt) wounded++;
                if (!Autonomous(member, player)) continue;
                survivor = member;
                critical |= badlyHurt;
                regrouping |= member.SquadWithdrawing;
                Vector2 position = member.Actor.current_position;
                if (member.Flying) away = true;
                else if (Corps.OutsideWalls(position))
                    away |= Titans.Nearest(position, 14) != null;
                else
                    away |= hasCamp && (position - Home(member)).sqrMagnitude > 25;
            }

            // Track the high-water mark so a long engagement can be judged on how
            // much of the squad it has already cost, not just on the handful
            // still standing. Without this the column fought to the last few
            // troopers before the withdrawal branch could ever fire.
            if (alive > Corps.FieldPeak) Corps.FieldPeak = alive;
            if (alive == 0) Corps.FieldPeak = 0;

            // The two-person exception keeps a lone healthy escort with a
            // critically wounded comrade even though one wound is only 50%.
            bool broke = survivor != null && (CorpsDoctrine.Break(survivor, alive, wounded) || (alive == 2 && critical) ||
                CorpsDoctrine.HeavyLosses(Corps.FieldPeak, alive, wounded));
            bool withdraw = !SiegeEvents.Engaged && !SiegeEvents.Fallen && (broke || (regrouping && away));
            if (withdraw && broke && !regrouping)
            {
                Main.Notify("兵团伤亡过重，撤离战场");
                ExpeditionBriefing.HeavyLosses(alive, System.Math.Max(0, Corps.FieldPeak - alive));
            }
            foreach (Corps.Member member in Corps.Squad)
            {
                bool retreat = withdraw && Autonomous(member, player) && !SurveyExpedition.Includes(member.Actor);
                if (retreat && !member.SquadWithdrawing) member.NextOrderCheck = 0;
                member.SquadWithdrawing = retreat;
                if (retreat && WallCannons.Owns(member.Actor)) WallCannons.Leave(member.Actor, false);
            }
            if (withdraw) return;

            foreach (TitanState titan in Titans.Active)
            {
                if (!Titans.Valid(titan) || !Titans.Hostile(titan.Actor) || !TitanGrab.Owns(titan.Captive)) continue;
                Corps.Member captive = Corps.StateOf(titan.Captive);
                if (captive == null || !ActiveMember(captive)) continue;

                Corps.Member first = null, second = null;
                float nearest = float.MaxValue, next = float.MaxValue;
                foreach (Corps.Member member in Corps.Squad)
                {
                    // A rescue takes priority for a soldier who can still act on it.
                    if (!Autonomous(member, player) || SurveyExpedition.Includes(member.Actor) || member.RescueTarget != null ||
                        !InDutyArea(member, titan) || !CanRescue(member, titan))
                        continue;
                    float distance = ((Vector2)member.Actor.current_position - titan.Actor.current_position).sqrMagnitude;
                    if (distance < nearest || (distance == nearest && first != null && member.Id < first.Id))
                    {
                        second = first;
                        next = nearest;
                        first = member;
                        nearest = distance;
                    }
                    else if (distance < next || (distance == next && second != null && member.Id < second.Id))
                    {
                        second = member;
                        next = distance;
                    }
                }
                AssignRescue(first, titan);
                AssignRescue(second, titan);
            }
        }

        private static void AssignRescue(Corps.Member member, TitanState titan)
        {
            if (member == null) return;
            member.RescueTarget = titan;
            if (WallCannons.Owns(member.Actor)) WallCannons.Leave(member.Actor, false);
        }

        private static float RouteDistance(Vector2 point, Vector2 start, Vector2 end)
        {
            Vector2 route = end - start;
            float along = route.sqrMagnitude < .01f ? 0 : Mathf.Clamp01(Vector2.Dot(point - start, route) / route.sqrMagnitude);
            return Vector2.Distance(point, start + route * along);
        }

        internal static bool HeatEscape(Vector2 position, out Vector2 desired)
        {
            desired = Vector2.zero; float nearest = float.MaxValue;
            foreach (TitanState s in Titans.Active)
            {
                if (!Titans.Valid(s) || !s.Colossal || (s.SteamWindupUntil <= Main.SimulationTime && s.SteamUntil <= Main.SimulationTime)) continue;
                Vector2 away = position - s.Actor.current_position;
                if (away.magnitude >= Colossal.SteamRadius + 4 || away.sqrMagnitude >= nearest) continue;
                nearest = away.sqrMagnitude; desired = (away.sqrMagnitude < .01f ? Vector2.up : away.normalized) * 24;
            }
            return nearest < float.MaxValue;
        }

        internal static bool TryStation(Corps.Member m)
        {
            if (HumanRoles.Of(m.Actor) != 1 || !Ready(m) || Ramparts.Owns(m.Actor)) return false;
            Vector2 position = m.Actor.current_position;
            WorldTile post = m.GuardPost;
            if (post != null && !ReboardAllowed(m, post)) post = null;
            if (post == null || !AvailablePost(m, post) || !CanBoard(position, post))
            {
                if (m.AvoidOldPatrol ||
                    ((Campaign.Enabled || Events.Enabled) && !HasGuardWall(m)) ||
                    Main.SimulationTime < m.NextBoardingCheck) return false;
                m.NextBoardingCheck = Main.SimulationTime + .8f;
                post = NearbyBoardingPost(m, position);
            }
            if (post == null || !Ramparts.Station(m.Actor, post)) return false;
            m.GuardPost = m.GuardApproach = m.GuardLeg = m.GroundOrder = null;
            m.GuardGroundPath.Clear();
            m.GuardGatePass = default;
            m.BlockedGuardApproach = m.PreviousGuardApproach = null;
            m.WaitingAtGuardGate = m.AvoidOldPatrol = false;
            return true;
        }

        private static bool ReboardAllowed(Corps.Member member, WorldTile tile)
        {
            if (!member.AvoidOldPatrol) return true;
            if (((Vector2)tile.posV3 - member.OldPatrolEdge).sqrMagnitude <= 9 * 9) return false;
            Walls.Wall wall = GuardWall(member);
            if (wall == null) return false;
            Vector2 center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            PatrolSector(member, out float angle, out _);
            float previous = Mathf.Abs(WallPatrolRoute.AngleTo(member.OldPatrolEdge - center, angle));
            float next = Mathf.Abs(WallPatrolRoute.AngleTo((Vector2)tile.posV3 - center, angle));
            return next < previous - .5f / wall.Radius;
        }

        /// <summary>
        /// Status line for the roster. Kept short on purpose: the column is
        /// narrow and a longer phrase runs past its rect and gets cut, which is
        /// what made several rows read as half a sentence.
        /// </summary>
        internal static string Status(Corps.Member m)
        {
            if (ControllableUnit.getControllableUnit() == m.Actor) return "玩家操控";
            bool survey = SurveyExpedition.Active && SurveyExpedition.Includes(m.Actor);
            // A survey rider never "returns to camp" while the mission is live;
            // it falls back to a nearby refuge instead, so say that.
            if (m.RetreatOutside || m.FieldRefuge != null)
                return survey && !SurveyExpedition.Returning ? "就地避险" : "撤离整备";
            if (m.Retreating || m.Refitting)
            {
                if (survey && !m.SquadWithdrawing) return "退避整补";
                return Corps.IsMounted(m.Actor) ? "骑马回营" : "返营整补";
            }
            if (Corps.IsMounted(m.Actor)) return "骑马行军";
            if (m.Target != null && m.TargetId == m.SurveyThreatId && survey)
                return "迎击拦路巨人";
            if (Campaign.MissionActive && FieldMember(m.Actor))
                return Campaign.Save.Cargo ? "护送返营" : "墙外调查";
            if (m.Target != null) return HumanRoles.Of(m.Actor) == 2 ? "拦截威胁" : "迎击巨人";
            if (HumanRoles.Of(m.Actor) == 1 && GuardWall(m) != null)
            {
                if (WallCannons.Owns(m.Actor)) return "操作火炮";
                if (!Ramparts.Owns(m.Actor) && m.WaitingAtGuardGate && m.GuardApproach != null)
                    return "城门候命";
                if (!Ramparts.Owns(m.Actor) && m.GuardApproach == null)
                    return m.BlockedGuardApproach == null ? "寻找上墙点" : "绕行找入口";
                string wall = m.GuardRing == 0 ? "玛利亚" : m.GuardRing == 1 ? "罗塞" : "希娜";
                if (!Ramparts.Owns(m.Actor)) return "前往" + wall + "墙";
                if (PatrolSector(m, out float angle, out float halfWidth))
                {
                    Vector2 position = m.Actor.current_position;
                    Vector2 radial = position - PatrolWallCenter(m.Actor, Ramparts.TileAt(position));
                    if (!WallPatrolRoute.InSector(radial, WallPatrolRoute.AngleTo(radial, angle), halfWidth))
                        return "前往巡逻区";
                }
                return "巡逻·" + wall;
            }
            if (HumanRoles.Of(m.Actor) == 0 && SurveyTrainingGround(out Vector2 headquarters))
                return (m.Actor.current_position - headquarters).sqrMagnitude <= 12 * 12 ? "总部训练" : "前往总部";
            return HumanRoles.Of(m.Actor) == 1 ? "守墙待命" : HumanRoles.Of(m.Actor) == 2 ? "城内巡逻" : "待命整备";
        }
    }
}
