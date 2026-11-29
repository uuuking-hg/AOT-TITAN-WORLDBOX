using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static partial class Corps
    {
        internal enum PassStage { Flank, Align, Commit }
        private const int AttackSectors = 6;

        private static bool AssignedTo(Member member, TitanState target)
        {
            // Count everyone committed to this titan, airborne or not. Requiring
            // Flight also dropped the trooper that had just landed after a slash
            // and the one still running in, so the same few fliers looked like
            // the only attackers and the rest of the squad kept joining the same
            // crowded target.
            return member.Phase != FlightPhase.Return &&
                member.Target == target.Actor && member.TargetId == target.Id &&
                CorpsOrders.Autonomous(member, ControllableUnit.getControllableUnit()) && !member.SquadWithdrawing;
        }

        private static int OtherAttackers(Member member, TitanState target)
        {
            int count = 0;
            foreach (Member other in Squad)
                if (other != member && AssignedTo(other, target) &&
                    !CorpsOrders.Retreat(other, finishingStrike: other.StrikePending)) count++;
            return count;
        }

        private static void TryRebalanceTarget(Member m, TitanState current)
        {
            float now = Main.SimulationTime;
            if (m.StrikePending || m.Pass == PassStage.Commit || now < m.EscapeUntil || now < m.TargetLockUntil)
                return;

            int currentSupport = OtherAttackers(m, current);
            float currentScore = CorpsOrders.TargetScore(m, current, currentSupport);
            bool currentUrgent = CorpsOrders.ImmediateThreat(m, current);
            bool justHit = m.LastHitTargetId == current.Id && now - m.LastHitAt < SlashCooldown(m);
            Actor best = null;
            float bestScore = float.PositiveInfinity;
            foreach (TitanState candidate in Titans.Active)
            {
                if (candidate == current || !CombatHookInRange(m, candidate) || !Titans.Hostile(candidate.Actor))
                    continue;
                int support = OtherAttackers(m, candidate);
                float score = CorpsOrders.TargetScore(m, candidate, support);
                if (float.IsPositiveInfinity(score)) continue;
                bool urgent = CorpsOrders.ImmediateThreat(m, candidate) && !currentUrgent;
                bool cover = !currentUrgent && currentSupport > 0 && support == 0 &&
                    (candidate.Actor.current_position - m.Actor.current_position).sqrMagnitude <= 26 * 26;
                bool leavingUncovered = currentSupport == 0 && support > 0;
                if (!urgent && !cover && (leavingUncovered || justHit || float.IsPositiveInfinity(currentScore) || score + 4 >= currentScore))
                    continue;
                // An uncovered titan can draw one soldier from a group. Once it
                // has a soldier, both sides use the ordinary score and margin.
                if (urgent) score -= 40;
                else if (cover) score -= 24;
                if (score >= bestScore) continue;
                bestScore = score;
                best = candidate.Actor;
            }
            if (best != null) SwitchCombatTarget(m, best);
        }

        private static void SwitchCombatTarget(Member m, Actor target)
        {
            long previousId = m.TargetId;
            SetTarget(m, target);
            Sounds.Play(Cue.Hook, m.Actor.current_position);
            Main.LogInfo("AOT_CORPS switch id=" + m.Id + " from=" + previousId + " target=" + m.TargetId);
        }

        private static bool WantsNapeHeight(Member m, float distance)
        {
            if (m.Phase == FlightPhase.Escape) return false;
            if (m.StrikePending || m.Pass == PassStage.Commit) return true;
            return distance <= 13.5f && Main.SimulationTime - m.SlashAt >= SlashCooldown(m) - .55f;
        }

        private static int AssignSlot(Member member, TitanState target)
        {
            int best = 0, load = int.MaxValue;
            for (int slot = 0; slot < AttackSectors; slot++)
            {
                int users = 0;
                foreach (Member other in Squad)
                    if (other != member && other.Slot == slot && AssignedTo(other, target)) users++;
                if (users >= load) continue;
                best = slot;
                load = users;
                if (users == 0) break;
            }
            return best;
        }

        private static bool IsRescue(Member m, TitanState target)
        {
            return target != null && m.RescueTarget == target && !m.SquadWithdrawing &&
                Titans.Valid(target) && Titans.Hostile(target.Actor) && TitanGrab.Owns(target.Captive);
        }

        private static void MarchHome(Member m, Vector2 home)
        {
            if (Ramparts.Owns(m.Actor)) Ramparts.Leave(m.Actor, true);
            m.FieldRefuge = null;
            m.RetreatOutside = false;
            m.Retreating = true;
            if ((home - m.Actor.current_position).sqrMagnitude <= 25)
            {
                Horses.Release(m);
                m.Actor.stopMovement();
                return;
            }
            WorldTile destination = Events.SafeNear(home, 6);
            if (destination != null) TravelOnOrder(m, destination, true, true);
        }

        private static void WalkToward(Member m, WorldTile waypoint, bool allowDetour, bool stayOnGateLeg = false)
        {
            Actor actor = m.Actor;
            Vector2 position = actor.current_position;
            float now = Main.SimulationTime;
            bool sameOrder = m.GroundOrder == waypoint;
            bool progressed = (position - m.GroundProgressPosition).sqrMagnitude >= 1;
            if (!sameOrder || progressed)
            {
                m.GroundOrder = waypoint;
                m.GroundProgressPosition = position;
                m.GroundProgressAt = now;
            }

            bool hasPath = actor.is_moving || actor.current_path_index < actor.current_path.Count ||
                actor.current_path_global != null;
            if (sameOrder && hasPath && now - m.GroundProgressAt < 2.5f &&
                (!m.RetreatOutside || ExteriorLocalPath(actor))) return;

            Vector2 delta = (Vector2)waypoint.posV3 - position;
            if (!stayOnGateLeg && sameOrder && Horses.Mounted(m) && now - m.GroundProgressAt >= 2.5f)
            {
                m.GroundProgressAt = now;
                if (TryMountedBypass(actor, delta)) return;
            }

            // Giant maps can exceed native pathfinding's range. If the full
            // route was rejected, approach the same destination in short legs.
            if (sameOrder && !hasPath && !m.RetreatOutside && delta.sqrMagnitude > 48 * 48)
            {
                Vector2 forward = delta.normalized;
                if (TrySideStep(actor, position + forward * 24, false) ||
                    TrySideStep(actor, position + forward * 12, false)) return;
            }

            // Once the same order has stalled, test short native paths to either side.
            if (allowDetour && sameOrder && now - m.GroundProgressAt >= 2.5f)
            {
                Vector2 direction = ((Vector2)waypoint.posV3 - position).normalized;
                Vector2 side = new Vector2(-direction.y, direction.x);
                if ((m.Id & 1) != 0) side = -side;
                m.GroundProgressAt = now;
                if (TrySideStep(actor, position + direction * 2 + side * 5, m.RetreatOutside) ||
                    TrySideStep(actor, position + direction * 2 - side * 5, m.RetreatOutside))
                    return;
            }
            actor.goTo(waypoint);
            if (m.RetreatOutside && !ExteriorLocalPath(actor)) actor.stopMovement();
        }

        private static bool TryMountedBypass(Actor actor, Vector2 direction)
        {
            Vector2 from = actor.current_position;
            float bearing = Mathf.Atan2(direction.y, direction.x);
            for (int turn = 0; turn <= 6; turn++)
            for (int side = -1; side <= 1; side += 2)
            {
                if (turn == 0 && side == 1) continue;
                float angle = bearing + side * turn * Mathf.PI / 6;
                Vector2 along = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                for (int distance = 16; distance >= 4; distance -= 6)
                {
                    WorldTile tile = TravelTile(from + along * distance);
                    if (!Horses.Safe(tile) || tile.building != null || ScenarioGates.Separates(from, tile.posV3))
                        continue;

                    Vector2 step = (Vector2)tile.posV3 - from;
                    int samples = Mathf.CeilToInt(step.magnitude * 2);
                    bool clear = true;
                    for (int sample = 1; sample <= samples; sample++)
                        if (!Horses.Safe(TravelTile(from + step * ((float)sample / samples))))
                        { clear = false; break; }
                    if (clear && TrySideStep(actor, tile.posV3, false)) return true;
                }
            }
            return false;
        }

        private static bool ExteriorLocalPath(Actor actor)
        {
            for (int i = actor.current_path_index; i < actor.current_path.Count; i++)
                if (!OutsideWalls(actor.current_path[i].posV3)) return false;
            return true;
        }

        private static bool TrySideStep(Actor actor, Vector2 point, bool outside)
        {
            WorldTile tile = TravelTile(point);
            if (!SafeGround(tile) || tile.building != null ||
                (outside && !OutsideRoute(actor.current_position, tile.posV3)) ||
                ScenarioGates.Separates(actor.current_position, tile.posV3)) return false;
            actor.goTo(tile);
            if (outside && !ExteriorLocalPath(actor))
            {
                actor.stopMovement();
                return false;
            }
            return actor.current_path_index < actor.current_path.Count || actor.current_path_global != null;
        }

        private static void PatrolGround(Member m, Vector2 center, float radius = 4)
        {
            float now = Main.SimulationTime;
            if (now < m.NextOrderCheck) return;
            m.NextOrderCheck = now + 1.25f;
            Vector2 position = m.Actor.current_position;
            WorldTile waypoint = m.PatrolWaypoint;
            bool samePatrol = waypoint != null && (center - m.PatrolCenter).sqrMagnitude <= 4;
            bool progressing = (position - m.PatrolLastPosition).sqrMagnitude > .25f ||
                (m.Actor.current_path_index < m.Actor.current_path.Count && now - m.GroundProgressAt < 3f);
            m.PatrolLastPosition = position;
            if (samePatrol && SafeGround(waypoint) && progressing &&
                ((Vector2)waypoint.posV3 - position).sqrMagnitude > 4) return;

            m.PatrolCenter = center;
            m.PatrolWaypoint = null;
            // Keep each patrol local and rotate destinations if the last route stalled.
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float angle = ((m.Id % 12) + m.PatrolLeg * 3) * Mathf.PI / 6;
                m.PatrolLeg = (m.PatrolLeg + 1) % 4;
                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                WorldTile next = Events.SafeNear(center + offset, 2);
                if (next == waypoint || !SafeGround(next) || !CorpsOrders.PatrolTile(m, next) ||
                    ((Vector2)next.posV3 - position).sqrMagnitude <= 4)
                    continue;
                m.PatrolWaypoint = next;
                m.GroundProgressAt = now;
                Horses.Release(m);
                WorldTile route = ScenarioGates.Waypoint(position, next);
                m.Actor.goTo(route);
                return;
            }
        }

        private static bool SurveyCityDuty(Member member, float dt)
        {
            if (HumanRoles.Of(member.Actor) != 0 || !Campaign.Enabled || Campaign.MissionActive ||
                Titans.PracticeActive || SiegeEvents.Engaged || SiegeEvents.Fallen ||
                Events.Phase == DefensePhase.Assault) return false;

            float cycle = (Main.SimulationTime + (member.Id % 53) * 2) % 105;
            if (cycle < 40 && TrainAtHeadquarters(member, dt)) return true;

            WorldTile town = member.Actor.city?.getTile();
            Vector2 district = town != null && CorpsOrders.InSurveyPatrolArea(town.posV3) ?
                (Vector2)town.posV3 : Campaign.Home;
            if ((member.Actor.current_position - district).sqrMagnitude > 24 * 24)
            {
                member.PatrolWaypoint = null;
                WorldTile approach = Events.SafeNear(district, 8);
                if (SafeGround(approach) && CorpsOrders.PatrolTile(member, approach))
                    TravelOnOrder(member, approach, false, true, allowMount: false);
                return true;
            }
            PatrolGround(member, district, 14);
            return true;
        }

        private static bool TrainAtHeadquarters(Member member, float dt)
        {
            if (HumanRoles.Of(member.Actor) != 0 || !CorpsOrders.SurveyTrainingGround(out Vector2 headquarters))
                return false;

            Vector2 position = member.Actor.current_position;
            if ((position - headquarters).sqrMagnitude > 12 * 12)
            {
                member.PatrolWaypoint = null;
                Vector2 toward = (position - headquarters).normalized;
                WorldTile destination = Events.SafeNear(headquarters + toward * 7, 5);
                if (destination != null) TravelOnOrder(member, destination, false, true, allowMount: false);
                return true;
            }

            Horses.Release(member);
            member.TrainingSeconds += dt;
            if (member.TrainingSeconds >= 60)
            {
                member.TrainingSeconds -= 60;
                Veterans.Award(member.Actor, 2);
            }

            float now = Main.SimulationTime;
            if (member.PatrolWaypoint != null && (member.PatrolCenter - headquarters).sqrMagnitude <= 4 &&
                ((Vector2)member.PatrolWaypoint.posV3 - position).sqrMagnitude <= 4 &&
                now >= member.NextTrainingStrike)
            {
                member.NextTrainingStrike = now + 3 + member.Id % 4;
                member.TrainingStrikeAt = now;
                member.Actor.stopMovement();
            }
            if (now - member.TrainingStrikeAt >= .42f) PatrolGround(member, headquarters, 7);
            return true;
        }

        private const float FieldSafetyRadius = 14f;
        private const int GroundEscapeReach = 24;
        private const float GroundEscapeSpeed = 5.5f;
        private static readonly int[] EscapeStepX = { 1, -1, 0, 0 };
        private static readonly int[] EscapeStepY = { 0, 0, 1, -1 };
        private static readonly List<WorldTile> EscapeSearch = new List<WorldTile>();
        private static readonly Dictionary<WorldTile, WorldTile> EscapeParent = new Dictionary<WorldTile, WorldTile>();

        internal static bool OutsideWalls(Vector2 position)
        { return Walls.Built.Count > 0 && !Walls.Contains(position, 0); }

        private static bool UseFieldRetreat(Member m, bool threatened)
        {
            if (!Campaign.Enabled && !Events.Enabled) return true;
            bool outside = OutsideWalls(m.Actor.current_position);
            if (NeedsTreatment(m) && (outside || threatened)) return true;
            if (outside && m.SquadWithdrawing) return true;
            // Remaining gas can be replenished on the ground. Camp is only
            // needed for actual supplies, treatment or an explicit regroup.
            return !m.SquadWithdrawing && !NeedsTreatment(m) &&
                m.Blades >= 4 && m.Gas < Main.Options.GasCapacity * (m.Refitting ? .5f : .4f);
        }

        private static bool OutsideRoute(Vector2 from, Vector2 to)
        {
            int steps = Mathf.CeilToInt(Vector2.Distance(from, to));
            for (int i = 1; i <= steps; i++)
                if (!OutsideWalls(Vector2.Lerp(from, to, (float)i / steps))) return false;
            return OutsideWalls(to);
        }

        private static void RestInField(Member m, Actor threat, float dt, Vector2 heatEscape = default)
        {
            if (Ramparts.Owns(m.Actor)) Ramparts.Leave(m.Actor, true);
            m.Retreating = true;
            Vector2 position = m.Actor.current_position;
            m.RetreatOutside = OutsideWalls(position);
            if (threat == null && !m.EscapingGroundHeat && heatEscape.sqrMagnitude < .01f)
            {
                Horses.Release(m);
                m.FieldRefuge = null;
                m.GroundOrder = null;
                m.GroundEscapePath.Clear();
                m.NextEscapePlan = 0;
                m.Actor.stopMovement();
                return;
            }
            if (Main.SimulationTime >= m.NextOrderCheck)
            {
                m.NextOrderCheck = Main.SimulationTime + 1.25f;
                WorldTile refuge = m.FieldRefuge;
                if (!SafeGround(refuge) || Titans.Nearest(refuge.posV3, FieldSafetyRadius) != null ||
                    CorpsOrders.HeatEscape(refuge.posV3, out _) ||
                    (m.RetreatOutside && !OutsideRoute(position, refuge.posV3)))
                {
                    Vector2 away = heatEscape.sqrMagnitude > .01f ? heatEscape :
                        threat == null ? Vector2.up : position - threat.current_position;
                    refuge = FindFieldRefuge(position, away, m.RetreatOutside);
                }
                m.FieldRefuge = refuge;
                if (refuge != null && TryFieldHook(m, refuge)) return;
                if (!NeedsTreatment(m))
                {
                    if (refuge != null) WalkToward(m, refuge, allowDetour: true);
                    else m.Actor.stopMovement();
                }
            }
            if (NeedsTreatment(m)) AdvanceGroundEscape(m, dt, heatEscape.sqrMagnitude > .01f);
        }

        private static void AdvanceGroundEscape(Member m, float dt, bool fleeingSteam)
        {
            Actor actor = m.Actor;
            if (Horses.Mounted(m)) Horses.Release(m);
            if (actor.is_moving || actor.current_path.Count > 0 || actor.current_path_global != null)
                actor.stopMovement();

            List<WorldTile> path = m.GroundEscapePath;
            float now = Main.SimulationTime;
            if (path.Count > 0 && !EscapeGround(path[path.Count - 1], m.RetreatOutside))
            {
                path.Clear();
                m.NextEscapePlan = 0;
            }
            if (now >= m.NextEscapePlan)
            {
                BuildGroundEscapePath(m, fleeingSteam);
                m.NextEscapePlan = now + 1f;
            }
            if (path.Count == 0) return;

            Vector2 position = actor.current_position;
            Vector2 waypoint = path[path.Count - 1].posV3;
            Vector2 next = Vector2.MoveTowards(position, waypoint, GroundEscapeSpeed * dt);
            WorldTile current = TravelTile(position);
            WorldTile step = TravelTile(next);
            if (step == null || (step != current && !EscapeGround(step, m.RetreatOutside)))
            {
                path.Clear();
                m.NextEscapePlan = 0;
                return;
            }
            if ((next - waypoint).sqrMagnitude < .0001f) path.RemoveAt(path.Count - 1);
            m.GroundEscaping = true;
            m.Facing = (next - position).normalized;
            actor.current_position = next;
            if (SafeGround(step)) m.SafeLanding = next;
            Sync(m);
        }

        private static bool EscapeGround(WorldTile tile, bool outside)
        {
            return SafeGround(tile) && tile.building == null && (!outside || OutsideWalls(tile.posV3));
        }

        private static void BuildGroundEscapePath(Member m, bool fleeingSteam)
        {
            Vector2 position = m.Actor.current_position;
            WorldTile start = TravelTile(position);
            m.GroundEscapePath.Clear();
            if (start == null) return;
            EscapeSearch.Clear();
            EscapeParent.Clear();
            EscapeSearch.Add(start);
            EscapeParent.Add(start, null);
            WorldTile best = start;
            float bestClearance = EscapeGround(start, m.RetreatOutside) && !fleeingSteam ?
                ThreatClearance(position) : -1f;

            // Search only connected ground. The first safe tile reached is
            // also the shortest walking route within the search radius.
            bool safe = false;
            int head = 0;
            for (int depth = 1; depth <= GroundEscapeReach && head < EscapeSearch.Count && !safe; depth++)
            {
                int layerEnd = EscapeSearch.Count;
                while (head < layerEnd && !safe)
                {
                    WorldTile from = EscapeSearch[head++];
                    for (int side = 0; side < EscapeStepX.Length; side++)
                    {
                        WorldTile tile = World.world.GetTile(from.x + EscapeStepX[side], from.y + EscapeStepY[side]);
                        if (!EscapeGround(tile, m.RetreatOutside) || EscapeParent.ContainsKey(tile)) continue;
                        EscapeParent.Add(tile, from);
                        EscapeSearch.Add(tile);
                        Vector2 point = tile.posV3;
                        if (fleeingSteam && CorpsOrders.HeatEscape(point, out _)) continue;
                        float clearance = ThreatClearance(point);
                        if (clearance <= bestClearance) continue;
                        best = tile;
                        bestClearance = clearance;
                        if (clearance < FieldSafetyRadius) continue;
                        safe = true;
                        break;
                    }
                }
            }
            for (WorldTile tile = best; tile != start; tile = EscapeParent[tile])
                m.GroundEscapePath.Add(tile);
            EscapeSearch.Clear();
            EscapeParent.Clear();
        }

        private static WorldTile FindFieldRefuge(Vector2 position, Vector2 away, bool outside)
        {
            if (away.sqrMagnitude < .01f) away = Vector2.up;
            else away = away.normalized;
            WorldTile best = null;
            float bestScore = float.NegativeInfinity;
            for (int distance = 8; distance <= 24; distance += 8)
            for (int sector = 0; sector < 12; sector++)
            {
                Vector2 heading = Quaternion.Euler(0, 0, sector * 30) * away;
                WorldTile tile = TravelTile(position + heading * distance);
                if (!SafeGround(tile) || tile.building != null) continue;
                Vector2 point = tile.posV3;
                if ((outside && !OutsideRoute(position, point)) || CorpsOrders.HeatEscape(point, out _)) continue;
                float clearance = ThreatClearance(point);
                float enRoute = ThreatClearance(Vector2.Lerp(position, point, .5f));
                // Prefer nearby refuge with no hostile titan, falling back to
                // the least crowded route when completely surrounded.
                float score = (clearance >= FieldSafetyRadius ? 100f : clearance * 3f) +
                    Mathf.Min(clearance, 24) * .35f + Mathf.Min(enRoute, FieldSafetyRadius) -
                    distance * .65f + Vector2.Dot(heading, away) * 2f;
                if (score <= bestScore) continue;
                bestScore = score;
                best = tile;
            }
            return best;
        }

        private static float ThreatClearance(Vector2 point)
        {
            Actor nearest = Titans.Nearest(point, 32);
            return nearest == null ? 32 : Vector2.Distance(point, nearest.current_position);
        }

        private static bool RetreatAnchor(WorldTile tile)
        {
            return TerrainAnchor(tile) || (tile != null && tile.Type != null && !tile.Type.lava &&
                tile.building != null && tile.building.exists && tile.building.isAlive());
        }

        private static bool TryFieldHook(Member m, WorldTile refuge)
        {
            float gasBurn = FlyGasPerSecond * HumanRoles.GasBurn(m.Actor);
            if (m.Gas < 2f + gasBurn * .65f) return false;
            Vector2 position = m.Actor.current_position;
            Vector2 delta = (Vector2)refuge.posV3 - position;
            Vector2 direction = delta.normalized;
            Vector2 side = new Vector2(-direction.y, direction.x);
            int reach = Mathf.Min(CrossReach, Mathf.FloorToInt(Main.Options.HookRange));
            float leg = Mathf.Min(delta.magnitude, CrossSpeed * Mathf.Min(1.25f, (m.Gas - 2f) / gasBurn) - 2f);
            WorldTile landing = null;
            for (int distance = Mathf.FloorToInt(leg); distance >= 4; distance--)
            {
                WorldTile tile = TravelTile(position + direction * distance);
                if (!SafeGround(tile) || tile.building != null ||
                    m.RetreatOutside && !OutsideRoute(position, tile.posV3)) continue;
                landing = tile;
                break;
            }
            if (landing == null) return false;

            for (int distance = 2; distance <= reach; distance++)
            for (int lateral = -3; lateral <= 3; lateral++)
            {
                WorldTile tile = TravelTile(position + direction * distance + side * lateral);
                if (!RetreatAnchor(tile) || (m.RetreatOutside && !OutsideWalls(tile.posV3) && !Walls.Custom(tile)) ||
                    ((Vector2)tile.posV3 - position).sqrMagnitude > reach * reach) continue;
                LaunchCrossing(m, tile, landing, direction);
                return true;
            }
            return false;
        }

        private static bool DodgeOnRetreat(Member m, TitanState target)
        {
            float now = Main.SimulationTime;
            if (now < m.EscapeUntil)
            {
                m.Retreating = true;
                return true;
            }
            if (target == null || !Titans.Valid(target) || !AvoidWindup(m, target)) return false;

            WorldTile refuge = Events.SafeNear(m.Actor.current_position + m.EscapeVector.normalized * 5, 3);
            if (refuge == null)
            {
                m.EscapeUntil = 0;
                return false;
            }
            if (Ramparts.Owns(m.Actor)) Ramparts.Leave(m.Actor, true);
            m.GroundOrder = null;
            m.Actor.goTo(refuge);
            m.Retreating = true;
            m.NextOrderCheck = 0;
            return true;
        }

        private static float ReactionDelay(Member m)
        {
            int skill = Veterans.Level(m.Actor);
            float jitter = (unchecked((ulong)m.Id * 2654435761UL) % 1000) / 1000f;
            return (.22f - skill * .025f + jitter * .06f) * Levi.Timing(m.Actor);
        }

        private static void ResetPass(Member m)
        {
            m.Pass=PassStage.Flank;m.PassUntil=0;m.EscapeUntil=0;
            m.ThreatCue=0;m.ThreatReactAt=0;m.EscapeVector=Vector2.zero;
        }

        private static void ExitPass(Member m,TitanState target,float duration,Vector2 direction,bool hit = false)
        {
            Vector2 radial=(m.Actor.current_position-target.Actor.current_position).normalized;
            if(radial.sqrMagnitude<.01f)radial=-target.Facing;
            Vector2 tangent=new Vector2(-radial.y,radial.x)*(m.OrbitSign==0?1:m.OrbitSign);
            Vector2 exit=direction.sqrMagnitude>.01f?direction:
                radial*1.25f+tangent*.7f+m.Velocity.normalized*.3f;
            m.EscapeVector=exit.normalized*(17 * Levi.Agility(m.Actor));
            float now = Main.SimulationTime;
            m.EscapeUntil = now + duration;
            if (m.Pass == PassStage.Commit && m.Slot >= 0 && target != null && Titans.Valid(target) && target.Actor.hasHealth())
                HandOffSlot(m, target, now, duration, hit);
            m.StrikePending=false;m.Phase=FlightPhase.Escape;m.Pass=PassStage.Flank;
            m.PassUntil = m.EscapeUntil;
        }

        private static void HandOffSlot(Member source, TitanState target, float now, float duration, bool hit)
        {
            Member next = null;
            float nearest = float.MaxValue;
            foreach (Member other in Squad)
            {
                if (other == source || other.Slot != source.Slot || !AssignedTo(other, target) ||
                    other.Pass == PassStage.Commit || other.StrikePending || other.EscapeUntil > now ||
                    CorpsOrders.Retreat(other)) continue;
                other.PassUntil = Mathf.Max(other.PassUntil, now + duration);
                if (!hit || now - other.SlashAt < SlashCooldown(other) || other.PassUntil > now + duration) continue;

                float distance = ((Vector2)other.Actor.current_position - target.Actor.current_position).sqrMagnitude;
                if (distance < nearest) { next = other; nearest = distance; }
            }
            if (next != null) next.PassUntil = now + duration * .6f;
        }

        // A cue is observed once and answered after a finite reaction delay.
        // Neither the direction nor the timer is refreshed every frame.
        private static bool AvoidWindup(Member m,TitanState target)
        {
            float now=Main.SimulationTime;
            Vector2 offset=m.Actor.current_position-target.Actor.current_position;
            float distance=offset.magnitude;
            Vector2 radial=distance>.01f?offset/distance:-target.Facing;
            float cue=0,deadline=0;
            Vector2 escape=Vector2.zero;
            float side=m.OrbitSign==0?1:m.OrbitSign;
            if(target.AttackAt>now&&distance<Titans.MoveReach(target)+2&&
                Vector2.Dot(radial,target.AttackDirection)>.15f)
            {
                cue=target.AttackAt;deadline=cue+.12f;
                escape=radial*9+new Vector2(-radial.y,radial.x)*side*16;
            }
            if(target.PounceWindupUntil>now&&distance<26&&Vector2.Dot(radial,target.PounceDirection)>.7f)
            {
                cue=target.PounceWindupUntil;deadline=cue+.5f;
                escape=new Vector2(-target.PounceDirection.y,target.PounceDirection.x)*side*18+radial*4;
            }
            if(target.ColossalMeleeAt>now)
            {
                bool ground=target.ColossalMeleeKind==1||target.ColossalMeleeKind==5;
                Vector2 foot=m.Actor.current_position-target.ColossalMeleePoint;
                bool danger=ground?m.Altitude<=(target.ColossalMeleeKind==5?3:2.5f)&&
                    foot.magnitude<Colossal.StompRadius+1.5f:
                    m.Altitude<=(target.ColossalMeleeKind==6?16:Colossal.SweepHeight)&&
                    distance<Colossal.SweepRadius+2&&Vector2.Dot(radial,target.ColossalMeleeDirection)>.15f;
                if(danger)
                {
                    cue=target.ColossalMeleeAt;deadline=cue+.25f;
                    Vector2 away=ground?foot.normalized:radial;
                    if(away.sqrMagnitude<.01f)away=-target.ColossalMeleeDirection;
                    escape=away*18+new Vector2(-away.y,away.x)*side*10;
                }
            }
            if(cue<=0)return false;
            if(m.ThreatCue!=cue)
            {
                m.ThreatCue=cue;
                m.ThreatReactAt=now+ReactionDelay(m);
                m.ThreatEscape=escape;return false;
            }
            if(now<m.ThreatReactAt)return false;
            // Mark this cue answered even after the escape ends.
            m.ThreatReactAt=float.PositiveInfinity;
            ExitPass(m,target,Mathf.Clamp(deadline-now,.5f,1.25f),m.ThreatEscape);
            return true;
        }

        internal static bool ResolveStrike(Member m)
        {
            if (!m.StrikePending) return false;
            m.StrikePending = false;
            // Recheck at the active animation frame: turning or escaping can
            // make a committed attack miss instead of receiving remote damage.
            if (!m.Flying || m.Blades <= 0 ||
                m.Target == null || m.Target.id != m.TargetId || !ValidTarget(m.Target, m.Actor.current_position)) return false;
            TitanState targetState = Titans.StateOf(m.Target);
            if (targetState == null || !Titans.Valid(targetState) ||
                (!IsRescue(m, targetState) && !CorpsOrders.CanContinueEngagement(m, targetState))) return false;
            m.Blades--;
            if (!Titans.AtNape(targetState, m.Actor)) return false;
            if (!Levi.Is(m.Actor) && Veterans.Level(m.Actor) < 2 && Random.value < .15f)
            {
                Main.LogInfo("AOT_CORPS miss id=" + m.Id + " target=" + m.TargetId);
                return false;
            }
            int before = m.Target.getHealth();
            Titans.HurtTitan(m.Target, m.Actor, SlashDamage * HumanRoles.Damage(m.Actor));
            int damage = before - m.Target.getHealth();
            if (damage > 0)
            {
                m.LastHitAt = Main.SimulationTime;
                m.LastHitTargetId = m.TargetId;
                Veterans.Award(m.Actor, m.Target.hasHealth() ? 4 : 34);
            }
            if (damage > 0) Sounds.Play(Cue.Nape, m.Target.current_position);
            m.HitPoint=OdmGeometry.NapePoint(targetState);
            m.HitUntil = Main.SimulationTime + 0.2f;
            Main.LogInfo("AOT_CORPS slash id=" + m.Id + " target=" + m.TargetId + " damage=" + damage);
            return damage > 0;
        }

        private static Vector2 PassVelocity(Member m,TitanState state)
        {
            float now=Main.SimulationTime;
            if(m.StrikePending)
            {
                m.Phase=FlightPhase.Windup;
                if(now>=m.SlashAt+.14f * Levi.Timing(m.Actor))
                {
                    bool hit = ResolveStrike(m);
                    ExitPass(m,state,.72f / Levi.Agility(m.Actor),Vector2.zero,hit);
                    return m.EscapeVector;
                }
                // A strike is a short committed pass; no last-frame homing.
                return m.SlashDirection*14;
            }
            if(now<m.EscapeUntil){m.Phase=FlightPhase.Escape;return m.EscapeVector;}
            if(AvoidWindup(m,state))return m.EscapeVector;
            return PlanApproach(m,state);
        }

        private static Vector2 PlanApproach(Member m, TitanState state)
        {
            float now = Main.SimulationTime;
            Vector2 center = state.Actor.current_position;
            Vector2 offset = (Vector2)m.Actor.current_position - center;
            float distance = offset.magnitude;
            Vector2 rear = -state.Facing.normalized;
            Vector2 radial = distance > .01f ? offset / distance : rear;
            float sign = m.OrbitSign == 0 ? 1 : m.OrbitSign;
            Vector2 tangent = new Vector2(-radial.y, radial.x) * sign;
            float radius = Mathf.Clamp(Main.Options.NapeRange - .9f, 1.2f, 5.3f);
            if (m.Slot < 0) m.Slot = AssignSlot(m, state);

            Vector2 slot = center + (Vector2)(Quaternion.Euler(0, 0, m.Slot * 60) * (rear * radius));
            if (m.Pass == PassStage.Commit)
            {
                if (now >= m.PassUntil || distance < 1.1f)
                {
                    ExitPass(m, state, .65f, Vector2.zero);
                    return m.EscapeVector;
                }
                return CutTowardNape(m, center, rear, radial, distance, radius);
            }

            // Blades cool outside the titan's reach. Then each scout approaches
            // their own sector before cutting in toward the existing rear arc.
            if (now - m.SlashAt < SlashCooldown(m))
            {
                m.Pass = PassStage.Align;
                m.Phase = FlightPhase.Orbit;
                return tangent * 11 + radial * Mathf.Clamp((10 - distance) * 3, -9, 9);
            }

            Vector2 lane = (slot - center).normalized;
            float alignment = Vector2.Dot(radial, lane);
            m.Pass = distance > 12 ? PassStage.Flank : PassStage.Align;
            m.Phase = distance > 12 ? FlightPhase.Approach : FlightPhase.Orbit;
            if (alignment > .86f && distance <= radius + 1.5f &&
                OdmGeometry.AtNapeHeight(state, m.Actor) && CanEnterSlot(m, state, now))
            {
                m.Pass = PassStage.Commit;
                // Wider approaches need enough travel to turn behind the titan.
                float arc = Mathf.Acos(Mathf.Clamp(Vector2.Dot(radial, rear), -1, 1));
                m.PassUntil = now + Mathf.Clamp(.5f + radius * arc / 13, .5f, 1.9f);
                return CutTowardNape(m, center, rear, radial, distance, radius);
            }

            if (m.Pass == PassStage.Align && distance <= radius + 1.5f && alignment > .86f)
            {
                // Waiting candidates stay outside the active blade run.
                return tangent * 8 + radial * Mathf.Clamp((radius + 2 - distance) * 3, -8, 8);
            }
            return SectorVelocity(radial, lane, distance, radius, sign) * Levi.Agility(m.Actor);
        }

        private static bool CanEnterSlot(Member m, TitanState state, float now)
        {
            if (IsRescue(m, state)) return true;
            if (now < m.PassUntil) return false;
            int assigned = 0, committed = 0, occupied = 0;
            int veteranLevels = Veterans.Level(m.Actor);
            foreach (Member other in Squad)
            {
                if (other == m || !AssignedTo(other, state)) continue;
                assigned++;
                veteranLevels += Veterans.Level(other.Actor);
                if (other.Pass != PassStage.Commit && !other.StrikePending) continue;
                committed++;
                if (other.Slot == m.Slot) occupied++;
            }
            int lanes = CorpsDoctrine.AttackLanes(veteranLevels, assigned, state.Captive != null || Titans.Downed(state));
            return committed < lanes && (occupied == 0 || lanes > AttackSectors && committed >= AttackSectors && occupied == 1);
        }

        private static float SideToward(Vector2 from, Vector2 to, float fallback)
        {
            float cross = from.x * to.y - from.y * to.x;
            return Mathf.Abs(cross) > .03f ? Mathf.Sign(cross) : fallback;
        }

        private static Vector2 SectorVelocity(Vector2 radial, Vector2 lane, float distance, float radius, float side)
        {
            float dot = Vector2.Dot(radial, lane);
            if (dot > .9f)
                return Vector2.ClampMagnitude((lane * radius - radial * distance) * 4, ApproachSpeed);

            // Orbit around the body instead of crossing it on the way to a far-side slot.
            float sign = SideToward(radial, lane, side);
            Vector2 around = new Vector2(-radial.y, radial.x) * sign;
            float radialSpeed = Mathf.Clamp((radius + 1.5f - distance) * 4, -15, 12);
            return Vector2.ClampMagnitude(around * OrbitSpeed + radial * radialSpeed, ApproachSpeed);
        }

        private static Vector2 CutTowardNape(Member m, Vector2 center, Vector2 rear, Vector2 radial, float distance, float radius)
        {
            Vector2 heading;
            if (Vector2.Dot(radial, rear) > .78f)
                heading = center + rear * Mathf.Max(1.5f, radius * .55f) - m.Actor.current_position;
            else
            {
                float side = SideToward(radial, rear, m.Slot < 4 ? -1 : 1);
                heading = new Vector2(-radial.y, radial.x) * side * 13 +
                    radial * Mathf.Clamp((radius - distance) * 4, -8, 8);
            }
            m.PassDirection = heading.sqrMagnitude > .01f ? heading.normalized : -radial;
            m.Phase = FlightPhase.Approach;
            return m.PassDirection * (15 * Levi.Agility(m.Actor));
        }

        // A short safe detour retains the pass rather than aborting an entire
        // sortie on the first obstructed heading. Native Apply still clips it.
        private static bool SafePassHeading(Member m,ref Vector2 desired)
        {
            Vector2 position=m.Actor.current_position;
            float clearance=(m.Left.Attached||m.Right.Attached)?Mathf.Max(m.Altitude,OdmTerrain.FireClearance):m.Altitude;
            if(HeadingSafe(position,desired,clearance))return true;
            float sign=m.OrbitSign==0?1:m.OrbitSign;
            Vector2 direction=desired.sqrMagnitude>.01f?desired.normalized:m.Facing;
            Vector2 side=new Vector2(-direction.y,direction.x)*sign;
            Vector2 alternative=(side+direction*.4f).normalized*12;
            if(!HeadingSafe(position,alternative,clearance))
            {alternative=(-side+direction*.4f).normalized*12;if(!HeadingSafe(position,alternative,clearance))return false;}
            if(m.StrikePending)m.StrikePending=false;
            m.Pass=PassStage.Flank;m.EscapeVector=alternative;
            m.EscapeUntil=Main.SimulationTime+.4f;m.Phase=FlightPhase.Escape;
            desired=alternative;return true;
        }
    }
}
