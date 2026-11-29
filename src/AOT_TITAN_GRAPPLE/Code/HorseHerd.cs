using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static partial class Horses
    {
        internal sealed class Horse
        {
            internal Actor Actor;
            internal long Id;
            internal Corps.Member Rider, Claim;
            internal float Stamina = 100, Fear;
            internal float RideRate = MountStartRate;
            internal float FleeUntil, NextOrder, ClaimUntil, NextHook;
            internal float MountDistance, MountProgressUntil;
            // Stamp set when ApproachMount walks a claimed horse toward its
            // rider, so the idle handler knows not to cancel that order.
            internal float PulledAt;
            internal long WaitingFor;
            internal int WaitingTrip;
            internal float WaitUntil;
            internal Vector2 LastPosition;
            internal WorldTile HomeYard, Stand, StandOrigin;
            internal int Capacity { get { return 16 + (int)(Id % 3) * 4; } }
        }

        private static readonly Dictionary<Actor, Horse> Herd = new Dictionary<Actor, Horse>();
        private static readonly List<Actor> Expired = new List<Actor>();
        private const float ExpeditionRest = 65f;
        // Generous enough that a rider and horse standing on adjoining tiles
        // count as together. A single-tile reach meant the pair could be half a
        // step apart and still be judged too far, and the mount never happened.
        private const float MountReach = 2.6f;
        private const float MountStallTime = 8f;
        private const float MountStartRate = .8f;
        // Mounted travel is a march, not a charge. The previous ceiling let a
        // rider outrun the rest of the screen, which made the survey formation
        // impossible to hold and let a single rider kite titans forever.
        // The mounted speed cap was low enough that the column crawled to the gate
        // and across the field: a horse covers ground faster than a man walks,
        // and the survey is timed. Step is per native update, so it has to grow
        // with the speed or the cap just re-imposes the old speed.
        private const float MaxMountedSpeed = 21f;
        private const float MaxMountedStep = 1.15f;
        private static float nextScan, nextVitals, nextReport;
        private static WorldTile rally;
        internal static int Count { get { return Herd.Count; } }
        internal static int Available { get; private set; }
        internal static int Riding { get; private set; }
        internal static int Waiting { get; private set; }

        internal static int NearCount(Vector2 point, float radius)
        {
            int count = 0;
            foreach (Horse horse in Herd.Values)
                if (Alive(horse) && (horse.Actor.current_position - point).sqrMagnitude <= radius * radius &&
                    ScenarioGates.SameEnclosure(horse.Actor.current_position, point)) count++;
            return count;
        }
        internal static bool Safe(WorldTile tile) { return Titans.Land(tile) && !Walls.IsWallTile(tile) && !tile.isOnFire(); }
        private static bool Alive(Horse horse) { return horse.Actor.exists && horse.Actor.id == horse.Id && horse.Actor.isAlive(); }
        internal static bool Target(Actor actor) { return IsHorse(actor) && actor.exists && actor.isAlive(); }

        /// <summary>
        /// Whether this horse currently carries somebody. Titans ignore a riderless
        /// horse; the herd is scenery until a trooper is in the saddle.
        /// </summary>
        internal static bool HasRider(Actor actor)
        {
            if (!IsHorse(actor)) return false;
            Horse horse = Track(actor);
            return horse != null && horse.Rider != null &&
                horse.Rider.Actor != null && horse.Rider.Actor.exists;
        }
        internal static int Coat(long id) { return (int)(unchecked((ulong)id) % 3); }

        private static Horse Track(Actor actor)
        {
            if (Herd.TryGetValue(actor, out Horse horse) && horse.Id == actor.id) return horse;
            // Actor objects can be recycled by the native manager within a frame.
            if (horse != null) Retire(horse);
            horse = new Horse
            {
                Actor = actor, Id = actor.id, LastPosition = actor.current_position,
                HomeYard = actor.current_tile
            };
            Titans.Data(actor).get("aot_horse_stamina", out horse.Stamina, 100f);
            Titans.Data(actor).get("aot_horse_fear", out horse.Fear, 0f);
            horse.Stamina = Mathf.Clamp(horse.Stamina, 0, 100);
            horse.Fear = Mathf.Clamp(horse.Fear, 0, 100);
            Herd[actor] = horse;
            return horse;
        }

        internal static void Clear()
        {
            foreach (Horse horse in Herd.Values) Unlink(horse, syncPosition: false);
            Herd.Clear();
            Expired.Clear();
            rally = null;
            Available = Riding = Waiting = 0;
            nextScan = nextVitals = nextReport = 0;
        }

        internal static bool SetRally(WorldTile tile, GodPower power)
        {
            if (!Safe(tile) || tile.building != null)
            {
                Main.Notify("请在安全空地设置马匹集结点。");
                return false;
            }
            WorldTile old = RallyTile();
            rally = old == tile ? null : tile;
            if (Campaign.Enabled)
            {
                Campaign.Save.HorseRally = rally != null;
                if (rally != null) { Campaign.Save.HorseRallyX = tile.x; Campaign.Save.HorseRallyY = tile.y; }
                Campaign.Persist();
            }
            Main.Notify(rally == null ? "已撤销马匹集结点。" : "已设置马匹集结点。空闲马匹会自行前往。");
            return true;
        }

        internal static WorldTile RallyTile()
        {
            if (Campaign.Enabled)
            {
                if (!Campaign.Save.HorseRally) return null;
                if (rally == null || rally.x != Campaign.Save.HorseRallyX || rally.y != Campaign.Save.HorseRallyY)
                    rally = World.world.GetTile(Campaign.Save.HorseRallyX, Campaign.Save.HorseRallyY);
            }
            return Safe(rally) && rally.building == null ? rally : null;
        }

        private static void Retire(Horse horse)
        {
            Unlink(horse);
            if (Campaign.Enabled)
                Campaign.Save.HorseLossPressure = Mathf.Min(45, Campaign.Save.HorseLossPressure + 10);
        }

        private static bool AvailableForWork(Horse horse, float now)
        {
            // No height test here. The native force response lifts a horse
            // briefly when it is shoved, and treating that as "not a horse you
            // can ride" made the whole herd intermittently invisible to the
            // riders who were trying to mount them at the gate.
            return Alive(horse) && horse.Rider == null && horse.Claim == null &&
                now >= horse.FleeUntil && horse.Stamina >= 20 && horse.Fear < 70 &&
                Safe(horse.Actor.current_tile) && horse.Actor != ControllableUnit.getControllableUnit();
        }

        private static bool WaitingForRider(Horse horse, float now)
        {
            return horse.WaitingFor != 0 && now < horse.WaitUntil &&
                Campaign.MissionActive && horse.WaitingTrip == Campaign.Data.MissionSerial;
        }

        private static bool ExpeditionRider(Corps.Member member)
        {
            if (SurveyExpedition.Active) return SurveyExpedition.Includes(member.Actor) && !Titans.PracticeActive;
            return Campaign.MissionActive && !Titans.PracticeActive && HumanRoles.Of(member.Actor) == 0 &&
                !Campaign.IsSurvivor(member.Actor) && Events.Phase != DefensePhase.Assault &&
                !member.SquadWithdrawing && !member.Refitting;
        }

        private static bool CanRide(Corps.Member member)
        {
            Actor actor = member.Actor;
            // A mounted rider brushing a wall is briefly lifted by the native
            // force response (updateVelocity accumulates position_height while
            // under_forces is set). Treating that momentary lift as "cannot
            // ride" threw the rider off every time the column scraped the
            // rampart on the way out, which read as the horse attacking its own
            // rider. Only a real climb ends the ride: flying, standing on a
            // wall deck, or being carried by a titan.
            bool climbing = member.Flying || Ramparts.Owns(actor) || TitanGrab.Owns(actor);
            return Titans.IsScout(actor) && !climbing && !Shifters.Owns(actor) &&
                !WallCannons.Owns(actor) && !Veterans.Injured(actor);
        }

        /// <summary>
        /// Whether a rider keeps its horse despite a momentary failed mount test.
        ///
        /// The temporary failures come from the native collision response (being
        /// shoved off a wall or a building) and from a rider being flicked into
        /// the air for a frame. Genuine reasons to dismount — death, capture, a
        /// titan carrying the body, a shift, leaving the survey — still go
        /// through immediately.
        /// </summary>
        private static bool HoldsMountThrough(Corps.Member rider)
        {
            if (rider == null || !ExpeditionRider(rider)) return false;
            Actor actor = rider.Actor;
            if (actor == null || !actor.exists || !actor.isAlive() || !actor.hasHealth()) return false;
            if (TitanGrab.Owns(actor) || Shifters.Owns(actor)) return false;
            if (Ramparts.Owns(actor) || WallCannons.Owns(actor)) return false;
            return true;
        }

        internal static bool Mounted(Corps.Member member)
        {
            Horse horse = member == null ? null : member.Horse;
            return horse != null && horse.Rider == member && Alive(horse) && CanRide(member);
        }

        internal static bool HidesBody(Actor actor)
        {
            return IsHorse(actor) && Herd.TryGetValue(actor, out Horse horse) && horse.Rider != null && Mounted(horse.Rider);
        }

        internal static bool OwnsMovement(Actor actor) { return HidesBody(actor); }

        internal static float Speed(Actor actor)
        {
            if (IsHorse(actor))
                return Herd.TryGetValue(actor, out Horse horse) && horse.FleeUntil > Main.SimulationTime
                    ? Mathf.Lerp(1.1f, 1.48f, horse.Stamina / 100f) : 1;
            if (!Titans.IsScout(actor)) return 1;
            Corps.Member member = Corps.StateOf(actor);
            if (!Mounted(member)) return 1;
            return member.Horse.RideRate;
        }

        internal static float MovementTime(Actor actor, float nativeSpeed, float elapsed)
        {
            if (elapsed <= 0 || nativeSpeed <= 0) return elapsed;
            if (IsHorse(actor)) return elapsed * Speed(actor);
            if (!Titans.IsScout(actor)) return elapsed;
            Corps.Member member = Corps.StateOf(actor);
            if (!Mounted(member)) return elapsed;

            // Budget the whole native update, including all tiles it walks recursively.
            float speed = Mathf.Min(nativeSpeed * member.Horse.RideRate, MaxMountedSpeed);
            return Mathf.Min(speed * elapsed, MaxMountedStep) / nativeSpeed;
        }

        internal static float MovePossessed(Actor actor, Vector2 target, float nativeSpeed, float elapsed)
        {
            Vector2 start = actor.current_position;
            float distance = nativeSpeed * MovementTime(actor, nativeSpeed, elapsed);
            Vector2 next = Vector2.MoveTowards(start, target, distance);
            if (!WalkableStep(start, next))
            {
                // Slide along the wall when the input points diagonally into it.
                Vector2 horizontal = new Vector2(next.x, start.y);
                Vector2 vertical = new Vector2(start.x, next.y);
                bool canMoveHorizontally = WalkableStep(start, horizontal);
                bool canMoveVertically = WalkableStep(start, vertical);
                if (canMoveHorizontally && (!canMoveVertically || Mathf.Abs(next.x - start.x) >= Mathf.Abs(next.y - start.y)))
                    next = horizontal;
                else next = canMoveVertically ? vertical : start;
            }
            if ((next - start).sqrMagnitude < .000001f) return 0;
            actor.current_position = next;
            ActorMotion.Sync(actor);
            return Vector2.Distance(start, next);
        }

        private static bool Walkable(Vector2 point) =>
            Safe(World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)));

        private static bool WalkableStep(Vector2 from, Vector2 to) =>
            Walkable(Vector2.Lerp(from, to, .33f)) && Walkable(Vector2.Lerp(from, to, .67f)) && Walkable(to);

        private static void UpdateGait(Horse horse, float now, float dt)
        {
            Corps.Member rider = horse.Rider;
            float target = MountStartRate;
            if (rider.Actor.is_moving || rider.Actor == ControllableUnit.getControllableUnit())
            {
                target = Mathf.Lerp(1.35f, 1.75f, horse.Stamina / 100f);
                if (now < rider.HorseHookUntil) target += .18f;
            }
            horse.RideRate = Mathf.MoveTowards(horse.RideRate, target, dt * 2.4f);
        }

        private static void Follow(Horse horse, Actor rider)
        {
            Actor body = horse.Actor;
            if ((body.current_position - rider.current_position).sqrMagnitude < .000001f) return;
            Vector2 previous = body.current_position;
            body.current_position = rider.current_position;
            body.position_height = 0;
            ActorMotion.Sync(body);
            Titans.CombatActorMoved(previous, body.current_position);
        }

        private static void Unlink(Horse horse, bool syncPosition = true)
        {
            Corps.Member rider = horse.Rider;
            if (rider != null)
            {
                if (syncPosition && Alive(horse) && rider.Actor.exists && rider.Actor.id == rider.Id && Safe(rider.Actor.current_tile))
                    Follow(horse, rider.Actor);
                rider.Horse = null;
                rider.HorseHookUntil = 0;
                rider.Left.Attached = false;
                rider.NextOrderCheck = 0;
            }
            if (horse.Claim != null) horse.Claim.Horse = null;
            horse.Rider = horse.Claim = null;
        }

        internal static void Release(Corps.Member member, bool waitForRider = false)
        {
            Horse horse = member.Horse;
            if (horse == null) return;
            bool park = waitForRider && horse.Rider == member && Alive(horse) && ExpeditionRider(member) &&
                horse.Fear < 80 && Safe(member.Actor.current_tile);
            Unlink(horse);
            if (!park) return;
            horse.WaitingFor = member.Id;
            horse.WaitingTrip = Campaign.Data.MissionSerial;
            horse.WaitUntil = Main.SimulationTime + ExpeditionRest;
            horse.Actor.stopMovement();
        }

        // Returns true while the soldier is walking to a reserved horse.
        internal static bool ApproachMount(Corps.Member member, Vector2 destination, float? musterStep = null)
        {
            if (member.Actor == ControllableUnit.getControllableUnit() || Mounted(member)) return false;
            if (!ExpeditionRider(member)) { Release(member); return false; }
            float now = Main.SimulationTime;
            Actor rider = member.Actor;
            float morale = Campaign.Enabled ? 1 - Campaign.Save.HorseLossPressure / 55f : 1;
            bool survey = SurveyExpedition.Includes(rider);
            bool muster = musterStep.HasValue;
            float minimumJourney = Campaign.Save.Cargo && Campaign.Save.CarrierId == member.Id ? 12 : 22;
            if (!CanRide(member) || (!survey && (morale < .48f || rider.getHealthRatio() < .45f ||
                (member.Horse == null && (destination - rider.current_position).sqrMagnitude < minimumJourney * minimumJourney))))
            { Release(member); return false; }

            Horse horse = member.Horse;
            if (horse != null && (horse.Claim != member || !Alive(horse) || horse.Fear >= 55 || now >= horse.ClaimUntil))
            { Release(member); horse = null; member.NextMount = now + 12; }
            if (horse == null)
            {
                // A survey rider is expected to remount while the column is
                // still moving; refusing whenever a titan is within fourteen
                // tiles meant an unhorsed rider rarely looked for a spare at
                // all, and walked the rest of the expedition.
                float clear = survey ? 8f : 14f;
                if (now < member.NextMount || Titans.Nearest(rider.current_position, clear) != null) return false;
                float best = float.PositiveInfinity;
                foreach (Horse candidate in Herd.Values)
                {
                    if (!AvailableForWork(candidate, now)) continue;
                    bool waiting = WaitingForRider(candidate, now);
                    if (waiting && candidate.WaitingFor != member.Id) continue;
                    float distance = (candidate.Actor.current_position - rider.current_position).sqrMagnitude;
                    float score = distance - (waiting ? 32 * 32 : 0);
                    // A survey rider hunting a remount looks across the whole
                    // camp rather than a fixed radius. Spare horses are wherever
                    // the herd or the player left them, and a rider that cannot
                    // see one stops trying and walks the rest of the trip.
                    float search = member.SurveyRejoining ? (waiting ? 66 : 26) : survey ? 260 : 32;
                    if (distance > search * search || score >= best) continue;
                    Vector2 target = candidate.Actor.current_position;
                    if (muster)
                    {
                        if (candidate.Fear >= 55 || !ScenarioGates.SameEnclosure(rider.current_position, target) ||
                            member.BlockedMounts != null && member.BlockedMounts.TryGetValue(candidate.Id, out float retryAt) &&
                            now < retryAt) continue;
                    }
                    else if (ScenarioGates.Separates(rider.current_position, target) ||
                        !Titans.ClearStrike(rider.current_position, target)) continue;
                    horse = candidate; best = score;
                }
                if (horse == null) { member.NextMount = now + (survey ? 1.5f : 4f); return false; }
                horse.Claim = member; horse.ClaimUntil = now + (survey ? 28 : 14); member.Horse = horse;
                horse.MountDistance = Vector2.Distance(rider.current_position, horse.Actor.current_position);
                horse.MountProgressUntil = now + MountStallTime;
                horse.PulledAt = 0;
                horse.Actor.stopMovement();
            }
            WorldTile location = horse.Actor.current_tile;
            if (!Safe(location)) { Release(member); return false; }
            Vector2 horsePosition = horse.Actor.current_position;
            bool close = (horsePosition - rider.current_position).sqrMagnitude <= MountReach * MountReach;
            bool sameEnclosure = !muster || ScenarioGates.SameEnclosure(rider.current_position, horsePosition);
            if (!close || muster && (!sameEnclosure || !ScenarioGates.SurveyGround(rider.current_tile) ||
                !ClearMountReach(rider.current_position, horsePosition, location)))
            {
                if (muster)
                {
                    // Walk to a stationary horse on a checked leg. A blocked pair can retry
                    // after looking for another mount, instead of renewing the same claim.
                    float distance = Vector2.Distance(rider.current_position, horsePosition);
                    if (distance <= horse.MountDistance - .5f)
                    {
                        horse.MountDistance = distance;
                        horse.MountProgressUntil = now + MountStallTime;
                        horse.ClaimUntil = now + 28;
                    }
                    WorldTile approach = sameEnclosure ? MountApproach(location, rider, horsePosition) : null;
                    if (now < horse.MountProgressUntil && approach != null &&
                        ((Vector2)approach.posV3 - rider.current_position).sqrMagnitude > .01f &&
                        Corps.MarchSurveyGround(member, approach, musterStep.Value))
                        return true;
                    var blocked = member.BlockedMounts ??= new Dictionary<long, float>();
                    blocked[horse.Id] = now + 12;
                    if (survey && SurveyExpedition.Mounting)
                        Main.LogInfo($"AOT_SURVEY mount retry rider={member.Id} at={rider.current_position} " +
                            $"horse={horse.Id} at={horsePosition} timedOut={now >= horse.MountProgressUntil}");
                    Release(member);
                    member.NextMount = now + .35f;
                    return false;
                }
                // Walk to the horse. A rider that keeps getting bounced off a
                // wall or a building on the way never closes the last tile and
                // never mounts, so the walk is re-issued and the horse is pulled
                // toward the rider as well; between the two they converge.
                rider.goTo(location);
                if ((horse.Actor.current_position - rider.current_position).sqrMagnitude > MountReach * MountReach)
                {
                    horse.Actor.goTo(rider.current_tile);
                    horse.PulledAt = now + .5f;
                }
                return true;
            }

            float training = Veterans.Level(rider) * .085f + (Campaign.Enabled ? Campaign.Data.Tech[1] * .065f : 0);
            float chance = Mathf.Clamp(.73f + training - horse.Fear * .004f - (1 - morale) * .38f, .32f, .98f);
            if (!(survey && SurveyExpedition.Mounting) && !WaitingForRider(horse, now) && UnityEngine.Random.value > chance)
            {
                horse.Fear = Mathf.Min(100, horse.Fear + 15);
                Release(member);
                member.NextMount = now + 18;
                return false;
            }
            horse.Claim = null; horse.Rider = member; horse.WaitingFor = 0;
            horse.RideRate = MountStartRate;
            horse.Stand = null;
            horse.Actor.stopMovement();
            horse.Actor.clearAttackTarget();
            Follow(horse, rider);
            return false;
        }

        private static bool ClearMountReach(Vector2 rider, Vector2 horse, WorldTile location)
        {
            int samples = Mathf.CeilToInt(Vector2.Distance(rider, horse) * 4);
            for (int i = 1; i < samples; i++)
            {
                Vector2 point = Vector2.Lerp(rider, horse, (float)i / samples);
                WorldTile tile = World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
                if (tile != location && !ScenarioGates.SurveyGround(tile)) return false;
            }
            return true;
        }

        private static WorldTile MountApproach(WorldTile location, Actor rider, Vector2 horsePosition)
        {
            bool Open(WorldTile tile) => ScenarioGates.SurveyGround(tile) &&
                ScenarioGates.SameEnclosure(rider.current_position, tile.posV3) &&
                Corps.SurveySpaceOpen(rider, tile.posV3, tile.posV3);

            if (Open(location)) return location;
            WorldTile best = null;
            float score = float.PositiveInfinity;
            // Saddle from the side if someone is standing by the horse or it is in a building.
            for (int x = -3; x <= 3; x++)
            for (int y = -3; y <= 3; y++)
            {
                WorldTile tile = World.world.GetTile(location.x + x, location.y + y);
                if (!Open(tile) || ((Vector2)tile.posV3 - horsePosition).sqrMagnitude > MountReach * MountReach ||
                    !ClearMountReach(tile.posV3, horsePosition, location)) continue;
                float distance = ((Vector2)tile.posV3 - rider.current_position).sqrMagnitude;
                if (distance >= score) continue;
                best = tile;
                score = distance;
            }
            return best;
        }

        internal static void Hit(Actor actor, float damage)
        {
            if (damage > 0 && Herd.TryGetValue(actor, out Horse horse))
                horse.Fear = Mathf.Min(100, horse.Fear + Mathf.Clamp(damage * .9f, 12, 65));
        }

        internal static bool ShortHook(Corps.Member member, WorldTile anchor, WorldTile destination)
        {
            Horse horse = member.Horse;
            float now = Main.SimulationTime;
            if (!Mounted(member) || anchor == null || !Safe(destination) || now < horse.NextHook ||
                horse.Fear >= 62 || horse.Stamina < 18 || member.Gas < 7) return false;
            Vector2 point = anchor.posV3;
            float reach = Mathf.Min(7, Main.Options.HookRange);
            if ((point - member.Actor.current_position).sqrMagnitude > reach * reach) return false;
            member.Gas -= 7;
            horse.Fear = Mathf.Min(100, horse.Fear + 30);
            horse.Stamina = Mathf.Max(0, horse.Stamina - 6);
            horse.NextHook = now + 8;
            member.HorseHookUntil = now + .6f;
            OdmHook hook = member.Left;
            hook.Tile = anchor; hook.Actor = null; hook.Id = 0;
            hook.Point = point; hook.Height = 1.8f; hook.FiredAt = now;
            hook.Length = Vector2.Distance(member.Actor.current_position, point);
            hook.Attached = true;
            Sounds.Play(Cue.Hook, member.Actor.current_position);
            return true;
        }

        internal static void Tick(float dt)
        {
            float now = Main.SimulationTime;
            if (now >= nextScan)
            {
                nextScan = now + 3;
                foreach (Actor actor in World.world.units) if (Target(actor)) Track(actor);
            }
            bool vitals = now >= nextVitals;
            if (vitals) nextVitals = now + .25f;
            Expired.Clear();
            int free = 0, ridden = 0, waiting = 0;
            foreach (Horse horse in Herd.Values)
            {
                if (!Alive(horse)) { Retire(horse); Expired.Add(horse.Actor); continue; }
                if (horse.Rider != null)
                {
                    if (Mounted(horse.Rider) && (ExpeditionRider(horse.Rider) ||
                        horse.Rider.Actor == ControllableUnit.getControllableUnit()))
                    {
                        UpdateGait(horse, now, dt);
                        Follow(horse, horse.Rider.Actor);
                    }
                    // A survey rider in the middle of mustering or marching keeps
                    // the horse even if the mount test briefly fails. Clipping a
                    // wall shakes the pair apart for a frame, and dropping the
                    // rider over that is what kept thinning the column below the
                    // number needed to ride out. The horse is still walked with
                    // the rider so the two do not separate.
                    else if (HoldsMountThrough(horse.Rider))
                    {
                        Follow(horse, horse.Rider.Actor);
                    }
                    else Unlink(horse);
                }
                if (!vitals) continue;
                UpdateVitals(horse, now);
                if (horse.Rider != null) ridden++;
                else if (WaitingForRider(horse, now)) waiting++;
                else if (AvailableForWork(horse, now)) free++;
            }
            foreach (Actor actor in Expired) Herd.Remove(actor);
            if (vitals) { Available = free; Riding = ridden; Waiting = waiting; }
            if (Campaign.Enabled) Campaign.Save.HorseLossPressure = Mathf.Max(0, Campaign.Save.HorseLossPressure - dt * .055f);
        }

        private static void UpdateVitals(Horse horse, float now)
        {
            Actor actor = horse.Actor;
            Vector2 position = actor.current_position;
            float distanceMoved = Vector2.Distance(horse.LastPosition, position);
            horse.LastPosition = position;
            bool moving = distanceMoved > .11f;
            bool fleeing = now < horse.FleeUntil;
            bool exerting = (horse.Rider != null || fleeing) && moving;
            int load = HorseLogistics.LoadOn(horse);
            bool survey = horse.Rider != null && SurveyExpedition.Includes(horse.Rider.Actor);
            float effort = survey ? .38f : 1.05f;
            horse.Stamina = Mathf.Clamp(horse.Stamina + (exerting ? -effort - load * .028f : .95f), 0, 100);

            float alarm = 0, nearest = float.MaxValue;
            Vector2 source = position;
            foreach (TitanState titan in Titans.Active)
            {
                if (!Titans.Valid(titan) || !Titans.Hostile(titan.Actor)) continue;
                float distance = (titan.Actor.current_position - position).sqrMagnitude;
                if (distance > 29 * 29 || ScenarioGates.Separates(titan.Actor.current_position, position) ||
                    !Titans.ClearStrike(titan.Actor.current_position, position)) continue;
                bool charge = titan.Abnormal && (titan.Running || titan.RushUntil > now || titan.PounceUntil > now);
                bool impact = now - titan.SwingAt < .45f || titan.SteamUntil > now;
                float stress = (distance < 9 * 9 ? 5 : distance < 16 * 16 ? 2.8f : 0) + (charge ? 4.5f : 0) + (impact ? 4 : 0);
                if (stress > 0 && distance < nearest) { nearest = distance; source = titan.Actor.current_position; }
                alarm = Mathf.Max(alarm, stress);
            }
            if (actor.current_tile != null && actor.current_tile.isOnFire()) alarm += 7;
            int training = horse.Rider == null ? 0 : Veterans.Level(horse.Rider.Actor);
            // Horses are prey animals and should startle, but a warhorse that
            // throws its rider every time a titan walks past makes the mounted
            // squad unusable. Alarm costs are damped and the calm recovery is
            // quicker, so a horse only bolts when genuinely surrounded.
            horse.Fear = Mathf.Clamp(horse.Fear + (alarm > 0 ? alarm * .62f * (1 - training * .08f) : -3.4f - training * .3f), 0, 100);
            if (!fleeing && horse.Fear >= 96)
            {
                Corps.Member rider = horse.Rider;
                Unlink(horse);
                if (rider != null)
                {
                    rider.Actor.stopMovement();
                    rider.NextMount = now + 22;
                    rider.NextLaunch = now + .8f;
                    if (now >= nextReport) { nextReport = now + 6; Main.Notify("马匹受惊，甩下骑手逃跑。"); }
                }
                horse.WaitingFor = 0;
                horse.FleeUntil = now + 7;
                horse.NextOrder = 0;
                fleeing = true;
            }
            Titans.Data(actor).set("aot_horse_stamina", horse.Stamina);
            Titans.Data(actor).set("aot_horse_fear", horse.Fear);
            if (horse.Rider != null) return;
            if (horse.Claim != null)
            {
                if (now >= horse.ClaimUntil || !CanRide(horse.Claim)) Unlink(horse);
                // A claimed horse stays put unless ApproachMount is actively
                // walking it toward its rider. The flat stopMovement here used
                // to erase that order every frame (Horses.Tick runs before
                // Corps.Tick), so a pair separated by a wall never closed up and
                // the rider looped on a failed mount until the claim expired.
                else if (now >= horse.PulledAt) actor.stopMovement();
                if (horse.Claim != null) return;
            }
            if (!fleeing && WaitingForRider(horse, now)) return;
            horse.WaitingFor = 0;
            if (!fleeing && actor.isHungry()) return;
            if (now < horse.NextOrder || actor == ControllableUnit.getControllableUnit()) return;
            horse.NextOrder = now + (fleeing ? 1.2f : 2.5f);
            WorldTile target;
            if (fleeing)
            {
                Vector2 away = position - source;
                if (away.sqrMagnitude < .1f) away = new Vector2((horse.Id & 1) == 0 ? 1 : -1, .6f);
                target = FindRefuge(position, away.normalized, source);
            }
            else target = RecoveryTile(horse);
            if (!Safe(target)) return;
            WorldTile waypoint = ScenarioGates.Waypoint(position, target);
            // A riderless horse walking itself home must obey the walls too. The
            // native pathfinder will happily route a horse straight through the
            // city wall, which is how the herd ended up inside masonry; the gate
            // waypoint above only fixes the destination, not the route, so the
            // step has to be checked against the same enclosure it is standing in.
            if (Safe(waypoint) && waypoint.building == null &&
                ScenarioGates.SameEnclosure(position, waypoint.posV3) &&
                ((Vector2)waypoint.posV3 - position).sqrMagnitude > (waypoint == target && !fleeing ? .64f : 4f))
                actor.goTo(waypoint);
            else actor.stopMovement();
        }

        private static WorldTile ParkingOrigin()
        {
            WorldTile target = RallyTile();
            WorldTile stable = HorseLogistics.StableTile;
            if (stable == null || target != null && !SurveyExpedition.Assembling) return target;
            return HorseLogistics.Paddock(stable);
        }

        private static WorldTile RecoveryTile(Horse horse)
        {
            WorldTile origin = ParkingOrigin() ?? horse.HomeYard;
            if (!Safe(origin)) return null;
            if (horse.StandOrigin != origin || !Safe(horse.Stand) || horse.Stand.building != null)
            {
                horse.StandOrigin = origin;
                horse.Stand = FreeStand(origin, horse);
            }
            return horse.Stand;
        }

        internal static WorldTile FreeStand(WorldTile origin) => FreeStand(origin, null);

        private static WorldTile FreeStand(WorldTile origin, Horse except)
        {
            if (!Safe(origin)) return null;
            const int spacing = 4;
            for (int row = 0; row <= 7; row++)
            for (int y = -row; y <= row; y++)
            for (int x = -row; x <= row; x++)
            {
                if (Mathf.Abs(x) != row && Mathf.Abs(y) != row) continue;
                WorldTile tile = World.world.GetTile(origin.x + x * spacing, origin.y + y * spacing);
                if (!Safe(tile) || tile.building != null || StandOccupied(tile, except) ||
                    ScenarioGates.Separates(origin.posV3, tile.posV3) ||
                    !Titans.ClearStrike(origin.posV3, tile.posV3)) continue;
                return tile;
            }
            return null;
        }

        private static bool StandOccupied(WorldTile tile, Horse except)
        {
            foreach (Horse horse in Herd.Values)
                if (horse != except && Alive(horse) &&
                    (horse.Stand == tile || (horse.Actor.current_position - (Vector2)tile.posV3).sqrMagnitude < 4))
                    return true;
            return false;
        }

        internal static bool OwnsParking(Actor actor) =>
            IsHorse(actor) && Herd.TryGetValue(actor, out Horse horse) && horse.Stand != null &&
                horse.Rider == null && horse.Claim == null && !actor.isHungry() && horse.FleeUntil <= Main.SimulationTime;

        internal static int RecoveryTraffic()
        {
            WorldTile target = ParkingOrigin();
            if (target == null) return 0;
            float now = Main.SimulationTime;
            int mask = 0;
            foreach (Horse horse in Herd.Values)
            {
                if (!Alive(horse) || horse.Rider != null || horse.Claim != null ||
                    horse.FleeUntil > now || horse.Fear >= 55 || WaitingForRider(horse, now) ||
                    horse.Actor == ControllableUnit.getControllableUnit()) continue;
                mask |= ScenarioGates.NearbyTraffic(horse.Actor.current_position, target.posV3);
            }
            return mask;
        }

        private static WorldTile FindRefuge(Vector2 position, Vector2 away, Vector2 danger)
        {
            Vector2 side = new Vector2(-away.y, away.x);
            for (int attempt = 0; attempt < 5; attempt++)
            {
                float offset = attempt == 0 ? 0 : (attempt + 1) / 2 * ((attempt & 1) == 0 ? -5 : 5);
                WorldTile tile = Events.SafeNear(position + away * 12 + side * offset, 3);
                if (!Safe(tile) || tile.building != null) continue;
                Vector2 point = tile.posV3;
                if ((point - danger).sqrMagnitude <= (position - danger).sqrMagnitude ||
                    ScenarioGates.Separates(position, point) || !Titans.ClearStrike(position, point)) continue;
                return tile;
            }
            return null;
        }
    }
}
