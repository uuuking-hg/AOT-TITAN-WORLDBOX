using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static partial class Titans
    {
        // Perception may change an idle plan, never an already committed action.
        //
        // Trimmed from 70/90. At the old radius a titan noticed the survey column
        // while it was still a third of the way across the open ground, so every
        // expedition turned into an escort mission from the gate outward. Closer
        // to the source material, where a titan notices what is actually near it,
        // and it gives the column room to steer around a contact it has already
        // seen. Mounted riders stay loudest: a galloping horse should carry.
        private const float PreyRange = 46f, MountedPreyRange = 62f;
        private const float OpportunityRange = 12f, OpportunityCooldown = 1.5f;
        private static bool LoudPrey(Actor actor) { return Horses.IsHorse(actor) || Corps.IsMounted(actor); }
        private static float DetectionRange(Actor actor) { return LoudPrey(actor) ? MountedPreyRange : PreyRange; }
        private static readonly Dictionary<Actor,int> PreyClaims=new Dictionary<Actor,int>();
        private static void CountPreyClaims(TitanState s)
        {
            PreyClaims.Clear();
            foreach(TitanState other in Active)
            {
                Actor prey=other.Prey;
                if (other == s || !Valid(other) || other.PlayerControlled || other.Armored ||
                    !NaturalPrey(other, prey) || other.PreyId != prey.id) continue;
                float range = DetectionRange(prey);
                if ((other.Actor.current_position - prey.current_position).sqrMagnitude > range * range) continue;
                int claims;PreyClaims.TryGetValue(prey,out claims);
                PreyClaims[prey]=claims+1;
            }
        }
        private static float PreyScore(TitanState s,Actor prey,float distance,float swipeReach)
        {
            int claims;PreyClaims.TryGetValue(prey,out claims);
            float priority = LoudPrey(prey) ? .60f : s.Abnormal && !IsScout(prey) ? .72f : 1;
            return distance * priority + claims * 16 - (distance < swipeReach ? 8 : 0) + ReachPenalty(s, prey);
        }

        internal static void UpdateFocus(TitanState s)
        {
            float now=Main.SimulationTime;
            Actor ordered=CoordinatePower.For(s);
            if(ordered!=null)
            {
                if(s.Prey!=ordered||s.PreyId!=ordered.id||!s.FollowingCoordinate)
                { CancelFootwork(s);ResetFlow(s); }
                s.Prey = ordered;
                s.PreyId = ordered.id;
                s.FollowingCoordinate = true;
                return;
            }

            if (s.FollowingCoordinate)
            {
                s.FollowingCoordinate = false;
                SetHuntPrey(s, null);
            }

            if (s.Prey != null)
            {
                if (!NaturalPrey(s, s.Prey) || s.Prey.id != s.PreyId)
                    SetHuntPrey(s, null);
                else
                {
                    float distance = Vector2.Distance(s.Prey.current_position, s.Actor.current_position);
                    if (distance > DetectionRange(s.Prey))
                        SetHuntPrey(s, null);
                    else
                        CheckPursuitProgress(s, distance, now);
                }
            }

            if (now < s.NextPreyCheck) return;
            Actor next = SelectPrey(s, s.Prey, now < s.FocusUntil, out bool opportunity);
            if (next != s.Prey) SetHuntPrey(s, next);
            if (opportunity) s.OpportunityReadyAt = now + OpportunityCooldown;
            s.NextPreyCheck = now + .65f + (s.Id % 5) * .05f;
        }

        private static void CheckPursuitProgress(TitanState s, float distance, float now)
        {
            if (s.TrackedPrey != s.Prey)
            {
                // Story events can point a titan at an actor directly.
                StartTracking(s, distance, now);
                return;
            }

            if (s.PreyDistance - distance > .5f)
            {
                s.PreyDistance = distance;
                s.LastProgressAt = now;
            }

            // Being in contact is progress. Once the prey is inside swinging
            // reach the titan stops closing the gap on purpose, so a distance
            // test alone reports "no progress" for every second of a grapple
            // and the titan walks away mid-fight. Holding a target at arm's
            // length keeps the current hunt alive.
            if (distance <= SwipeReach(s.Actor) + 1f)
            {
                s.PreyDistance = distance;
                s.LastProgressAt = now;
                return;
            }
            // A target that is actively being hit is not being lost either.
            if (now - s.LastHit < 2f)
            {
                s.LastProgressAt = now;
                return;
            }

            float limit = s.Abnormal ? 5 : 7;
            if (now - s.LastProgressAt <= limit) return;

            // Skip the abandoned actor during the immediate scan and the next
            // few scans so a blocked pursuer does not instantly lock on again.
            s.AbandonedPreyId = s.PreyId;
            s.AbandonedUntil = now + limit;
            SetHuntPrey(s, null);
        }

        private static void StartTracking(TitanState s, float distance, float now)
        {
            s.TrackedPrey = s.Prey;
            s.ChaseStartedAt = s.LastProgressAt = now;
            s.PreyDistance = distance;
        }

        internal static void SetHuntPrey(TitanState s, Actor prey)
        {
            float now = Main.SimulationTime;
            s.Prey = prey;
            s.PreyId = prey == null ? 0 : prey.id;
            s.NextPreyCheck = 0;
            s.FocusUntil = prey == null ? 0 : now + (Agile(s) ? 2.2f : 3.2f);
            StartTracking(s, prey == null ? 0 : Vector2.Distance(prey.current_position, s.Actor.current_position), now);
            CancelFootwork(s);
            ResetFlow(s);
        }

        internal static void ResetFlow(TitanState s)
        {
            s.PursuitVelocity=Vector2.zero;s.ObservedThreat=null;
            s.ObservedThreatId=0;s.ThreatSeenAt=0;
        }

        private static void PursuitMove(TitanState s,Vector2 direction,float speed,float dt)
        {
            dt=Mathf.Max(0,dt);
            Vector2 desired=direction.normalized*speed*WanderSpeedMultiplier;
            s.PursuitVelocity=Vector2.MoveTowards(s.PursuitVelocity,desired,(Agile(s)?20:11)*dt);
            if(s.PursuitVelocity.sqrMagnitude<.001f)return;
            if(!Advance(s,s.PursuitVelocity,s.PursuitVelocity.magnitude*dt))
                s.PursuitVelocity=Vector2.zero;
        }

        // The first part of recovery is planted and rear-vulnerable. Only a
        // late, slow retreat is allowed; it cannot start a new attack or turn.
        private static bool RecoverFlow(TitanState s,float dt)
        {
            float now=Main.SimulationTime,end=Mathf.Max(s.NextHunt,s.ExposedUntil);
            if(now>=end)return false;
            s.PursuitVelocity=Vector2.zero;s.Running=false;
            float remaining=end-now;
            if(remaining<.45f&&now-s.SwingAt>MoveDuration(s)&&CombatPrey(s,s.Prey))
            {
                Vector2 away=s.Actor.current_position-s.Prey.current_position;
                if(away.sqrMagnitude<9&&away.sqrMagnitude>.01f)
                    Advance(s,away,(Agile(s)?1.4f:.85f)*WanderSpeedMultiplier*Mathf.Max(0,dt));
            }
            return true;
        }

        // A visible closing pass / fist windup, or a recent wound, is a cue.
        // Merely being airborne is not. Rear cues require being hit first.
        private static bool PerceivedThreat(TitanState s,Actor a)
        {
            Vector2 delta=a.current_position-s.Actor.current_position;
            float distance=delta.magnitude;
            if(distance<.05f)return false;
            bool visible=Vector2.Dot(delta/distance,s.Facing)>-.1f;
            if(!visible)return Main.SimulationTime-s.LastHit<.7f&&distance<7;
            TitanState enemy=StateOf(a);
            if(enemy!=null)return enemy.AttackAt>Main.SimulationTime&&distance<MoveReach(enemy)+2&&
                Vector2.Dot(-delta/distance,enemy.AttackDirection)>.15f||
                enemy.PounceWindupUntil>Main.SimulationTime&&distance<16&&
                Vector2.Dot(-delta/distance,enemy.PounceDirection)>.7f;
            Corps.Member member=Corps.StateOf(a);
            bool slash=a==Grapple.Scout?Main.SimulationTime-Grapple.SlashAtTime<.25f&&
                Vector2.Dot(Grapple.SlashDirection,-delta/distance)>.1f:
                member!=null&&member.StrikePending&&member.Target==s.Actor;
            Vector2 velocity=PreyVelocity(a);
            float closing=-Vector2.Dot(velocity,delta/distance);
            return slash&&distance<8||IsAirbornePrey(a)&&closing>7&&distance<9;
        }

        private static Actor ObserveDefense(TitanState s)
        {
            float now=Main.SimulationTime;
            if(now<s.ThreatScanAt||now<s.DefenseDecisionAt)return null;
            s.ThreatScanAt=now+.12f+(s.Id%3)*.015f;
            Actor cue=null;float nearest=s.Colossal?169:121;
            Actor ordered=CoordinatePower.For(s);
            var candidates=NearbyCombatActors(s,s.Actor.current_position,Mathf.Sqrt(nearest));
            if(ordered!=null&&!candidates.Contains(ordered))candidates.Add(ordered);
            foreach(Actor a in candidates)
            {
                if(!CombatPrey(s,a))continue;
                float d=(a.current_position-s.Actor.current_position).sqrMagnitude;
                if(d>=nearest||!PerceivedThreat(s,a)||!ClearStrike(s.Actor.current_position,a.current_position))continue;
                cue=a;nearest=d;
            }
            if(cue==null){s.ObservedThreat=null;s.ObservedThreatId=0;return null;}
            if(s.ObservedThreat!=cue||s.ObservedThreatId!=cue.id)
            {s.ObservedThreat=cue;s.ObservedThreatId=cue.id;s.ThreatSeenAt=now;return null;}
            if(now-s.ThreatSeenAt<(s.Colossal?.42f:Agile(s)?.16f:.28f)||now<s.DefenseDecisionAt)return null;
            // One roll per decision interval, independent of render frequency.
            s.DefenseDecisionAt=now+1.4f;
            return Random.value<(s.Armored?.5f:Shifters.IsForm(s.Actor)?.6f:s.Colossal?.35f:s.Abnormal?.4f:.25f)?cue:null;
        }
    }
}
