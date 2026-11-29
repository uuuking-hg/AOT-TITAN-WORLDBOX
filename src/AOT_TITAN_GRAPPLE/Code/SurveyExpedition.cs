using System;
using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static class SurveyExpedition
    {
        internal const int MaxRiders = CampaignModel.MaximumSurveyRiders;
        internal const float InterceptRange = 30f;
        /// <summary>Clearance kept around a sighted titan when planning a leg.</summary>
        private const float RiderClearance = 19f;
        /// <summary>
        /// How far ahead the scouts look. Long enough that a threat is spotted
        /// with room to turn, short enough that the column is not constantly
        /// swerving around titans that would never have mattered.
        /// </summary>
        private const float LookAhead = 76f;

        /// <summary>
        /// How far out a titan is treated as a sighting for the flare. This is
        /// deliberately much longer than the route check: a scouting screen's
        /// whole job is to notice a titan early and signal it, and the column
        /// only has to avoid the ones that actually threaten its next leg.
        /// Tying both to LookAhead meant a titan was only ever reported when it
        /// was already close enough to be dodged.
        /// </summary>
        private const float SightRange = 180f;
        private const float FormationLookAhead = 160f;
        private const float FormationClearance = 34f;

        /// <summary>
        /// Only titans this close to the column count towards a massed-attack
        /// warning. Beyond it a group is scenery, not a reason to stand down from
        /// fighting.
        /// </summary>
        private const float ClusterAlarmRange = SightRange;

        /// <summary>
        /// Distance at which a blocker stops being something to walk around and
        /// becomes something to kill. Inside this range there is no room left
        /// for a detour, so the column answers with a small detachment instead.
        /// </summary>
        private const float LastResort = 14f;
        /// <summary>How close a titan has to be to count as part of a pursuit.</summary>
        private const float PursuitRange = 42f;
        private const float GateRealignTime = 18f;
        // How far from the gate a rider may stand and still count as mustered.
        // Wide enough to cover the whole staging yard, tight enough that the
        // column is actually gathered at one gate.
        private const float StageRadius = 30f;
        // Longest the column waits for its last one or two riders before riding
        // out without them.
        private const float GateLagPatienceSeconds = 25f;
        private static float gateLagSince = -1f;
        private const float GateQuorumGrace = 12f;
        private const float MountQuorumGrace = 30f;
        private const float UnavailableRidersTimeout = 90f;
        private static readonly List<Corps.Member> Riders = new List<Corps.Member>();
        private static readonly List<TitanState> Sightings = new List<TitanState>();
        private static CampaignSave bound;
        private static Vector2 heading = Vector2.down, formationCenter;
        private static WorldTile detour;
        // Last detour tile a green route marker was raised for, so re-planning
        // the same bend does not fire a flare every tick.
        private static WorldTile lastDetourPoint;
        // Once a green all-clear has been sent for the current contact, do not
        // send another until a new sighting arrives.
        private static bool clearedContact;
        // Whether a warning was raised during the current quiet stretch. The
        // all-clear only makes sense after one, and this survives the plume being
        // pruned so the check does not depend on the smoke still being drawn.
        private static bool sightedThisPass;
        private static float nextUpdate, nextSightScan, detourUntil, nextOrbit, nextBypass;
        private static Corps.Member fieldCommander;
        private static bool fieldFormation;
        private static TitanState interception;
        private static float formationWidth = 1;
        private static int orbitStep;
        private static bool recoveringGateLineup;
        private static bool formingAtGate;
        private static float nextAssemblyReport;
        private static float gateQuorumSince = -1f;
        private static float mountQuorumSince = -1f;
        private static float fieldBlockedSince = -1f;

        /// <summary>
        /// Riders ordered home but not yet gathered. Withdrawing used to be a
        /// single flag, so each trooper turned for the camp on its own and the
        /// column arrived as a straggling line. A withdrawal now has a short
        /// muster first: the squad closes up on one point, then moves home
        /// together.
        /// </summary>
        private static bool rallyingHome;
        private static Vector2 rallyHome;
        private static float rallyHomeUntil;

        /// <summary>Rendezvous point for a withdrawal in progress.</summary>
        internal static Vector2 WithdrawalRally => rallyHome;
        private static ScenarioGates.GateLineup lineup;
        private static int lineupRing = -1;
        private static float nextLineupCheck;
        private static float ridersUnavailableSince = -1;
        internal static bool GateReady { get; private set; }

        internal static bool Active => Campaign.MissionActive && Campaign.Data.MissionKind == 0;
        internal static bool Includes(Actor actor) => Active && actor != null &&
            Array.IndexOf(Campaign.Save.SurveyRoster, actor.id) >= 0;
        internal static bool Assembling => Active && !Campaign.Save.SurveyDeparted && !Campaign.Save.SurveyWithdrawing;
        internal static bool Mounting => Assembling && !formingAtGate;
        internal static int DepartureGate => ScenarioGates.SurveyExit(Rally, Campaign.Goal);
        internal static bool ReservesGate(int ring) =>
            Assembling && formingAtGate && DepartureGate == ring;

        /// <summary>
        /// True while the returning column is actually outside this ring and
        /// still has to cross it. Gates use this to decide whether the survey
        /// is the reason to raise that particular gate.
        /// </summary>
        internal static bool ContainsRing(int ring)
        {
            if (!Returning || ring < 0 || ring >= 3) return false;
            int front = SiegeEvents.FrontRing;
            if (ring < front) return false;
            // Outside this ring but not already inside an inner one.
            foreach (Corps.Member rider in Riders)
            {
                if (rider.Actor == null || !rider.Actor.exists) continue;
                Vector2 at = rider.Actor.current_position;
                if (!ScenarioGates.Outside(Campaign.Save, at, ring)) continue;
                if (ring + 1 >= 3 || !ScenarioGates.Outside(Campaign.Save, at, ring + 1)) return true;
            }
            return false;
        }

        /// <summary>
        /// True when the returning column is already bunched up against this
        /// gate. At that range there is no room to wait safely, so the gate is
        /// allowed to open despite a titan nearby.
        /// </summary>
        /// <summary>
        /// True when the whole returning column is gathered at this gate and done
        /// fighting.
        ///
        /// The gate opens for the whole squad or not at all. Opening as soon as two
        /// riders were pressed against it let the first pair in and left the rest -
        /// including the rearguard - outside to be picked off one by one.
        ///
        /// Being close is not enough. A pursuit follows the column home, so the
        /// rearguard is often tangled with a titan a dozen tiles from the gate:
        /// counting distance alone read that as "everyone is home" and the main
        /// body walked in while its escort was still airborne and fighting. A rider
        /// counts only once it is grounded and no longer committed to a target.
        /// </summary>
        internal static bool CrowdingGate(int ring)
        {
            if (!Returning || ring < 0 || ring >= 3) return false;
            if (!ScenarioGates.Available) return false;
            float now = Main.SimulationTime;
            Vector2 gate = ScenarioGates.Gate(Campaign.Save, ring);
            int live = 0, near = 0;
            foreach (Corps.Member rider in Riders)
            {
                if (rider.Actor == null || !rider.Actor.exists || !rider.Actor.isAlive()) continue;
                live++;
                if (Engaged(rider)) continue;
                if ((rider.Actor.current_position - gate).sqrMagnitude > HomeyardRadius * HomeyardRadius) continue;
                if (ScenarioGates.Separates(rider.Actor.current_position, gate)) continue;
                near++;
            }
            if (live == 0) { homeyardSince = -1f; return false; }
            if (near >= live) { homeyardSince = -1f; return true; }
            // Everyone is gathered except a straggler that may never arrive. Wait,
            // but not forever, and never while anybody is still fighting.
            if (EngagedCount() > 0) { homeyardSince = -1f; return false; }
            if (homeyardSince < 0) homeyardSince = now;
            return now - homeyardSince >= HomeyardPatienceSeconds && near >= live - 1;
        }

        /// <summary>How many riders are still committed to a fight.</summary>
        private static int EngagedCount()
        {
            int count = 0;
            foreach (Corps.Member rider in Riders)
            {
                if (rider.Actor == null || !rider.Actor.exists || !rider.Actor.isAlive()) continue;
                if (Engaged(rider)) count++;
            }
            return count;
        }

        /// <summary>
        /// Whether this rider is still in a fight rather than forming up.
        ///
        /// Airborne counts, and so does holding a live target: either way the rider
        /// is not ready to walk through a gate, whatever its distance from it.
        /// </summary>
        private static bool Engaged(Corps.Member rider)
        {
            if (rider.Flying) return true;
            if (rider.Target != null && rider.TargetId != 0 &&
                Titans.Valid(Titans.StateOf(rider.Target))) return true;
            if (Interceptors.Contains(rider)) return true;
            return false;
        }

        /// <summary>How far from the gate a returning rider still counts as home.</summary>
        private const float HomeyardRadius = 26f;
        // A straggler that will never arrive must not hold the gate shut: after
        // this long, the majority is enough to open. Without it a single rider
        // stuck on terrain kept the whole column outside until the mission failed.
        private const float HomeyardPatienceSeconds = 40f;
        private static float homeyardSince = -1f;
        internal static bool Returning => Active && (Campaign.Save.Cargo || Campaign.Save.SurveyWithdrawing);

        internal static Vector2 Rally => HorseLogistics.StableTile is WorldTile stable ?
            (HorseLogistics.Paddock(stable) ?? stable).posV3 : Campaign.Home;
        internal static bool NearRally(Vector2 position)
        {
            Vector2 rally = Rally;
            if ((position - rally).sqrMagnitude <= 26 * 26 && ScenarioGates.SameEnclosure(position, rally)) return true;
            // Horses are not always standing in the paddock. A herd driven into
            // the camp, or horses the player set down near the gate, are inside
            // the walls but nowhere near the stable, and a rider tied to the
            // paddock radius could never mount them: the squad waited at the
            // gate with an empty "mounted" count while its horses stood a
            // hundred tiles away inside the same city.
            Walls.Wall outer = CorpsOrders.OuterWall(Campaign.Home);
            return outer != null && Walls.WithinBoundary(outer, position, -6) &&
                ScenarioGates.SameEnclosure(position, Campaign.Home);
        }

        internal static string AssemblyStatus { get; private set; }

        internal static bool Eligible(Corps.Member member, Actor controlled)
        {
            if (!CorpsOrders.Autonomous(member, controlled) || HumanRoles.Of(member.Actor) != 0 ||
                Veterans.Injured(member.Actor) || !CorpsOrders.Ready(member)) return false;
            int stance = Campaign.Save.AutoStance;
            return member.Actor.getHealthRatio() >= (stance == 0 ? .85f : stance == 1 ? .75f : .65f);
        }

        /// <summary>
        /// Whether a rider that is already mounted may stay in the departing
        /// team. Deliberately weaker than <see cref="Eligible"/>: that test
        /// decides who is picked at the start, this one only removes someone who
        /// genuinely cannot ride any more, so ordinary wear on the way to the
        /// gate does not shrink the column.
        /// </summary>
        private static bool Rideable(Corps.Member member)
        {
            Actor actor = member.Actor;
            if (actor == null || !actor.exists || !actor.isAlive() || !actor.hasHealth()) return false;
            if (member.SquadWithdrawing || member.Refitting) return false;
            if (TitanGrab.Owns(actor) || Shifters.Owns(actor)) return false;
            return actor.getHealthRatio() > .3f;
        }

        private static bool ReadyForMuster(Corps.Member member, Actor player) =>
            Horses.Mounted(member) ? member.Actor != player && Rideable(member) : Eligible(member, player);

        internal static int CountReady()
        {
            Actor player = ControllableUnit.getControllableUnit();
            int count = 0;
            foreach (Corps.Member member in Corps.Squad)
                if (Eligible(member, player)) count++;
            return count;
        }

        internal static long[] CollectRoster(bool keepMounted = false, int limit = MaxRiders)
        {
            var candidates = new List<Corps.Member>();
            Actor controlled = ControllableUnit.getControllableUnit();
            int corpsSize = 0;
            foreach (Corps.Member member in Corps.Squad)
            {
                if (!CorpsOrders.ActiveMember(member) || HumanRoles.Of(member.Actor) != 0) continue;
                corpsSize++;
                if (keepMounted && Includes(member.Actor) ? ReadyForMuster(member, controlled) : Eligible(member, controlled))
                    candidates.Add(member);
            }
            Vector2 rally = Rally;
            Actor commander = Commanders.Of(0);
            candidates.Sort((a, b) =>
            {
                if (keepMounted)
                {
                    bool aMounted = Includes(a.Actor) && Horses.Mounted(a);
                    bool bMounted = Includes(b.Actor) && Horses.Mounted(b);
                    if (aMounted != bMounted) return aMounted ? -1 : 1;
                }
                if (a.Actor == commander) return b.Actor == commander ? 0 : -1;
                if (b.Actor == commander) return 1;
                int distance = (a.Actor.current_position - rally).sqrMagnitude.CompareTo(
                    (b.Actor.current_position - rally).sqrMagnitude);
                return distance == 0 ? a.Id.CompareTo(b.Id) : distance;
            });
            int count = Mathf.Min(Mathf.Min(limit, CampaignModel.SurveySize(corpsSize)), candidates.Count);
            var roster = new long[count];
            for (int i = 0; i < count; i++) roster[i] = candidates[i].Id;
            return roster;
        }

        internal static void Begin(long[] roster)
        {
            Clear();
            bound = Campaign.Save;
            bound.SurveyRoster = roster;
            bound.SurveyDeparted = bound.SurveyWithdrawing = false;
            foreach (Corps.Member member in Corps.Squad)
                if (Array.IndexOf(roster, member.Id) >= 0) member.NextOrderCheck = 0;
        }

        internal static void Clear()
        {
            if (Campaign.Save != null) Campaign.Save.SurveyRoster = Array.Empty<long>();            bound = null;
            AssemblyStatus = null;
            lineup = null;
            lineupRing = -1;
            nextLineupCheck = 0;
            nextAssemblyReport = 0;
            mountQuorumSince = -1f;
            fieldBlockedSince = -1f;
            recoveringGateLineup = false;
            ridersUnavailableSince = -1;
            GateReady = formingAtGate = false;
            ResetGatePasses();
            Riders.Clear();
            ResetInterception();
            Sightings.Clear();
            SurveyFlare.Reset();
            ClearWithdrawalRally();
            nextUpdate = nextSightScan = detourUntil = nextOrbit = nextBypass = 0;
            fieldCommander = null;
            fieldFormation = false;
            formationWidth = 1;
            orbitStep = 0;
            detour = null;
            // The green route marker remembers the last bend it was raised for.
            // Leaving that behind meant the next expedition's first detour was
            // silently swallowed because it landed within twenty tiles of the
            // previous mission's turn.
            lastDetourPoint = null;
            clearedContact = false;
            sightedThisPass = false;
            ClosingGap.Clear();
            ClosingAt.Clear();
            homeyardSince = -1f;
            gateLagSince = -1f;
            heading = Vector2.down;
        }

        internal static void Update()
        {
            if (!Active) return;
            CampaignSave save = Campaign.Save;
            if (bound != save)
            {
                bound = save;
                lineup = null;
                GateReady = formingAtGate = false;
                nextAssemblyReport = 0;
                mountQuorumSince = -1f;
                fieldBlockedSince = -1f;
                recoveringGateLineup = false;
                ResetGatePasses();
                Riders.Clear();
                Sightings.Clear();
                nextUpdate = nextSightScan = detourUntil = nextOrbit = nextBypass = 0;
                SurveyFlare.Reset();
                ResetInterception();
                fieldCommander = null;
                fieldFormation = false;
                formationWidth = 1;
                orbitStep = 0;
                detour = null;
                ridersUnavailableSince = -1;
                if (save.SurveyRoster.Length == 0)
                {
                    save.SurveyRoster = CollectRoster();
                    save.SurveyDeparted = save.Cargo;
                    if (!save.Cargo) save.Hold = save.MissionElapsed = 0;
                }
            }
            float now = Main.SimulationTime;
            // Re-plan four times a second instead of roughly once a second. At
            // 0.9 s a bypass that opened a moment ago was missed until the next
            // tick, which the player saw as the column halting, waiting, then
            // turning. The per-tick work is a short path probe, so the higher
            // rate is affordable.
            if (now < nextUpdate) return;
            nextUpdate = now + .25f;
            Riders.Clear();
            if (Assembling && !(Mounting ? TryMountTeam(save) : TryReleaseGate(save))) return;
            Vector2 center = Vector2.zero;
            Actor player = ControllableUnit.getControllableUnit();
            int living = 0;
            bool allHome = true;
            bool autonomousAway = false;
            bool blocked = true;
            int marching = 0;
            foreach (long id in save.SurveyRoster)
            {
                Actor actor = Campaign.Find(id);
                if (actor == null || !actor.hasHealth()) continue;
                living++;
                bool inCamp = InCamp(actor);
                allHome &= inCamp;
                Corps.Member member = Corps.StateOf(actor);
                if (!CorpsOrders.Autonomous(member, player)) continue;
                Riders.Add(member);
                autonomousAway |= !inCamp;
                if (!member.DetachedFromSurvey && !member.SurveyRejoining)
                {
                    blocked &= member.SurveyRouteBlocked && !member.Flying;
                    center += actor.current_position;
                    marching++;
                }
            }
            if (living == 0) { Campaign.EndSurvey(false); return; }
            if (living * 5 < save.SurveyRoster.Length)
                Withdraw("调查队阵亡超过八成，全队撤回。");
            if (save.SurveyWithdrawing && allHome) { Campaign.EndSurvey(false); return; }
            bool waitingForUnavailable = Returning ? !allHome && !autonomousAway : Riders.Count == 0;
            if (waitingForUnavailable)
            {
                if (ridersUnavailableSince < 0) ridersUnavailableSince = now;
                else if (now - ridersUnavailableSince >= UnavailableRidersTimeout)
                {
                    Campaign.EndSurvey(false);
                    return;
                }
            }
            else ridersUnavailableSince = -1;
            if (!Returning && marching > 0 && blocked && Detached.Count == 0 && Interceptors.Count == 0)
            {
                if (fieldBlockedSince < 0) fieldBlockedSince = now;
                else if (now - fieldBlockedSince >= 30f)
                {
                    Main.LogInfo("AOT_SURVEY no clear field route");
                    Withdraw("前方没有安全通路，调查队开始撤回。");
                }
            }
            else fieldBlockedSince = -1f;
            if (marching > 0) Plan(center / marching, now);
            else if (Riders.Count > 0) Plan(Riders[0].Actor.current_position, now);
        }

        /// <summary>
        /// Remove roster members that no longer exist, or that have left the
        /// squad. Called before any count that is compared against the roster
        /// length, so a lost trooper cannot hold the column hostage.
        /// </summary>
        private static void PruneRoster(CampaignSave save)
        {
            long[] roster = save.SurveyRoster;
            if (roster == null || roster.Length == 0) return;
            int keep = 0;
            for (int i = 0; i < roster.Length; i++)
            {
                Actor actor = Campaign.Find(roster[i]);
                if (actor == null || !actor.exists || !actor.hasHealth()) continue;
                Corps.Member member = Corps.StateOf(actor);
                if (member == null || !Includes(actor)) continue;
                roster[keep++] = roster[i];
            }
            if (keep == roster.Length) return;
            var trimmed = new long[keep];
            Array.Copy(roster, trimmed, keep);
            save.SurveyRoster = trimmed;
            Main.LogInfo("AOT_SURVEY roster pruned to=" + keep + " from=" + roster.Length);
        }

        private static bool TryMountTeam(CampaignSave save)
        {
            // Drop anyone on the roster who no longer exists before counting
            // anything. The whole team has to be mounted before the column rides,
            // so a dead or captured member left on the list made the target
            // unreachable forever: mounted could never equal teamSize, and the
            // "not enough riders" timeout only fired below nine, so a squad of
            // fifteen that lost one stood at the stables indefinitely.
            PruneRoster(save);
            int teamSize = save.SurveyRoster.Length;
            int required = CampaignModel.MinimumSurveyRiders;
            if (teamSize < required)
            {
                long[] refreshed = CollectRoster(keepMounted: true);
                if (refreshed.Length < required)
                {
                    Main.Notify($"可出勤的调查兵不足 {required} 人，取消本次调查。");
                    Campaign.EndSurvey(false);
                    return false;
                }
                SetRoster(save, refreshed, ControllableUnit.getControllableUnit());
                teamSize = refreshed.Length;
            }
            int present = 0, eligible = 0;
            int claimed = 0, mountedAway = 0, blocked = 0;
            var mounted = new List<Corps.Member>(teamSize);
            Actor player = ControllableUnit.getControllableUnit();
            Vector2 rally = Rally;
            float now = Main.SimulationTime;
            bool report = now >= nextAssemblyReport;
            float longestLeg = 0;
            foreach (long id in save.SurveyRoster)
            {
                Actor actor = Campaign.Find(id);
                if (actor == null) continue;
                Corps.Member member = Corps.StateOf(actor);
                if (!ReadyForMuster(member, player)) continue;
                eligible++;
                Vector2 position = actor.current_position;
                bool riding = Horses.Mounted(member);
                if (!riding && member.Horse?.Claim == member) claimed++;
                if (report && member.Horse == null && member.BlockedMounts != null)
                    foreach (float retryAt in member.BlockedMounts.Values)
                    {
                        if (now >= retryAt) continue;
                        blocked++;
                        break;
                    }
                WorldTile stand = riding ? MusterStand(member) : null;
                bool readyAtGate = stand != null && (position - (Vector2)stand.posV3).sqrMagnitude <= 9;
                if (!readyAtGate && !NearRally(position) &&
                    !(riding && ScenarioGates.Available && ScenarioGates.SameEnclosure(position, rally)))
                {
                    if (riding) mountedAway++;
                    longestLeg = Mathf.Max(longestLeg, Vector2.Distance(position, rally));
                    continue;
                }
                present++;
                if (riding && mounted.Count < teamSize) mounted.Add(member);
            }

            if (mounted.Count < required) mountQuorumSince = -1;
            else if (mountQuorumSince < 0) mountQuorumSince = now;
            // The whole planned team has to be mounted. There is no grace that
            // leaves the tail behind: cutting the roster down to whoever happened
            // to be saddled first is exactly what made the squad smaller on every
            // attempt. If somebody cannot mount, the muster waits for them.
            if (mounted.Count >= required && mounted.Count == teamSize)
            {
                var roster = new long[mounted.Count];
                for (int i = 0; i < roster.Length; i++) roster[i] = mounted[i].Id;
                SetRoster(save, roster, player);
                if (DepartureGate < 0) return MarkDeparted(save);

                formingAtGate = true;
                gateQuorumSince = -1;
                nextLineupCheck = 0;
                nextAssemblyReport = 0;
                save.MissionElapsed = 0;
                GateReady = false;
                Main.LogInfo($"AOT_SURVEY lineup riders={roster.Length} planned={teamSize} gate={DepartureGate}");
                AssemblyStatus = "全队已上马，前往城门内列队。";
                Main.Notify(AssemblyStatus);
                Campaign.Persist();
                return false;
            }

            // Only ever add replacements here, never shrink. A rider that is
            // temporarily not "eligible" (low gas on the way to the stables, a
            // scratch) must not be struck off the roster; the previous check
            // replaced the whole list whenever the ready count dipped, which is
            // the other half of why the column kept losing people before it left.
            if (eligible < teamSize)
            {
                long[] refreshed = CollectRoster(keepMounted: true, limit: Mathf.Max(required, teamSize));
                if (refreshed.Length < required)
                {
                    Main.Notify($"调查队可出征人数不足 {required} 人，本次调查取消。");
                    Campaign.EndSurvey(false);
                    return false;
                }
                if (refreshed.Length > save.SurveyRoster.Length)
                    SetRoster(save, refreshed, player);
            }

            string assemblySite = HorseLogistics.StableTile == null ? "营地集结" : "马厩集结";
            AssemblyStatus = $"{assemblySite} · 已到 {present}/{teamSize} · 已上马 {mounted.Count}/{teamSize}（至少 {required} 人）";
            if (report)
            {
                nextAssemblyReport = now + 10f;
                Main.LogInfo("AOT_SURVEY muster present=" + present + " mounted=" + mounted.Count +
                    " eligible=" + eligible + " roster=" + save.SurveyRoster.Length +
                    " claimed=" + claimed + " mountedAway=" + mountedAway + " blocked=" + blocked + " herd=" + Horses.Count +
                    " available=" + Horses.Available + " riding=" + Horses.Riding +
                    " stable=" + (HorseLogistics.StableTile != null) + " rally=" + rally);
            }
            if (mounted.Count < required && save.MissionElapsed > 240 + Mathf.Min(360, longestLeg))
            {
                Main.LogInfo($"AOT_SURVEY assembly timeout present={present} mounted={mounted.Count} eligible={eligible}");
                Main.Notify(AssemblyStatus + " · 集结超时，本次调查取消。");
                Campaign.EndSurvey(false);
            }
            return false;
        }

        private static void SetRoster(CampaignSave save, long[] roster, Actor player)
        {
            foreach (Corps.Member member in Corps.Squad)
            {
                bool selected = Array.IndexOf(roster, member.Id) >= 0;
                bool wasSelected = Array.IndexOf(save.SurveyRoster, member.Id) >= 0;
                if (!selected && !wasSelected) continue;
                if (!selected && member.Actor != player) Horses.Release(member);
                member.NextOrderCheck = 0;
            }
            save.SurveyRoster = roster;
            lineup = null;
        }

        private static bool MarkDeparted(CampaignSave save)
        {
            formingAtGate = false;
            save.SurveyDeparted = true;
            save.MissionElapsed = 0;
            GateReady = false;
            AssemblyStatus = null;
            foreach (long id in save.SurveyRoster)
            {
                Corps.Member member = Corps.StateOf(Campaign.Find(id));
                if (member != null) member.NextOrderCheck = 0;
            }
            Main.Notify($"调查兵团 {save.SurveyRoster.Length} 名骑手已出发，展开探敌队形。");
            ExpeditionBriefing.SurveyDeparted(save.SurveyRoster.Length, Campaign.Data.MissionRegion);
            Main.LogInfo($"AOT_SURVEY departed riders={save.SurveyRoster.Length} region={Campaign.Data.MissionRegion}");
            Campaign.Persist();
            return true;
        }

        private static bool TryReleaseGate(CampaignSave save)
        {
            int ring = DepartureGate;
            var mounted = new List<long>(save.SurveyRoster.Length);
            var linedUp = new List<long>(save.SurveyRoster.Length);
            Actor player = ControllableUnit.getControllableUnit();
            // Staging-ground test instead of a rigid grid slot. Assigning riders
            // to a three-by-five grid made a jam every time: the front row belongs
            // to the first roster slots, but those riders often approach from the
            // rear, so they had to push through everyone already standing in the
            // back rows. The back rows never move and the column waits forever
            // with nine of fifteen in place. What matters is being inside the wall
            // and near the gate, not standing on a particular tile.
            Vector2 gateCentre = ring < 0 ? Vector2.zero : ScenarioGates.Gate(save, ring);
            for (int slot = 0; slot < save.SurveyRoster.Length; slot++)
            {
                long id = save.SurveyRoster[slot];
                Corps.Member member = Corps.StateOf(Campaign.Find(id));
                if (!Horses.Mounted(member) || member.Actor != player && !Rideable(member)) continue;
                mounted.Add(id);
                if (ring < 0)
                {
                    linedUp.Add(id);
                    continue;
                }
                Vector2 position = member.Actor.current_position;
                // Inside the ring it is leaving by, and within the muster yard in
                // front of that gate.
                if (!ScenarioGates.Outside(save, position, ring) &&
                    (position - gateCentre).sqrMagnitude <= StageRadius * StageRadius)
                    linedUp.Add(id);
            }

            float timeLimit = GateTimeLimit(ring);
            int minimum = CampaignModel.MinimumSurveyRiders;
            float now = Main.SimulationTime;
            bool quorum = linedUp.Count >= minimum;
            if (!quorum) gateQuorumSince = -1;
            else if (gateQuorumSince < 0) gateQuorumSince = now;

            // Ready means the whole roster is lined up. Letting the gate open for
            // whoever had arrived after a grace period is what quietly cut the tail
            // off the column.
            //
            // But a rider that cannot get into the yard - spooked horse, terrain,
            // somebody else's fence - must not hold the gate shut until the mission
            // expires. After a bounded wait the rest rides out without it.
            GateReady = quorum && linedUp.Count == save.SurveyRoster.Length;
            if (!GateReady && quorum && linedUp.Count >= save.SurveyRoster.Length - 1)
            {
                if (gateLagSince < 0) gateLagSince = now;
                else if (now - gateLagSince >= GateLagPatienceSeconds) GateReady = true;
            }
            else gateLagSince = -1;
            if (ring >= 0 && now >= nextAssemblyReport)
            {
                nextAssemblyReport = now + 10;
                var pending = new System.Text.StringBuilder();
                for (int slot = 0; slot < save.SurveyRoster.Length; slot++)
                {
                    long id = save.SurveyRoster[slot];
                    if (linedUp.Contains(id)) continue;
                    Actor actor = Campaign.Find(id);
                    WorldTile stand = LineupTile(ring, slot);
                    pending.Append(id).Append('@').Append(actor?.current_position.ToString() ?? "missing")
                        .Append("->").Append(stand == null ? "no-slot" : stand.posV3.ToString()).Append(' ');
                }
                Main.LogInfo($"AOT_SURVEY gate lineup ring={ring} mounted={mounted.Count} linedUp={linedUp.Count}" +
                    $"/{save.SurveyRoster.Length} ready={GateReady} lift={ScenarioGates.Lift(ring):0.00} " +
                    $"siegeLock={SiegeEvents.LockGate(ring)} pending={pending}");
            }
            if (GateReady && (ring < 0 || ScenarioGates.ReadyToCross(ring)))
            {
                // Everyone rides out. No trimming of the tail at the last moment:
                // the gate opens for the whole roster or it waits.
                if (linedUp.Count >= save.SurveyRoster.Length) return MarkDeparted(save);
            }

            if (save.MissionElapsed > timeLimit)
            {
                var surviving = new List<long>();
                foreach (long id in save.SurveyRoster)
                {
                    Actor actor = Campaign.Find(id);
                    if (actor != null && actor.hasHealth()) surviving.Add(id);
                }
                if (!recoveringGateLineup && surviving.Count >= minimum &&
                    surviving.Count < save.SurveyRoster.Length)
                {
                    SetRoster(save, surviving.ToArray(), player);
                    recoveringGateLineup = true;
                    gateQuorumSince = -1;
                    save.MissionElapsed = Mathf.Max(0, timeLimit - GateRealignTime);
                    Campaign.Persist();
                    return false;
                }
                if (mounted.Count < minimum && !recoveringGateLineup)
                {
                    long[] refreshed = CollectRoster(keepMounted: true, limit: save.SurveyRoster.Length);
                    if (refreshed.Length >= minimum)
                    {
                        SetRoster(save, refreshed, player);
                        formingAtGate = GateReady = false;
                        recoveringGateLineup = true;
                        mountQuorumSince = gateQuorumSince = -1;
                        ResetGatePasses();
                        save.MissionElapsed = 0;
                        Campaign.Persist();
                        return false;
                    }
                }
                Main.LogInfo($"AOT_SURVEY gate timeout mounted={mounted.Count} linedUp={linedUp.Count} gate={ring}");
                Main.Notify("城门前未能集结或未能安全开门，本次调查取消。");
                Campaign.EndSurvey(false);
                return false;
            }
            AssemblyStatus = GateReady ? "调查队已列队，等候城门安全开启。" :
                $"城门前列队 · {linedUp.Count}/{save.SurveyRoster.Length} 人就位";
            return false;
        }

        private static float GateTimeLimit(int ring)
        {
            if (ring < 0) return 240;
            return 240 + Mathf.Min(600, Vector2.Distance(Rally, ScenarioGates.Gate(Campaign.Save, ring)) * 1.5f);
        }

        internal static void Withdraw(string reason)
        {
            if (!Active || Campaign.Save.SurveyWithdrawing) return;
            Campaign.Save.SurveyWithdrawing = true;
            Campaign.Save.MissionElapsed = 0;
            BeginWithdrawalRally();
            ReturnNow();
            Main.Notify(reason);
        }

        /// <summary>
        /// Open the muster step of a withdrawal.
        ///
        /// The rally is the centre of the riders still standing, pushed away
        /// from any nearby titan. Muster used to be the plain centroid, which
        /// put the whole squad on top of whatever was chasing it: a column
        /// broken at the gate regrouped at the gate, with the titans it had just
        /// run from. The point is nudged to clear ground instead, and only
        /// falls back to the centroid when nothing safe is near.
        /// </summary>
        private static void BeginWithdrawalRally()
        {
            Vector2 centre = Vector2.zero;
            int live = 0;
            foreach (Corps.Member member in Riders)
            {
                if (member.Actor == null || !member.Actor.exists || !member.Actor.isAlive()) continue;
                centre += member.Actor.current_position;
                live++;
            }
            Vector2 anchor = live > 0 ? centre / live : (Vector2)Campaign.Home;
            Vector2 safe = SafeMuster(anchor);
            rallyHome = safe;
            // Bounded: a squad that cannot close up still has to come home.
            rallyHomeUntil = Main.SimulationTime + 25f;
            rallyingHome = true;
            Main.LogInfo("AOT_SURVEY withdraw rally at=" + rallyHome + " from=" + anchor + " riders=" + live);
        }

        /// <summary>
        /// Nearest standable ground well clear of titans, searched outward from
        /// a preferred point. Returns the input when nothing better exists, so
        /// the caller always gets a usable anchor.
        /// </summary>
        private static Vector2 SafeMuster(Vector2 anchor)
        {
            const float clear = 26f;
            if (Titans.Nearest(anchor, clear) == null && ScenarioGates.SurveyGround(Tile(anchor))) return anchor;
            for (int radius = 4; radius <= 40; radius += 4)
            {
                float bearing = (anchor.x + anchor.y) * .37f;
                for (int step = 0; step < 8; step++)
                {
                    float angle = bearing + step * Mathf.PI / 4f;
                    Vector2 candidate = anchor + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                    WorldTile tile = Tile(candidate);
                    if (!ScenarioGates.SurveyGround(tile) || !ScenarioGates.SameEnclosure(anchor, candidate)) continue;
                    if (Titans.Nearest(candidate, clear) != null) continue;
                    return candidate;
                }
            }
            return anchor;
        }

        internal static void ClearWithdrawalRally()
        {
            rallyingHome = false;
            rallyHome = Vector2.zero;
            rallyHomeUntil = 0;
        }

        /// <summary>
        /// True while a withdrawing squad is still closing up. Riders are held
        /// at the rally until either the whole squad is present or the muster
        /// window runs out.
        ///
        /// The muster is abandoned early if a titan reaches the rally point. A
        /// column that keeps waiting for stragglers while a titan walks into the
        /// middle of it is worse than a column that leaves in ones and twos;
        /// this is exactly how the squad was being caught bunched up at the gate.
        /// </summary>
        internal static bool WithdrawalRallying
        {
            get
            {
                if (!rallyingHome || !Campaign.Save.SurveyWithdrawing) return false;
                if (Main.SimulationTime >= rallyHomeUntil) { rallyingHome = false; return false; }
                int live = 0, gathered = 0;
                foreach (Corps.Member member in Riders)
                {
                    if (member.Actor == null || !member.Actor.exists || !member.Actor.isAlive()) continue;
                    live++;
                    if ((member.Actor.current_position - rallyHome).sqrMagnitude <= 14 * 14) gathered++;
                }
                // Everyone in is the normal exit; an empty squad must not block.
                if (live == 0 || gathered >= live) { rallyingHome = false; return false; }
                // A titan inside the muster circle ends the gathering. The squad
                // scatters for the gate instead of standing in a knot.
                if (Titans.Nearest(rallyHome, 18) != null)
                {
                    rallyingHome = false;
                    Main.LogInfo("AOT_SURVEY withdraw rally abandoned titan near=" + rallyHome);
                    return false;
                }
                return true;
            }
        }

        internal static void ReturnNow()
        {
            detour = null;
            interception = null;
            Interceptors.Clear();
            nextUpdate = nextSightScan = nextBypass = 0;
            ridersUnavailableSince = -1;
            foreach (Corps.Member member in Corps.Squad)
            {
                if (!Includes(member.Actor)) continue;
                member.NextOrderCheck = 0;
                member.NextSurveyFieldPlan = 0;
                member.SurveyFieldLeg = null;
                if (!member.SurveyGatePass.Crossing) member.SurveyGatePass = default;
                member.SurveyGatePath.Clear();
            }
        }

        internal static bool AtHome()
        {
            bool hasSurvivor = false;
            foreach (long id in Campaign.Save.SurveyRoster)
            {
                Actor actor = Campaign.Find(id);
                if (actor == null || !actor.hasHealth()) continue;
                if (!InCamp(actor)) return false;
                hasSurvivor = true;
            }
            return hasSurvivor;
        }

        private static bool InCamp(Actor actor)
        {
            Vector2 position = actor.current_position;
            Vector2 camp = Campaign.Home;
            return !TitanGrab.Owns(actor) && (position - camp).sqrMagnitude <= 15 * 15 &&
                ScenarioGates.SameEnclosure(position, camp);
        }

        /// <summary>
        /// Dismount the returning column.
        ///
        /// Rideable survey members still in the saddle come off, and any trooper
        /// that is still linked to a horse through a stale claim is unlinked too, so
        /// nobody is left mounted after the mission ends. Called before the roster is
        /// cleared, since the roster is what identifies the returning riders.
        /// </summary>
        internal static void ReleaseReturnedMounts()
        {
            long[] roster = Campaign.Save == null ? null : Campaign.Save.SurveyRoster;
            if (roster == null) return;
            foreach (Corps.Member member in Corps.Squad)
            {
                if (Array.IndexOf(roster, member.Id) < 0) continue;
                Horses.Release(member);
                member.NextOrderCheck = 0;
                member.PatrolWaypoint = null;
                member.MarchingToWall = false;
                member.SurveyGatePass = default;
                member.SurveyFieldLeg = null;
                member.SurveyPaddockStand = null;
                member.SurveyRejoining = false;
                member.DetachedFromSurvey = false;
            }
        }

        private static void ChooseFieldCommander()
        {
            Actor commander = Commanders.Of(0);
            Corps.Member acting = null;
            foreach (Corps.Member rider in Riders)
            {
                if (rider.Flying || rider.DetachedFromSurvey || rider.SurveyRejoining || !Rideable(rider)) continue;
                if (rider.Actor == commander)
                {
                    fieldCommander = rider;
                    return;
                }
                if (acting == null || Veterans.Level(rider.Actor) > Veterans.Level(acting.Actor) ||
                    Veterans.Level(rider.Actor) == Veterans.Level(acting.Actor) && rider.Id < acting.Id)
                    acting = rider;
            }
            if (fieldCommander != null && fieldCommander != acting && Riders.Contains(fieldCommander) &&
                !fieldCommander.Flying && !fieldCommander.DetachedFromSurvey && !fieldCommander.SurveyRejoining &&
                Rideable(fieldCommander)) return;
            fieldCommander = acting;
        }

        private static bool FormationGround(Vector2 position)
        {
            if (!ScenarioGates.Available) return true;
            int front = SiegeEvents.FrontRing;
            return front < 3 && ScenarioGates.Outside(Campaign.Save, position, front) &&
                (position - ScenarioGates.Gate(Campaign.Save, front)).sqrMagnitude > 22 * 22;
        }

        private static void Plan(Vector2 center, float now)
        {
            ChooseFieldCommander();
            fieldFormation = Riders.Count >= 3 && fieldCommander != null &&
                FormationGround(fieldCommander.Actor.current_position) && !WithdrawalRallying;
            if (fieldFormation) center = fieldCommander.Actor.current_position;
            formationCenter = center;
            if (now >= nextSightScan)
            {
                nextSightScan = now + .55f;
                ObserveTitans(center);
            }

            Vector2 objective = Returning ? Campaign.Home : Campaign.Goal;
            if (!Returning && (center - objective).sqrMagnitude < 40 * 40 && now >= nextOrbit)
            {
                nextOrbit = now + 3.4f;
                orbitStep = (orbitStep + 1) & 7;
            }
            WorldTile destination = Events.SafeNear(objective, 6);
            if (destination == null) return;
            WorldTile leg = ScenarioGates.Waypoint(center, destination);
            if (leg == null) return;
            Vector2 goal = leg.posV3;
            float lookAhead = fieldFormation ? FormationLookAhead : LookAhead;
            float margin = fieldFormation ? FormationClearance : RiderClearance;
            TitanState blocker = ThreatOnRoute(center, Vector2.MoveTowards(center, goal, lookAhead), margin);
            bool keepDetour = detour != null && now < detourUntil && Sightings.Exists(LivingThreat) &&
                (center - (Vector2)detour.posV3).sqrMagnitude > 7 * 7 &&
                RouteOpen(center, detour.posV3, RiderClearance);
            if (!keepDetour)
            {
                detour = null;
                // A fresh detour decision: forget the last marker so the new leg
                // announces itself even if it happens to land near the old one.
                // Without this the twenty-tile test compared against the previous
                // mission's turn, and small course corrections went unsignalled.
                lastDetourPoint = null;
                if (blocker != null && now >= nextBypass)
                {
                    nextBypass = now + .75f;
                    float preview = Mathf.Min(lookAhead, Vector2.Distance(center, goal));
                    detour = FindBypass(center, goal, margin, 48, preview: preview);
                    if (detour == null) detour = FindBypass(center, goal, RiderClearance, 48, preview: preview);
                    if (detour == null && SevereContact(blocker))
                    {
                        Vector2 away = (center - blocker.Actor.current_position).normalized;
                        detour = FindBypass(center, center + away * 36, margin + 7, 36, escaping: true);
                    }
                    if (detour != null)
                    {
                        detourUntil = now + 9;
                        // Green means "the way ahead is clear, follow this line".
                        // It goes up the moment the column actually commits to a
                        // detour, and only when the chosen ground is somewhere new:
                        // re-evaluating every 0.75 s would otherwise spam a marker
                        // for the same bend in the road.
                        //
                        // Fired from a rider, not from the chosen tile: the marker
                        // has to read as somebody in the column signalling, and a
                        // rocket standing alone on empty ground looks like a bug.
                        if (lastDetourPoint == null ||
                            ((Vector2)detour.posV3 - (Vector2)lastDetourPoint.posV3).sqrMagnitude > 20f * 20f)
                        {
                            lastDetourPoint = detour;
                            Corps.Member signaller = DetourShooter(out Vector2 flareFrom);
                            if (signaller != null)
                            {
                                SurveyFlare.Raise(SurveyFlare.Kind.Green, flareFrom, SpotterRole(signaller), 0);
                                Main.LogInfo("AOT_FLARE Green detour shooter=" + signaller.Id +
                                    " from=" + flareFrom + " to=" + (Vector2)detour.posV3);
                            }
                        }
                        Main.LogInfo("AOT_SURVEY detour commander=" + fieldCommander?.Id + " titan=" + blocker.Id +
                            " to=" + (Vector2)detour.posV3);
                    }
                }
            }
            // A withdrawal clears its pursuit instead of outrunning it: if a titan
            // is chasing, send the rearguard even when a detour route exists. The
            // gate stays shut until the chase is dead, and riding away from a live
            // chase while the gate refuses to open simply pinned the column
            // outside with the titans behind it.
            TitanState engage;
            if (Campaign.Save.SurveyWithdrawing)
            {
                engage = blocker ?? ThreatBeside(center, PursuitRange);
                // The gate itself may be the only thing in the way. When the column
                // has reached the walls and something is sitting on the gate mouth,
                // send riders at it: every other rule would have them stand in a
                // queue waiting for it to wander off.
                if (engage == null && ScenarioGates.Available)
                {
                    int ring = DepartureGate >= 0 ? DepartureGate : 0;
                    WorldTile gateTile = World.world.GetTile(
                        Mathf.RoundToInt(ScenarioGates.Gate(Campaign.Save, ring).x),
                        Mathf.RoundToInt(ScenarioGates.Gate(Campaign.Save, ring).y));
                    TitanState gateTitan = ThreatBeside(ScenarioGates.Gate(Campaign.Save, ring), GateClearRange);
                    if (gateTitan != null && gateTile != null) engage = gateTitan;
                }
            }
            else
            {
                // Having a detour is not the same as being safe. A titan already
                // running at the column will reach it before the turn completes,
                // and a charge through the formation scatters it. Meet that one
                // head-on with the riders on its side; everything else stays the
                // old rule of riding around it if a route exists.
                //
                // A titan in the column's wake is checked separately: the route scan
                // only looks along the planned heading, so anything closing from
                // behind was structurally invisible, no matter how close it got.
                TitanState charging = ChargingThreat(center) ?? PursuingThreat(center);
                engage = charging ?? (detour == null &&
                    GroundLegOpen(center, Vector2.MoveTowards(center, goal, 8)) ? blocker : null);
            }
            // When the threat cannot be ridden around, hold the formation and meet
            // it: send the riders on that side. A charge through the column breaks
            // the shape, and a broken column is how a withdrawal turns into a rout.
            // Only when titans are closing from every quarter does the formation
            // stop being worth holding.
            if (engage != null) engage = ChargeToMeet(center, engage, now);
            UpdateInterception(engage);
            Vector2 direction = (detour == null ? goal : (Vector2)detour.posV3) - center;
            if (direction.sqrMagnitude <= 4) return;
            Vector2 wanted = direction.normalized;
            heading = Vector2.Lerp(heading, wanted, .45f);
            heading = heading.sqrMagnitude < .01f ? wanted : heading.normalized;
            if (!fieldFormation) return;
            // Tuck the wing that would ride into water or an obstacle. Keep
            // the same formation slots so riders spread out again automatically.
            Vector2 side = new Vector2(-heading.y, heading.x);
            Vector2 forward = Vector2.MoveTowards(center, detour == null ? goal : detour.posV3, 12);
            bool openWings = GroundLegOpen(forward, forward + side * 15) &&
                GroundLegOpen(forward, forward - side * 15) &&
                ThreatOnRoute(center, forward, FormationClearance) == null;
            formationWidth = Mathf.MoveTowards(formationWidth, openWings ? 1f : .4f, .2f);
        }

        private static void ObserveTitans(Vector2 center)
        {
            Sightings.Clear();
            TitanState contact = null;
            var signalPoint = center;
            Corps.Member spotter = null;
            float bestDistance = float.PositiveInfinity;
            int priority = 0, cluster = 0;
            float lookSq = SightRange * SightRange;
            foreach (TitanState titan in Titans.Active)
            {
                if (!LivingThreat(titan)) continue;
                Vector2 enemy = titan.Actor.current_position;
                foreach (Corps.Member scout in Riders)
                {
                    if (scout.Flying || scout.DetachedFromSurvey) continue;
                    Vector2 position = scout.Actor.current_position;
                    if ((position - enemy).sqrMagnitude > lookSq || ScenarioGates.Separates(position, enemy) ||
                        !Titans.ClearStrike(position, enemy)) continue;
                    Sightings.Add(titan);
                    break;
                }
            }
            foreach (TitanState titan in Sightings)
            {
                Vector2 enemy = titan.Actor.current_position;
                // Count the cluster only within the range that actually threatens
                // the column. With the sighting radius widened, counting every
                // titan within thirty tiles of each other made a scattered field
                // read as a massed attack and kept raising red warnings for
                // ordinary titans that the squad should simply have fought.
                int group = 0;
                foreach (TitanState other in Sightings)
                {
                    if ((other.Actor.current_position - enemy).sqrMagnitude > 30 * 30) continue;
                    if ((other.Actor.current_position - center).sqrMagnitude > ClusterAlarmRange * ClusterAlarmRange) continue;
                    group++;
                }
                // Rank the sighting explicitly rather than casting the colour enum.
                // The enum's numeric order put Red above Black, so as soon as any
                // ordinary titan was in view the abnormal report was suppressed and
                // the black rocket essentially never appeared.
                int severity = SurveyFlare.Kind.Black == SurveyFlare.Classify(titan, group) ? 2 : 1;
                foreach (Corps.Member scout in Riders)
                {
                    if (scout.Flying || scout.DetachedFromSurvey) continue;
                    Vector2 position = scout.Actor.current_position;
                    float distance = (position - enemy).sqrMagnitude;
                    if (distance > lookSq || severity == priority && distance >= bestDistance ||
                        ScenarioGates.Separates(position, enemy) || !Titans.ClearStrike(position, enemy)) continue;
                    contact = titan;
                    spotter = scout;
                    signalPoint = position;
                    bestDistance = distance;
                    priority = severity;
                    cluster = group;
                }
            }
            RaiseFlare(contact, cluster, signalPoint, SpotterRole(spotter));
        }

        private static Vector2 Direction(float angle) => new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));

        /// <summary>
        /// A walkable tile at the rally point, or the rally tile itself when no
        /// safe neighbour exists. Callers use this as the never-null fallback:
        /// a rider always has an order, even if it is only "stand at the camp".
        /// </summary>
        internal static WorldTile RallyTile()
        {
            Vector2 rally = Rally;
            WorldTile tile = Events.SafeNear(rally, 6);
            return tile ?? World.world.GetTile(Mathf.RoundToInt(rally.x), Mathf.RoundToInt(rally.y));
        }

        /// <summary>
        /// Grade the current sighting and launch a flare when the vocabulary
        /// calls for one. <paramref name="at"/> is the observer's position, so
        /// the smoke rises where the titan was actually seen.
        /// </summary>
        private static void RaiseFlare(TitanState nearest, int cluster, Vector2 at, string origin)
        {
            if (nearest != null)
            {
                // A live sighting re-arms the all-clear latch: the next time the
                // sky goes quiet the commander will send a fresh green.
                clearedContact = false;
                sightedThisPass = true;
                SurveyFlare.Kind kind = SurveyFlare.Classify(nearest, cluster);
                if (SurveyFlare.Raise(kind, at, origin, nearest.Id))
                    Main.LogInfo("AOT_FLARE " + kind + " from=" + origin + " at=" + at + " cluster=" + cluster);
                return;
            }
            // No contact: the commander calls the all-clear. A rocket has to come
            // from a person, so this only fires when there is a real rider to fire
            // it - falling back to the formation centre put green smoke over empty
            // grass with nobody standing there.
            if (!SurveyFlare.Alarm && sightedThisPass && !clearedContact &&
                AllClearShooter(out Corps.Member shooter, out Vector2 from))
            {
                clearedContact = true;
                SurveyFlare.Raise(SurveyFlare.Kind.Green, from, SpotterRole(shooter), 0);
                Main.LogInfo("AOT_FLARE Green shooter=" + shooter.Id + " at=" + from);
            }
        }

        /// <summary>
        /// Pick the rider that fires a route marker: the one nearest the head of
        /// the column, so the smoke appears where the turn is being made.
        /// </summary>
        private static Corps.Member DetourShooter(out Vector2 from)
        {
            from = Vector2.zero;
            Corps.Member best = null;
            float bestGap = float.PositiveInfinity;
            foreach (Corps.Member rider in Riders)
            {
                if (rider.Actor == null || !rider.Actor.exists || !rider.Actor.isAlive()) continue;
                if (rider.Flying || rider.DetachedFromSurvey) continue;
                if (!ScenarioGates.SurveyGround(Tile(rider.Actor.current_position))) continue;
                float gap = (rider.Actor.current_position - formationCenter).sqrMagnitude;
                if (gap >= bestGap) continue;
                bestGap = gap;
                best = rider;
            }
            if (best == null) return null;
            from = best.Actor.current_position;
            return best;
        }

        /// <summary>
        /// Pick a live rider to fire the all-clear, preferring the commander.
        ///
        /// Returns false when nobody is in a position to raise a rocket, in which
        /// case no signal goes up at all - an unattended plume is worse than a
        /// missing one, because it marks ground the player thinks someone is on.
        /// </summary>
        private static bool AllClearShooter(out Corps.Member shooter, out Vector2 from)
        {
            shooter = null;
            from = Vector2.zero;
            Corps.Member best = null;
            float bestGap = float.PositiveInfinity;
            Vector2 centre = fieldCommander != null
                ? fieldCommander.Actor.current_position : formationCenter;
            foreach (Corps.Member rider in Riders)
            {
                if (rider.Actor == null || !rider.Actor.exists || !rider.Actor.isAlive()) continue;
                if (rider.Flying || rider.DetachedFromSurvey) continue;
                if (!ScenarioGates.SurveyGround(Tile(rider.Actor.current_position))) continue;
                float gap = (rider.Actor.current_position - centre).sqrMagnitude;
                if (rider == fieldCommander) { best = rider; break; }
                if (gap >= bestGap) continue;
                bestGap = gap;
                best = rider;
            }
            if (best == null) return false;
            shooter = best;
            from = best.Actor.current_position;
            return true;
        }

        private static bool LivingThreat(TitanState titan) =>
            Titans.Valid(titan) && titan.Actor.hasHealth() && Titans.Hostile(titan.Actor);

        /// <summary>
        /// Cap on riders sent after a single blocking titan at once.
        ///
        /// A long-range formation does not commit the whole column to one
        /// titan: two or three peel off, kill it, and rejoin. Committing
        /// everyone looked like the squad abandoning the mission, and it also
        /// let a single titan pin the entire expedition.
        /// </summary>
        private const int InterceptSquad = 3;

        /// <summary>Riders currently detached to clear a blocker.</summary>
        private static readonly System.Collections.Generic.List<Corps.Member> Detached =
            new System.Collections.Generic.List<Corps.Member>();

        private static readonly List<Corps.Member> Interceptors = new List<Corps.Member>();

        private static void ResetInterception()
        {
            foreach (Corps.Member rider in Detached) rider.DetachedFromSurvey = false;
            Detached.Clear();
            Interceptors.Clear();
            interception = null;
        }

        private static void UpdateInterception(TitanState blocker)
        {
            for (int i = Detached.Count - 1; i >= 0; i--)
            {
                Corps.Member rider = Detached[i];
                if (rider.Flying && Riders.Contains(rider)) continue;
                rider.DetachedFromSurvey = false;
                Detached.RemoveAt(i);
            }
            if (blocker != interception) Interceptors.Clear();
            // A withdrawing column commits to the fight rather than trying to
            // outrun it. `CanEngageBlocker` refuses whole classes of contact -
            // armoured, colossal, steam, a pack of three - which is right for a
            // scouting screen that can still ride around them, but during a
            // withdrawal the gate will not open until the pursuit is dead. Skipping
            // the fight left the column pinned outside with nothing sending anyone,
            // so the hold and the refusal cancelled each other out.
            bool mustFight = Campaign.Save.SurveyWithdrawing;
            if (!mustFight && !CanEngageBlocker(blocker)) blocker = null;
            // Do not abandon a target that is already being worked on just because
            // the chase scan picked a different one this tick. Clearing the squad on
            // every switch dropped the riders mid-flight and started them over, so
            // a pursuit with two titans in it never got finished: each tick bounced
            // the rearguard between targets.
            if (blocker == null && interception != null && LivingThreat(interception) &&
                (interception.Actor.current_position - formationCenter).sqrMagnitude <=
                    (PursuitRange + 20f) * (PursuitRange + 20f))
                blocker = interception;
            interception = blocker;
            if (blocker == null)
            {
                Interceptors.Clear();
                return;
            }

            Interceptors.RemoveAll(rider => !rider.DetachedFromSurvey && !CanSend(rider, blocker));
            // A retreating column sends a party sized to the pursuit: one rider
            // for each titan chasing it, capped so the column cannot be stripped
            // bare. The old flat limit of three was a scouting-screen number, and
            // it left three men trying to hold off a whole pack while everyone
            // else rode for the gate, which is how the rearguard was lost.
            int pursuers = Mathf.Max(1, PursuerCount(blocker));
            bool retreating = Campaign.Save.SurveyWithdrawing;
            int cap = retreating ? Mathf.Max(2, Mathf.CeilToInt(Riders.Count * .5f)) : InterceptSquad;
            int limit = Riders.Count <= 2 ? Riders.Count : Mathf.Min(Mathf.Max(pursuers, InterceptSquad), cap);
            if (limit > Riders.Count - 1) limit = Mathf.Max(1, Riders.Count - 1);
            int committed = Interceptors.Count;
            foreach (Corps.Member rider in Detached)
                if (!Interceptors.Contains(rider)) committed++;
            // Diagnostics for the case that matters: an order was decided but no
            // rider could take it, which is invisible from the outside.
            if (committed < limit && Main.SimulationTime >= nextInterceptReport)
            {
                nextInterceptReport = Main.SimulationTime + 4f;
                int eligible = 0, inRange = 0, reachable = 0;
                foreach (Corps.Member rider in Riders)
                {
                    if (!CanSend(rider, blocker)) continue;
                    eligible++;
                    if ((rider.Actor.current_position - blocker.Actor.current_position).sqrMagnitude <= 42 * 42) inRange++;
                    if (CanApproach(rider.Actor.current_position, blocker)) reachable++;
                }
                Main.LogInfo($"AOT_SURVEY intercept_wait titan={blocker.Id} limit={limit} committed={committed}" +
                    $" riders={Riders.Count} eligible={eligible} inRange={inRange} reachable={reachable}" +
                    $" dist={(blocker.Actor.current_position - formationCenter).magnitude:0.0}");
            }
            while (committed < limit)
            {
                Corps.Member nearest = null;
                float best = float.PositiveInfinity;
                foreach (Corps.Member rider in Riders)
                {
                    if (Interceptors.Contains(rider) || !CanSend(rider, blocker)) continue;
                    float distance = (rider.Actor.current_position - blocker.Actor.current_position).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    nearest = rider;
                }
                if (nearest == null) break;
                Interceptors.Add(nearest);
                committed++;
                nearest.SurveyFieldLeg = null;
                nearest.NextOrderCheck = 0;
                Main.LogInfo($"AOT_SURVEY intercept rider={nearest.Id} titan={blocker.Id}");
            }
        }

        /// <summary>Rate limit for the "no rider could take the order" diagnostic.</summary>
        private static float nextInterceptReport;

        /// <summary>
        /// How many titans are actually chasing the column right now. Used to size
        /// the rearguard: a party that is outnumbered from the start is not a
        /// rearguard, it is a casualty list.
        /// </summary>
        private static int PursuerCount(TitanState blocker)
        {
            if (blocker == null) return 1;
            Vector2 point = blocker.Actor.current_position;
            int count = 0;
            foreach (TitanState titan in Titans.Active)
            {
                if (!LivingThreat(titan)) continue;
                if ((titan.Actor.current_position - point).sqrMagnitude > PursuitRange * PursuitRange) continue;
                if (++count >= 8) break;
            }
            return Mathf.Max(1, count);
        }

        private static bool CanSend(Corps.Member member, TitanState blocker) =>
            Riders.Contains(member) && (Riders.Count <= 2 || member != fieldCommander) &&
            !member.Flying && !member.SurveyRejoining && !member.SurveyGatePass.Active &&
            !member.DetachedFromSurvey && Rideable(member) && Corps.CanLaunchSurveyIntercept(member) &&
            // Reach is measured to the flight range the ODM gear can cover, not to
            // 42 tiles from the titan. The old figure was a scouting-screen number;
            // against a pursuit it refused every rider in a column that had already
            // ridden on, which is exactly when a rearguard is needed.
            (member.Actor.current_position - blocker.Actor.current_position).sqrMagnitude <=
                (PursuitRange + 20f) * (PursuitRange + 20f) &&
            CanApproach(member.Actor.current_position, blocker);

        internal static TitanState InterceptionOrder(Corps.Member member) =>
            Interceptors.Contains(member) && LivingThreat(interception) ? interception : null;

        internal static void NoteDetached(Corps.Member member)
        {
            if (!Detached.Contains(member)) Detached.Add(member);
        }

        /// <summary>
        /// Where the column currently is. A rider that finished its detachment
        /// flies here instead of heading for the camp, so the squad reforms
        /// instead of trickling home one at a time.
        /// </summary>
        internal static Vector2 FormationAnchor => formationCenter;

        internal static void ReleaseDetached(Corps.Member member)
        {
            Detached.Remove(member);
            Interceptors.Remove(member);
        }

        private static bool Distracted(TitanState titan)
        {
            if (titan.Prey == null || Detached.Count == 0 || SevereContact(titan)) return false;
            foreach (Corps.Member rider in Detached)
                if (rider.Actor == titan.Prey && rider.Flying && rider.TargetId == titan.Id) return true;
            return false;
        }

        internal static bool CanIntercept(Corps.Member member, TitanState titan, bool engaged = false)
        {
            if (!CanApproach(member.Actor.current_position, titan)) return false;
            Vector2 from = member.Actor.current_position;
            float range = engaged ? InterceptRange + 6 : InterceptRange;
            return (titan.Actor.current_position - from).sqrMagnitude <= range * range;
        }

        private static bool CanApproach(Vector2 from, TitanState titan)
        {
            if (titan == null || !LivingThreat(titan) || CorpsOrders.SteamActive(titan)) return false;
            Vector2 enemy = titan.Actor.current_position;
            return !ScenarioGates.Separates(from, enemy) && Titans.ClearStrike(from, enemy);
        }

        private static TitanState ThreatOnRoute(Vector2 from, Vector2 to, float margin)
        {
            TitanState closest = null;
            float best = float.PositiveInfinity;
            Vector2 line = to - from;
            foreach (TitanState titan in Sightings)
            {
                if (!LivingThreat(titan)) continue;
                Vector2 enemy = titan.Actor.current_position;
                if (ScenarioGates.Separates(from, enemy)) continue;
                float limit = Distracted(titan) ? 14f : margin + (titan.Abnormal ? 4 : titan.Colossal ? 9 : 0);
                Vector2 offset = enemy - from;
                float projection = line.sqrMagnitude < .01f ? 0 :
                    Mathf.Clamp01(Vector2.Dot(offset, line) / line.sqrMagnitude);
                if ((offset - line * projection).sqrMagnitude >= limit * limit) continue;
                // Permit an escape that starts beside an enemy and opens distance.
                if (offset.sqrMagnitude < limit * limit && Vector2.Dot(line, offset) <= 0 &&
                    (enemy - to).sqrMagnitude >= limit * limit) continue;
                if (offset.sqrMagnitude < best) { best = offset.sqrMagnitude; closest = titan; }
            }
            return closest;
        }

        private static WorldTile Tile(Vector2 point) =>
            World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        private static bool RouteOpen(Vector2 from, Vector2 to, float margin) =>
            ThreatOnRoute(from, to, margin) == null && GroundLegOpen(from, to);

        internal static bool GroundLegOpen(Vector2 from, Vector2 to)
        {
            if (!ScenarioGates.SameEnclosure(from, to)) return false;
            WorldTile start = Tile(from);
            int enclosure = ScenarioGates.Enclosure(start);
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) * 4));
            for (int i = 1; i <= steps; i++)
            {
                WorldTile tile = Tile(Vector2.Lerp(from, to, (float)i / steps));
                if (tile != start && (!ScenarioGates.SurveyGround(tile) ||
                    ScenarioGates.Enclosure(tile) != enclosure)) return false;
            }
            return true;
        }

        private static WorldTile FindBypass(Vector2 from, Vector2 goal, float margin, int reach, bool escaping = false,
            float preview = 0)
        {
            Vector2 delta = goal - from;
            Vector2 forward = delta.normalized;
            float initialDistance = delta.magnitude;
            float bearing = Mathf.Atan2(delta.y, delta.x);

            for (int length = reach; length >= 12; length -= 12)
            for (int attempt = 0; attempt <= 6; attempt++)
            {
                int turn = (attempt + 1) / 2 * (attempt % 2 == 0 ? 1 : -1);
                WorldTile tile = Tile(from + Direction(bearing + turn * Mathf.PI / 6) * length);
                if (!ScenarioGates.SurveyGround(tile)) continue;
                Vector2 point = tile.posV3;
                float distance = Vector2.Distance(goal, point);
                if (!GroundLegOpen(from, point)) continue;
                // A sideways leg only helps if it opens a second leg past the blocker.
                // This keeps riders from bouncing back and forth across a dead end.
                if (!escaping && initialDistance - distance < 2)
                {
                    Vector2 onward = Vector2.MoveTowards(point, goal, reach);
                    if (Vector2.Dot(onward - from, forward) < 4 || !GroundLegOpen(point, onward))
                        continue;
                }
                // The short walking leg must also turn far enough to avoid
                // the contact ahead, or the squad will keep following it.
                Vector2 projected = preview > length ? from + (point - from).normalized * preview : point;
                if (ThreatOnRoute(from, projected, margin) != null) continue;
                return tile;
            }
            return null;
        }

        internal static WorldTile ApproachBlocker(Corps.Member member, TitanState titan)
        {
            Vector2 from = member.Actor.current_position;
            if (!CanApproach(from, titan)) return null;
            Vector2 enemy = titan.Actor.current_position;

            // Close just far enough to get an anchor in range, in short verified legs.
            float distance = Vector2.Distance(from, enemy);
            float standOff = Mathf.Min(InterceptRange - 4, Main.Options.HookRange * .5f);
            float advance = Mathf.Min(12, distance - standOff);
            if (advance < 2) return null;
            WorldTile approach = Tile(Vector2.MoveTowards(from, enemy, advance));
            return approach != null && GroundLegOpen(from, approach.posV3) ? approach : null;
        }

        internal static Vector2 Duty(Actor actor = null)
        {
            // A withdrawal holds the squad at a rally point until it is gathered
            // and only then marches it home, so the order is "close up", not
            // "everyone run for the gate".
            if (WithdrawalRallying) return rallyHome;
            if (!Assembling) return Returning ? Campaign.Home : Campaign.Goal;
            WorldTile slot = actor == null ? null : LineupTile(actor);
            return slot == null ? Rally : (Vector2)slot.posV3;
        }

        private static WorldTile LineupTile(Actor actor)
        {
            if (!formingAtGate) return null;
            int ring = DepartureGate;
            int slot = Array.IndexOf(Campaign.Save.SurveyRoster, actor.id);
            return ring >= 0 && slot >= 0 ? LineupTile(ring, slot) : null;
        }

        internal static WorldTile MusterStand(Corps.Member member)
        {
            int ring = DepartureGate;
            int slot = Array.IndexOf(Campaign.Save.SurveyRoster, member.Id);
            if (ring < 0 || slot < 0) return null;
            WorldTile stand = LineupTile(ring, slot);
            return stand != null && ScenarioGates.SameEnclosure(member.Actor.current_position, stand.posV3) ? stand : null;
        }

        internal static WorldTile PaddockStand(Corps.Member member)
        {
            Vector2 rally = Rally;
            long[] roster = Campaign.Save.SurveyRoster;
            int slot = Array.IndexOf(roster, member.Id);
            if (slot < 0 || !ScenarioGates.Available ||
                (member.Actor.current_position - rally).sqrMagnitude > 26 * 26 ||
                !ScenarioGates.SameEnclosure(member.Actor.current_position, rally)) return null;

            bool Open(WorldTile tile) => ScenarioGates.SurveyGround(tile) &&
                ScenarioGates.SameEnclosure(rally, tile.posV3) &&
                Corps.SurveySpaceOpen(member.Actor, tile.posV3, tile.posV3);

            if (Open(member.SurveyPaddockStand)) return member.SurveyPaddockStand;
            Vector2 ideal = rally + Direction(2 * Mathf.PI * slot / roster.Length) * 13;
            WorldTile best = null;
            float bestDistance = float.PositiveInfinity;
            int centerX = Mathf.FloorToInt(ideal.x), centerY = Mathf.FloorToInt(ideal.y);
            for (int x = centerX - 5; x <= centerX + 5; x++)
            for (int y = centerY - 5; y <= centerY + 5; y++)
            {
                WorldTile tile = World.world.GetTile(x, y);
                if (!Open(tile)) continue;
                Vector2 position = tile.posV3;
                float distance = (position - ideal).sqrMagnitude;
                if (distance >= bestDistance || (position - rally).sqrMagnitude < 8 * 8) continue;
                bool reserved = Corps.Squad.Exists(other => other != member && other.SurveyPaddockStand == tile &&
                    Includes(other.Actor) && Horses.Mounted(other));
                if (reserved) continue;
                best = tile;
                bestDistance = distance;
            }
            return member.SurveyPaddockStand = best;
        }

        /// <summary>
        /// A standable tile just inside the departure gate.
        ///
        /// Used as the last fallback when neither a staging square nor a roster
        /// slot could be placed. Being near the right gate always counts as mustered
        /// - the gathering test measures distance to the gate, not to a square.
        /// </summary>
        private static WorldTile GateApproachTile(int ring)
        {
            if (ring < 0) return RallyTile();
            Vector2 gate = ScenarioGates.Gate(Campaign.Save, ring);
            for (int depth = 7; depth <= 22; depth += 3)
            for (int offset = 0; offset <= 8; offset++)
            {
                for (int side = 0; side < 2; side++)
                {
                    int x = Mathf.RoundToInt(gate.x) + (side == 0 ? offset : -offset);
                    WorldTile tile = World.world.GetTile(x, Mathf.RoundToInt(gate.y) + depth);
                    if (tile == null) continue;
                    if (!ScenarioGates.SurveyGround(tile)) continue;
                    if (ScenarioGates.Outside(Campaign.Save, tile.posV3, ring)) continue;
                    return tile;
                }
            }
            return RallyTile();
        }

        private static WorldTile LineupTile(int ring, int slot)
        {
            ScenarioGates.GateLineup plan = LineupPlan(ring);
            return ScenarioGates.SurveyGround(plan.Slots[slot]) ? plan.Slots[slot] : null;
        }

        /// <summary>
        /// A staging square for one rider: three abreast, ranks stacked away from
        /// the gate.
        ///
        /// Three per rank is the formation the column rides in, so it is also what
        /// the muster should look like. The rank is chosen from how deep the rider
        /// already is, so nobody crosses a rank it is not already in front of -
        /// assigning ranks by roster order was what jammed the gate before, because
        /// the front rank belonged to troopers approaching from the rear.
        /// </summary>
        private static WorldTile StagingTile(int ring, Corps.Member member)
        {
            Vector2 gate = ScenarioGates.Gate(Campaign.Save, ring);
            Vector2 position = member.Actor.current_position;
            if (member.SurveyPaddockStand is WorldTile held && ScenarioGates.SurveyGround(held) &&
                Corps.SurveySpaceOpen(member.Actor, held.posV3, held.posV3) &&
                ((Vector2)held.posV3 - gate).sqrMagnitude <= StageRadius * StageRadius)
                return held;

            // Ranks start a little inside the gate and stack back in four-tile
            // steps. A rider already deep in the yard keeps a deep rank; one close
            // to the gate takes the front.
            float depth = position.y - gate.y;
            int rank = Mathf.Clamp(Mathf.RoundToInt((depth - 7f) / 4f), 0, 6);
            // Three lanes, four tiles apart, centred on the gate.
            float side = position.x - gate.x;
            int lane = Mathf.Clamp(Mathf.RoundToInt(side / 4f), -1, 1);
            // Prefer a lane this rider is not already queued behind. Three riders
            // nose to tail on the same heading cannot pass each other, which is
            // exactly how the last few wedged inside the gate: each kept the lane
            // it approached on and the one in front never moved.
            int[] laneOrder = LaneOrder(lane);
            for (int spread = 0; spread <= 8; spread++)
            {
                // Push later attempts further back, but try every lane before
                // dropping a rank: a wider rank is better than a longer column.
                // Capped at rank five: the gathering test measures distance to the
                // gate, so a rank assigned past the yard would never count.
                int row = Mathf.Clamp(rank + spread / 3, 0, 5);
                for (int order = 0; order < laneOrder.Length; order++)
                {
                    int currentLane = laneOrder[order];
                    Vector2 candidate = new Vector2(gate.x + currentLane * 4f, gate.y + (7f + row * 4f));
                    WorldTile tile = Tile(candidate);
                    if (tile == null) continue;
                    if (!ScenarioGates.SurveyGround(tile)) continue;
                    if (ScenarioGates.Outside(Campaign.Save, tile.posV3, ring)) continue;
                    if (!Corps.SurveySpaceOpen(member.Actor, tile.posV3, tile.posV3)) continue;
                    // One rider per square: a rank is three wide, not a pile.
                    bool taken = Corps.Squad.Exists(other => other != member &&
                        other.SurveyPaddockStand == tile && Includes(other.Actor) && Horses.Mounted(other));
                    if (taken) continue;
                    return member.SurveyPaddockStand = tile;
                }
            }
            return member.SurveyPaddockStand = null;
        }

        /// <summary>
        /// Lane preference: the rider's own lane first, then the two others, so a
        /// rider that cannot take its natural column still has somewhere to stand
        /// without queueing behind the trooper in front of it.
        /// </summary>
        private static int[] LaneOrder(int lane)
        {
            switch (lane)
            {
                case -1: return LaneOrderLeft;
                case 0: return LaneOrderCentre;
                default: return LaneOrderRight;
            }
        }

        private static readonly int[] LaneOrderLeft = { -1, 1, 0 };
        private static readonly int[] LaneOrderCentre = { 0, 1, -1 };
        private static readonly int[] LaneOrderRight = { 1, -1, 0 };

        private static ScenarioGates.GateLineup LineupPlan(int ring)
        {
            int size = Campaign.Save.SurveyRoster.Length;
            if (lineup == null || lineupRing != ring || lineup.Slots.Length != size ||
                Main.SimulationTime >= nextLineupCheck && Array.Exists(lineup.Slots, tile => tile == null ||
                    !Corps.SurveySpaceOpen(null, tile.posV3, tile.posV3, ignoreRiders: true)) ||
                Array.Exists(lineup.Slots, tile => tile != null && !ScenarioGates.SurveyGround(tile)))
            {
                lineup = ScenarioGates.SurveyLineup(ring, size);
                lineupRing = ring;
                nextLineupCheck = Main.SimulationTime + 4;
            }
            return lineup;
        }

        private static void ResetGatePasses()
        {
            gateQuorumSince = -1f;
            foreach (Corps.Member member in Corps.Squad)
            {
                member.SurveyGatePass = default;
                member.SurveyGatePath.Clear();
                member.SurveyGateTarget = null;
                member.SurveyFieldLeg = null;
                member.SurveyPaddockStand = null;
                member.NextSurveyFieldPlan = 0;
                member.NextSurveyCrowdPath = 0;
                member.SurveyRidePace = 1f;
                member.SurveyRejoining = false;
                member.SurveyMovedAt = float.NegativeInfinity;
                member.SurveyRouteBlocked = false;
                member.BlockedMounts = null;
            }
        }

        private static WorldTile GateLeg(Corps.Member member, WorldTile destination, out bool waiting) =>
            ScenarioGates.SurveyWaypoint(member, destination, out waiting);

        // Keep approaches and landings distinct while a row is crossing.
        internal static bool GateLandingReserved(Corps.Member member, int ring, WorldTile tile)
        {
            foreach (Corps.Member other in Corps.Squad)
            {
                if (other == member || !GateParticipant(other, ring)) continue;
                var pass = other.SurveyGatePass;
                if (pass.Entry == tile || pass.Exit == tile) return true;
            }
            return false;
        }

        private static bool GateParticipant(Corps.Member member, int ring) =>
            member != null && member.SurveyGatePass.Active && member.SurveyGatePass.Ring == ring &&
            Includes(member.Actor) && !member.Flying &&
            CorpsOrders.Autonomous(member, ControllableUnit.getControllableUnit());

        internal static bool SurveyLaneFree(Corps.Member member, int ring, bool fromInside, int x, int capacity)
        {
            int lanes = 0;
            foreach (Corps.Member other in Corps.Squad)
            {
                if (other == member || !GateParticipant(other, ring)) continue;
                var pass = other.SurveyGatePass;
                if (pass.Exit == null || pass.Entry == null ||
                    pass.Crossing && ScenarioGates.ClearedSurveyGate(Campaign.Save, other.Actor.current_position, pass)) continue;
                // Let approaching lanes run in parallel, with a gap between
                // horses. Opposing traffic waits off the road until they clear.
                // The gap is one tile, not two: at two a seven tile portal could
                // only carry two riders abreast no matter how many lanes the
                // search offered, so the column still filed out one pair at a time.
                if (pass.FromInside != fromInside || Mathf.Abs(pass.Entry.x - x) < 1 || ++lanes >= capacity)
                    return false;
            }
            return true;
        }

        internal static bool CanFormGateRow(Corps.Member member, int ring, bool fromInside)
        {
            Vector2 gate = ScenarioGates.Gate(Campaign.Save, ring);
            Actor player = ControllableUnit.getControllableUnit();
            bool approaching = false;
            foreach (Corps.Member other in Corps.Squad)
            {
                if (other == member || !Includes(other.Actor) || other.Flying ||
                    !CorpsOrders.Autonomous(other, player)) continue;
                Vector2 position = other.Actor.current_position;
                if ((position - gate).sqrMagnitude > 17 * 17) continue;
                var pass = other.SurveyGatePass;
                if (pass.Active && pass.Ring == ring && pass.FromInside == fromInside && pass.Exit != null &&
                    (pass.Crossing && !ScenarioGates.ClearedSurveyGate(Campaign.Save, position, pass) ||
                    !pass.Crossing && ScenarioGates.AtSurveyLaneEntry(position, pass.Entry)))
                    return false;
                if (ScenarioGates.Outside(Campaign.Save, position, ring) == fromInside) continue;
                if (!pass.Active || pass.Ring == ring && pass.FromInside == fromInside) approaching = true;
            }
            return approaching;
        }

        internal static float MountedPace(Corps.Member rider, Vector2 from, Vector2 goal)
        {
            float remaining = Vector2.Distance(from, goal);
            Vector2 direction = (goal - from).normalized;
            float pace = 1f;
            int ring = rider.SurveyGatePass.Active ? rider.SurveyGatePass.Ring :
                Assembling && !Mounting ? DepartureGate : -1;
            if (ring >= 0)
            {
                float toGate = Vector2.Distance(from, ScenarioGates.Gate(Campaign.Save, ring));
                pace = rider.SurveyGatePass.Crossing ? .72f : Mathf.Lerp(.66f, 1f, Mathf.InverseLerp(8f, 21f, toGate));
            }
            else if (Assembling || WithdrawalRallying)
                pace = Mathf.Lerp(.6f, 1f, Mathf.InverseLerp(3f, 18f, remaining));
            else if (Riders.Count > 1 && ScenarioGates.SameEnclosure(from, formationCenter))
            {
                // Leaders ease off while stragglers close the gap.
                float lead = Vector2.Dot(from - formationCenter, direction);
                pace = Mathf.Lerp(.78f, 1.16f, Mathf.InverseLerp(20f, -22f, lead));
            }

            if (fieldFormation && rider == fieldCommander && ring < 0)
            {
                foreach (Corps.Member scout in Riders)
                {
                    if (scout == rider || scout.Flying || scout.DetachedFromSurvey) continue;
                    float depth = Vector2.Dot(scout.Actor.current_position - from, heading);
                    if (depth >= FormationOffset(scout).y - 24f) continue;
                    pace = Mathf.Min(pace, .8f);
                    break;
                }
            }
            if (ring < 0 && !Assembling)
            {
                foreach (TitanState titan in Sightings)
                {
                    if (!LivingThreat(titan)) continue;
                    Vector2 away = from - titan.Actor.current_position;
                    if (away.sqrMagnitude > 28 * 28 || Vector2.Dot(away, direction) <= 0 ||
                        ScenarioGates.Separates(from, titan.Actor.current_position)) continue;
                    // Only accelerate when the chosen route actually opens a gap.
                    pace = Mathf.Max(pace, Mathf.Lerp(1.1f, 1.4f, 1f - away.magnitude / 28f));
                }
            }
            if (rider.SurveyRejoining && ring < 0 && remaining > 10f)
                pace = Mathf.Max(pace, 1.28f);
            if (!Assembling && !rider.SurveyGatePass.Crossing && remaining < 5f)
                pace = Mathf.Min(pace, Mathf.Lerp(.48f, 1.4f, Mathf.InverseLerp(.3f, 5f, remaining)));
            return pace;
        }

        /// <summary>
        /// The titan that is actually running at the column, if there is one.
        ///
        /// Two conditions, both about closing distance rather than about the
        /// titan's chosen prey. A titan that happened to be locked onto a straggler
        /// or a horse was invisible here even while it was charging through the
        /// middle of the column, and a titan that is merely near but not closing is
        /// not a charge and should be ridden around.
        ///
        ///  - it is inside the charge range, and
        ///  - it is closer to the column now than it was a moment ago by enough to
        ///    mean it is coming this way.
        /// </summary>
        private static TitanState ChargingThreat(Vector2 center)
        {
            TitanState closest = null;
            float best = ChargeRange * ChargeRange;
            float now = Main.SimulationTime;
            foreach (TitanState titan in Titans.Active)
            {
                if (!LivingThreat(titan)) continue;
                Vector2 enemy = titan.Actor.current_position;
                if (ScenarioGates.Separates(center, enemy)) continue;
                float gap = (enemy - center).sqrMagnitude;
                if (gap >= best) continue;

                float last;
                bool tracked = ClosingGap.TryGetValue(titan.Id, out last);
                ClosingGap[titan.Id] = gap;
                ClosingAt[titan.Id] = now;
                // First frame this titan is seen: remember the gap and decide next
                // scan, rather than treating "no history" as a charge.
                if (!tracked) continue;
                // It has to have closed meaningfully since the last sample, and be
                // moving at a pace that suggests it is running here.
                if (gap > last - ClosingStep * ClosingStep) continue;

                best = gap;
                closest = titan;
            }
            // Forgetting a titan that has not been seen for a while so a later
            // sighting starts fresh.
            if (ClosingAt.Count > 32) PruneClosing(now);
            return closest;
        }

        /// <summary>
        /// The closest titan behind the column, chasing it.
        ///
        /// The route scan looks forward along the planned heading, so a titan that
        /// appears in the column's wake - the classic case, since the squad rides
        /// out away from them - was never seen at all. This looks behind the
        /// heading on the march, and anywhere on a withdrawal, out to a wider range
        /// than the head-on charge test.
        /// </summary>
        private static TitanState PursuingThreat(Vector2 center)
        {
            Vector2 rear = -heading;
            TitanState closest = null;
            float best = PursuitRange * PursuitRange;
            foreach (TitanState titan in Titans.Active)
            {
                if (!LivingThreat(titan)) continue;
                Vector2 enemy = titan.Actor.current_position;
                if (ScenarioGates.Separates(center, enemy)) continue;
                // Behind, or close enough that facing does not matter.
                Vector2 offset = enemy - center;
                float gap = offset.sqrMagnitude;
                if (gap >= best) continue;
                bool behind = gap <= 18f * 18f || Vector2.Dot(offset.normalized, rear) > .15f;
                if (!behind) continue;
                if (!Titans.ClearStrike(center, enemy)) continue;
                best = gap;
                closest = titan;
            }
            return closest;
        }

        private static readonly Dictionary<long, float> ClosingGap = new Dictionary<long, float>();
        private static readonly Dictionary<long, float> ClosingAt = new Dictionary<long, float>();

        private static void PruneClosing(float now)
        {
            var stale = new List<long>();
            foreach (var pair in ClosingAt)
                if (now - pair.Value > 3f) stale.Add(pair.Key);
            foreach (long id in stale) { ClosingGap.Remove(id); ClosingAt.Remove(id); }
        }

        /// <summary>How much closer a titan must get between samples to count as
        /// charging. Samples are about half a second apart and a titan walks a few
        /// tiles in that time.</summary>
        private const float ClosingStep = 2.2f;

        /// <summary>
        /// Decide whether a charge should be met head-on, and by which side.
        ///
        /// A titan that is clearly running at the column cannot be avoided: it will
        /// arrive inside the formation before the column can turn. The answer is to
        /// send the riders on that side out to meet it, so the rest of the column
        /// keeps its shape. The exception is a genuine encirclement - titans in
        /// every quarter - where no line can be held and breaking the formation is
        /// the only remaining option.
        /// </summary>
        private static TitanState ChargeToMeet(Vector2 center, TitanState threat, float now)
        {
            if (threat == null) return null;
            Vector2 enemy = threat.Actor.current_position;
            float distance = Vector2.Distance(center, enemy);
            // Only an actual charge matters: something far away, or something the
            // column is already turning away from, stays a normal contact.
            bool charging = distance <= ChargeRange && threat.Prey != null &&
                (threat.Prey.current_position - enemy).sqrMagnitude <= ChargeRange * ChargeRange;
            if (!charging) return threat;
            // Count the quarters that hold a titan closing in. Four means there is
            // no side left to fall back to, so nothing is gained by holding.
            int quarters = QuartersThreatened(center);
            if (quarters >= 4)
            {
                if (now >= nextSurroundedReport)
                {
                    nextSurroundedReport = now + 12f;
                    Main.LogInfo("AOT_SURVEY surrounded quarters=" + quarters + " center=" + center);
                }
                return threat;
            }
            // Send this side: the interception already picks the nearest riders, so
            // pointing it at the charging titan is enough to commit that flank.
            return threat;
        }

        /// <summary>
        /// How many of the four quarters around the column hold a titan closing in.
        /// </summary>
        private static int QuartersThreatened(Vector2 center)
        {
            bool[] quarter = new bool[4];
            float range = ChargeRange * ChargeRange;
            foreach (TitanState titan in Sightings)
            {
                if (!LivingThreat(titan)) continue;
                Vector2 offset = titan.Actor.current_position - center;
                if (offset.sqrMagnitude > range) continue;
                int index = Mathf.Abs(offset.x) >= Mathf.Abs(offset.y)
                    ? (offset.x >= 0 ? 0 : 1)
                    : (offset.y >= 0 ? 2 : 3);
                quarter[index] = true;
                if (quarter[0] && quarter[1] && quarter[2] && quarter[3]) return 4;
            }
            int count = 0;
            for (int i = 0; i < 4; i++) if (quarter[i]) count++;
            return count;
        }

        /// <summary>Range inside which a titan is treated as charging the column.</summary>
        private const float ChargeRange = 34f;
        private static float nextSurroundedReport;

        /// <summary>
        /// Steer one leg of an existing order around a titan on the way.
        ///
        /// Used during a withdrawal, where the destination is fixed (the rally
        /// point or the gate) but the route still has to bend. Returns the
        /// original leg when the way is clear, so this never changes a safe
        /// march.
        /// </summary>
        private static WorldTile AvoidOnTheWay(Corps.Member member, WorldTile leg)
        {
            Vector2 from = member.Actor.current_position;
            Vector2 to = leg.posV3;
            Vector2 step = Vector2.MoveTowards(from, to, 40);
            TitanState threat = ThreatOnRoute(from, step, RiderClearance) ?? ThreatBeside(from, LastResort);
            if (threat == null) return leg;

            float margin = SevereContact(threat) ? RiderClearance + 7 : RiderClearance;
            if (detour != null && Main.SimulationTime < detourUntil)
            {
                Vector2 around = Vector2.MoveTowards(from, detour.posV3, 36);
                WorldTile path = Tile(around);
                if (ScenarioGates.SurveyGround(path) &&
                    ((Vector2)path.posV3 - from).sqrMagnitude > 9 && RouteOpen(from, path.posV3, margin))
                    return path;
            }
            WorldTile bypass = FindBypass(from, to, margin, 36);
            if (bypass != null) return bypass;
            // Nothing clean: sidestep the contact rather than walk into it.
            Vector2 enemy = threat.Actor.current_position;
            Vector2 away = (from - enemy).normalized;
            if (away.sqrMagnitude < .01f) away = Vector2.up;
            WorldTile escape = FindBypass(from, from + away * 30, margin, 36, escaping: true);
            return escape ?? leg;
        }

        internal static WorldTile Waypoint(Corps.Member member)
        {
            if (WithdrawalRallying)
            {
                WorldTile mustered = Events.SafeNear(rallyHome, 8);
                WorldTile leg = GateLeg(member, mustered ?? RallyTile(), out _);
                // A withdrawing column still has to steer. Returning the plain
                // gate leg here skipped the threat scan entirely, which is why a
                // squad being chased rode straight at the titans and only the
                // signal rocket showed that anything had been seen.
                return leg == null ? null : AvoidOnTheWay(member, leg);
            }
            if (Assembling)
            {
                if (Mounting) return GateLeg(member, RallyTile(), out _);
                int ring = DepartureGate;
                // A rider that is not on the roster or whose wall has no exit
                // still has somewhere to be: the rally point. Returning null
                // here is what left stragglers standing at the gate forever.
                if (ring < 0) return GateLeg(member, RallyTile(), out _);
                // Everyone aims for a clear patch of the muster yard rather than a
                // private grid slot. Per-slot assignment is what built the jam at
                // the gate: riders had to walk through the rows already standing to
                // reach "their" square, and could not.
                WorldTile staging = StagingTile(ring, member);
                // Never send a rider back to camp at this stage. RallyTile points
                // at the stables, so a rider whose staging square could not be
                // placed walked away from the gate and the line-up could never
                // reach full strength. Heading for the gate itself always works.
                WorldTile stand = staging ??
                    LineupTile(ring, Array.IndexOf(Campaign.Save.SurveyRoster, member.Id)) ??
                    GateApproachTile(ring);
                return GateLeg(member, stand, out _);
            }
            Vector2 from = member.Actor.current_position;
            Vector2 objective = Duty();
            WorldTile destination = Events.SafeNear(objective, 6);
            if (destination == null) return null;
            WorldTile gate = GateLeg(member, destination, out _);
            if (gate == null) return null;
            if (member.SurveyGatePass.Active || gate != destination)
                return gate;
            Vector2 next = FormationPoint(member, objective);
            if (member.SurveyRejoining)
            {
                // Rejoin the column, not the place it used to be. During a return
                // or withdrawal the formation centre is stale, so a rider that had
                // peeled off kept flying toward where the fight was and ended up
                // alone at the back. Use the objective while heading home.
                Vector2 rally = Returning ? objective : fieldFormation ? next : formationCenter;
                if ((rally - from).sqrMagnitude <= 10 * 10) member.SurveyRejoining = false;
                else next = Vector2.MoveTowards(from, rally, 42);
            }
            WorldTile formation = Events.SafeNear(next, 4);
            if (formation != null && ScenarioGates.SameEnclosure(from, formation.posV3)) destination = formation;
            next = destination.posV3;
            Vector2 step = Vector2.MoveTowards(from, next, 40);
            float margin = RiderClearance;
            TitanState threat = ThreatOnRoute(from, step, margin) ?? ThreatBeside(from, LastResort);
            if (threat == null) return destination;

            bool severe = SevereContact(threat);
            if (severe) margin += 7;
            if (detour != null && Main.SimulationTime < detourUntil)
            {
                Vector2 around = Vector2.MoveTowards(from, detour.posV3, 36);
                WorldTile leg = Tile(around);
                if (ScenarioGates.SurveyGround(leg) && ((Vector2)leg.posV3 - from).sqrMagnitude > 9 &&
                    RouteOpen(from, leg.posV3, margin)) return leg;
            }

            WorldTile bypass = FindBypass(from, next, margin, 36);
            if (bypass != null) return bypass;
            Vector2 enemy = threat.Actor.current_position;
            if (severe || (from - enemy).sqrMagnitude < LastResort * LastResort)
            {
                // Use the live contact, so an expired smoke plume cannot send riders back into danger.
                Vector2 away = (from - enemy).normalized;
                if (away.sqrMagnitude < .01f) away = Vector2.up;
                WorldTile retreat = FindBypass(from, from + away * 36, margin, 36, escaping: true);
                if (retreat != null) return retreat;
                // No clean way around and it is already on top of us: keep going.
                // Returning null here stopped the rider dead, which is precisely
                // the "halts and waits for the titan" the column was doing after
                // firing a bypass signal. Standing still in front of the thing is
                // worse than walking past it.
                return Tile(next) ?? destination;
            }
            // A detour could not be found but the titan is still far enough that
            // there is no need to stop: carry on along the planned leg.
            return Tile(next) ?? destination;
        }

        private static bool SevereContact(TitanState titan)
        {
            if (titan.Armored || titan.Colossal || CorpsOrders.SteamActive(titan)) return true;
            int nearby = 1;
            Vector2 point = titan.Actor.current_position;
            foreach (TitanState other in Sightings)
            {
                if (other != titan && LivingThreat(other) &&
                    (other.Actor.current_position - point).sqrMagnitude <= 30 * 30 && ++nearby >= 3) return true;
            }
            return false;
        }

        internal static bool CanEngageBlocker(TitanState titan) => titan != null && !SevereContact(titan);

        /// <summary>
        /// The column is pulling out. While this holds, the ordinary "do not
        /// engage that" screen is waived: the gate will not open until the pursuit
        /// is dead, so refusing to fight it only pins the squad outside the walls.
        /// </summary>
        internal static bool Withdrawing => Campaign.Save != null && Campaign.Save.SurveyWithdrawing;

        /// <summary>
        /// True while any titan is still on the column's trail.
        ///
        /// The gate stays shut until the pursuit is dead. This is not a timer: an
        /// earlier version released after forty-five seconds, which meant a squad
        /// that could not finish the fight opened the gate with titans still on its
        /// heels and carried the chase inside the walls. The only ways out are
        /// killing the pursuit or losing the riders that were carrying it.
        ///
        /// The one exception is the mission clock: if the whole expedition is about
        /// to time out as a failure, the column is let in regardless, so a single
        /// unkillable titan cannot hold the gate against its own army forever.
        /// </summary>
        internal static bool PursuitAlive
        {
            get
            {
                if (!Campaign.Save.SurveyWithdrawing || Riders.Count == 0) return false;
                foreach (Corps.Member rider in Riders)
                {
                    if (rider.Actor == null || !rider.Actor.exists || !rider.Actor.isAlive()) continue;
                    if (rider.Flying && rider.Target != null && LivingThreat(Titans.StateOf(rider.Target))) return true;
                }
                foreach (Corps.Member rider in Riders)
                {
                    if (rider.Actor == null || !rider.Actor.exists || !rider.Actor.isAlive()) continue;
                    if (Titans.Nearest(rider.Actor.current_position, PursuitRange) != null) return true;
                }
                // A titan parked on the gate mouth blocks it just as surely as one
                // in the ranks, but no rider was ever near enough to make the checks
                // above notice. Count it, so the rearguard is sent to clear the gate
                // instead of the column waiting outside until the mission expires.
                int ring = DepartureGate >= 0 ? DepartureGate : 0;
                if (ScenarioGates.Available &&
                    Titans.Nearest(ScenarioGates.Gate(Campaign.Save, ring), GateClearRange) != null) return true;
                return false;
            }
        }

        /// <summary>Radius around the gate that must be clear before it opens.</summary>
        private const float GateClearRange = 22f;

        internal static bool FieldStepOpen(Vector2 from, Vector2 to)
        {
            foreach (TitanState titan in Sightings)
            {
                if (!LivingThreat(titan)) continue;
                Vector2 enemy = titan.Actor.current_position;
                float radius = Distracted(titan) ? 14f :
                    RiderClearance + (titan.Abnormal ? 4 : 0) + (SevereContact(titan) ? 7 : 0);
                float next = (to - enemy).sqrMagnitude;
                if (next >= radius * radius || next >= (from - enemy).sqrMagnitude ||
                    ScenarioGates.Separates(to, enemy)) continue;
                if (Titans.ClearStrike(to, enemy)) return false;
            }
            return true;
        }

        /// <summary>
        /// Closest hostile titan within <paramref name="radius"/> of a point,
        /// regardless of which way the column is facing.
        /// </summary>
        private static TitanState ThreatBeside(Vector2 from, float radius)
        {
            TitanState closest = null;
            float best = radius * radius;
            foreach (TitanState titan in Titans.Active)
            {
                if (!LivingThreat(titan)) continue;
                Vector2 enemy = titan.Actor.current_position;
                if (ScenarioGates.Separates(from, enemy)) continue;
                float d = (enemy - from).sqrMagnitude;
                if (d < best && Titans.ClearStrike(from, enemy)) { best = d; closest = titan; }
            }
            return closest;
        }

        // X is lateral distance and Y is depth along the direction of march.
        private static readonly Vector2[] ScreenSlots =
        {
            new Vector2(0, 22), new Vector2(17, 13), new Vector2(-17, 13), new Vector2(26, 1),
            new Vector2(-26, 1), new Vector2(16, -12), new Vector2(-16, -12), new Vector2(0, -21)
        };

        private static Vector2 FormationOffset(Corps.Member member)
        {
            if (member == fieldCommander) return Vector2.zero;
            int slot = Array.IndexOf(Campaign.Save.SurveyRoster, member.Id);
            int commanderSlot = fieldCommander == null ? -1 : Array.IndexOf(Campaign.Save.SurveyRoster, fieldCommander.Id);
            if (commanderSlot >= 0 && slot > commanderSlot) slot--;
            slot = Mathf.Max(0, slot);
            Vector2 offset = ScreenSlots[slot % ScreenSlots.Length];
            int rank = slot / ScreenSlots.Length;
            // Larger units add depth to the same screen. Separate each rank
            // enough that it doesn't converge on the same riding positions.
            return offset + new Vector2(Mathf.Sign(offset.x) * rank * 7, rank * (offset.y > 0 ? 8 : -8));
        }

        private static string SpotterRole(Corps.Member spotter)
        {
            if (spotter == null || spotter == fieldCommander) return "中队";
            Vector2 offset = FormationOffset(spotter);
            if (offset.x > 0) return "左翼";
            if (offset.x < 0) return "右翼";
            return offset.y > 0 ? "前哨" : "后卫";
        }

        private static Vector2 FormationPoint(Corps.Member member, Vector2 objective)
        {
            Vector2 from = member.Actor.current_position;
            if (Returning && (from - objective).sqrMagnitude <= 28 * 28) return objective;
            int slot = Array.IndexOf(Campaign.Save.SurveyRoster, member.Id);
            if (detour == null && !Returning && (formationCenter - objective).sqrMagnitude < 31 * 31 &&
                FormationGround(from))
            {
                float radius = member == fieldCommander ? 7 : 13;
                return objective + Direction((orbitStep + slot * 1.65f) * Mathf.PI / 4) * radius;
            }
            Vector2 target = detour == null ? objective : detour.posV3;
            if (!fieldFormation || !FormationGround(from) || member == fieldCommander ||
                !ScenarioGates.SameEnclosure(from, formationCenter))
                return target;

            Vector2 offset = FormationOffset(member);
            Vector2 side = new Vector2(-heading.y, heading.x);
            Vector2 center = Vector2.MoveTowards(formationCenter, target, 6);
            // Pull exposed slots inward when the shared route is narrow.
            for (float width = formationWidth; width >= .35f; width *= .65f)
            {
                Vector2 position = center + side * (offset.x * width) + heading * (offset.y * Mathf.Lerp(.7f, 1f, width));
                if (ScenarioGates.SurveyGround(Tile(position)) &&
                    ScenarioGates.SameEnclosure(from, position) && ThreatOnRoute(from, position, RiderClearance) == null)
                    return position;
            }
            return target;
        }
    }
}
