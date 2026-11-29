using System;
using System.Collections.Generic;
using UnityEngine;

// ===== 墙外调查主逻辑：集结、出城、行军、侦察、绕行、撤退、返程。 =====

namespace AotWings
{
    internal static class SurveyExpedition
    {
        internal const int MaxRiders = CampaignModel.MaximumSurveyRiders;
        internal const float InterceptRange = 30f;

        private const float RiderClearance = 19f;

        private const float LookAhead = 76f;

        private const float SightRange = 180f;
        private const float FormationLookAhead = 160f;
        private const float FormationClearance = 34f;

        private const float ClusterAlarmRange = SightRange;

        private const float LastResort = 14f;

        private const float PursuitRange = 42f;
        private const float GateRealignTime = 18f;

        private const float StageRadius = 30f;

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

        private static WorldTile lastDetourPoint;

        private static bool clearedContact;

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

        private static bool rallyingHome;
        private static Vector2 rallyHome;
        private static float rallyHomeUntil;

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

        internal static bool ContainsRing(int ring)
        {
            if (!Returning || ring < 0 || ring >= 3) return false;
            int front = SiegeEvents.FrontRing;
            if (ring < front) return false;

            foreach (Corps.Member rider in Riders)
            {
                if (rider.Actor == null || !rider.Actor.exists) continue;
                Vector2 at = rider.Actor.current_position;
                if (!ScenarioGates.Outside(Campaign.Save, at, ring)) continue;
                if (ring + 1 >= 3 || !ScenarioGates.Outside(Campaign.Save, at, ring + 1)) return true;
            }
            return false;
        }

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

            if (EngagedCount() > 0) { homeyardSince = -1f; return false; }
            if (homeyardSince < 0) homeyardSince = now;
            return now - homeyardSince >= HomeyardPatienceSeconds && near >= live - 1;
        }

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

        private static bool Engaged(Corps.Member rider)
        {
            if (rider.Flying) return true;
            if (rider.Target != null && rider.TargetId != 0 &&
                Titans.Valid(Titans.StateOf(rider.Target))) return true;
            if (Interceptors.Contains(rider)) return true;
            return false;
        }

        private const float HomeyardRadius = 26f;

        private const float HomeyardPatienceSeconds = 40f;
        private static float homeyardSince = -1f;
        internal static bool Returning => Active && (Campaign.Save.Cargo || Campaign.Save.SurveyWithdrawing);

        internal static Vector2 Rally => HorseLogistics.StableTile is WorldTile stable ?
            (HorseLogistics.Paddock(stable) ?? stable).posV3 : Campaign.Home;
        internal static bool NearRally(Vector2 position)
        {
            Vector2 rally = Rally;
            if ((position - rally).sqrMagnitude <= 26 * 26 && ScenarioGates.SameEnclosure(position, rally)) return true;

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

            rallyHomeUntil = Main.SimulationTime + 25f;
            rallyingHome = true;
            Main.LogInfo("AOT_SURVEY withdraw rally at=" + rallyHome + " from=" + anchor + " riders=" + live);
        }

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

                if (live == 0 || gathered >= live) { rallyingHome = false; return false; }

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

            TitanState engage;
            if (Campaign.Save.SurveyWithdrawing)
            {
                engage = blocker ?? ThreatBeside(center, PursuitRange);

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

                TitanState charging = ChargingThreat(center) ?? PursuingThreat(center);
                engage = charging ?? (detour == null &&
                    GroundLegOpen(center, Vector2.MoveTowards(center, goal, 8)) ? blocker : null);
            }

            if (engage != null) engage = ChargeToMeet(center, engage, now);
            UpdateInterception(engage);
            Vector2 direction = (detour == null ? goal : (Vector2)detour.posV3) - center;
            if (direction.sqrMagnitude <= 4) return;
            Vector2 wanted = direction.normalized;
            heading = Vector2.Lerp(heading, wanted, .45f);
            heading = heading.sqrMagnitude < .01f ? wanted : heading.normalized;
            if (!fieldFormation) return;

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

                int group = 0;
                foreach (TitanState other in Sightings)
                {
                    if ((other.Actor.current_position - enemy).sqrMagnitude > 30 * 30) continue;
                    if ((other.Actor.current_position - center).sqrMagnitude > ClusterAlarmRange * ClusterAlarmRange) continue;
                    group++;
                }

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

        internal static WorldTile RallyTile()
        {
            Vector2 rally = Rally;
            WorldTile tile = Events.SafeNear(rally, 6);
            return tile ?? World.world.GetTile(Mathf.RoundToInt(rally.x), Mathf.RoundToInt(rally.y));
        }

        private static void RaiseFlare(TitanState nearest, int cluster, Vector2 at, string origin)
        {
            if (nearest != null)
            {

                clearedContact = false;
                sightedThisPass = true;
                SurveyFlare.Kind kind = SurveyFlare.Classify(nearest, cluster);
                if (SurveyFlare.Raise(kind, at, origin, nearest.Id))
                    Main.LogInfo("AOT_FLARE " + kind + " from=" + origin + " at=" + at + " cluster=" + cluster);
                return;
            }

            if (!SurveyFlare.Alarm && sightedThisPass && !clearedContact &&
                AllClearShooter(out Corps.Member shooter, out Vector2 from))
            {
                clearedContact = true;
                SurveyFlare.Raise(SurveyFlare.Kind.Green, from, SpotterRole(shooter), 0);
                Main.LogInfo("AOT_FLARE Green shooter=" + shooter.Id + " at=" + from);
            }
        }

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

        private const int InterceptSquad = 3;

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

            bool mustFight = Campaign.Save.SurveyWithdrawing;
            if (!mustFight && !CanEngageBlocker(blocker)) blocker = null;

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

