using System;
using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static class SiegeEvents
    {
        private static readonly Vector2[] Directions = { Vector2.down, Vector2.right, Vector2.up, Vector2.left };
        private static readonly string[] SideNames = { "南", "东", "北", "西" };
        private static readonly string[] WallNames = { "玛利亚墙", "罗塞墙", "希娜墙" };
        private static readonly int[] Offsets = { 0, -7, 7, -14, 14, -22, 22, -31, 31, -42, 42 };
        private static readonly Vector2[] Damage = new Vector2[12], Alerts = new Vector2[12];
        private static readonly int[] Missing = new int[12], Threat = new int[12];
        private static SiegeProgress sampledState;
        private static float nextDefenseSample;
        internal const int RepairBatch = 4;

        internal static bool Enabled => Campaign.Enabled && Campaign.Save.WallRadius >= 24;
        private static SiegeProgress State => Enabled ? Campaign.Save.Siege : null;
        internal static bool Engaged => State != null && (State.Warning || State.Active || State.Withdrawing);
        internal static bool Fighting => State != null && (State.Active || State.Withdrawing);
        internal static bool Withdrawing => State != null && State.Withdrawing;
        internal static bool Fallen => State != null && State.Fallen;
        internal static bool Rebuilding => State != null && State.Rebuilding;
        internal static int FrontRing => State?.Ring ?? 0;
        internal static void ScheduleRaid(SiegeProgress state, int radius, bool victory) =>
            state.ScheduleRaid(SiegeProgress.PeaceSeconds(radius, victory), Main.Options.RaidIntervalSeconds);

        internal static bool CanSetRaidTimer => State != null && !State.Fallen && !Fighting;
        internal static float RaidTimeRemaining
        {
            get
            {
                SiegeProgress state = State;
                if (state == null) return 0;
                if (state.Warning) return state.Countdown;
                var front = Walls.SiegeBoundary(state.Ring);
                float lead = state.ScheduledWarning > 0 ? state.ScheduledWarning
                    : WarningLead(front?.Radius ?? Campaign.Save.WallRadius);
                return state.Cooldown + lead;
            }
        }
        internal static int MaxRaidTimer => State?.Warning == true ? 135 : 720;

        internal static void SetRaidTimer(int seconds)
        {
            if (!CanSetRaidTimer) return;
            int remaining = Mathf.Clamp(seconds, 1, MaxRaidTimer);
            if (State.Warning) State.Countdown = remaining;
            else State.ScheduleRaid(0, remaining);
            Campaign.Persist();
        }
        internal static Vector2 Target => State == null ? Campaign.Home : new Vector2(State.TargetX + .5f, State.TargetY + .5f);
        internal static bool LockGate(int ring) => Engaged && !Withdrawing && ring == FrontRing &&
            ScenarioGates.InGateArea(Tile(Target), ring, 7);
        internal static bool CanExpedition => !RepairUnsafe;
        internal static bool RepairUnsafe
        {
            get
            {
                if (Engaged || Fallen) return true;
                if (State == null || sampledState != State) return false;
                foreach (int threat in Threat) if (threat > 0) return true;
                return false;
            }
        }

        internal static bool GuardAlert(Corps.Member member, out Vector2 point, out bool intrusion)
        {
            point = Vector2.zero;
            intrusion = false;
            SiegeProgress state = State;
            int sector = GuardSector(member);
            if (sector < 0 || state == null || sampledState != state || state.Defenses[sector]?.Withdrawing == true ||
                Threat[sector] == 0 && Missing[sector] == 0) return false;
            // The alert is a battle order: it only exists once titans are actually
            // inside the ring. Reporting one during the warning window put the whole
            // ring on alert for an enemy that had not appeared yet.
            if (state.Warning && !state.Active) return false;
            point = Alerts[sector];
            intrusion = Threat[sector] == 3;
            return true;
        }

        internal static int GuardRetreatRing(Corps.Member member)
        {
            SiegeProgress state = State;
            if (state == null) return -1;
            for (int i = 0; i < state.Defenses.Length; i++)
            {
                WallDefense defense = state.Defenses[i];
                if (defense?.Withdrawing == true && Array.IndexOf(defense.Defenders, member.Id) >= 0)
                    return i / 4;
            }
            return -1;
        }

        private static int GuardSector(Corps.Member member)
        {
            if (member == null || member.GuardRing < FrontRing || member.GuardRing >= 3 ||
                HumanRoles.Of(member.Actor) != 1) return -1;
            var save = Campaign.Save;
            Vector2 side = member.HasPatrolSector
                ? new Vector2(Mathf.Cos(member.PatrolAngle), Mathf.Sin(member.PatrolAngle))
                : member.Actor.current_position - new Vector2(save.WallX + .5f, save.WallY + .5f);
            return member.GuardRing * 4 + WallDefense.Face(side.x, side.y);
        }

        private static int SectorAt(int ring, Vector2 point)
        {
            var save = Campaign.Save;
            return ring * 4 + WallDefense.Face(point.x - save.WallX - .5f, point.y - save.WallY - .5f);
        }

        private static void SampleWallDefense(SiegeProgress state)
        {
            float now = Main.SimulationTime;
            if (sampledState == state && now < nextDefenseSample) return;
            sampledState = state;
            nextDefenseSample = now + 2;
            Array.Clear(Threat, 0, Threat.Length);
            Array.Clear(Missing, 0, Missing.Length);
            Walls.SurveyDamage(Damage, Missing);
            for (int i = 0; i < Missing.Length; i++)
                if (Missing[i] > 0) Alerts[i] = Damage[i];
            if (Engaged && !Withdrawing)
            {
                int attack = SectorAt(state.Ring, Target);
                Threat[attack] = state.Active ? 2 : 1;
                Alerts[attack] = Target;
                // The four sectors of a wall share one rampart: a breach on the
                // south face has to pull the east, north and west files too, or
                // three quarters of the garrison keeps strolling while the gate
                // is open. Broadcast at support level so the attacked sector
                // still resolves as the primary defence for the withdrawal test.
                Broadcast(state.Ring, attack, Target);
            }

            foreach (TitanState titan in Titans.Active)
            {
                if (!Titans.Valid(titan) || !Titans.Hostile(titan.Actor) ||
                    !titan.Actor.hasHealth() || titan.Actor == ControllableUnit.getControllableUnit()) continue;
                Vector2 point = titan.Actor.current_position;
                for (int ring = 2; ring >= state.Ring; ring--)
                {
                    Walls.Wall wall = Walls.SiegeBoundary(ring);
                    if (wall == null || !Walls.WithinBoundary(wall, point, -1)) continue;
                    int sector = SectorAt(ring, point);
                    if (Threat[sector] < 3)
                    {
                        Threat[sector] = 3;
                        Alerts[sector] = point;
                        Broadcast(ring, sector, point);
                    }
                    break;
                }
                for (int ring = state.Ring; ring < 3; ring++)
                {
                    Walls.Wall wall = Walls.SiegeBoundary(ring);
                    if (wall == null || !Walls.WithinBoundary(wall, point, 28) ||
                        Walls.WithinBoundary(wall, point, -1)) continue;
                    int sector = SectorAt(ring, point);
                    if (!titan.Colossal && !titan.Armored &&
                        (Missing[sector] == 0 || (point - Damage[sector]).sqrMagnitude > 52 * 52)) continue;
                    if (Threat[sector] < 2)
                    {
                        Threat[sector] = 2;
                        Alerts[sector] = Missing[sector] > 0 ? Damage[sector] : point;
                        Broadcast(ring, sector, point);
                    }
                    break;
                }
            }

            for (int i = 0; i < Threat.Length; i++)
            {
                WallDefense defense = state.Defenses[i];
                if (Threat[i] == 0)
                {
                    if (defense?.Withdrawing != true ||
                        Missing[i] == 0 && !PatrolStillRetreating(defense, i / 4)) state.Defenses[i] = null;
                    continue;
                }
                if (defense == null || defense.Defenders.Length == 0)
                {
                    var roster = new List<long>();
                    foreach (Corps.Member member in Corps.Squad)
                        if (CorpsOrders.ActiveMember(member) && GuardSector(member) == i)
                            roster.Add(member.Id);
                    defense = state.Defenses[i] = new WallDefense { Defenders = roster.ToArray() };
                }
                if (Threat[i] < 2 || defense.Withdrawing) continue;
                int ready = 0;
                foreach (long id in defense.Defenders)
                {
                    Actor guard = Alive(id);
                    if (guard != null && guard.hasHealth() && guard.getHealthRatio() > .15f) ready++;
                }
                if (!WallDefense.Overwhelmed(defense.Defenders.Length, ready)) continue;
                defense.Withdrawing = true;
                Main.Notify(WallNames[i / 4] + SideNames[i % 4] + "侧守军伤亡超过八成，撤向内侧防线");
                Campaign.Persist();
            }
        }

        /// <summary>
        /// Raise the other three sectors of the same wall to support level.
        ///
        /// A rampart is one continuous deck: a breach on one face has to pull
        /// every file standing on that ring. Broadcast writes only the response
        /// arrays, never <see cref="SiegeProgress.Defenses"/>, so a wall is
        /// still judged for withdrawal on the sector that was actually attacked
        /// rather than on four sectors that all show a threat at once.
        /// </summary>
        private static void Broadcast(int ring, int primary, Vector2 point)
        {
            if (ring < 0 || ring >= 3) return;
            int first = ring * 4;
            for (int side = 0; side < 4; side++)
            {
                int sector = first + side;
                if (sector == primary || sector >= Threat.Length) continue;
                // Never downgrade a sector that already has a stronger reading.
                if (Threat[sector] >= 1) continue;
                Threat[sector] = 1;
                Alerts[sector] = point;
            }
        }

        private static bool PatrolStillRetreating(WallDefense defense, int ring)
        {
            Walls.Wall inner = ring < 2 ? Walls.SiegeBoundary(ring + 1) : null;
            foreach (long id in defense.Defenders)
            {
                Actor actor = Alive(id);
                if (actor == null || actor == ControllableUnit.getControllableUnit()) continue;
                Vector2 position = actor.current_position;
                if (inner != null ? !Walls.WithinBoundary(inner, position, -3) :
                    (position - SiegeEvacuation.Refuge(ring, id)).sqrMagnitude > 12 * 12) return true;
            }
            return false;
        }

        private static void TickRepair(SiegeProgress state, float dt)
        {
            if (!state.RepairBatchDue(dt, RepairUnsafe)) return;
            int count = Walls.RepairCampaign(false, RepairBatch);
            if (count == 0)
            {
                state.RepairOrdered = false;
                Main.Notify("城墙修复完成");
                Campaign.Persist();
                return;
            }
            var data = Campaign.Data;
            if (data.Spend(1, count * 2, 0, 0, 0, 0))
            {
                Walls.RepairCampaign(true, count);
                Campaign.Persist();
            }
        }
        internal static WorldTile BreachOf(int ring)
        {
            var state = State;
            if (state == null || (state.LostBreaches & (1 << ring)) == 0) return null;
            var tile = World.world.GetTile(state.LostBreachX[ring], state.LostBreachY[ring]);
            return ValidLane(tile) ? tile : null;
        }
        internal static bool Preparing => State != null && State.Warning;

        /// <summary>
        /// A titan has got through the wall and is inside the ring.
        ///
        /// This is the line that matters for the people behind it: an assault
        /// stopped at the masonry is a military problem, one that has broken in is a
        /// crisis. Civilians and the muster both wait for this, so the wall holding
        /// does not empty the city and the wall breaking does.
        /// </summary>
        internal static bool InsideWalls
        {
            get
            {
                SiegeProgress state = State;
                if (state == null || !state.Active || state.Withdrawing) return false;
                if (state.Breached) return true;
                Walls.Wall front = Walls.SiegeBoundary(state.Ring);
                if (front == null) return false;
                foreach (TitanState titan in Titans.Active)
                {
                    if (!Titans.Valid(titan) || !Titans.Hostile(titan.Actor) ||
                        !titan.Actor.hasHealth() || titan.Actor == ControllableUnit.getControllableUnit()) continue;
                    if (!Walls.WithinBoundary(front, titan.Actor.current_position, -4)) continue;
                    // The innermost ring has nothing inside it, so treat a titan inside
                    // the wall on the last line as having broken in too.
                    return true;
                }
                return false;
            }
        }
        internal static bool Confirmed
        {
            get
            {
                SiegeProgress state = State;
                return state != null && state.Active && state.Confirmed(ConfirmedBoss(state) != null);
            }
        }
        internal static string Report
        {
            get
            {
                SiegeProgress state = State;
                if (state == null) return "建成三道城墙后，巨人会定期进攻。";
                if (state.Fallen) return "三道防线已沦陷 · 幸存居民继续在世界中生活";
                string wall = WallNames[state.Ring];
                if (state.Withdrawing)
                    return wall + "撤防 · 正向" + (state.Ring < 2 ? WallNames[state.Ring + 1] : "最后的避难点") + "转移";
                string front = wall + SideNames[state.Side < 0 ? 0 : state.Side] + "侧";
                if (state.Warning)
                    return front + "备战 · " + (state.RallyWait > 0 ? "守军集结中 · " : "") +
                        Mathf.CeilToInt(state.Countdown) + "秒后检查防线";
                if (state.Active)
                {
                    if (state.Breached) return front + "已破开 · 守军交战";
                    if (ConfirmedBoss(state) != null) return Name(state.Kind) + "来袭 · " + front;
                    return front + " · 正在清点战场";
                }
                return wall + (state.Rebuilding ? "战后重建" : "和平期") + " · 距下次备战约 " +
                    Mathf.CeilToInt(state.Cooldown) + "秒";
            }
        }

        internal static void Tick(float dt)
        {
            SiegeProgress state = State;
            if (state == null || state.Fallen || dt <= 0 || Titans.PracticeActive) return;
            SampleWallDefense(state);
            TickRepair(state, dt);
            if (state.Active || state.Withdrawing)
            {
                state.ActiveSeconds += dt;
                if (state.Withdrawing) state.WithdrawalSeconds += dt;
                state.Sample += dt;
                if (state.Sample < 1) return;
                state.Sample = 0;
                EvaluateBattle(state);
                return;
            }
            if (state.Warning)
            {
                state.Countdown = Mathf.Max(0, state.Countdown - dt);
                if (state.Countdown <= 0) StartAttack(state);
                return;
            }
            if (state.Cooldown > 0)
            {
                state.Cooldown = Mathf.Max(0, state.Cooldown - dt);
                if (state.Rebuilding)
                {
                    state.Sample += dt;
                    if (state.Sample >= 5)
                    {
                        state.Sample = 0;
                        if (Rebuilt()) state.Rebuilding = false;
                    }
                }
                return;
            }
            Walls.Wall front = Walls.SiegeBoundary(state.Ring);
            if (front == null) return;
            if (RepairUnsafe) return;
            if (!UpcomingLane(out _, out WorldTile target, out WorldTile spawn, out int side))
            { state.Cooldown = 25; return; }
            if (!HasPeople(front)) { state.Cooldown = 20; return; }

            Campaign.RecallForSiege();
            BeginWarning(state, front, target, spawn, side, false);
        }

        private static void BeginWarning(SiegeProgress state, Walls.Wall front, WorldTile target, WorldTile spawn,
            int side, bool redirected)
        {
            state.Kind = state.NextKind;
            RememberLane(state, target, spawn, side);
            state.Countdown = state.ScheduledWarning > 0 ? state.ScheduledWarning : WarningLead(front.Radius);
            state.ScheduledWarning = 0;
            state.Rebuilding = false;
            state.Sample = 0;
            state.AssaultTitans = Array.Empty<long>();
            state.RepairDelay = SiegeProgress.RepairQuietSeconds;
            SiegeEvacuation.Refresh();
            Announce((redirected ? "备战地点调整 · " : "") + Report);
            if (!redirected)
                ExpeditionBriefing.SiegeBegan(state.Ring,
                    SideNames[side < 0 || side > 3 ? 0 : side], Mathf.CeilToInt(state.Countdown));
            Main.LogInfo("AOT_SIEGE preparing target=" + Target + " spawn=" + spawn.posV3);
        }

        private static float WarningLead(int radius) =>
            Mathf.Clamp(Mathf.Max(Campaign.Data.WarningLead, 45 + radius * .22f), 45, 135);

        private static bool Rebuilt()
        {
            if (SiegeEvacuation.Count > 0 || Walls.RepairCampaign(false) > 0) return false;
            for (int facility = 0; facility < 5; facility++)
                if (CampaignBuildings.IsDamaged(facility)) return false;
            return true;
        }

        private static bool HasPeople(Walls.Wall wall)
        {
            foreach (Actor actor in World.world.units)
                if (Titans.HumanPrey(actor) && Walls.WithinBoundary(wall, actor.current_position)) return true;
            return false;
        }

        private static void StartAttack(SiegeProgress state)
        {
            Walls.Wall front = Walls.SiegeBoundary(state.Ring);
            if (front == null)
            {
                state.End(25);
                SiegeEvacuation.Refresh();
                Announce("防线已不存在 · 结束备战");
                return;
            }
            WorldTile target = Tile(Target);
            bool armored = state.Kind == SiegeKind.Armored;
            WorldTile spawn = state.LanePlanned ? World.world.GetTile(state.SpawnX, state.SpawnY) : null;
            if (!LaneUsable(front, target, spawn, armored))
            {
                // Old saves may lack the spawn tile. Recover it on the announced lane if possible.
                WorldTile same = target == null ? null : FindLane(front, state.Side, armored, out spawn, target);
                if (same == null)
                {
                    WorldTile alternate = FindLane(front, state.Side, armored, out spawn);
                    int side = state.Side;
                    if (alternate == null) alternate = FindApproach(state, front, out side, out spawn);
                    if (alternate == null)
                    {
                        state.End(25);
                        SiegeEvacuation.Refresh();
                        Announce("路线已封闭 · 结束备战");
                    }
                    else BeginWarning(state, front, alternate, spawn, side, true);
                    return;
                }
                RememberLane(state, same, spawn, state.Side);
            }

            int guards = ReadyGuards();
            if (state.WaitForGuards(guards))
            {
                if (state.RallyWait <= 5) Announce(Report);
                return;
            }

            Actor actor = state.Kind == SiegeKind.Armored ? Armored.Spawn(spawn) : Colossal.Spawn(spawn);
            if (!MatchesBoss(state, actor))
            {
                state.End(25);
                SiegeEvacuation.Refresh();
                Announce("袭击未发生 · 结束备战");
                return;
            }
            RememberTarget(state, target.posV3);
            state.Attacker = actor.id;
            state.Attacks = Math.Min(10000, state.Attacks + 1);
            state.InitialGuards = guards;
            TitanState titan = Titans.Track(actor);
            titan.SiegeTarget = Walls.Custom(target) ? target : null;
            titan.SiegeSearchAt = Main.SimulationTime + 8;
            titan.Facing = -Directions[state.Side];

            RallyEscorts(state, front);
            // First wave goes up now. Later waves are released as this one is
            // spent, so the wall is fed five at a time instead of emptied at
            // the first alarm.
            CommitBatch(state, front);
            Sounds.Play(Cue.Warning, actor.current_position);
            Announce(Report);
            ExpeditionBriefing.SiegeStarted(state.Ring, SideNames[state.Side], Name(state.Kind));
            if (!Walls.Custom(target)) OnBreach(titan, target.posV3);
        }

        internal static bool UpcomingLane(out Walls.Wall front, out WorldTile target, out WorldTile spawn, out int side)
        {
            front = null;
            target = spawn = null;
            side = 0;
            var state = State;
            if (state == null || state.Fallen || Engaged) return false;
            front = Walls.SiegeBoundary(state.Ring);
            if (front == null) return false;
            target = FindApproach(state, front, out side, out spawn);
            if (target == null || spawn == null) return false;
            return true;
        }

        private static bool ValidLane(WorldTile tile) =>
            Titans.Land(tile) && !tile.isOnFire() && tile.building == null && !Walls.Custom(tile);

        private static WorldTile FindApproach(SiegeProgress state, Walls.Wall wall, out int side, out WorldTile spawn)
        {
            int[] sides = { 0, 1, 2, 3 };
            for (int i = 0; i < sides.Length; i++)
            {
                int draw = UnityEngine.Random.Range(i, sides.Length);
                side = sides[draw];
                sides[draw] = sides[i];
                WorldTile target = FindLane(wall, side, (state.Kind == SiegeKind.None ? state.NextKind : state.Kind) == SiegeKind.Armored, out spawn);
                if (target != null) return target;
            }
            side = 0;
            spawn = null;
            return null;
        }

        private static WorldTile FindLane(Walls.Wall wall, int side, bool armored, out WorldTile spawn,
            WorldTile requiredTarget = null)
        {
            spawn = null;
            Vector2 outward = Directions[side], lateral = new Vector2(-outward.y, outward.x);
            Vector2 center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            foreach (int offset in Offsets)
            {
                // Try a closer foothold as well, for walls built near the coastline.
                for (int space = 38; space >= 8; space -= 5)
                {
                    Vector2 outside = center + outward * (wall.Half + space) + lateral * offset;
                    WorldTile candidate = Tile(outside);
                    if (!ValidLane(candidate) || Walls.WithinBoundary(wall, outside)) continue;
                    Vector2 inside = center + outward * Mathf.Max(0, wall.Radius - 5) + lateral * offset;
                    if (!Walls.WithinBoundary(wall, inside)) continue;
                    WorldTile target = Walls.FirstSegment(outside, inside), gap = null;
                    if (target != null && (Walls.RingOf(target) != wall.Ring ||
                        armored && !Armored.CanTarget(target))) continue;

                    Vector2 end = target == null ? inside : (Vector2)target.posV3;
                    bool clear = true;
                    float distance = Vector2.Distance(outside, end);
                    for (float step = 0; step < distance - .85f; step += .75f)
                    {
                        WorldTile path = Tile(outside - outward * step);
                        if (path == target && target != null) break;
                        if (!ValidLane(path)) { clear = false; break; }
                        if (gap == null && Walls.WithinBoundary(wall, path.posV3)) gap = path;
                    }
                    // Prefer masonry. A genuine existing opening can still be entered.
                    if (!clear || (target == null && (gap == null || side == 0 && offset == 0 &&
                        ScenarioGates.Available && (Campaign.Save.OpenGates & (1 << wall.Ring)) != 0))) continue;
                    WorldTile impact = target ?? gap;
                    if (requiredTarget != null && impact != requiredTarget ||
                        !LaneUsable(wall, impact, candidate, armored)) continue;
                    spawn = candidate;
                    return impact;
                }
            }
            return null;
        }

        private static bool LaneUsable(Walls.Wall wall, WorldTile target, WorldTile spawn, bool armored)
        {
            if (target == null || !ValidLane(spawn) || Walls.WithinBoundary(wall, spawn.posV3) ||
                (armored && ScenarioGates.InGateArea(target, wall.Ring, 7))) return false;
            if (Walls.Custom(target))
            {
                if (Walls.RingOf(target) != wall.Ring || armored && !Armored.CanTarget(target)) return false;
            }
            else if (!ValidLane(target) || !Walls.WithinBoundary(wall, target.posV3)) return false;

            Vector2 from = spawn.posV3, to = target.posV3;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(from, to) * 2));
            for (int step = 0; step < steps; step++)
            {
                WorldTile tile = Tile(Vector2.Lerp(from, to, (float)step / steps));
                if (tile == target) break;
                if (!ValidLane(tile)) return false;
            }
            return true;
        }

        private static void RememberLane(SiegeProgress state, WorldTile target, WorldTile spawn, int side)
        {
            state.LanePlanned = true;
            state.Side = side;
            state.SpawnX = spawn.x;
            state.SpawnY = spawn.y;
            RememberTarget(state, target.posV3);
        }

        private static WorldTile Tile(Vector2 point) =>
            World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        private static void RememberTarget(SiegeProgress state, Vector2 point)
        {
            state.TargetX = Mathf.FloorToInt(point.x);
            state.TargetY = Mathf.FloorToInt(point.y);
        }

        private static Actor Alive(long id)
        {
            if (id <= 0) return null;
            Actor actor = World.world.units.get(id);
            return actor != null && actor.exists && actor.isAlive() ? actor : null;
        }

        private static bool MatchesBoss(SiegeProgress state, Actor actor) =>
            actor != null && actor.exists && actor.isAlive() && actor.hasHealth() &&
            (state.Kind == SiegeKind.Armored ? Armored.Is(actor) : Colossal.Is(actor));

        private static Actor ConfirmedBoss(SiegeProgress state)
        {
            Actor actor = Alive(state.Attacker);
            return MatchesBoss(state, actor) ? actor : null;
        }

        internal static bool OwnsBoss(TitanState titan) => State != null && State.Attacker == titan.Id;
        internal static bool RestoreTarget(TitanState titan)
        {
            SiegeProgress state = State;
            if (state == null || state.Attacker != titan.Id || state.Breached || state.Withdrawing) return false;
            WorldTile target = Tile(Target);
            if (Walls.RingOf(target) == state.Ring && (!titan.Armored || Armored.CanTarget(target)))
            {
                titan.SiegeTarget = target;
                return true;
            }
            return false;
        }

        internal static void OnBreach(TitanState titan, Vector2 impact)
        {
            SiegeProgress state = State;
            if (state == null || state.Attacker != titan.Id || state.Breached) return;
            state.Breached = true;
            RememberTarget(state, impact);
            state.DangerSeconds = 0;
            // The gap stays a live opening for a short window: reinforcements keep
            // walking in through it rather than the whole escort being enlisted at
            // the instant the wall falls.
            state.BreachPourUntil = Main.SimulationTime + BreachPourSeconds;
            state.BreachPourAt = 0;
            var wall = Walls.SiegeBoundary(state.Ring);
            if (wall != null) RallyEscorts(state, wall);
            Announce("城墙被突破 · 巨人正从缺口涌入");
            ExpeditionBriefing.WallBreached(state.Ring);
            Campaign.Persist();
        }

        /// <summary>How long reinforcements keep streaming through a breach.</summary>
        internal const float BreachPourSeconds = 25f;
        /// <summary>Seconds between reinforcement pulses through the gap.</summary>
        private const float BreachPourInterval = 4.5f;
        /// <summary>How many titans each pulse adds.</summary>
        private const int BreachPourBatch = 2;

        /// <summary>
        /// Keep feeding the breach while the window is open.
        ///
        /// The wave used to be fixed the moment the wall broke, so once those
        /// titans were killed the assault was over no matter how wide the gap was.
        /// A live breach now keeps pulling in more for a limited time, which is
        /// what makes the moment of collapse feel like a collapse.
        /// </summary>
        private static void PourThroughBreach(SiegeProgress state, Walls.Wall front)
        {
            float now = Main.SimulationTime;
            if (!state.Breached || state.Withdrawing) return;
            if (now >= state.BreachPourUntil) return;
            if (now < state.BreachPourAt) return;
            state.BreachPourAt = now + BreachPourInterval / Main.Options.TitanSpawnRate;
            int want = SiegeProgress.EscortCount(state.Escalation, state.Ring, state.InitialGuards) + BreachExtra;
            if (state.AssaultTitans.Length >= want) return;
            var spawn = World.world.GetTile(state.SpawnX, state.SpawnY);
            long[] escorts = TitanWilderness.Rally(front, spawn, Tile(Target), want, state.AssaultTitans);
            if (escorts.Length <= state.AssaultTitans.Length) return;
            state.AssaultTitans = escorts;
            Main.LogInfo("AOT_SIEGE breach pour escorts=" + escorts.Length + "/" + want);
        }

        /// <summary>
        /// Extra titans a breach admits beyond the normal escort size. A live gap
        /// should feel worse than a closed wall, not merely equal to it.
        /// </summary>
        private const int BreachExtra = 4;

        private static void RallyEscorts(SiegeProgress state, Walls.Wall wall)
        {
            int count = SiegeProgress.EscortCount(state.Escalation, state.Ring, state.InitialGuards);
            var spawn = World.world.GetTile(state.SpawnX, state.SpawnY);
            long[] escorts = TitanWilderness.Rally(wall, spawn, Tile(Target), count, state.AssaultTitans);
            if (escorts == state.AssaultTitans) return;
            state.AssaultTitans = escorts;
            Main.LogInfo("AOT_SIEGE rally escorts=" + escorts.Length + "/" + count + " target=" + Target);
        }

        // The wave uses the physical gap to enter. In reach of a person it uses normal hunting.
        internal static bool ApproachBreach(TitanState titan, out Vector2 point)
        {
            point = Target;
            SiegeProgress state = State;
            if (state == null || !state.Active || state.Withdrawing ||
                (state.Attacker != titan.Id && Array.IndexOf(state.AssaultTitans, titan.Id) < 0)) return false;
            var wall = Walls.SiegeBoundary(state.Ring);
            if (wall == null || state.Breached && Walls.WithinBoundary(wall, titan.Actor.current_position, -3)) return false;
            if (!state.Breached)
            {
                // Approach from outside and leave room for the breacher.
                if (state.Attacker == titan.Id) return false;
                Vector2 outward = Directions[state.Side];
                Vector2 lateral = new Vector2(-outward.y, outward.x);
                point += outward * (7 + titan.Id % 4) + lateral * (titan.Id % 9 - 4);
                return true;
            }
            point -= Directions[state.Side] * 7;
            return true;
        }

        /// <summary>
        /// Rally position for the defence.
        ///
        /// Every trooper assigned to the ring under threat is sent to the same
        /// stretch of wall, offset by their own index so they spread along it
        /// instead of stacking on one tile. Soldiers belonging to another ring
        /// are left alone: pulling them off their own wall would open a second
        /// gap while the first one is still being defended.
        ///
        /// This runs for the whole engagement, not only the warning window. A
        /// later wave is released after the fighting has already started, so a
        /// warning-only order would leave it standing at the muster point with
        /// nothing to do.
        /// </summary>
        internal static bool MusterPoint(Walls.Wall assigned, long actorId, out Vector2 point)
        {
            point = Vector2.zero;
            SiegeProgress state = State;
            if (state == null || !(state.Warning || state.Active)) return false;
            if (state.Withdrawing) return false;
            Walls.Wall front = Walls.SiegeBoundary(state.Ring);
            if (front == null) return false;
            // Only troops on the ring that is actually threatened answer.
            if (assigned != null && assigned.Ring != front.Ring) return false;
            Vector2 target = Target;
            Vector2 center = new Vector2(front.CenterX, front.CenterY);
            Vector2 inward = (center - target).normalized;
            if (inward.sqrMagnitude < .01f) inward = Vector2.up;
            Vector2 lateral = new Vector2(-inward.y, inward.x);
            // Stand just inside the wall on the threatened stretch, fanned along
            // it so the formation can cover the approach rather than one point.
            float depth = 10f;
            float spread = (int)(actorId % 9) - 4;
            point = target + inward * depth + lateral * (spread * 4f);
            return true;
        }

        /// <summary>
        /// Whether a military police trooper belongs to the defence of the ring
        /// under attack.
        ///
        /// MPs have no rampart assignment of their own - they patrol the streets -
        /// so they are attached to a wall by where they patrol rather than by a
        /// guard post. Only the ring being assaulted draws them: the inner rings keep
        /// their own patrols, and pulling them forward leaves those districts
        /// unwatched.
        /// </summary>
        internal static bool GuardsThreatenedRing(Corps.Member member)
        {
            SiegeProgress state = State;
            if (member == null || state == null || !(state.Warning || state.Active)) return false;
            if (HumanRoles.Of(member.Actor) != 2) return false;
            Walls.Wall front = Walls.SiegeBoundary(state.Ring);
            if (front == null) return false;
            Vector2 here = member.Actor.current_position;
            if (!Walls.WithinBoundary(front, here, -2)) return false;
            // An inner ring is not this one's business.
            Walls.Wall inner = state.Ring < 2 ? Walls.SiegeBoundary(state.Ring + 1) : null;
            return inner == null || !Walls.WithinBoundary(inner, here, -4);
        }

        /// <summary>
        /// Pick the next wave from the troops that belong to this wall.
        ///
        /// Only soldiers whose guard assignment is on the ring under attack are
        /// eligible; pulling a file off an intact wall to plug a breach
        /// elsewhere just moves the problem. Anyone already committed in an
        /// earlier wave is skipped, and the living members of the current wave
        /// keep fighting rather than being withdrawn.
        /// </summary>
        private static void CommitBatch(SiegeProgress state, Walls.Wall front)
        {
            if (front == null) return;
            var wave = new List<long>(SiegeProgress.BatchSize);
            foreach (Corps.Member member in Corps.Squad)
            {
                if (wave.Count >= SiegeProgress.BatchSize) break;
                if (!CorpsOrders.ActiveMember(member)) continue;
                if (!member.Actor.isAlive() || TitanGrab.Owns(member.Actor)) continue;
                if (member.Actor.getHealthRatio() <= .40f || member.Refitting) continue;
                if (!(WallCannons.Owns(member.Actor) || member.Blades > 0)) continue;
                Walls.Wall assigned = CorpsOrders.WallOf(member);
                if (assigned == null || assigned.Ring != front.Ring) continue;
                // Anyone already sent this siege is out, including survivors of
                // earlier waves: they are still on the wall, and re-drafting
                // them would let one veteran fill every wave in turn.
                if (Array.IndexOf(state.Committed, member.Id) >= 0) continue;
                wave.Add(member.Id);
                member.NextOrderCheck = 0;
            }
            if (wave.Count == 0) return;
            // Roll the current wave into the committed list before replacing it.
            var committed = new List<long>(state.Committed.Length + wave.Count);
            committed.AddRange(state.Committed);
            committed.AddRange(wave);
            state.Committed = committed.ToArray();
            state.Batch = wave.ToArray();
            state.BatchNumber++;
            Main.LogInfo("AOT_SIEGE batch=" + state.BatchNumber + " size=" + wave.Count +
                " committed=" + state.Committed.Length + " ring=" + front.Ring);
        }

        /// <summary>How many of the current wave are still standing.</summary>
        private static int BatchAlive(SiegeProgress state)
        {
            int alive = 0;
            foreach (long id in state.Batch)
            {
                Actor actor = Alive(id);
                if (actor != null && actor.isAlive() && actor.hasHealth()) alive++;
            }
            return alive;
        }

        private static int ReadyGuards()        {
            int ready = 0;
            foreach (Corps.Member member in Corps.Squad)
                if (CorpsOrders.ActiveMember(member) && member.Actor.getHealthRatio() > .40f &&
                    (WallCannons.Owns(member.Actor) || member.Blades > 0) &&
                    !TitanGrab.Owns(member.Actor) && !member.Refitting &&
                    (member.Actor.current_position - Target).sqrMagnitude < 55 * 55) ready++;
            return ready;
        }

        private static void EvaluateBattle(SiegeProgress state)
        {
            Actor boss = ConfirmedBoss(state);
            int invaders = 0, followers = 0;
            var front = Walls.SiegeBoundary(state.Ring);
            if (front == null) return;
            if (!state.Withdrawing) RallyEscorts(state, front);
            PourThroughBreach(state, front);
            // Feed the wall in waves. Once the committed wave is four fifths
            // gone the next one is released; the survivors keep fighting and
            // simply stop counting towards the next release.
            if (!state.Withdrawing && front != null)
            {
                int standing = BatchAlive(state);
                if (SiegeProgress.BatchSpent(state.Batch.Length, standing)) CommitBatch(state, front);
            }
            float rallyRange = TitanWilderness.RallyRadius(front) + 20;
            foreach (TitanState titan in Titans.Active)
            {
                if (!Titans.Valid(titan) || !Titans.Hostile(titan.Actor) || titan.Id == state.Attacker) continue;
                if (Array.IndexOf(state.AssaultTitans, titan.Id) >= 0 &&
                    (titan.Actor.current_position - Target).sqrMagnitude <= rallyRange * rallyRange) followers++;
                if (Walls.WithinBoundary(front, titan.Actor.current_position, -2) &&
                    (Array.IndexOf(state.AssaultTitans, titan.Id) >= 0 ||
                     (titan.Actor.current_position - Target).sqrMagnitude < 105 * 105)) invaders++;
            }
            if (state.Breached && boss != null && Walls.WithinBoundary(front, boss.current_position, -2))
                invaders += 2;

            if (state.Withdrawing)
            {
                float limit = Mathf.Clamp(front.Radius * 1.2f, 105, 240);
                bool clearing = state.WithdrawalSeconds < 24 ||
                    (SiegeEvacuation.StillCrossing || SoldiersCrossing(front, state.Ring)) && state.WithdrawalSeconds < limit;
                if (clearing) return;
                Depart(boss);
                Vector2 refuge = SiegeEvacuation.Refuge(state.Ring);
                int lostRing = state.Ring;
                state.LoseLine(0);
                if (!state.Fallen) ScheduleRaid(state, Campaign.Save.WallRadius, false);
                if (!state.Fallen) Campaign.MoveCampInside(Walls.SiegeBoundary(state.Ring), refuge);
                Campaign.WaveResult(false);
                SiegeEvacuation.Refresh();
                Announce(state.Fallen ? "三道城墙已全部沦陷" : "防线失守 · 退守" + WallNames[state.Ring]);
                ExpeditionBriefing.SiegeLost(lostRing, state.Fallen);
                return;
            }

            // Restored games can have an armored raid aimed at the old gate lane.
            if (!state.Breached && Armored.Is(boss) && !Armored.CanTarget(Tile(Target)) &&
                (Walls.RingOf(Tile(Target)) == state.Ring || ScenarioGates.InGateArea(Tile(Target), state.Ring, 7)))
            {
                WorldTile newTarget = FindApproach(state, front, out int side, out _);
                if (newTarget != null)
                {
                    state.Side = side;
                    RememberTarget(state, newTarget.posV3);
                    Announce("袭击改道 · " + Report);
                }
            }

            if (!state.Breached && boss != null && Walls.RingOf(Tile(Target)) != state.Ring &&
                (!Armored.Is(boss) || !ScenarioGates.InGateArea(Tile(Target), state.Ring, 7)))
            {
                TitanState titan = Titans.Track(boss);
                if (titan != null) OnBreach(titan, Target);
            }
            if (invaders > 0) state.InvasionCount = Math.Max(state.InvasionCount, invaders);
            int attackedSector = SectorAt(state.Ring, Target);
            if (state.Defenses[attackedSector]?.Withdrawing == true &&
                (boss != null || followers > 0 || invaders > 0))
            {
                state.Withdrawing = true;
                state.WithdrawalSeconds = 0;
                Main.LogInfo("AOT_SIEGE withdrawal guards=" + ReadyGuards() +
                    " mobilized=" + state.InitialGuards + " invaders=" + invaders + " corps_alive=" + Corps.Alive);
                Announce(Report);
                return;
            }
            if (boss == null && invaders == 0 && followers == 0) Win(state);
            else if (!state.Breached && state.ActiveSeconds >= 180 && invaders == 0 &&
                (boss == null || !ControllableUnit.isControllingUnit(boss)))
            {
                Depart(boss);
                Win(state);
            }
        }

        private static bool SoldiersCrossing(Walls.Wall front, int ring)
        {
            Vector2 refuge = SiegeEvacuation.Refuge(ring);
            Walls.Wall inner = ring < 2 ? Walls.SiegeBoundary(ring + 1) : null;
            Actor player = ControllableUnit.getControllableUnit();
            foreach (Corps.Member member in Corps.Squad)
                if (CorpsOrders.Autonomous(member, player) && Walls.WithinBoundary(front, member.Actor.current_position, 8) &&
                    (inner != null ? !Walls.WithinBoundary(inner, member.Actor.current_position, -4) :
                    ((Vector2)member.Actor.current_position - refuge).sqrMagnitude > 12 * 12)) return true;
            return false;
        }

        private static void Depart(Actor boss)
        {
            if (boss == null || ControllableUnit.isControllingUnit(boss)) return;
            TitanSteam.Departure(boss);
            boss.dieAndDestroy(AttackType.None);
        }

        private static void Win(SiegeProgress state)
        {
            // Holding the line buys a breather: the next wave steps back down one
            // notch. Losing ground leaves the escalation where it is, so a colony
            // that keeps being pushed gets steadily larger assaults.
            if (state.Escalation > 0) state.Escalation--;
            // Everyone who stood the wall earns from the successful defence.
            Veterans.TeamAward(15);
            state.End(0);
            ScheduleRaid(state, Campaign.Save.WallRadius, true);
            state.Rebuilding = true;
            state.RepairDelay = SiegeProgress.RepairQuietSeconds;
            state.RepairOrdered |= Campaign.Save.AutoEnabled;
            Campaign.WaveResult(true);
            SiegeEvacuation.Refresh();
            Announce("守住" + WallNames[state.Ring] + " · 居民返乡，开始重建");
            ExpeditionBriefing.SiegeHeld(state.Ring);
        }

        private static void Announce(string message)
        {
            Campaign.Status = message;
            Main.Notify(message);
            Main.LogInfo("AOT_SIEGE ring=" + FrontRing + " " + message);
            Campaign.Persist();
        }

        private static string Name(SiegeKind kind) => kind == SiegeKind.Armored ? "铠之巨人" : "超大型巨人";
    }
}
