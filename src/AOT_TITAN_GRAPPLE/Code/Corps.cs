using System;
using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    // Three corps share the ODM movement/strike system but follow distinct orders.
    // Each member is an ordinary "human" actor carrying
    // the scout trait; while engaging a titan the squad flies its own simple ODM
    // trajectory (owned movement), and on the ground it hands control back to the
    // native movement so health, aging, kingdom and pathing keep working.
    // Autonomous weapon actions are owned by this squad's combat doctrine.
    //
    internal static partial class Corps
    {
        internal enum FlightPhase { Ground, Approach, Orbit, Windup, Escape, Return }
        internal sealed class Member
        {
            internal Actor Actor;
            internal long Id;
            // ---- state the HUD and the movement patches depend on ----
            internal bool Flying;
            internal Horses.Horse Horse;
            internal float NextMount, HorseHookUntil;
            internal Vector2 Velocity;
            internal Actor Target;
            internal float SlashAt = -100f;
            internal float LaunchAt = -100f;
            internal float LandAt = -100f;
            internal float Gas = 100f;
            // ---- internal steering state ----
            internal float Altitude;
            internal Vector2 Facing = Vector2.right;
            internal Vector2 SafeLanding, PatrolOrigin;
            internal Vector2 PatrolCenter, PatrolLastPosition;
            internal WorldTile PatrolWaypoint;
            internal int PatrolLeg;
            internal float TrainingSeconds, NextTrainingStrike;
            internal float TrainingStrikeAt = -100f;
            internal float NextRally, NextSupplyAttempt;
            internal FlightPhase Phase;
            internal long TargetId, LastHitTargetId, SurveyThreatId;
            internal float LastHitAt = float.NegativeInfinity;
            internal int Slot = -1;
            internal int GuardRing = -1;
            internal float PatrolAngle, PatrolHalfWidth;
            internal bool HasPatrolSector;
            internal WorldTile GuardPost, GuardApproach, BlockedGuardApproach, PreviousGuardApproach, GuardLeg;
            internal Vector2 GuardSector;
            internal float NextBoardingCheck, GuardFailedUntil;
            internal readonly List<WorldTile> GuardGroundPath = new List<WorldTile>();
            internal bool MarchingToWall;
            internal bool WaitingAtGuardGate;
            internal ScenarioGates.GuardPass GuardGatePass, SurveyGatePass;
            internal readonly List<WorldTile> SurveyGatePath = new List<WorldTile>();
            internal WorldTile SurveyGateTarget, SurveyFieldLeg, SurveyPaddockStand;
            internal float SurveyMovedAt = -100f, NextSurveyFieldPlan;
            internal float NextSurveyCrowdPath, SurveyRidePace = 1f;
            internal bool SurveyRouteBlocked;
            internal bool AvoidOldPatrol;
            internal Vector2 OldPatrolEdge;
            internal TitanState RescueTarget;
            internal bool SquadWithdrawing;
            internal bool DefendingCargo;
            internal readonly OdmHook Left = new OdmHook(), Right = new OdmHook();
            internal bool StrikePending, PlayerOwned, Boosting, Refitting;
            internal bool EscapingGroundHeat;
            internal float RefitStartedAt = -1;
            internal int Blades = 20, SlashCombo;
            internal float EscapeUntil, NextLaunch, HitUntil;
            internal Vector2 SlashDirection, HitPoint;
            internal Vector2 ReturnPoint;
            /// <summary>True while this rider is one of the few peeled off to
            /// clear a blocker ahead of the survey column, so its return leg
            /// aims at the formation rather than at the camp.</summary>
            internal bool DetachedFromSurvey;
            internal bool SurveyRejoining;
            // Ground-level evasion of an incoming swing. The cue is the titan's
            // attack timestamp, so one sidestep is committed per wind-up.
            internal float DodgeCue = -100f, DodgeUntil;
            // Throttles the push-out from building tiles so it does not fight the
            // native pathfinder every frame.
            internal float BuildingEvictAt;
            internal Vector2 DodgeVector;
            internal WorldTile FieldRefuge;
            internal bool RetreatOutside;
            internal bool GroundEscaping;
            internal readonly List<WorldTile> GroundEscapePath = new List<WorldTile>();
            internal float NextEscapePlan;
            internal WorldTile LandingRefuge;
            internal float LandingRefugeUntil;
            internal float NextTargetCheck, NextPostCheck, NextOrderCheck;
            internal WorldTile GroundOrder;
            // Obstacle recovery: where the trooper last counted as making progress,
            // when that stopped, and how many sidesteps have been tried since.
            internal Vector2 StuckAnchor;
            internal float StuckSince, StuckRetryAt;
            internal int StuckAttempt;
            internal Dictionary<long, float> BlockedMounts;
            internal Vector2 GroundProgressPosition;
            internal float GroundProgressAt;
            internal float OrbitSign, TargetLockUntil;
            internal bool Retreating;
            internal PassStage Pass;
            internal float PassUntil, ThreatCue, ThreatReactAt;
            internal Vector2 PassDirection, EscapeVector, ThreatEscape;
        }

        internal const int MaxSquad = 45 + 125 + 75;

        // Flight tuning. Kept deliberately slow and predictable: the squad should
        // read as "a soldier swinging in", not as a teleporting hit squad.
        private const float EngageRadius = 36f;   // intercept before a titan reaches the wall
        private const float TargetCheckInterval = .45f;
        private const float ApproachSpeed = 19f;
        private const float OrbitSpeed = 13f;
        private const float MaxSpeed = 26f;
        private const float Accel = 60f;
        private const float CruiseAltitude = 3.2f;
        private const float CrossSpeed = 13f;
        private const int GroundLookAhead = 36;
        private const int CrossReach = 10;
        private const int CrossLandingReach = 9;
        // A new survey scout has 80 gas for the pass after launch and before the 18% retreat reserve.
        private const float FlyGasPerSecond = 1.6666667f;
        // Extra drain while staying above a titan's reach: a flat cost for
        // hovering plus a little more for every tile of unnecessary height.
        private const float HoverGasPerSecond = 1.1f;
        private const float HoverGasPerTile = .35f;
        internal const float CombatLaunchGas = 2f;
        private const float GroundGasPerSecond = 9f;
        // A grounded trooper that has not moved this long while still holding an
        // order counts as blocked, and gets a sidestep. Long enough that ordinary
        // pathfinding pauses and the crowd-separation shuffle do not trigger it.
        private const float StuckSeconds = 1.6f;
        private const float StuckRetrySeconds = 1.1f;
        private const float ThreatenedGroundGasPerSecond = 3f;
        private const float RefitTimeout = 20f;
        private static float SlashCooldown(Member member) => 2.5f * Levi.Timing(member.Actor);
        private const float SlashDamage = 32f;    // rear-angle multiplier is applied by native getHit patch

        internal static readonly List<Member> Squad = new List<Member>();
        internal static int Recruited, Lost;
        // High-water mark of the current field strength, used to judge whether
        // casualties have become heavy enough to pull the squad back.
        internal static int FieldPeak;
        private static float nextAdopt;

        internal static void Clear()
        {
            // Anybody still alive must come back down: leaving a corpse of altitude
            // on a living actor makes the next world load render it floating.
            foreach (Member m in Squad)
            {
                if (m.Actor == null || !m.Actor.exists) continue;
                m.Flying = false;
                m.Altitude = 0f;
                m.Velocity = Vector2.zero;
                ReleaseHooks(m);
                m.Actor.position_height = 0;
            }
            Horses.Clear();
            CorpsOrders.Clear();
            Squad.Clear();
            Recruited = Lost = FieldPeak = 0;
            nextAdopt = 0;
        }

        internal static bool IsMember(Actor a)
        {
            if (a == null || !a.exists || !a.isAlive()) return false;
            foreach (Member m in Squad) if (m.Actor == a && m.Id == a.id) return true;
            return false;
        }

        internal static Actor Recruit(WorldTile tile, bool equip)
        {
            if (Squad.Count >= MaxSquad) return null;
            if (!Titans.Land(tile)) return null;
            Actor a = World.world.units.spawnNewUnit("human", tile, pSpawnHeight: 0, pAdultAge: true);
            if (a == null) return null;
            // Only sanitize new recruits, never existing civilian actors.
            Titans.PrepareRecruit(a);
            if (equip) Titans.Equip(a);
            Titans.Data(a).set("aot_campaign_member",1);
            a.setName(HumanRoles.Label(a), false);
            a.setHealth(a.getMaxHealth());
            Squad.Add(new Member
            {
                Actor = a,
                Id = a.id,
                Gas = Main.Options.GasCapacity,
                Altitude = 0f,
                SafeLanding = a.current_position, PatrolOrigin = a.current_position,
                LandAt = Main.SimulationTime
            });
            Recruited++;
            return a;
        }

        internal static int Deploy(WorldTile center, int count, int radius)
        {
            if (center == null) return 0;
            int placed = 0;
            for (int i = 0; i < count; i++)
            {
                if (Squad.Count >= MaxSquad) break;
                double angle = i * 2.399963; // golden angle keeps the ring even
                int x = Mathf.RoundToInt(center.x + Mathf.Cos((float)angle) * radius);
                int y = Mathf.RoundToInt(center.y + Mathf.Sin((float)angle) * radius);
                WorldTile tile = World.world.GetTile(x, y);
                if (!Titans.Land(tile) || tile.isOnFire())
                {
                    // Fall back to the nearest usable tile inside the ring.
                    tile = null;
                    for (int r = 1; r <= 6 && tile == null; r++)
                        for (int dx = -r; dx <= r && tile == null; dx++)
                            for (int dy = -r; dy <= r; dy++)
                            {
                                WorldTile candidate = World.world.GetTile(x + dx, y + dy);
                                if (Titans.Land(candidate) && !candidate.isOnFire()) { tile = candidate; break; }
                            }
                }
                if (Recruit(tile, true) != null) placed++;
            }
            if (placed > 0) Main.Notify("调查兵团已部署：" + placed + " 名 · 总计 " + Squad.Count + " 名");
            Main.LogInfo("AOT_CORPS deploy placed=" + placed + " total=" + Squad.Count);
            return placed;
        }

        internal static int Alive
        {
            get
            {
                int count = 0;
                foreach (Member member in Squad) if (OnRoster(member)) count++;
                return count;
            }
        }
        internal static bool EnrolledActor(Actor actor)
        {
            if (Titans.IsScout(actor)) return true;
            if (!Shifters.IsForm(actor) || !actor.isAlive()) return false;
            Titans.Data(actor).get("aot_campaign_member", out int member, 0);
            return member == 1;
        }

        internal static bool OnRoster(Member member)
        {
            Actor actor = member.Actor;
            return actor != null && actor.exists && actor.id == member.Id && actor.hasHealth() &&
                EnrolledActor(actor);
        }

        internal static void AdoptCampaign(Actor a)
        {
            if(!EnrolledActor(a)||IsMember(a)||Squad.Count>=MaxSquad)return;
            float gas;int blades;Titans.Data(a).get("aot_gas",out gas,Main.Options.GasCapacity);Titans.Data(a).get("aot_blades",out blades,20);
            Squad.Add(new Member{Actor=a,Id=a.id,Gas=Mathf.Clamp(gas,0,Main.Options.GasCapacity),Blades=Mathf.Clamp(blades,0,20),SafeLanding=a.current_position,PatrolOrigin=a.current_position,LandAt=Main.SimulationTime});
        }

        // ---- new interface used by the movement patches, HUD and animation ----

        // Only a live, non-player member that is actually airborne owns its
        // movement. Everything else must fall through to native behaviour.
        internal static bool OwnsMovement(Actor a)
        {
            if (a == null || !a.exists || !a.isAlive()) return false;
            if (ControllableUnit.getControllableUnit() == a) return false;
            Member m = StateOf(a);
            return m != null && m.Flying && Titans.IsScout(a) && !Shifters.Owns(a);
        }

        internal static bool OwnsGroundEscape(Actor actor)
        {
            if (!Main.Playing || actor == null || actor == ControllableUnit.getControllableUnit() ||
                TitanGrab.Owns(actor) || Shifters.Owns(actor) || WallCannons.Owns(actor)) return false;
            Member member = StateOf(actor);
            return member != null && member.GroundEscaping && Titans.IsScout(actor);
        }

        internal static bool OwnsWallMarch(Actor actor)
        {
            if (!Main.Playing || actor == null || actor == ControllableUnit.getControllableUnit() ||
                TitanGrab.Owns(actor) || Shifters.Owns(actor) || WallCannons.Owns(actor)) return false;
            Member member = StateOf(actor);
            return member != null && member.MarchingToWall && Titans.IsScout(actor);
        }

        internal static bool OwnsDuty(Actor actor)
        {
            if (!Main.Playing || (!Campaign.Enabled && !Events.Enabled) || !Titans.IsScout(actor) ||
                actor == ControllableUnit.getControllableUnit()) return false;
            return StateOf(actor) != null;
        }

        internal static Member StateOf(Actor a)
        {
            if (a == null || !a.exists) return null;
            foreach (Member m in Squad) if (m.Actor == a && m.Id == a.id) return m;
            return null;
        }

        // ---- simulation ----

        internal static void Tick(float dt)
        {
            if (dt <= 0) return;
            if (dt > 0.1f) dt = 0.1f;
            if (Squad.Count < MaxSquad && Main.SimulationTime >= nextAdopt)
            {
                nextAdopt = Main.SimulationTime + 1;
                foreach (Actor a in World.world.units)
                {
                    if (Squad.Count >= MaxSquad) break;
                    if (!EnrolledActor(a) || IsMember(a) || a == ControllableUnit.getControllableUnit()) continue;
                    // Saved members can resume duty anywhere; unassigned scouts
                    // join only when they are close enough to help.
                    int campaignMember;Titans.Data(a).get("aot_campaign_member",out campaignMember,0);
                    if (!(Campaign.Enabled&&campaignMember==1) && (Events.Enabled ? Vector2.Distance(a.current_position, Events.Center) > 40 :
                        Titans.Nearest(a.current_position, EngageRadius) == null)) continue;
                    Titans.Data(a).set("aot_campaign_member",1);
                    float gas; int blades;
                    Titans.Data(a).get("aot_gas", out gas, Main.Options.GasCapacity);
                    Titans.Data(a).get("aot_blades", out blades, 20);
                    Squad.Add(new Member { Actor = a, Id = a.id, Gas = Mathf.Clamp(gas, 0, Main.Options.GasCapacity),
                        Blades = Mathf.Clamp(blades, 0, 20), SafeLanding = a.current_position, PatrolOrigin = a.current_position, LandAt = Main.SimulationTime });
                }
            }
            CorpsOrders.UpdateTactics();
            if (SurveyExpedition.Active) IndexSurveyTraffic();
            for (int i = Squad.Count - 1; i >= 0; i--)
            {
                Member m = Squad[i];
                if (m.Actor == null || !m.Actor.exists || m.Actor.id != m.Id || !m.Actor.isAlive())
                {
                    Horses.Release(m);
                    if (m.Actor != null && m.Id == m.Actor.id) Lost++;
                    Main.LogInfo("AOT_CORPS removed id=" + m.Id + " reason=actor_ended");
                    Squad.RemoveAt(i);
                    continue;
                }
                // The player may possess a squad member; never fight for control.
                m.MarchingToWall = false;
                int retreatRing = SiegeEvents.GuardRetreatRing(m);
                if ((SiegeEvents.Withdrawing || retreatRing >= 0) && m.Actor != ControllableUnit.getControllableUnit() && WallCannons.Owns(m.Actor))
                    WallCannons.Leave(m.Actor, false);
                if (TitanGrab.Owns(m.Actor) || Shifters.Owns(m.Actor) || WallCannons.Owns(m.Actor))
                { Horses.Release(m); continue; }
                if (Ramparts.Owns(m.Actor)) Horses.Release(m);
                if (!Titans.IsScout(m.Actor))
                {
                    if (m.Flying) Disengage(m);
                    Horses.Release(m);
                    Main.LogInfo("AOT_CORPS removed id=" + m.Id + " reason=no_scout_trait");
                    Squad.RemoveAt(i);
                    continue;
                }
                if (ControllableUnit.getControllableUnit() == m.Actor)
                {
                    if (!m.PlayerOwned)
                    {
                        Disengage(m, preserveMount: Horses.Mounted(m));
                        m.Actor.stopMovement();
                    }
                    m.PlayerOwned = true;
                    continue;
                }
                if (m.PlayerOwned)
                {
                    Titans.Data(m.Actor).get("aot_gas", out m.Gas, Main.Options.GasCapacity);
                    Titans.Data(m.Actor).get("aot_blades", out m.Blades, 20);
                    m.Gas = Mathf.Clamp(m.Gas, 0, Main.Options.GasCapacity);
                    m.Blades = Mathf.Clamp(m.Blades, 0, 20);
                    m.NextLaunch = Main.SimulationTime + 0.75f;
                    m.NextOrderCheck = 0;
                    m.PlayerOwned = false;
                }
                if (SiegeEvents.Withdrawing || retreatRing >= 0)
                {
                    if (SiegeEvents.Withdrawing) retreatRing = Mathf.Max(retreatRing, SiegeEvents.FrontRing);
                    Vector2 refuge = SiegeEvacuation.Refuge(retreatRing, m.Id);
                    if (m.Flying && m.Phase != FlightPhase.Return) BeginReturn(m, "wall_withdrawal");
                    else if (!m.Flying) MarchHome(m, refuge);
                    if (m.Flying) ReturnTick(m, dt);
                    SaveSupplies(m);
                    continue;
                }
                if (m.Blades <= 0) { m.Actor.clearAttackTarget(); m.StrikePending = false; }
                if (m.Flying) FlyTick(m, dt);
                else GroundTick(m, dt);
                SaveSupplies(m);
            }
            SeparateGround(dt);
            EvictFromBuildings();
            UnstickGround();
        }

        /// <summary>
        /// Notice a grounded trooper that keeps bouncing off the same obstacle and
        /// route it around.
        ///
        /// Garrison and military police patrols go through PatrolGround, which
        /// hands the whole leg to the native pathfinder and never consults the
        /// detour logic in WalkToward. Wherever the native route clips a wall, a
        /// fence or the outside of a building, the trooper walks into it, is
        /// pushed back and repeats - visibly twitching on the spot forever.
        ///
        /// The test is displacement, not the path: if the trooper has not actually
        /// moved for a while while still trying to walk, it is stuck, whatever the
        /// reason. Recovery is a short verified sidestep, tried alternately to
        /// either hand and then widening. It never teleports and never cancels the
        /// underlying order.
        /// </summary>
        private static void UnstickGround()
        {
            if (!Campaign.Enabled && !Events.Enabled) return;
            float now = Main.SimulationTime;
            for (int i = 0; i < Squad.Count; i++)
            {
                Member member = Squad[i];
                Actor actor = member.Actor;
                if (actor == null || !actor.exists || !actor.isAlive()) continue;
                if (member.Flying || Ramparts.Owns(actor) || WallCannons.Owns(actor) ||
                    TitanGrab.Owns(actor) || Shifters.Owns(actor)) { member.StuckSince = 0; continue; }
                // Only applies to a trooper that believes it is going somewhere.
                bool ordered = actor.is_moving || actor.current_path.Count != 0 || member.GroundOrder != null;
                Vector2 position = actor.current_position;
                if (!ordered || (position - member.StuckAnchor).sqrMagnitude > 1.2f)
                {
                    member.StuckAnchor = position;
                    member.StuckSince = now;
                    continue;
                }
                if (member.StuckSince <= 0) { member.StuckSince = now; continue; }
                if (now - member.StuckSince < StuckSeconds || now < member.StuckRetryAt) continue;
                member.StuckRetryAt = now + StuckRetrySeconds;
                member.StuckAttempt++;
                if (TryUnstick(member, position, member.StuckAttempt)) member.StuckSince = 0;
                else if (member.StuckAttempt >= 6) { member.StuckSince = 0; member.StuckAttempt = 0; }
            }
        }

        /// <summary>
        /// One recovery attempt: sidestep the obstacle, widening and alternating.
        /// Returns true when a step was issued.
        /// </summary>
        private static bool TryUnstick(Member member, Vector2 position, int attempt)
        {
            Actor actor = member.Actor;
            Vector2 heading = member.Facing;
            WorldTile order = member.GroundOrder ?? member.PatrolWaypoint;
            if (order != null)
            {
                Vector2 toward = (Vector2)order.posV3 - position;
                if (toward.sqrMagnitude > .01f) heading = toward.normalized;
            }
            if (heading.sqrMagnitude < .01f) heading = Vector2.down;
            Vector2 side = new Vector2(-heading.y, heading.x);
            // Alternate hands and lengthen the step with each failed attempt, so a
            // fence needs one nudge and a long wall gets a wider arc.
            float reach = 3f + Mathf.Min(9f, attempt * 1.5f);
            int first = attempt % 2 == 0 ? 1 : -1;
            for (int pass = 0; pass < 3; pass++)
            for (int hand = 0; hand < 2; hand++)
            {
                float sign = hand == 0 ? first : -first;
                // pass 0: pure sidestep, 1: forward-diagonal, 2: hard back-off
                Vector2 point = pass == 2
                    ? position - heading * reach + side * sign * reach
                    : position + heading * (pass == 0 ? 1.5f : reach * .6f) + side * sign * reach;
                WorldTile tile = TravelTile(point);
                if (tile == null || !SafeGround(tile) || tile.building != null) continue;
                if (ScenarioGates.Separates(position, tile.posV3)) continue;
                actor.goTo(tile);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Nudge troopers out of building tiles.
        ///
        /// The mod's soldiers are rendered under the building layer, so a trooper
        /// that walks onto a building tile is simply hidden until it steps off
        /// again: to the player it looks like the soldier vanished into the
        /// house. Ground movement here is native pathing, which is happy to route
        /// straight through a house, so the squad has to be pushed back out onto
        /// open ground instead.
        /// </summary>
        private static void EvictFromBuildings()
        {
            float now = Main.SimulationTime;
            for (int i = 0; i < Squad.Count; i++)
            {
                Member member = Squad[i];
                Actor actor = member.Actor;
                if (actor == null || !actor.exists || !actor.isAlive()) continue;
                if (member.Flying) continue;
                if (Ramparts.Owns(actor) || WallCannons.Owns(actor)) continue;
                Vector2 position = actor.current_position;
                WorldTile tile = TravelTile(position);
                if (tile == null || tile.building == null) { member.BuildingEvictAt = 0; continue; }
                // Do not fight the pathfinder. Stopping movement every frame while
                // the native route still points through the house made the trooper
                // jerk back and forth on the spot. A gentle nudge on a slow clock
                // lets it slide out without cancelling the order it is following.
                if (now < member.BuildingEvictAt) continue;
                member.BuildingEvictAt = now + .35f;
                WorldTile escape = null;
                for (int radius = 1; radius <= 4 && escape == null; radius++)
                    for (int x = -radius; x <= radius && escape == null; x++)
                        for (int y = -radius; y <= radius && escape == null; y++)
                        {
                            WorldTile probe = World.world.GetTile(tile.x + x, tile.y + y);
                            if (!SafeGround(probe) || probe.building != null) continue;
                            if (Titans.Nearest(probe.posV3, 8) != null) continue;
                            escape = probe;
                        }
                if (escape == null) continue;
                actor.current_position = Vector2.MoveTowards(position, escape.posV3, .45f);
                Sync(member);
            }
        }

        /// <summary>
        /// Push grounded troopers out of each other's footprints.
        ///
        /// Native movement can leave several troopers on the same tile.
        /// Survey riders use space checks before taking a step instead.
        /// </summary>
        private static void SeparateGround(float dt)
        {
            if (dt <= 0) return;
            float now = Main.SimulationTime;
            const float spacing = 1.15f;
            for (int i = 0; i < Squad.Count; i++)
            {
                Member a = Squad[i];
                Actor actor = a.Actor;
                if (actor == null || !actor.exists || !actor.isAlive()) continue;
                if (SurveyExpedition.Includes(actor) || actor == ControllableUnit.getControllableUnit()) continue;
                if (a.Flying || TitanGrab.Owns(actor) || Shifters.Owns(actor)) continue;
                if (Ramparts.Owns(actor) || WallCannons.Owns(actor)) continue;
                Vector2 position = actor.current_position;
                Vector2 push = Vector2.zero;
                int count = 0;
                for (int j = 0; j < Squad.Count; j++)
                {
                    if (i == j) continue;
                    Member b = Squad[j];
                    Actor other = b.Actor;
                    if (other == null || !other.exists || !other.isAlive()) continue;
                    if (SurveyExpedition.Includes(other)) continue;
                    if (b.Flying || TitanGrab.Owns(other) || Shifters.Owns(other)) continue;
                    if (Ramparts.Owns(other) || WallCannons.Owns(other)) continue;
                    Vector2 away = position - other.current_position;
                    float gap = away.magnitude;
                    if (gap >= spacing) continue;
                    if (gap < .0001f)
                    {
                        // Identical positions: break the tie deterministically so
                        // the pair does not jitter on the spot forever.
                        away = new Vector2(((a.Id + count) & 1) == 0 ? 1f : -1f, (((a.Id >> 1) + count) & 1) == 0 ? .7f : -.7f);
                        gap = away.magnitude;
                    }
                    push += away / gap * (spacing - gap);
                    if (++count >= 4) break;
                }
                if (count == 0) continue;
                push = Vector2.ClampMagnitude(push, .55f);
                Vector2 step = push * Mathf.Min(1f, dt * 9f);
                WorldTile tile = TravelTile(position + step);
                if (!SafeGround(tile) || Walls.Custom(tile)) continue;
                actor.current_position = position + step;
                Sync(a);
            }
        }

        private const float SurveySpacing = .85f;
        private static readonly Dictionary<WorldTile, List<Actor>> SurveyTraffic = new Dictionary<WorldTile, List<Actor>>();
        private static readonly List<List<Actor>> TrafficLists = new List<List<Actor>>();

        private static WorldTile surveyTrafficOrigin;
        private static float surveyTrafficAt = float.NegativeInfinity;

        private static void IndexSurveyTraffic()
        {
            foreach (List<Actor> actors in SurveyTraffic.Values)
            {
                actors.Clear();
                TrafficLists.Add(actors);
            }
            SurveyTraffic.Clear();
            surveyTrafficOrigin = World.world.GetTile(0, 0);
            surveyTrafficAt = Main.SimulationTime;
            foreach (Actor actor in World.world.units)
                if (Titans.HumanPrey(actor) && actor.position_height <= 1 && !Ramparts.Owns(actor) &&
                    !WallCannons.Owns(actor) && !TitanGrab.Owns(actor))
                    AddSurveyTraffic(actor, TravelTile(actor.current_position));
        }

        private static void AddSurveyTraffic(Actor actor, WorldTile tile)
        {
            if (tile == null) return;
            if (!SurveyTraffic.TryGetValue(tile, out List<Actor> actors))
            {
                int last = TrafficLists.Count - 1;
                if (last < 0) actors = new List<Actor>();
                else
                {
                    actors = TrafficLists[last];
                    TrafficLists.RemoveAt(last);
                }
                SurveyTraffic.Add(tile, actors);
            }
            actors.Add(actor);
        }

        private static void EnsureSurveyTraffic()
        {
            if (surveyTrafficAt != Main.SimulationTime || surveyTrafficOrigin != World.world.GetTile(0, 0))
                IndexSurveyTraffic();
        }

        /// <summary>
        /// Whether a rider may step into this space without crowding somebody.
        ///
        /// The test was symmetric, which is a deadlock: two riders approaching each
        /// other each saw the other as "in my way" and both stopped, permanently.
        /// Walking is now settled by right of way - the rider with the lower id
        /// passes and the other yields - so one of any pair always moves and the
        /// jam breaks itself. Yielding still happens at real body distance, so the
        /// column does not overlap.
        /// </summary>
        internal static bool SurveySpaceOpen(Actor actor, Vector2 from, Vector2 to, bool ignoreRiders = false)
        {
            EnsureSurveyTraffic();
            for (int x = Mathf.FloorToInt(to.x - SurveySpacing); x <= Mathf.FloorToInt(to.x + SurveySpacing); x++)
            for (int y = Mathf.FloorToInt(to.y - SurveySpacing); y <= Mathf.FloorToInt(to.y + SurveySpacing); y++)
            {
                WorldTile tile = World.world.GetTile(x, y);
                if (tile == null || !SurveyTraffic.TryGetValue(tile, out List<Actor> actors)) continue;
                foreach (Actor other in actors)
                {
                    if (other == actor || other.position_height > 1 || ignoreRiders && SurveyExpedition.Includes(other))
                        continue;
                    Vector2 position = other.current_position;
                    float next = (to - position).sqrMagnitude;
                    if (next >= SurveySpacing * SurveySpacing) continue;
                    // Existing overlap may unwind freely.
                    if (next > (from - position).sqrMagnitude) continue;
                    // Right of way breaks head-on deadlocks: the lower id goes and
                    // the higher id waits. Only when the other rider is the one
                    // yielding does this rider need to stop.
                    if (other.id < actor.id) return false;
                    // The other rider is the one that yields. Step past it as long as
                    // it has not already given up this frame.
                    if (!other.is_moving && other.current_path.Count == 0) continue;
                }
            }
            return true;
        }

        private static float SurveyTrafficPace(Actor actor, Vector2 from, Vector2 direction)
        {
            const float lookAhead = 3f;
            EnsureSurveyTraffic();
            Vector2 end = from + direction * lookAhead;
            float gap = lookAhead;
            for (int x = Mathf.FloorToInt(Mathf.Min(from.x, end.x) - 1); x <= Mathf.FloorToInt(Mathf.Max(from.x, end.x) + 1); x++)
            for (int y = Mathf.FloorToInt(Mathf.Min(from.y, end.y) - 1); y <= Mathf.FloorToInt(Mathf.Max(from.y, end.y) + 1); y++)
            {
                WorldTile tile = World.world.GetTile(x, y);
                if (tile == null || !SurveyTraffic.TryGetValue(tile, out List<Actor> actors)) continue;
                foreach (Actor other in actors)
                {
                    if (other == actor || other.position_height > 1) continue;
                    Vector2 offset = other.current_position - from;
                    float forward = Vector2.Dot(offset, direction);
                    if (forward > .45f && forward < gap && (offset - direction * forward).sqrMagnitude < 1f)
                        gap = forward;
                }
            }
            return Mathf.Lerp(.35f, 1.4f, Mathf.InverseLerp(SurveySpacing, lookAhead, gap));
        }
        private static void SaveSupplies(Member m)
        {
            Titans.Data(m.Actor).set("aot_gas", m.Gas);
            Titans.Data(m.Actor).set("aot_blades", m.Blades);
        }

        internal static Actor SelectTarget(Member member, bool requireHook = false)
        {
            if (member.SquadWithdrawing) return null;
            TitanState rescue = member.RescueTarget;
            if (IsRescue(member, rescue) && (!requireHook || CombatHookInRange(member, rescue)))
                return rescue.Actor;
            Actor best = null; float score = float.MaxValue;
            foreach (TitanState state in Titans.Active)
            {
                if (!Titans.Valid(state) || !state.Actor.hasHealth() || !Titans.Hostile(state.Actor) ||
                    (requireHook && !CombatHookInRange(member, state))) continue;
                float candidate = CorpsOrders.TargetScore(member, state, OtherAttackers(member, state));
                if (candidate < score) { score = candidate; best = state.Actor; }
            }
            return best;
        }

        private static void GroundTick(Member m, float dt)
        {
            m.GroundEscaping = false;
            m.Phase = FlightPhase.Ground; m.Retreating = false;
            m.Altitude = Ramparts.Owns(m.Actor) ? Walls.DeckElevation : 0;
            m.Velocity = Vector2.zero; m.Boosting = false;
            m.Actor.position_height = m.Altitude; m.Actor.clearAttackTarget();
            m.Target = null; m.TargetId = 0;
            if (Main.SimulationTime >= m.HorseHookUntil && (m.Left.Attached || m.Right.Attached || m.StrikePending))
                ReleaseHooks(m);
            Vector2 home = CorpsOrders.Home(m);
            bool atHome = Vector2.Distance(m.Actor.current_position, home) < 8;
            Actor nearbyTitan = Titans.Nearest(m.Actor.current_position, 14);
            bool safe = nearbyTitan == null;
            WorldTile footing = m.Actor.current_tile ?? TravelTile(m.Actor.current_position);
            bool groundHeat = footing != null && ((footing.Type != null && footing.Type.lava) || footing.isOnFire());
            float capacity = Main.Options.GasCapacity;
            bool sandbox = !Campaign.Enabled && !Events.Enabled;
            Vector2 heatEscape;
            bool steam = CorpsOrders.HeatEscape(m.Actor.current_position, out heatEscape);
            // A grounded trooper has no dodging of its own, and the native flee
            // AI is switched off for scouts, so a titan winding up next to one
            // was a free kill. Sidestep out of the arc before the swing lands.
            if (!TitanGrab.Owns(m.Actor) && GroundDodge(m, nearbyTitan, dt)) return;
            if (!groundHeat)
            {
                // Field recovery keeps a grounded scout mobile even under pressure.
                float recovery = safe ? GroundGasPerSecond : ThreatenedGroundGasPerSecond;
                m.Gas = Mathf.Min(capacity, m.Gas + recovery * dt);
                if (!Campaign.Enabled && m.Gas >= capacity - .01f) m.Blades = 20;
                if (!steam)
                {
                    if (!sandbox && atHome) RallyAtCamp(m, capacity, safe);
                    else if ((sandbox || OutsideWalls(m.Actor.current_position)) && safe && SafeGround(footing) &&
                        NeedsTreatment(m)) TreatWounds(m);
                }
            }

            UpdateRefit(m, capacity);
            if (groundHeat || steam)
            {
                bool enteredGroundHeat = groundHeat && !m.EscapingGroundHeat;
                m.EscapingGroundHeat = groundHeat;
                if (Ramparts.Owns(m.Actor)) Ramparts.Leave(m.Actor, true);
                Vector2 position = m.Actor.current_position;
                if (UseFieldRetreat(m, threatened: true) && (OutsideWalls(position) || NeedsTreatment(m)))
                {
                    if (enteredGroundHeat) m.NextOrderCheck = 0;
                    RestInField(m, nearbyTitan, dt, steam ? heatEscape : Vector2.zero);
                    return;
                }
                WorldTile refuge = steam ? Events.SafeNear(position + heatEscape.normalized * 16, 4) : null;
                if (groundHeat)
                {
                    if (enteredGroundHeat) m.NextOrderCheck = 0;
                    m.Retreating = true;
                    if (Main.SimulationTime >= m.NextOrderCheck)
                    {
                        refuge = refuge ?? Events.SafeNear(footing.posV3, 16);
                        if (refuge != null) m.Actor.goTo(refuge);
                        m.NextOrderCheck = Main.SimulationTime + 1.25f;
                    }
                }
                else if (refuge != null) TravelOnOrder(m, refuge, true);
                return;
            }
            if (m.EscapingGroundHeat)
            {
                m.EscapingGroundHeat = false;
                m.NextOrderCheck = 0;
            }
            if (SurveyExpedition.Includes(m.Actor))
            {
                MarchSurvey(m, dt);
                return;
            }
            bool rescueDuty = IsRescue(m, m.RescueTarget);
            if (m.SquadWithdrawing || (!rescueDuty && !CorpsOrders.Ready(m)))
            {
                m.PatrolWaypoint = null;
                if (UseFieldRetreat(m, threatened: !safe)) RestInField(m, nearbyTitan, dt);
                else if (!DodgeOnRetreat(m, Titans.StateOf(nearbyTitan)))
                {
                    MarchHome(m, home);
                }
                return;
            }
            if (m.FieldRefuge != null)
            {
                m.FieldRefuge = null;
                m.NextOrderCheck = 0;
            }
            m.RetreatOutside = false;
            m.GroundEscapePath.Clear();
            m.NextEscapePlan = 0;
            if (!rescueDuty && nearbyTitan == null && CorpsOrders.TryStation(m)) return;
            if (rescueDuty || Main.SimulationTime >= m.NextLaunch)
            {
                Actor threat = rescueDuty ? m.RescueTarget.Actor :
                    SelectTarget(m, requireHook: true) ?? SelectTarget(m);
                if (threat != null)
                {
                    if (m.PatrolWaypoint != null) m.NextOrderCheck = 0;
                    m.PatrolWaypoint = null;
                    TitanState target = Titans.StateOf(threat);
                    // An expedition can stay in the saddle to bypass an unneeded fight.
                    if (!rescueDuty && !CorpsOrders.ImmediateThreat(m, target) &&
                        Horses.Mounted(m) && Campaign.MissionActive && CorpsOrders.FieldMember(m.Actor) &&
                        (Campaign.Save.Cargo || (!Campaign.IsMissionEnemy(threat) &&
                            (threat.current_position - Campaign.Goal).sqrMagnitude > 22 * 22)))
                    {
                        WorldTile onward = Events.SafeNear(Campaign.OrderFor(m.Actor), 6);
                        if (onward != null) TravelOnOrder(m, onward, false, true);
                        return;
                    }
                    if (CombatHookInRange(m, target)) TakeOff(m, threat);
                    else
                    {
                        bool responding = SiegeEvents.GuardAlert(m, out Vector2 intrusion, out bool inside) &&
                            inside && (threat.current_position - intrusion).sqrMagnitude < 55 * 55;
                        if (!responding && !rescueDuty && !CorpsOrders.ImmediateThreat(m, target) && FollowWallDuty(m, dt, sandbox))
                            return;
                        if (Ramparts.Owns(m.Actor)) Ramparts.Leave(m.Actor, true);
                        WorldTile approach = Events.SafeNear(threat.current_position, 6);
                        // A survey rider answering a blocker keeps its mount. The
                        // default order tears the rider off the horse, and during
                        // the run-up to departure that is enough to drop the
                        // squad below the number needed to ride out at all.
                        if (approach != null) TravelOnOrder(m, approach, false, SurveyExpedition.Includes(m.Actor));
                    }
                    return;
                }
            }
            if (FollowWallDuty(m, dt, sandbox)) return;
            if (Ramparts.Owns(m.Actor)) return;
            if (sandbox)
            {
                PatrolGround(m, m.PatrolOrigin);
                return;
            }
            if (SurveyCityDuty(m, dt)) return;
            Vector2 order = Campaign.Enabled ? Campaign.OrderFor(m.Actor) : CorpsOrders.Duty(m.Actor);
            bool expedition = Campaign.MissionActive && !SurveyExpedition.Active && CorpsOrders.FieldMember(m.Actor);
            float distance = (order - m.Actor.current_position).sqrMagnitude;
            bool onLocalPatrol = m.PatrolWaypoint != null && (m.PatrolCenter - order).sqrMagnitude <= 4 && distance <= 64;
            if (!expedition && (distance <= 25 || onLocalPatrol))
            {
                PatrolGround(m, order);
                return;
            }
            if (m.PatrolWaypoint != null) m.NextOrderCheck = 0;
            m.PatrolWaypoint = null;
            if (distance <= 25)
            {
                if (Campaign.Save.Cargo || !Horses.Mounted(m)) Horses.Release(m);
                m.Actor.stopMovement();
                return;
            }
            WorldTile destination = Events.SafeNear(order, 6);
            if (destination != null) TravelOnOrder(m, destination, false, true);
            else Horses.Release(m);
        }

        private static void MarchSurvey(Member member, float dt)
        {
            // Critical injuries still take priority over the survey and combat orders.
            if (!SurveyExpedition.Assembling && NeedsTreatment(member))
            {
                Actor danger = Titans.Nearest(member.Actor.current_position, SurveyExpedition.InterceptRange);
                if (danger != null)
                {
                    RestInField(member, danger, dt);
                    return;
                }
            }
            if (Main.SimulationTime < member.NextOrderCheck) return;
            member.SurveyRouteBlocked = false;
            member.PatrolWaypoint = null;
            member.SurveyThreatId = 0;
            Vector2 rally = SurveyExpedition.Rally;
            if (SurveyExpedition.Mounting && MarchSurveyMuster(member, rally, dt)) return;
            // A survey rider that lost its mount — knocked off by a wall, a
            // building, a titan or a whole herd panicking — has to be able to
            // remount. Waiting for it to wander back into the muster radius
            // meant it walked the entire expedition on foot while the rest of
            // the column rode, and it never rejoined the ride at all.
            //
            // Mounting goes false as soon as the first muster completes, so the
            // remount check below cannot be gated on it: riders that fell off
            // during the ride to the gate were left on foot permanently.
            if (SurveyExpedition.Assembling && !SurveyExpedition.Mounting &&
                !member.SurveyGatePass.Active && !Horses.Mounted(member) &&
                !NeedsTreatment(member) && !member.SquadWithdrawing)
            {
                if (Horses.ApproachMount(member, rally, musterStep: dt)) return;
                // No spare horse in reach. Walk to the muster point so a waiting
                // horse can be picked up there instead of standing still.
                if (!SurveyExpedition.NearRally(member.Actor.current_position))
                {
                    WorldTile regroup = Events.SafeNear(rally, 6);
                    if (regroup != null)
                    {
                        TravelOnOrder(member, regroup, false, true);
                        return;
                    }
                }
            }
            Actor actor = member.Actor;
            if (!SurveyExpedition.Assembling && !member.SurveyGatePass.Active &&
                Main.SimulationTime < member.NextSurveyFieldPlan &&
                member.SurveyFieldLeg != null && SurveyExpedition.FieldStepOpen(actor.current_position, member.SurveyFieldLeg.posV3))
            {
                if (MarchSurveyGround(member, member.SurveyFieldLeg, dt, field: true)) return;
            }
            member.SurveyFieldLeg = null;
            WorldTile waypoint = SurveyExpedition.Waypoint(member);
            TitanState threat = SurveyExpedition.InterceptionOrder(member);
            // The gate predicate here must match the one that assigned the order.
            // `UpdateInterception` already decided this rider is to fight - it
            // waives the "cannot engage" screen entirely during a withdrawal - but
            // this launch check re-applied the screen and refused, so the order was
            // issued, logged, and then silently ignored: nobody ever took off.
            if (threat != null && !SurveyExpedition.Assembling && !member.SurveyGatePass.Active &&
                CanLaunchSurveyIntercept(member) &&
                (!SurveyExpedition.Withdrawing || SurveyExpedition.CanEngageBlocker(threat)))
            {
                if (SurveyExpedition.CanIntercept(member, threat) && CombatHookInRange(member, threat) &&
                    Main.SimulationTime >= member.NextLaunch)
                {
                    member.SurveyThreatId = threat.Id;
                    member.DetachedFromSurvey = true;
                    SurveyExpedition.NoteDetached(member);
                    TakeOff(member, threat.Actor);
                    return;
                }
                if (!member.SurveyGatePass.Active && Main.SimulationTime >= member.NextLaunch)
                {
                    WorldTile approach = SurveyExpedition.ApproachBlocker(member, threat);
                    if (approach != null && MarchSurveyGround(member, approach, dt, field: true)) return;
                }
            }
            if (waypoint != null)
            {
                if (MarchSurveyGate(member, waypoint, dt)) return;
                if (!SurveyExpedition.Assembling && !member.SurveyGatePass.Active)
                {
                    if (!Horses.Mounted(member) && !NeedsTreatment(member) &&
                        Horses.ApproachMount(member, rally, musterStep: dt)) return;
                    // If the original horse is gone, stay with the survey on foot.
                    // Sending lone riders back to the stable split the column on every remount.
                    if (MarchSurveyGround(member, waypoint, dt, field: true))
                    {
                        member.SurveyFieldLeg = waypoint;
                        member.NextSurveyFieldPlan = Main.SimulationTime + .65f;
                        return;
                    }
                }
                else
                {
                    TravelOnOrder(member, waypoint, false, true, allowMount: false,
                        surveyGateLeg: member.SurveyGatePass.Active);
                    return;
                }
            }
            member.SurveyRouteBlocked = !member.SurveyGatePass.Active;
            member.NextOrderCheck = Main.SimulationTime + .85f;
            member.Actor.stopMovement();
        }

        /// <summary>
        /// Whether this rider can take off to answer a blocker.
        ///
        /// A withdrawing column still has to be able to fight: the rearguard that
        /// holds off the pursuit is drawn from it, and refusing to launch while
        /// withdrawing meant nobody was ever sent and the column simply ran with
        /// titans on its heels. Everything else - injury, gas, blades - still
        /// applies.
        /// </summary>
        internal static bool CanLaunchSurveyIntercept(Member member) =>
            !NeedsTreatment(member) &&
            member.Gas - CombatLaunchGas > Main.Options.GasCapacity * .18f && member.Blades > 0;

        private static bool MarchSurveyMuster(Member member, Vector2 rally, float dt)
        {
            Actor actor = member.Actor;
            Vector2 position = actor.current_position;
            if (!Horses.Mounted(member) && !NeedsTreatment(member) && !member.SquadWithdrawing &&
                Horses.ApproachMount(member, rally, musterStep: dt)) return true;

            if (Horses.Mounted(member))
            {
                if (member.SurveyGatePass.Active && member.SurveyGatePass.Crossing &&
                    ScenarioGates.ClearedSurveyGate(Campaign.Save, position, member.SurveyGatePass))
                    member.SurveyGatePass = default;
                if (member.SurveyGatePass.Crossing)
                {
                    WorldTile exit = ScenarioGates.SurveyWaypoint(member, member.SurveyGatePass.Exit, out _);
                    if (exit != null) MarchSurveyGate(member, exit, dt);
                    return true;
                }
                // Mounted scouts clear the saddling area while the rest of the team catches up.
                WorldTile stand = SurveyExpedition.MusterStand(member) ?? SurveyExpedition.PaddockStand(member);
                if (stand != null)
                {
                    if (!MarchSurveyGround(member, stand, dt)) member.NextOrderCheck = Main.SimulationTime + .5f;
                    return true;
                }
                // No stand available means the rider is outside the paddock radius,
                // which is exactly the normal case on the way home from a survey.
                // Bailing out here left it with no order at all, so it simply stood
                // in the field while the rest of the squad rode for the gate.
                // Walk toward the muster point instead; the stand becomes reachable
                // as soon as it is close enough.
                if (!SurveyExpedition.NearRally(position))
                {
                    if (MarchSurveyGround(member, SurveyExpedition.RallyTile(), dt)) return true;
                }
            }
            else if ((position - rally).sqrMagnitude > 9)
            {
                WorldTile destination = SurveyExpedition.Waypoint(member);
                if (destination != null && ScenarioGates.SameEnclosure(position, destination.posV3) &&
                    MarchSurveyGround(member, destination, dt)) return true;
                return false;
            }

            member.NextOrderCheck = Main.SimulationTime + .5f;
            actor.stopMovement();
            member.GroundOrder = null;
            return true;
        }

        private static bool MarchSurveyGate(Member member, WorldTile target, float dt)
        {
            int ring = member.SurveyGatePass.Active ? member.SurveyGatePass.Ring :
                SurveyExpedition.Assembling && !SurveyExpedition.Mounting ? SurveyExpedition.DepartureGate : -1;
            if (ring < 0) return false;

            // Walk the local leg on the current tiles. Native routes can retain
            // the closed gate's old connectivity after its tiles become roads.
            if (!MarchSurveyGround(member, target, dt)) member.NextOrderCheck = Main.SimulationTime + .35f;
            return true;
        }

        internal static bool MarchSurveyGround(Member member, WorldTile target, float dt, bool field = false)
        {
            if (!ScenarioGates.SurveyGround(target)) return false;
            Actor actor = member.Actor;
            Vector2 position = actor.current_position;
            Vector2 goal = target.posV3;
            List<WorldTile> path = member.SurveyGatePath;
            if (member.GroundOrder != null || actor.is_moving || actor.current_path.Count != 0 ||
                actor.current_path_global != null) actor.stopMovement();
            member.GroundOrder = null;
            member.ReturnPoint = goal;
            WorldTile start = TravelTile(position);
            if (member.SurveyGateTarget != target)
            {
                member.SurveyGateTarget = target;
                path.Clear();
            }

            float pace = 1f;
            if (Horses.Mounted(member) && (!SurveyExpedition.Mounting || member.SurveyGatePass.Active))
            {
                Vector2 direction = path.Count > 0 ? (Vector2)path[path.Count - 1].posV3 - position : goal - position;
                float desired = SurveyExpedition.MountedPace(member, position, goal);
                desired = Mathf.Min(desired, SurveyTrafficPace(actor, position, direction.normalized));
                member.SurveyRidePace = Mathf.MoveTowards(member.SurveyRidePace, desired,
                    dt * (desired < member.SurveyRidePace ? 4f : 1.5f));
                pace = member.SurveyRidePace;
            }
            else member.SurveyRidePace = 1f;
            float distance = Mathf.Min(21f, WallMarchSpeed * Horses.Speed(actor) * pace) * dt;
            Vector2 next = Vector2.MoveTowards(position, goal, distance);
            bool crossing = member.SurveyGatePass.Crossing;
            bool committed = member.SurveyFieldLeg == target;
            bool crowdBlocked = !SurveySpaceOpen(actor, position, next);
            if (crossing && SurveyGateStepOpen(actor, position, next))
            {
                path.Clear();
                member.MarchingToWall = true;
                MoveGroundMarch(member, position, next);
                return true;
            }
            if (start == target || path.Count == 0 && (field || !SurveyExpedition.Mounting &&
                (goal - position).sqrMagnitude <= 16 * 16) &&
                SurveyExpedition.GroundLegOpen(position, committed ? next : goal))
            {
                if (!crowdBlocked && (!field || SurveyExpedition.FieldStepOpen(position, next)))
                {
                    path.Clear();
                    member.MarchingToWall = true;
                    MoveGroundMarch(member, position, next);
                    return true;
                }
                if (start == target) return true;
            }

            bool CanStep(WorldTile tile) => (!field || SurveyExpedition.FieldStepOpen(position, tile.posV3)) &&
                (!crowdBlocked || SurveySpaceOpen(actor, tile.posV3, tile.posV3));
            if (path.Count == 0 || !ScenarioGates.SurveyGround(path[path.Count - 1]) ||
                !GuardGroundRoute.Adjacent(start, path[path.Count - 1]) || !CanStep(path[path.Count - 1]))
            {
                float now = Main.SimulationTime;
                if (!field && crowdBlocked && now < member.NextSurveyCrowdPath) return true;
                if (!GuardGroundRoute.Plan(start, target, path, survey: true, safeStep: field || crowdBlocked ? CanStep : null))
                {
                    if (!field && crowdBlocked) member.NextSurveyCrowdPath = now + .6f;
                    return crowdBlocked;
                }
            }
            member.MarchingToWall = true;
            AdvanceGroundMarch(member, path, distance, survey: true, field: field);
            return true;
        }

        private static bool SurveyGateStepOpen(Actor actor, Vector2 from, Vector2 to)
        {
            float distance = Vector2.Distance(from, to);
            int samples = Mathf.Max(1, Mathf.CeilToInt(distance * 4));
            WorldTile start = TravelTile(from);
            Vector2 previous = from;
            for (int i = 1; i <= samples; i++)
            {
                Vector2 point = Vector2.Lerp(from, to, (float)i / samples);
                WorldTile tile = TravelTile(point);
                if (tile != start && !ScenarioGates.SurveyGround(tile) || !SurveySpaceOpen(actor, previous, point))
                    return false;
                previous = point;
            }
            return true;
        }

        private static bool FollowWallDuty(Member member, float dt, bool sandbox)
        {
            if (HumanRoles.Of(member.Actor) != 1) return false;
            if (SiegeEvents.GuardAlert(member, out Vector2 intrusion, out bool inside) && inside &&
                (member.Actor.current_position - intrusion).sqrMagnitude > 14 * 14)
            {
                if (Ramparts.Owns(member.Actor)) Ramparts.Leave(member.Actor, true);
                WorldTile intercept = Events.SafeNear(intrusion, 5);
                if (intercept != null) TravelOnOrder(member, intercept, false);
                return true;
            }
            if (Ramparts.Owns(member.Actor))
            {
                bool sameWall = CorpsOrders.SameWall(member, Ramparts.TileAt(member.Actor.current_position));
                if (sameWall)
                {
                    Ramparts.Patrol(member.Actor, dt);
                    return true;
                }
                member.NextOrderCheck = member.NextPostCheck = 0;
                Ramparts.Leave(member.Actor, true);
            }

            if (CorpsOrders.TryStation(member)) return true;
            if (sandbox || !CorpsOrders.HasGuardWall(member)) return false;
            member.PatrolWaypoint = null;
            if (!CorpsOrders.GuardOrder(member))
            {
                if (member.GroundOrder != null)
                {
                    member.Actor.stopMovement();
                    member.GroundOrder = null;
                }
                return true;
            }
            Horses.Release(member);
            MarchToWall(member, dt);
            return true;
        }

        private static void MarchToWall(Member member, float dt)
        {
            Actor actor = member.Actor;
            if (!CorpsOrders.GuardMarchLeg(member)) return;
            List<WorldTile> path = member.GuardGroundPath;
            Vector2 position = actor.current_position;
            WorldTile from = TravelTile(position);
            if (path.Count == 0 && from == member.GuardLeg && member.GuardLeg != member.GuardApproach)
            {
                member.NextOrderCheck = 0;
                return;
            }
            if (path.Count == 0 || !GuardGroundRoute.Walkable(path[path.Count - 1]) ||
                !GuardGroundRoute.Adjacent(from, path[path.Count - 1]))
            {
                if (!GuardGroundRoute.Plan(from, member.GuardLeg, path))
                {
                    if (member.GuardGatePass.Crossing)
                    {
                        member.WaitingAtGuardGate = true;
                        return;
                    }
                    CorpsOrders.GuardRouteBlocked(member);
                    return;
                }
                actor.stopMovement();
                member.GroundOrder = null;
            }

            member.MarchingToWall = true;
            AdvanceGroundMarch(member, path, WallMarchSpeed * dt);
        }

        private static void AdvanceGroundMarch(Member member, List<WorldTile> path, float distanceLeft, bool survey = false, bool field = false)
        {
            Vector2 position = member.Actor.current_position;
            Vector2 next = position;
            while (path.Count != 0 && distanceLeft > 0)
            {
                WorldTile tile = path[path.Count - 1];
                if (!(survey ? ScenarioGates.SurveyGround(tile) : GuardGroundRoute.Walkable(tile)))
                {
                    path.Clear();
                    break;
                }
                Vector2 goal = tile.posV3;
                Vector2 move = Vector2.MoveTowards(next, goal, distanceLeft);
                if (field && !SurveyExpedition.FieldStepOpen(next, move))
                {
                    path.Clear();
                    break;
                }
                if (survey && !SurveySpaceOpen(member.Actor, next, move))
                {
                    if (Main.SimulationTime >= member.NextSurveyCrowdPath)
                    {
                        member.NextSurveyCrowdPath = Main.SimulationTime + .6f;
                        Vector2 blockedAt = next;
                        WorldTile target = member.SurveyGateTarget;
                        // Re-route around occupied tiles without discarding the destination or shifting anyone.
                        GuardGroundRoute.Plan(TravelTile(blockedAt), target, path, survey: true, safeStep: step =>
                            SurveySpaceOpen(member.Actor, step.posV3, step.posV3) &&
                            (!field || SurveyExpedition.FieldStepOpen(blockedAt, step.posV3)));
                    }
                    else
                    {
                        // Being briefly blocked is not the same as being stuck. Try a
                        // short sidestep so a column that meets itself can unwind
                        // instead of standing still until the reroute timer fires.
                        Vector2 lateral = new Vector2(-(move - next).y, (move - next).x);
                        if (lateral.sqrMagnitude < .0001f) lateral = Vector2.right;
                        lateral = lateral.normalized * 1.6f;
                        Vector2 side = next + lateral;
                        if (SurveySpaceOpen(member.Actor, next, side) &&
                            ScenarioGates.SurveyGround(TravelTile(side)))
                        {
                            next = side;
                            distanceLeft -= Vector2.Distance(position, side);
                            break;
                        }
                        Vector2 other = next - lateral;
                        if (SurveySpaceOpen(member.Actor, next, other) &&
                            ScenarioGates.SurveyGround(TravelTile(other)))
                        {
                            next = other;
                            distanceLeft -= Vector2.Distance(position, other);
                            break;
                        }
                    }
                    break;
                }
                distanceLeft -= Vector2.Distance(next, move);
                next = move;
                if ((next - goal).sqrMagnitude > .0001f) break;
                path.RemoveAt(path.Count - 1);
            }
            MoveGroundMarch(member, position, next);
        }

        private static void MoveGroundMarch(Member member, Vector2 position, Vector2 next)
        {
            member.Actor.current_position = next;
            if (GuardGroundRoute.Walkable(TravelTile(next))) member.SafeLanding = next;
            if ((next - position).sqrMagnitude > .0001f)
            {
                if (SurveyExpedition.Includes(member.Actor))
                {
                    WorldTile previousTile = TravelTile(position), nextTile = TravelTile(next);
                    if (previousTile != nextTile)
                    {
                        if (previousTile != null && SurveyTraffic.TryGetValue(previousTile, out List<Actor> actors))
                            actors.Remove(member.Actor);
                        AddSurveyTraffic(member.Actor, nextTile);
                    }
                }
                member.SurveyMovedAt = Main.SimulationTime;
                member.Facing = (next - position).normalized;
                Sync(member);
            }
        }

        // Ground marching pace for the wall approach and the gate lineup. The old
        // value made the column crawl toward the gate, which read as the squad
        // being slow to leave the city.
        private const float WallMarchSpeed = 7.5f;

        private static bool NeedsTreatment(Member m)
        { return CorpsDoctrine.CriticalHealth(m.Actor.getHealthRatio()); }

        private static void TreatWounds(Member m)
        {
            if (Main.SimulationTime < m.NextRally) return;
            m.Actor.restoreHealth(12);
            m.NextRally = Main.SimulationTime + 2;
        }

        private static void RallyAtCamp(Member m, float capacity, bool safe)
        {
            // Only urgent supplies and minor wounds are handled under pressure.
            bool canRejoin = !m.SquadWithdrawing && !NeedsTreatment(m);
            if (safe) TreatWounds(m);

            if (!Campaign.Enabled || Main.SimulationTime < m.NextSupplyAttempt) return;
            bool needsSupplies = safe ? m.Gas < capacity * .8f || m.Blades < 10 : canRejoin && m.Blades < 4;
            if (!needsSupplies) return;
            if (!Campaign.Refit())
            {
                m.NextSupplyAttempt = Main.SimulationTime + 1.25f;
                return;
            }
            m.Gas = capacity;
            m.Blades = 20;
        }

        private static void UpdateRefit(Member m, float capacity)
        {
            if (!m.Refitting) return;
            if (m.Gas >= capacity * .5f && m.Blades >= 4)
            {
                m.Refitting = false;
                m.RefitStartedAt = -1;
                return;
            }

            float now = Main.SimulationTime;
            if (m.RefitStartedAt < 0) m.RefitStartedAt = now;
            if (now - m.RefitStartedAt <= RefitTimeout) return;
            m.Refitting = false;
            m.RefitStartedAt = -1;
            Main.LogInfo("AOT_CORPS refit timeout id=" + m.Id + " gas=" + m.Gas + " blades=" + m.Blades);
        }

        internal static bool SafeGround(WorldTile tile)
        { return Titans.Land(tile) && !Walls.Custom(tile) && !tile.isOnFire(); }

        private static WorldTile TravelTile(Vector2 position)
        {
            // WorldBox places unit and tile centres at (x + .5, y + .5).
            return World.world.GetTile(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));
        }

        private static WorldTile FindMountedAnchor(Vector2 position, WorldTile waypoint)
        {
            WorldTile nearby = waypoint;
            for (int radius = 1; radius <= 3; radius++)
            for (int x = -radius; x <= radius; x++)
            for (int y = -radius; y <= radius; y++)
            {
                if (Mathf.Abs(x) != radius && Mathf.Abs(y) != radius) continue;
                WorldTile candidate = World.world.GetTile(nearby.x + x, nearby.y + y);
                if (TerrainAnchor(candidate) && ((Vector2)candidate.posV3 - position).sqrMagnitude <= 49) return candidate;
            }
            return null;
        }

        private static bool TerrainAnchor(WorldTile tile)
        {
            return tile != null && tile.Type != null && !tile.Type.lava &&
                (Walls.Custom(tile) || tile.Type.block || tile.Type.mountains);
        }

        internal static void TravelOnOrder(Member m, WorldTile destination, bool retreating, bool routine = false,
            bool allowMount = true, bool surveyGateLeg = false)
        {
            // Dismounting is only correct for a rider that is about to fight on
            // foot or work a wall. A survey rider being re-ordered must stay in
            // the saddle: tearing it off the horse during the run-up to
            // departure is one of the ways the squad shrank below the number
            // needed to ride out.
            if (!routine && !retreating && !SurveyExpedition.Includes(m.Actor))
                Horses.Release(m, waitForRider: true);
            if (Main.SimulationTime < m.NextOrderCheck) return;
            // A marching order was re-issued only every 1.25 s, so a rider that
            // reached its waypoint early stood still until the next issue. The
            // route probe is cheap now that the survey planner runs at 0.25 s,
            // so the order keeps pace with it.
            m.NextOrderCheck = Main.SimulationTime + .35f;
            m.ReturnPoint = destination.posV3;
            m.Retreating = retreating;
            Vector2 position = m.Actor.current_position;
            Vector2 delta = m.ReturnPoint - position;
            Vector2 direction = delta.normalized;
            bool mounted = Horses.Mounted(m);
            WorldTile waypoint = routine && !surveyGateLeg
                ? ScenarioGates.Waypoint(position, destination, alignMounted: mounted) : destination;
            if (waypoint == null) { m.Actor.stopMovement(); return; }
            bool gateRoute = waypoint != destination;
            if (routine && allowMount && !retreating && Horses.ApproachMount(m, m.ReturnPoint))
            {
                m.GroundOrder = null;
                return;
            }
            bool liningUp = SurveyExpedition.Assembling && !SurveyExpedition.Mounting && SurveyExpedition.Includes(m.Actor);
            if (gateRoute && mounted && !liningUp)
            {
                WorldTile anchor = FindMountedAnchor(position, waypoint);
                Vector2 direct = (Vector2)waypoint.posV3 - position;
                if (direct.sqrMagnitude >= 4 && direct.sqrMagnitude <= 64)
                    Horses.ShortHook(m, anchor, waypoint);
            }
            // A survey rider left on foot after losing its mount is just a scout
            // with no horse: it still has ODM gear and can cross a wall the same
            // way any other trooper does. Excluding the whole survey here is
            // what stranded unhorsed riders against the wall while the rest of
            // the column moved on.
            bool mayCross = !SurveyExpedition.Includes(m.Actor) || !Horses.Mounted(m);
            if (m.Gas > 2 && !gateRoute && !surveyGateLeg && !mounted && mayCross)
            {
                int steps = Mathf.Min(GroundLookAhead, Mathf.CeilToInt(delta.magnitude));
                WorldTile approach = null;
                for (int step = 1; step <= steps; step++)
                {
                    WorldTile tile = TravelTile(position + direction * step);
                    if (SafeGround(tile))
                    {
                        approach = tile;
                        continue;
                    }
                    if (!TerrainAnchor(tile)) break;
                    // Use the obstruction itself as a real anchor and find a nearby
                    // landing on its far side. Long journeys resume on foot.
                    if (step <= Mathf.Min(CrossReach, Main.Options.HookRange))
                    {
                        int end = Mathf.Min(Mathf.CeilToInt(delta.magnitude), step + CrossLandingReach);
                        for (int far = step + 1; far <= end; far++)
                        {
                            WorldTile landing = TravelTile(position + direction * far);
                            if (!SafeGround(landing)) continue;
                            LaunchCrossing(m, tile, landing, direction);
                            return;
                        }
                    }
                    else if (approach != null && Walls.Custom(tile)) waypoint = approach;
                    break;
                }
            }
            float arrival = liningUp || surveyGateLeg ? .4f : 1f;
            if (((Vector2)waypoint.posV3 - position).sqrMagnitude <= arrival * arrival)
            {
                m.GroundOrder = null;
                m.Actor.stopMovement();
                return;
            }
            WalkToward(m, waypoint, allowDetour: !gateRoute && !surveyGateLeg, stayOnGateLeg: surveyGateLeg);
        }

        internal static bool IsMounted(Actor actor)
        {
            if (!Main.Playing) return false;
            Member m = StateOf(actor);
            return Horses.Mounted(m);
        }

        internal static void Dismount(Actor actor)
        {
            Member member = StateOf(actor);
            if (member != null) Horses.Release(member);
        }

        private static void LaunchCrossing(Member m, WorldTile tile, WorldTile landing, Vector2 direction)
        {
            Horses.Release(m);
            ReleaseHooks(m);
            OdmHook hook = m.Left;
            hook.Actor = null; hook.Id = 0; hook.Tile = tile;
            hook.Point = tile.posV3; hook.Height = CruiseAltitude;
            hook.Length = Vector2.Distance(m.Actor.current_position, hook.Point);
            hook.FiredAt = m.LaunchAt = Main.SimulationTime;
            hook.Attached = true;
            m.ReturnPoint = landing.posV3;
            m.Flying = true; m.Phase = FlightPhase.Return;
            m.Altitude = m.Actor.position_height = Mathf.Max(1f, m.Altitude);
            m.Facing = direction;
            m.Velocity = direction * Mathf.Clamp(Vector2.Dot(m.Velocity, direction), 5f, CrossSpeed);
            m.Gas -= 2;
            m.Actor.stopMovement();
            Sounds.Play(Cue.Hook, m.Actor.current_position);
        }

        internal static bool CombatHookInRange(Member m, TitanState target)
        {
            if (target == null || !Titans.Valid(target) || !target.Actor.hasHealth()) return false;
            return CombatAnchorFits(m, target, OdmGeometry.LowLevel) ||
                CombatAnchorFits(m, target, OdmGeometry.MidLevel) ||
                CombatAnchorFits(m, target, OdmGeometry.NapeLevel);
        }

        private static void SetTarget(Member m, Actor target)
        {
            ResetPass(m);
            m.Target = target; m.TargetId = target == null ? 0 : target.id;
            m.StrikePending = false;
            m.TargetLockUntil = Main.SimulationTime + 2f;
            TitanState state=target==null?null:Titans.StateOf(target);
            m.DefendingCargo = state != null && Campaign.MissionActive && Campaign.Save.Cargo &&
                CorpsOrders.ImmediateThreat(m, state);
            m.Slot = state == null ? -1 : AssignSlot(m, state);
            Vector2 radial=target==null?Vector2.right:(m.Actor.current_position-target.current_position).normalized;
            Vector2 rear=state==null?Vector2.up:-state.Facing;
            float cross=radial.x*rear.y-radial.y*rear.x;
            m.OrbitSign=Mathf.Abs(cross)>.1f?Mathf.Sign(cross):((m.Id&1)==0?1:-1);
            if (state != null) UpdateCombatRig(m, state, liningUp: false);
            else ReleaseHooks(m);
        }

        private static bool CombatAnchorFits(Member m, TitanState target, float level, float lateral = 0f)
        {
            Vector2 point = OdmGeometry.BodyAnchor(target, lateral);
            float vertical = OdmGeometry.AnchorHeight(target, level) - OdmGeometry.BladeHeight(m.Actor, m.Altitude);
            float range = Main.Options.HookRange;
            return (point - m.Actor.current_position).sqrMagnitude + vertical * vertical <= range * range;
        }

        private static void SetCombatAnchor(Member m, OdmHook hook, TitanState target, float level, float lateral)
        {
            if (!hook.Attached || hook.Id != target.Id || hook.Actor != target.Actor || hook.Level != level)
                hook.FiredAt = Main.SimulationTime;
            hook.Actor = target.Actor;
            hook.Id = target.Id;
            hook.Tile = null;
            hook.Building = null;
            hook.Level = level;
            hook.Lateral = lateral;
            hook.Attached = true;
            OdmGeometry.UpdateAnchor(hook, target);
            hook.Length = Vector2.Distance(m.Actor.current_position, hook.Point);
        }

        private static bool UpdateCombatRig(Member m, TitanState target, bool liningUp)
        {
            bool high = CombatAnchorFits(m, target, OdmGeometry.NapeLevel);
            bool mid = CombatAnchorFits(m, target, OdmGeometry.MidLevel);
            bool low = CombatAnchorFits(m, target, OdmGeometry.LowLevel);
            if (!high && !mid && !low) return false;

            float primary = liningUp && high ? OdmGeometry.NapeLevel :
                mid ? OdmGeometry.MidLevel : low ? OdmGeometry.LowLevel : OdmGeometry.NapeLevel;
            float backup = low && !liningUp ? OdmGeometry.LowLevel :
                mid ? OdmGeometry.MidLevel : low ? OdmGeometry.LowLevel : OdmGeometry.NapeLevel;
            if (backup == primary && high && primary != OdmGeometry.NapeLevel && !low)
                backup = OdmGeometry.NapeLevel;

            OdmHook lead = (m.Slot & 1) == 0 ? m.Right : m.Left;
            OdmHook second = lead == m.Left ? m.Right : m.Left;
            float side = lead == m.Left ? -.12f : .12f;
            SetCombatAnchor(m, lead, target, primary, CombatAnchorFits(m, target, primary, side) ? side : 0f);
            float backupSide = CombatAnchorFits(m, target, backup, -side) ? -side : 0f;
            if (backup != primary || backupSide != lead.Lateral)
                SetCombatAnchor(m, second, target, backup, backupSide);
            else second.Attached = false;
            return true;
        }

        private static void ReleaseHooks(Member m)
        { m.Left.Attached = m.Right.Attached = false; m.StrikePending = false; ResetPass(m); }

        private static void TakeOff(Member m, Actor target)
        {
            Horses.Release(m, waitForRider: true);
            m.GroundOrder = null;
            m.Actor.stopMovement();
            m.Retreating = false; m.NextTargetCheck = Main.SimulationTime + TargetCheckInterval;
            Sounds.Play(Cue.Hook,m.Actor.current_position);
            Ramparts.Leave(m.Actor, false);
            m.Flying = true; m.Phase = FlightPhase.Approach;
            m.Altitude = Mathf.Max(1, m.Altitude);
            SetTarget(m, target); m.Gas = Mathf.Max(0, m.Gas - CombatLaunchGas);
            m.LaunchAt = Main.SimulationTime;
            m.Facing = (target.current_position - m.Actor.current_position).normalized;
            m.Velocity = m.Facing * 8;
            m.Actor.position_height = m.Altitude;
            Main.LogInfo("AOT_CORPS launch id=" + m.Id + " target=" + target.id);
        }

        internal static Vector2 SteerAround(Member m,TitanState state)
        { return PlanApproach(m,state); }

        private static void FlyTick(Member m, float dt)
        {
            m.Actor.stopMovement(); m.Actor.clearAttackTarget();
            if (m.Phase == FlightPhase.Return)
            {
                ReturnTick(m, dt);
                if (m.Flying) Apply(m, dt);
                return;
            }
            bool linesReleased = !m.Left.Attached && !m.Right.Attached;
            // Releasing the hooks is part of a normal attack pass: the rider
            // lets go, swings around, and re-hooks. Treating "no cable attached
            // this instant" as a reason to go home made the whole detachment
            // fly back to the gate the moment it finished one pass, leaving the
            // mission unfinished.
            bool outOfCombat = linesReleased && !StillEngaging(m);
            if (outOfCombat || CorpsOrders.Retreat(m, finishingStrike: m.StrikePending))
            {
                BeginReturn(m, outOfCombat ? "hooks_released" : "combat_readiness");
                ReturnTick(m, dt);
                if (m.Flying) Apply(m, dt);
                return;
            }
            Vector2 position = m.Actor.current_position;
            TitanState previous = Titans.StateOf(m.Target);
            TitanState rescue = m.RescueTarget;
            bool rescueDuty = IsRescue(m, rescue) && CombatHookInRange(m, rescue);
            if (rescueDuty && (m.Target != rescue.Actor || m.TargetId != rescue.Id))
            {
                SetTarget(m, rescue.Actor);
                previous = rescue;
            }
            Vector2 heatEscape;
            if (ValidTarget(m.Target, position) && m.Target.id == m.TargetId &&
                CombatHookInRange(m, previous) && CorpsOrders.HeatEscape(position, out heatEscape))
            {
                m.StrikePending = false; m.Phase = FlightPhase.Escape; m.Boosting = true;
                m.Pass=PassStage.Flank;m.EscapeVector=heatEscape;m.EscapeUntil=Main.SimulationTime+.4f;
                UpdateCombatRig(m, previous, liningUp: false);
                m.Velocity = Vector2.MoveTowards(m.Velocity, heatEscape, Accel * dt);
                m.Altitude = Mathf.MoveTowards(m.Altitude, CruiseAltitude, 7 * dt);
                m.Gas = Mathf.Max(0, m.Gas - FlyGasPerSecond * HumanRoles.GasBurn(m.Actor) * dt);
                Apply(m, dt); return;
            }
            bool reachable = ValidTarget(m.Target, position) && m.Target.id == m.TargetId &&
                CombatHookInRange(m, previous);
            if (!rescueDuty && (!reachable || Main.SimulationTime >= m.NextTargetCheck))
            {
                m.NextTargetCheck = Main.SimulationTime + TargetCheckInterval;
                if (!reachable || !CorpsOrders.CanContinueEngagement(m, previous))
                {
                    Actor next = SelectTarget(m, requireHook: true);
                    if (next == null)
                    {
                        // Out of hook range is not the same as out of options. A
                        // rider that drifted past the engagement radius while
                        // chasing should close the distance again rather than turn
                        // for home with most of its gas unused. Only give up when
                        // the target is gone or has left the engagement area.
                        bool stillThere = previous != null && Titans.Valid(previous) &&
                            previous.Actor.hasHealth() &&
                            (previous.Actor.current_position - position).sqrMagnitude <= EngageRadius * EngageRadius;
                        if (stillThere)
                        {
                            m.NextTargetCheck = Main.SimulationTime + 1f;
                            return;
                        }
                        // Land and resume ground orders if no hook can reach
                        // or the mission has called off this engagement.
                        BeginReturn(m, !reachable ? "no_reachable_target" :
                            CorpsOrders.SteamActive(previous) ? "steam" : "mission_orders");
                        GlideDown(m, dt);
                        if (m.Flying) Apply(m, dt);
                        return;
                    }
                    SwitchCombatTarget(m, next);
                }
                else TryRebalanceTarget(m, previous);
            }
            TitanState state = Titans.StateOf(m.Target);
            if (!CombatHookInRange(m, state))
            {
                BeginReturn(m, "no_reachable_target");
                GlideDown(m, dt);
                if (m.Flying) Apply(m, dt);
                return;
            }
            m.Gas = Mathf.Max(0, m.Gas - FlyGasPerSecond * HumanRoles.GasBurn(m.Actor) * dt);
            // Hovering costs extra. Above the titan's reach the rider is
            // untouchable, and free untouchable altitude removed the entire risk
            // in the manoeuvre gear: the tactic became "climb and watch". The
            // surcharge is steep enough that hanging out of reach is a way to
            // spend gas, not a way to fight.
            float hover = m.Altitude - (OdmGeometry.SwipeSafeHeight(m.Target) - .5f);
            if (hover > 0)
                m.Gas = Mathf.Max(0, m.Gas - (HoverGasPerSecond + hover * HoverGasPerTile) * dt);
            Vector2 offset = position - m.Target.current_position;
            float distance = offset.magnitude;
            Vector2 desired=PassVelocity(m,state);
            foreach (Member other in Squad)
            {
                if (other == m || other.Actor == null || !other.Actor.exists || !other.Flying) continue;
                Vector2 apart = position - other.Actor.current_position;
                if (apart.sqrMagnitude < 4 && apart.sqrMagnitude > 0.01f)
                    desired += apart.normalized * (2 - apart.magnitude) * 3;
            }
            if(m.Phase!=FlightPhase.Escape&&!m.StrikePending&&m.Pass==PassStage.Commit)TrySlash(m,distance);
            if (!SafePassHeading(m,ref desired))
            {
                BeginReturn(m, "terrain");
                GlideDown(m, dt);
                if (m.Flying) Apply(m, dt);
                return;
            }
            m.Boosting = m.Phase == FlightPhase.Escape;
            UpdateCombatRig(m, state, WantsNapeHeight(m, distance));
            float agility = Levi.Agility(m.Actor);
            m.Velocity = Vector2.MoveTowards(m.Velocity, Vector2.ClampMagnitude(desired, MaxSpeed * agility),
                Accel * Levi.Acceleration(m.Actor) * dt);
            float anchorHeight = Mathf.Max(m.Left.Attached ? m.Left.Height : 0, m.Right.Attached ? m.Right.Height : 0);
            m.Altitude = Mathf.MoveTowards(m.Altitude, OdmGeometry.FlightHeight(m.Actor, anchorHeight), 7 * dt);
            Apply(m, dt);
        }

        private static void TrySlash(Member m, float distance)
        {
            if (m.StrikePending || CorpsOrders.Retreat(m)) return;
            if (Main.SimulationTime-m.SlashAt<SlashCooldown(m)||distance>Main.Options.NapeRange) return;
            TitanState state = Titans.StateOf(m.Target);
            if (state==null||!Titans.Valid(state)||!Titans.AtNape(state,m.Actor))return;
            m.SlashAt = Main.SimulationTime; m.StrikePending = true;
            Sounds.Play(Cue.Slash,m.Actor.current_position);
            m.SlashCombo = m.SlashCombo == 1 ? 2 : 1;
            m.SlashDirection = m.Pass==PassStage.Commit?m.PassDirection:
                (m.Target.current_position - m.Actor.current_position).normalized;
        }

        /// <summary>
        /// True while the rider still has a reason to fight: a live target in
        /// reach, a committed strike, or an active escape pass. Without this a
        /// rider between attack passes looked idle and was sent home.
        /// </summary>
        private static bool StillEngaging(Member m)
        {
            if (m.StrikePending) return true;
            if (Main.SimulationTime < m.EscapeUntil) return true;
            if (m.Target == null || !m.Target.exists || !m.Target.isAlive()) return false;
            TitanState state = Titans.StateOf(m.Target);
            if (state == null || !Titans.Valid(state)) return false;
            // An order to withdraw, or a body too damaged to keep going, ends
            // the engagement immediately.
            if (m.SquadWithdrawing || NeedsTreatment(m)) return false;
            return CombatHookInRange(m, state);
        }

        /// <summary>
        /// Step out of an incoming swing while on foot.
        ///
        /// Ground state had no avoidance at all: the native flee behaviour is
        /// disabled for scouts, so a trooper that happened to be grounded while
        /// a titan wound up simply stood in the arc and was hit or grabbed. This
        /// makes one committed sidestep per wind-up - the direction is chosen
        /// once, not re-aimed every frame, so the trooper actually moves instead
        /// of jittering.
        /// </summary>
        private static bool GroundDodge(Member m, Actor titan, float dt)
        {
            if (titan == null || !titan.exists || !titan.isAlive()) return false;
            TitanState state = Titans.StateOf(titan);
            if (state == null || !Titans.Valid(state)) return false;
            float now = Main.SimulationTime;
            if (state.AttackAt <= now || state.AttackAt - now > .9f) return false;
            Vector2 position = m.Actor.current_position;
            Vector2 threat = titan.current_position;
            float reach = Titans.SwipeReach(titan);
            if ((threat - position).sqrMagnitude > (reach + 3f) * (reach + 3f)) return false;
            // Pick the escape once per wind-up, keyed on the attack timestamp.
            if (m.DodgeCue != state.AttackAt)
            {
                m.DodgeCue = state.AttackAt;
                Vector2 away = position - threat;
                if (away.sqrMagnitude < .01f) away = -state.AttackDirection;
                away.Normalize();
                Vector2 side = new Vector2(-away.y, away.x);
                // Prefer the side that has open ground; fall back to straight out.
                Vector2 pick = side;
                if (!HeadingSafe(position, side, m.Altitude)) pick = -side;
                if (!HeadingSafe(position, pick, m.Altitude)) pick = away;
                m.DodgeVector = (pick * .8f + away * .55f).normalized;
                m.DodgeUntil = now + .55f;
            }
            if (now >= m.DodgeUntil) return false;
            Vector2 step = m.DodgeVector * 6f * dt;
            if (!HeadingSafe(position, step, m.Altitude)) return false;
            m.Actor.current_position = position + step;
            m.Actor.stopMovement();
            Sync(m);
            return true;
        }

        private static void BeginReturn(Member m, string reason)
        {
            long previousTarget = m.TargetId;
            ReleaseHooks(m);
            m.Target = null; m.TargetId = 0; m.Boosting = false;
            m.Retreating = true;
            m.Refitting = m.Gas < Main.Options.GasCapacity * .4f || m.Blades < 4 ||
                NeedsTreatment(m);
            m.RefitStartedAt = -1;
            m.Phase = FlightPhase.Return;
            // While the survey is still running, a wounded rider may fall back
            // to safety but must not walk home: the mission ends only on an
            // explicit withdrawal or on completing the objective. Allowing the
            // camp as a refuge had squads dribbling back one casualty at a time
            // and made the gate open for a column that had not finished.
            bool missionRunning = SurveyExpedition.Active && !SurveyExpedition.Returning;
            bool needsRefuge = reason == "combat_readiness" || (m.Refitting || m.SquadWithdrawing);
            Vector2 position = m.Actor.current_position;
            // A rider that peeled off to clear a blocker is rejoining the
            // column, not going home. Without this the return leg inherited
            // whatever stale ReturnPoint was left over, and the detachment
            // simply walked off on its own.
            if (!needsRefuge && SurveyExpedition.Includes(m.Actor) && m.DetachedFromSurvey)
            {
                Vector2 rally = SurveyExpedition.FormationAnchor;
                if ((rally - position).sqrMagnitude > 4f) m.ReturnPoint = rally;
                else m.ReturnPoint = position;
            }
            else if (missionRunning && !m.SquadWithdrawing)
            {
                // Keep the refuge local: the nearest safe ground away from the
                // fight, not the camp at the centre of the walls.
                WorldTile local = FindFieldRefuge(position,
                    position - (Titans.Nearest(position, FieldSafetyRadius)?.current_position ?? position - Vector2.up),
                    OutsideWalls(position));
                if (local != null) m.ReturnPoint = local.posV3;
                else if ((SurveyExpedition.FormationAnchor - position).sqrMagnitude > 4f)
                    m.ReturnPoint = SurveyExpedition.FormationAnchor;
                else m.ReturnPoint = position;
            }
            Actor threat = needsRefuge ? Titans.Nearest(position, FieldSafetyRadius) : null;
            if (needsRefuge && UseFieldRetreat(m, threatened: threat != null))
            {
                m.RetreatOutside = OutsideWalls(position);
                if (threat != null)
                {
                    m.FieldRefuge = FindFieldRefuge(position, position - threat.current_position, m.RetreatOutside);
                    if (m.FieldRefuge != null)
                    {
                        if (!TryFieldHook(m, m.FieldRefuge))
                        {
                            Vector2 away = ((Vector2)m.FieldRefuge.posV3 - position).normalized;
                            m.Velocity = away * Mathf.Max(0, Vector2.Dot(m.Velocity, away));
                        }
                    }
                }
            }
            Main.LogInfo("AOT_CORPS return id=" + m.Id + " gas=" + m.Gas.ToString("F1") +
                " reason=" + reason + " target=" + previousTarget + " blades=" + m.Blades +
                " health=" + m.Actor.getHealthRatio().ToString("P0") +
                " injured=" + Veterans.Injured(m.Actor) + " withdrawing=" + m.SquadWithdrawing +
                " rescue=" + IsRescue(m, m.RescueTarget));
        }

        private static void ReturnTick(Member m, float dt)
        {
            OdmHook hook = m.Left;
            Vector2 position = m.Actor.current_position;
            if (m.DetachedFromSurvey && SurveyExpedition.Includes(m.Actor) && !m.Refitting &&
                ScenarioGates.SameEnclosure(position, SurveyExpedition.FormationAnchor))
                m.ReturnPoint = SurveyExpedition.FormationAnchor;
            Vector2 delta = m.ReturnPoint - position;
            if (hook.Attached && hook.Tile == TravelTile(hook.Point) && (TerrainAnchor(hook.Tile) ||
                (m.FieldRefuge != null && RetreatAnchor(hook.Tile))) &&
                m.Gas > 0 && SafeGround(TravelTile(m.ReturnPoint)) &&
                (hook.Point - position).sqrMagnitude <= Main.Options.HookRange * Main.Options.HookRange &&
                // Swinging home used to be allowed only for two seconds after
                // take-off, which no return ever was, so every trooper dropped
                // its hooks and fell out of the sky on the way back. The hook is
                // good for as long as it is anchored and there is gas.
                (delta.sqrMagnitude > 1f || !SafeGround(TravelTile(position))))
            {
                m.Gas = Mathf.Max(0, m.Gas - FlyGasPerSecond * HumanRoles.GasBurn(m.Actor) * dt);
                m.Altitude = Mathf.MoveTowards(m.Altitude, CruiseAltitude, 7f * dt);
                m.Velocity = Vector2.MoveTowards(m.Velocity, Vector2.ClampMagnitude(delta * 5f, CrossSpeed), Accel * dt);
                return;
            }
            if (hook.Attached)
            {
                ReleaseHooks(m);
                if (delta.sqrMagnitude <= 1f) m.Velocity = Vector2.ClampMagnitude(delta * 2f, 2f);
            }
            GlideDown(m, dt);
        }

        private static void GlideDown(Member m, float dt)
        {
            m.Velocity *= Mathf.Exp(-2.6f * dt);
            m.Altitude = Mathf.MoveTowards(m.Altitude, 0, 5f * dt);
            if (m.Altitude <= OdmTerrain.FireClearance && TryGlideToLand(m, dt)) return;
            if (m.Altitude <= .05f) FinishLanding(m);
        }

        private static bool TryGlideToLand(Member m, float dt)
        {
            Vector2 position = m.Actor.current_position;
            if (SafeGround(TravelTile(position))) return false;

            if (m.LandingRefuge == null)
            {
                if (m.LandingRefugeUntil > 0) return false;
                WorldTile previous = TravelTile(m.SafeLanding);
                m.LandingRefuge = SafeGround(previous) && (m.SafeLanding - position).sqrMagnitude <= 36
                    ? previous : Events.SafeNear(position, 6);
                if (m.RetreatOutside && m.LandingRefuge != null && !OutsideWalls(m.LandingRefuge.posV3))
                    m.LandingRefuge = null;
                if (!SafeGround(m.LandingRefuge)) return false;
                m.LandingRefugeUntil = Main.SimulationTime + 1.25f;
            }
            if (Main.SimulationTime >= m.LandingRefugeUntil || !SafeGround(m.LandingRefuge)) return false;

            // Keep the last part of the descent above the obstruction and move
            // toward solid ground without restoring gas or attaching a new hook.
            m.Altitude = OdmTerrain.FireClearance;
            Vector2 delta = (Vector2)m.LandingRefuge.posV3 - position;
            m.Velocity = Vector2.ClampMagnitude(delta / dt, 12f);
            return true;
        }

        private static void FinishLanding(Member m)
        {
            m.Flying = false; m.Target = null; m.TargetId = 0; m.Phase = FlightPhase.Ground;
            ReleaseHooks(m); m.Altitude = 0; m.Velocity = Vector2.zero;
            m.LandingRefuge = null;
            m.LandingRefugeUntil = 0;
            m.GroundOrder = null;
            // Land, remount if possible, then follow the moving formation.
            if (m.DetachedFromSurvey && SurveyExpedition.Includes(m.Actor))
            {
                m.SurveyRejoining = true;
                m.NextMount = Main.SimulationTime;
            }
            m.SurveyThreatId = 0;
            m.DetachedFromSurvey = false;
            SurveyExpedition.ReleaseDetached(m);
            m.LandAt = Main.SimulationTime; m.NextLaunch = Main.SimulationTime + 2;
            if (m.Refitting && m.RefitStartedAt < 0) m.RefitStartedAt = m.LandAt;
            m.NextOrderCheck = Main.SimulationTime;
            m.Actor.position_height = 0; Sync(m);
        }

        private static void Disengage(Member m, bool preserveMount = false)
        {
            SaveSupplies(m); ReleaseHooks(m);
            if (!preserveMount) Horses.Release(m);
            m.Flying = false; m.Target = null; m.TargetId = 0; m.Phase = FlightPhase.Ground;
            m.PatrolWaypoint = null;
            m.GroundOrder = null;
            m.FieldRefuge = null;
            m.RetreatOutside = false;
            m.GroundEscaping = false;
            m.GroundEscapePath.Clear();
            m.NextEscapePlan = 0;
            m.LandingRefuge = null;
            m.LandingRefugeUntil = 0;
            m.Altitude = 0; m.Velocity = Vector2.zero; m.Boosting = false;
            m.LandAt = Main.SimulationTime; m.Actor.position_height = 0;
        }

        internal static void SuspendForShift(Actor a)
        {
            Member m=StateOf(a);if(m==null)return;
            if(m.PlayerOwned || ControllableUnit.getControllableUnit()==a)
            {
                Titans.Data(a).get("aot_gas",out m.Gas,Main.Options.GasCapacity);
                Titans.Data(a).get("aot_blades",out m.Blades,20);
            }
            Disengage(m);m.PlayerOwned=false;m.NextLaunch=Main.SimulationTime+3;
        }

        // Commit the simulated position through the same calls the player's ODM
        // kit uses, so tile bookkeeping, render sorting and flip stay native.
        private static void Apply(Member m, float dt)
        {
            Vector2 position = m.Actor.current_position;
            Vector2 next = position + m.Velocity * dt;

            // Map bounds. A little inset keeps tiles valid at the very edge.
            next.x = Mathf.Clamp(next.x, 0.1f, MapBox.width - 1.1f);
            next.y = Mathf.Clamp(next.y, 0.1f, MapBox.height - 1.1f);

            WorldTile destination = TravelTile(next);
            if(m.Flying&&(m.Left.Attached||m.Right.Attached)&&destination!=null&&
                !SafeGround(destination))
                m.Altitude=Mathf.Max(m.Altitude,OdmTerrain.FireClearance);
            if (destination == null || (m.RetreatOutside && !OutsideWalls(next)))
            { m.Velocity = Vector2.zero; next = position; }
            else if (!OdmTerrain.CanTraverse(destination, m.Flying, m.Altitude) &&
                !(destination.Type != null && !destination.Type.lava && destination.isOnFire() && m.Actor.current_tile != null && m.Actor.current_tile.isOnFire()))
            {
                // Airborne soldiers clear ground fire. Near the ground, retain
                // the escape exception for someone caught in a new ignition.
                m.Velocity = Vector2.zero;
                next = position;
            }
            // Solid walls are only passable because we are above the ground; the
            // altitude gate mirrors the player's rule.
            else if (m.Altitude < 1f && (!Titans.Land(destination) || Walls.Custom(destination))) { next = position; m.Velocity = Vector2.zero; }

            m.Actor.current_position = next;
            if (SafeGround(TravelTile(next))) m.SafeLanding = next;
            m.Actor.position_height = m.Altitude;

            if (m.Velocity.sqrMagnitude > 0.25f)
                m.Facing = Vector2.Lerp(m.Facing, m.Velocity.normalized, Mathf.Clamp01(dt * 10f)).normalized;

            Sync(m);

            foreach (Member other in Squad)
            {
                if (other == m || other.Actor == null || !other.Actor.exists) continue;
                if ((other.Actor.current_position - next).sqrMagnitude < 0.36f)
                {
                    // Tiny separation so the squad does not stack into one sprite.
                    m.Velocity += (next - other.Actor.current_position).normalized * 2f;
                    break;
                }
            }
        }

        private static void Sync(Member m)
        {
            ActorMotion.Sync(m.Actor);
            if (Mathf.Abs(m.Facing.x) > 0.1f) ActorMotion.Flip(m.Actor, m.Facing.x > 0);
        }

        private static bool ValidTarget(Actor target, Vector2 from)
        {
            if (target == null || !target.exists || !target.isAlive() || !target.hasHealth()) return false;
            if (!Titans.Hostile(target)) return false;
            return (target.current_position - from).sqrMagnitude <= EngageRadius * EngageRadius;
        }

        private static bool HeadingSafe(Vector2 position, Vector2 desired, float altitude)
        {
            if (desired.sqrMagnitude < 0.01f) return true;
            Vector2 unit = desired.normalized;
            // Look ahead in proportion to speed. A fixed one-and-a-half tile
            // probe is less than a tenth of a second of travel at cruising
            // speed, so a wall was only noticed on the frame the trooper was
            // already against it: the response was a hard stop, a jitter, then
            // another run at it. Multi-tile probes catch the wall while there
            // is still room to turn.
            for (int step = 1; step <= 4; step++)
            {
                WorldTile ahead = TravelTile(position + unit * (1.5f * step));
                if (!OdmTerrain.CanTraverse(ahead, true, altitude)) return false;
            }
            return true;
        }

    }
}