            int pursuers = Mathf.Max(1, PursuerCount(blocker));
            bool retreating = Campaign.Save.SurveyWithdrawing;
            int cap = retreating ? Mathf.Max(2, Mathf.CeilToInt(Riders.Count * .5f)) : InterceptSquad;
            int limit = Riders.Count <= 2 ? Riders.Count : Mathf.Min(Mathf.Max(pursuers, InterceptSquad), cap);
            if (limit > Riders.Count - 1) limit = Mathf.Max(1, Riders.Count - 1);
            int committed = Interceptors.Count;
            foreach (Corps.Member rider in Detached)
                if (!Interceptors.Contains(rider)) committed++;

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

        private static float nextInterceptReport;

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

            (member.Actor.current_position - blocker.Actor.current_position).sqrMagnitude <=
                (PursuitRange + 20f) * (PursuitRange + 20f) &&
            CanApproach(member.Actor.current_position, blocker);

        internal static TitanState InterceptionOrder(Corps.Member member) =>
            Interceptors.Contains(member) && LivingThreat(interception) ? interception : null;

        internal static void NoteDetached(Corps.Member member)
        {
            if (!Detached.Contains(member)) Detached.Add(member);
        }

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

                if (!escaping && initialDistance - distance < 2)
                {
                    Vector2 onward = Vector2.MoveTowards(point, goal, reach);
                    if (Vector2.Dot(onward - from, forward) < 4 || !GroundLegOpen(point, onward))
                        continue;
                }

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

            float distance = Vector2.Distance(from, enemy);
            float standOff = Mathf.Min(InterceptRange - 4, Main.Options.HookRange * .5f);
            float advance = Mathf.Min(12, distance - standOff);
            if (advance < 2) return null;
            WorldTile approach = Tile(Vector2.MoveTowards(from, enemy, advance));
            return approach != null && GroundLegOpen(from, approach.posV3) ? approach : null;
        }

        internal static Vector2 Duty(Actor actor = null)
        {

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

        private static WorldTile StagingTile(int ring, Corps.Member member)
        {
            Vector2 gate = ScenarioGates.Gate(Campaign.Save, ring);
            Vector2 position = member.Actor.current_position;
            if (member.SurveyPaddockStand is WorldTile held && ScenarioGates.SurveyGround(held) &&
                Corps.SurveySpaceOpen(member.Actor, held.posV3, held.posV3) &&
                ((Vector2)held.posV3 - gate).sqrMagnitude <= StageRadius * StageRadius)
                return held;

            float depth = position.y - gate.y;
            int rank = Mathf.Clamp(Mathf.RoundToInt((depth - 7f) / 4f), 0, 6);

            float side = position.x - gate.x;
            int lane = Mathf.Clamp(Mathf.RoundToInt(side / 4f), -1, 1);

            int[] laneOrder = LaneOrder(lane);
            for (int spread = 0; spread <= 8; spread++)
            {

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

                    bool taken = Corps.Squad.Exists(other => other != member &&
                        other.SurveyPaddockStand == tile && Includes(other.Actor) && Horses.Mounted(other));
                    if (taken) continue;
                    return member.SurveyPaddockStand = tile;
                }
            }
            return member.SurveyPaddockStand = null;
        }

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

                    pace = Mathf.Max(pace, Mathf.Lerp(1.1f, 1.4f, 1f - away.magnitude / 28f));
                }
            }
            if (rider.SurveyRejoining && ring < 0 && remaining > 10f)
                pace = Mathf.Max(pace, 1.28f);
            if (!Assembling && !rider.SurveyGatePass.Crossing && remaining < 5f)
                pace = Mathf.Min(pace, Mathf.Lerp(.48f, 1.4f, Mathf.InverseLerp(.3f, 5f, remaining)));
            return pace;
        }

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

                if (!tracked) continue;

                if (gap > last - ClosingStep * ClosingStep) continue;

                best = gap;
                closest = titan;
            }

            if (ClosingAt.Count > 32) PruneClosing(now);
            return closest;
        }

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

        private const float ClosingStep = 2.2f;

        private static TitanState ChargeToMeet(Vector2 center, TitanState threat, float now)
        {
            if (threat == null) return null;
            Vector2 enemy = threat.Actor.current_position;
            float distance = Vector2.Distance(center, enemy);

            bool charging = distance <= ChargeRange && threat.Prey != null &&
                (threat.Prey.current_position - enemy).sqrMagnitude <= ChargeRange * ChargeRange;
            if (!charging) return threat;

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

            return threat;
        }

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

        private const float ChargeRange = 34f;
        private static float nextSurroundedReport;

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

                return leg == null ? null : AvoidOnTheWay(member, leg);
            }
            if (Assembling)
            {
                if (Mounting) return GateLeg(member, RallyTile(), out _);
                int ring = DepartureGate;

                if (ring < 0) return GateLeg(member, RallyTile(), out _);

                WorldTile staging = StagingTile(ring, member);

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

                Vector2 away = (from - enemy).normalized;
                if (away.sqrMagnitude < .01f) away = Vector2.up;
                WorldTile retreat = FindBypass(from, from + away * 36, margin, 36, escaping: true);
                if (retreat != null) return retreat;

                return Tile(next) ?? destination;
            }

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

        internal static bool Withdrawing => Campaign.Save != null && Campaign.Save.SurveyWithdrawing;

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

                int ring = DepartureGate >= 0 ? DepartureGate : 0;
                if (ScenarioGates.Available &&
                    Titans.Nearest(ScenarioGates.Gate(Campaign.Save, ring), GateClearRange) != null) return true;
                return false;
            }
        }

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
