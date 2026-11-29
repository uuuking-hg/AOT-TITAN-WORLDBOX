using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    // A persistent siege boss, not the Armored Titan's disposable charge.
    // Damage uses native getHit; only a connected kick can alter AOT masonry.
    internal static partial class Colossal
    {
        internal const float Height = 3.8f, SteamRadius = 10f, KickReach = 2.4f;
        internal const float SteamWindup = 1.35f, SteamDuration = 3f, KickWindup = 1.65f;
        internal const float SteamHealthPerSecond = .04f, SteamHealthReserve = .20f;
        internal const float SteamCooldown = 12f, SteamRegenDelay = 30f;
        // How many people must be inside the ring before the steam is worth its
        // self-damage. One scout is a decoy, not a reason.
        internal const int SteamCrowd = 2;
        private static readonly System.Reflection.MethodInfo Hit = AccessTools.Method(typeof(Actor), "getHit");

        internal static bool Is(Actor actor)
        {
            if (!Titans.IsTitan(actor)) return false;
            int kind; Titans.Data(actor).get("aot_titan_kind", out kind, 0);
            return kind == 3;
        }

        internal static Actor Spawn(WorldTile tile)
        {
            Actor actor = Titans.Spawn(tile);
            if (actor == null) return null;
            Titans.Data(actor).set("aot_titan_kind", 3);
            Titans.Data(actor).set("aot_titan_height", Height);
            actor.setName("超大型巨人", false);
            TitanState s = Titans.Track(actor);
            s.Colossal = true; s.Armored = s.Abnormal = false;
            s.SteamReadyAt = Main.SimulationTime + 4;
            Titans.Refresh(actor); actor.setHealth(actor.getMaxHealth());
            TitanSteam.CombatBurst(actor.current_position, 12, 22);
            Sounds.Play(Cue.Steam, actor.current_position);
            Main.Notify("超大型巨人出现：蓄力踢墙、近身高热蒸汽；喷气结束后绕背斩颈！");
            Main.LogInfo("AOT_COLOSSAL spawn id=" + actor.id);
            return actor;
        }

        internal static void Tick(TitanState s, float dt,bool siege=true)
        {
            Actor actor = s.Actor; float now = Main.SimulationTime;
            actor.stopMovement(); actor.clearAttackTarget(); s.Running = false;
            LoadSiege(s);
            if (siege && SiegeEvents.OwnsBoss(s) && !SiegeEvents.RestoreTarget(s)) s.SiegeTarget = null;
            // Committed abilities lock position/facing and resolve before new decisions.
            if(TickMelee(s))return;
            if (s.SteamWindupUntil > 0)
            {
                if (now < s.SteamWindupUntil) return;
                s.SteamWindupUntil = 0;
                // Recheck after the warning: damage taken during windup can
                // remove the health budget before fire or damage is emitted.
                if (!CanSteam(actor)) { EndSteam(s, now); return; }
                s.SteamUntil = now + SteamDuration;
                s.SteamCostAt = now; s.SteamCostFraction = 0;
                s.SteamPulseAt = now; s.SteamVisualAt = now;
                ShiftFire.IgniteSteam(actor);
                Sounds.Play(Cue.SteamJet, actor.current_position);
                Main.LogInfo("AOT_COLOSSAL steam id=" + s.Id);
            }
            if (s.SteamUntil > 0)
            {
                // Charge elapsed simulation time, including the final partial
                // frame. Render frequency and dt=0 calls cannot change the cost.
                int reserve = Mathf.CeilToInt(actor.getMaxHealth() * SteamHealthReserve);
                float elapsed = Mathf.Max(0f, Mathf.Min(now, s.SteamUntil) - s.SteamCostAt);
                s.SteamCostAt = Mathf.Min(now, s.SteamUntil);
                if (elapsed > 0)
                {
                    s.SteamCostFraction += actor.getMaxHealth() * SteamHealthPerSecond * elapsed;
                    int cost = Mathf.FloorToInt(s.SteamCostFraction);
                    s.SteamCostFraction -= cost;
                    // This is body mass spent on steam, not incoming weapon or
                    // fire damage. Do not route it through armor/fire immunity.
                    int health = actor.getHealth();
                    if (cost > 0 && health > reserve) actor.setHealth(Mathf.Max(reserve, health - cost));
                    s.RegenFraction = 0; s.SteamRegenUntil = now + SteamRegenDelay;
                }
                if (now >= s.SteamUntil || actor.getHealth() <= reserve)
                {
                    EndSteam(s, now);
                    return;
                }
                if (now >= s.SteamVisualAt)
                {
                    TitanSteam.CombatBurst(actor.current_position, SteamRadius * 2, 24);
                    s.SteamVisualAt = now + 1;
                }
                if (now >= s.SteamPulseAt)
                {
                    DamageArea(s, actor.current_position, SteamRadius, Main.Options.TitanDamage * .38f, false);
                    s.SteamPulseAt = now + .6f;
                }
                return;
            }
            if (s.KickAt > 0)
            {
                if (now < s.KickAt) return;
                Kick(s); s.KickAt = 0; s.SwingAt = now;
                s.NextHunt = s.ExposedUntil = now + 3;
                s.KickReadyAt = now + 16;
                return;
            }
            if (now < s.NextHunt || now < s.ExposedUntil) return;

            if (siege && HoldOrRetreat(s,dt)) return;

            Titans.UpdateFocus(s);
            if(Titans.GroundPrey(s.Prey)&&s.Prey.id==s.PreyId&&
                (s.Prey.current_position-actor.current_position).sqrMagnitude<(SweepRadius+3)*(SweepRadius+3))
                s.Facing=Titans.Turn(s.Facing,s.Prey.current_position-actor.current_position,45*Mathf.Max(0,dt));
            if(Titans.CombatStep(s,s.Prey,dt))return;
            // Check actual proximity, not the distributed pursuit target. A
            // flying soldier counts too; speed never makes steam harmless.
            bool steamReady=now>=s.SteamReadyAt&&CanSteam(actor);
            int nearby=steamReady?NearbyHumans(s):0;
            // Below a crowd, a single punch is the answer. The threshold here has
            // to match the steam rule: with a hard-coded three the melee branch
            // claimed every case of two, so lowering SteamCrowd to two changed
            // nothing at all and the steam still only fired at three.
            if((nearby<SteamCrowd||s.LastColossalAttack==3)&&TryMelee(s))return;
            // Steam is expensive: it costs a slice of the titan's own health and
            // is easy to dodge. Firing it for a single scout let a player bait
            // it in and out of the ring for free chip damage until the ability
            // was permanently unavailable. Wait until there is a real cluster.
            if (steamReady && nearby >= SteamCrowd)
            {
                s.LastColossalAttack=3;
                Titans.CancelFootwork(s);
                s.SteamWindupUntil = now + SteamWindup;
                Sounds.Play(Cue.SteamCharge, actor.current_position);
                Main.Notify("超大型巨人正在蓄积蒸汽——离开红圈，等喷气结束再靠近！");
                return;
            }
            if (siege && !SiegeEvents.OwnsBoss(s) && now >= s.SiegeSearchAt)
            {
                s.SiegeSearchAt = now + 2;
                s.SiegeTarget = FindWall(s);
            }
            if (siege && s.SiegeTarget != null && Walls.Custom(s.SiegeTarget))
            {
                Vector2 delta = (Vector2)s.SiegeTarget.posV3 - actor.current_position;
                if (delta.magnitude <= KickReach)
                {
                    s.Facing = delta.normalized;
                    bool contact = ContactClear(s);
                    if (now >= s.KickReadyAt && contact)
                    {
                        s.KickDirection = s.Facing; s.KickAt = now + KickWindup;
                        Titans.CancelFootwork(s);
                        s.LastColossalAttack=4;
                        Main.Notify("超大型巨人抬脚踢墙——撤离落脚点，准备守住缺口！");
                    }
                    else if (!contact && now >= s.KickBlockedAt)
                    {
                        // Standing in reach but with no clean contact — an
                        // approach along a diagonal, a corner tower in the line,
                        // water between — used to just return every frame while
                        // the siege target was only ever cleared inside Kick.
                        // The titan froze at the wall for good. Give the search a
                        // fresh target every few seconds instead, remembering the
                        // rejected tile so the search cannot hand back the same
                        // unreachable stretch.
                        s.KickBlockedAt = now + 3f;
                        s.KickRejected = s.SiegeTarget;
                        s.KickRejectedUntil = now + 20f;
                        s.SiegeSearchAt = 0;
                        s.SiegeTarget = null;
                    }
                    return;
                }
                Walk(s, s.SiegeTarget.posV3, dt); return;
            }
            if (siege && SiegeEvents.OwnsBoss(s) && SiegeEvents.ApproachBreach(s, out Vector2 opening))
            {
                Walk(s, opening, dt);
                return;
            }

            if ((s.ColossalBreachedRing < 0 || SiegeEvents.OwnsBoss(s)) && Titans.GroundPrey(s.Prey) && s.Prey.id == s.PreyId)
            {
                Vector2 target = Titans.PursuitPoint(s, s.Prey);
                if (Vector2.Distance(target, actor.current_position) > 3) Walk(s, target, dt);
            }
            else if (s.ColossalBreachedRing < 0 || SiegeEvents.OwnsBoss(s)) Titans.Wander(s, dt);
        }

        private static bool CanSteam(Actor actor)
        {
            int maximum = actor.getMaxHealth();
            // Budget a complete cast above the emergency health reserve.
            return actor.getHealth() - Mathf.CeilToInt(maximum * SteamHealthReserve) >=
                Mathf.CeilToInt(maximum * SteamHealthPerSecond * SteamDuration);
        }

        private static void EndSteam(TitanState s, float now)
        {
            s.SteamWindupUntil = s.SteamUntil = s.SteamCostFraction = 0;
            s.ExposedUntil = s.NextHunt = now + 4;
            s.SteamReadyAt = now + SteamCooldown;
        }

        private static void Walk(TitanState s, Vector2 target, float dt)
        {
            Vector2 direction = TitanNavigation.DesiredDirection(s, target);
            float angle = Mathf.Atan2(s.Facing.y, s.Facing.x) * Mathf.Rad2Deg;
            float aim = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            angle = Mathf.MoveTowardsAngle(angle, aim, 55 * dt) * Mathf.Deg2Rad;
            s.Facing = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            Titans.Advance(s, s.Facing, 1.65f * Main.Options.TitanMoveRate * dt);
        }

        private static WorldTile FindWall(TitanState s)
        {
            Vector2 position=s.Actor.current_position;
            // Skip the stretch that just proved unreachable. Otherwise the same
            // deterministic search returned the same un-kickable tile every three
            // seconds and the titan stood at the wall forever, clearing and
            // re-finding its own blocked target.
            WorldTile banned = s.KickRejected;
            bool live = banned != null && s.KickRejectedUntil > Main.SimulationTime;
            if(s.ColossalBreachedRing>=0)
            {
                int next=NextRing(s);
                if(next<0)return null;
                Walls.Wall boundary=Walls.SiegeBoundary(next);
                WorldTile first=boundary==null?null:Walls.FirstSegment(position,
                    new Vector2(boundary.CenterX+.5f,boundary.CenterY+.5f));
                WorldTile pick = Walls.RingOf(first)==next?first:Walls.NearestSegment(position,next);
                return live && pick == banned ? Walls.NearestSegment(position, next) : pick;
            }
            Walls.Wall outer = null;
            foreach (Walls.Wall wall in Walls.Built)
                if (outer == null || wall.Half > outer.Half) outer = wall;
            WorldTile hit = outer == null ? null : Walls.FirstSegment(position,
                new Vector2(outer.CenterX + .5f, outer.CenterY + .5f));
            if (hit == null) hit = Walls.NearestSegment(position);
            // Accept a different stretch of the same wall if this one is the
            // stretch that just failed.
            return live && hit == banned ? Walls.NearestSegment(position, -1, accept: CanReach) ?? banned : hit;
        }

        private static bool CanReach(WorldTile tile) => tile != null && Walls.Custom(tile);

        internal static int Kick(TitanState s)
        {
            if (!Titans.Valid(s) || !s.Colossal || s.SiegeTarget == null || !Walls.Custom(s.SiegeTarget) ||
                Vector2.Distance(s.Actor.current_position, s.SiegeTarget.posV3) > KickReach) return 0;
            LoadSiege(s);
            int ring=Walls.RingOf(s.SiegeTarget);
            if(s.ColossalBreachedRing>=0 &&
                (ring!=NextRing(s) || HasDefenders(s.ColossalBreachedRing,ring)))
            {
                s.SiegeTarget=null;
                s.SiegeSearchAt=s.ColossalDefenseCheckAt=0;
                return 0;
            }
            Vector2 impact = s.SiegeTarget.posV3;
            // A different obstruction in front of the selected wall must not
            // allow a remote kick through mountains or another wall.
            if (!ContactClear(s)) return 0;
            int removed = Walls.Breach(s.SiegeTarget, s.KickDirection, 6.1f);
            if (removed > 0)
            {
                RecordBreach(s,ring);
                WallImpact.Emit(impact, s.KickDirection, removed);
                SiegeEvents.OnBreach(s,impact);
                DamageArea(s, impact, 6, Main.Options.TitanDamage * 2.4f, true);
                Main.Notify("超大型巨人踢开宽阔缺口！它仍在战场上，趁收腿时攻击后颈。");
                Main.LogInfo("AOT_COLOSSAL kick id=" + s.Id + " removed=" + removed);
            }
            s.SiegeTarget = null; s.SiegeSearchAt = Main.SimulationTime + 2;
            return removed;
        }

        private static bool ContactClear(TitanState s)
        {
            Vector2 start=s.Actor.current_position, end=s.SiegeTarget.posV3;
            int steps=Mathf.Max(1,Mathf.CeilToInt(Vector2.Distance(start,end)/.15f));
            for(int i=1;i<=steps;i++)
            {
                Vector2 p=Vector2.Lerp(start,end,(float)i/steps);
                WorldTile tile=World.world.GetTile(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));
                // The selected masonry must be the first obstruction. This
                // also works at diagonal corners without an arbitrary offset.
                if(Walls.Custom(tile))return tile==s.SiegeTarget;
                if(!Titans.Land(tile))return false;
            }
            return false;
        }

        private static int NearbyHumans(TitanState s)
        {
            Vector2 origin=s.Actor.current_position;
            int count=0;
            foreach (Actor human in Titans.NearbyCombatActors(s,origin,SteamRadius))
                if (Titans.GroundPrey(human) &&
                    !TitanGrab.Owns(human)&&Titans.PreyAltitude(human)<=24&&
                    Titans.ClearStrike(origin, human.current_position)&&++count>=3)return count;
            return count;
        }

        private static void DamageArea(TitanState s, Vector2 origin, float radius, float damage, bool kick)
        {
            foreach (Actor human in Titans.NearbyCombatActors(s,origin,radius))
            {
                if (!Titans.GroundPrey(human) || (human.current_position - origin).sqrMagnitude > radius * radius) continue;
                if (!Titans.ClearStrike(s.Actor.current_position, human.current_position)) continue;
                // The steam column covers ODM flight. Kicks remain a ground attack.
                if (kick && human.position_height > 3) continue;
                if (!kick && human.position_height > 24) continue;
                Hit.Invoke(human, new object[] { damage, true, AttackType.Weapon, s.Actor, false, false, false });
                if(!Titans.Valid(s))return;
            }
        }
    }
}
