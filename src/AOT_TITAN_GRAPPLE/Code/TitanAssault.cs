using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static partial class Titans
    {
        internal const float SwipeActiveTime = .20f;
        private const float SampleDisplacement = 40f;
        internal static bool Agile(TitanState s) { return s.Abnormal || s.Armored || Shifters.IsForm(s.Actor); }
        internal static float SwingWindupFor(TitanState s)
        {
            if(s.PlayerControlled||Shifters.IsForm(s.Actor))return Agile(s)?.23f:.45f;
            return Agile(s)?.32f:.58f;
        }
        internal static float SwingRecovery(TitanState s)
        {
            if(s.PlayerControlled||Shifters.IsForm(s.Actor))return Agile(s)?.50f:.65f;
            return Agile(s)?.95f:2.1f;
        }
        internal static float PreyAltitude(Actor actor)
        {
            if (actor == Grapple.Scout && Grapple.Flying) return Grapple.Altitude;
            Corps.Member m = Corps.StateOf(actor);
            return m != null && m.Flying ? m.Altitude : actor.position_height;
        }
        internal static bool IsAirbornePrey(Actor actor)
        {
            if (actor == Grapple.Scout && Grapple.Flying) return true;
            Corps.Member m = Corps.StateOf(actor);
            return m != null && m.Flying || actor.position_height > 1;
        }
        internal static float PounceReachHeight(TitanState s)
        { return 5.5f + HeightOf(s.Actor) * 2 + (Agile(s) ? 4 : 2.5f); }

        internal static void BeginSwing(TitanState s, Vector2 direction, float windup)
        {
            CancelFootwork(s);
            ResetFlow(s);s.SwingConnected=false;
            CoordinatePower.CommitAttack(s);
            s.Move=ChooseMove(s,direction.normalized);s.MoveTravel=0;
            windup*=MoveWindupScale(s.Move);
            s.AttackDirection = direction.normalized; s.AttackAt = Main.SimulationTime + windup;
            s.SwingWindup = windup;
            s.SwingAimAt = Main.SimulationTime;
            s.SwingAnimation=MoveWindup(s.Move);
            PrepareCombo(s);
            s.SwingVictims.Clear(); s.SwingSamples.Clear();
            SamplePrey(s);
        }
        private static void SamplePrey(TitanState s)
        {
            if(s.CoordinateVictim!=null)
            {
                if(AttackPrey(s,s.CoordinateVictim))RememberPrey(s,s.CoordinateVictim);
                return;
            }
            foreach (Actor a in NearbyCombatActors(s, s.Actor.current_position, 60))
                if (AttackPrey(s, a))
                    RememberPrey(s, a);
        }
        private static List<Actor> AttackActors(TitanState s, Vector2 from, Vector2 to, float reach)
        {
            if (s.CoordinateVictim == null)
                return NearbyCombatActors(s, (from + to) * .5f,
                    reach + Vector2.Distance(from, to) * .5f + SampleDisplacement);
            s.NearbyActors.Clear();
            if (AttackPrey(s, s.CoordinateVictim)) s.NearbyActors.Add(s.CoordinateVictim);
            return s.NearbyActors;
        }
        private static void RememberPrey(TitanState s, Actor a)
        {
            if (s.SwingSamples.Count >= 256 && !s.SwingSamples.ContainsKey(a.id)) return;
            s.SwingSamples[a.id] = new SwingSample {
                Actor = a, Position = a.current_position,
                Altitude = PreyAltitude(a), Time = Main.SimulationTime
            };
        }
        internal static Vector2 Turn(Vector2 from, Vector2 to, float degrees)
        {
            if (to.sqrMagnitude < .001f) return from;
            float angle = Mathf.MoveTowardsAngle(Mathf.Atan2(from.y,from.x)*Mathf.Rad2Deg,
                Mathf.Atan2(to.y,to.x)*Mathf.Rad2Deg,degrees)*Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        }

        private static bool ResolveSwing(TitanState s)
        {
            if (s.AttackAt <= 0) return false;
            float now = Main.SimulationTime;
            if (now < s.AttackAt)
            {
                // Follow the flight early in windup, then visibly commit for
                // the final warning interval. The active arc never auto-turns.
                Actor tracked=SwingTarget(s);
                if (!s.PlayerControlled && s.ComboStep<=1 && AttackPrey(s,tracked))
                {
                    // Chain swings track too, just less sharply. A follow-up with
                    // a long wind-up and no adjustment at all simply whiffed: the
                    // rider had half a second to leave the frozen arc. Letting the
                    // first part of the wind-up correct the line keeps the punish
                    // window (the final interval still commits) without making the
                    // chain free to land.
                    float tracking = Mathf.Max(0,Mathf.Min(now,s.AttackAt-(Agile(s)?.16f:.22f))-s.SwingAimAt);
                    float rate = s.ComboStep == 0 ? (Agile(s)?250:170) : (Agile(s)?150:105);
                    s.AttackDirection = Turn(s.AttackDirection,PursuitPoint(s,tracked)-s.Actor.current_position,
                        tracking*rate);
                    s.Facing = s.AttackDirection;
                }
                MoveAdvance(s,now);
                s.SwingAimAt=now; SamplePrey(s); return true;
            }
            MoveAdvance(s,s.AttackAt);
            float end = s.AttackAt+SwipeActiveTime;
            int limit=s.ComboStep>0||s.Move==TitanMove.Jab||s.Move==TitanMove.Uppercut||s.Move==TitanMove.Lunge||s.Move==TitanMove.Shoulder?1:
                s.PlayerControlled||Shifters.IsForm(s.Actor)?3:Agile(s)?1:2;
            if (now <= end+.25f)
            {
                if (s.SwingVictims.Count < limit)
                {
                    Vector2 origin=s.Actor.current_position;
                    float reach=MoveReach(s), height=MoveHeight(s);
                    var candidates=AttackActors(s,origin,origin,reach);
                    for(int i=candidates.Count-1;i>=0;i--)
                    {
                        Actor a=candidates[i];
                        if(AttackPrey(s,a)&&!s.SwingVictims.Contains(a.id)&&
                            (s.ComboStep==0||s.ComboTarget==null||a==s.ComboTarget&&a.id==s.ComboTargetId))continue;
                        int last=candidates.Count-1;
                        candidates[i]=candidates[last];
                        candidates.RemoveAt(last);
                    }
                    if(candidates.Count>1)
                        candidates.Sort((a,b)=>(a.current_position-origin).sqrMagnitude.CompareTo(
                            (b.current_position-origin).sqrMagnitude));
                    for(int i=0;i<candidates.Count&&s.SwingVictims.Count<limit;i++)
                    {
                        Actor a=candidates[i];
                        if(!AttackPrey(s,a)||!TouchesAttack(s,a,origin,origin,reach,height,s.AttackAt,end,true))continue;
                        s.SwingVictims.Add(a.id);
                        if (ContactDamage(s,a,MoveDamage(s)*ComboDamageScale(s),false,s.ComboStep==0&&MoveGrabs(s))) return true;
                        if(!Valid(s))return true;
                    }
                }
                if (s.SwingAt < s.AttackAt)
                {s.SwingAt=s.AttackAt;Sounds.Play(Cue.TitanSwing, s.Actor.current_position);}
            }
            if (now < end) { if(s.SwingVictims.Count<limit)SamplePrey(s); return true; }
            // Finish the active hit window, follow through to the handoff
            // pose, then blend into the next move without returning to idle.
            if(ComboAnticipating(s))
            {
                float link=s.AttackAt+Mathf.Max(SwipeActiveTime,MoveDuration(s)*6/11f);
                if(now<link)return true;
                if(TryComboSwing(s))return true;
            }
            s.AttackAt=0; s.SwingSamples.Clear();
            s.NextHunt=now+SwingRecovery(s)+(s.Move==TitanMove.Palm?.25f:s.Move==TitanMove.Shoulder?.35f:0)+(s.ComboStep>0?.65f:0);
            // A miss is a punishable opening; do not chain out of thin air.
            if(!s.SwingConnected)s.NextHunt+=Agile(s)?.2f:.35f;
            s.ExposedUntil=s.NextHunt;
            ClearCombo(s);
            s.CoordinateVictim=null;s.CoordinateVictimId=0;
            return true;
        }

        private static bool ContactDamage(TitanState s,Actor a,float damage,bool pounce=false,bool canGrab=true)
        {
            if (canGrab && TitanGrab.TryCatch(s, a, pounce))
            {
                s.SwingConnected = true;
                return true;
            }
            int health=a.getHealth();
            Vector2 contact = a.current_position;
            HitMethod.Invoke(a,new object[]{damage,true,AttackType.Weapon,s.Actor,false,false,false});
            bool hit = !a.exists || !a.hasHealth() || a.getHealth() < health;
            if (hit) Sounds.Play(Cue.TitanImpact, contact);
            if (hit && (s.ComboTarget == null || s.ComboTarget == a && s.ComboTargetId == a.id))
                s.SwingConnected = true;
            return false;
        }

        internal static float PounceRange(TitanState s) {return Agile(s)?40:32;}
        internal static float PounceWindup(TitanState s) {return Agile(s)?.55f:.72f;}
        private static float PounceSpeed(TitanState s) {return Agile(s)?34:28;}
        internal static bool TryAutoPounce(TitanState s,Vector2 target)
        {
            float now=Main.SimulationTime;
            if(now<s.PounceDecisionAt)return false;
            // Rejected decisions expire on simulation time, never next frame.
            // Otherwise even a tiny chance effectively becomes guaranteed.
            s.PounceDecisionAt=now+(s.Abnormal?1.5f:2f);
            if(Random.value>=(s.Abnormal?.60f:.20f))return false;
            return BeginPounce(s,target);
        }
        private static Vector2 PounceAim(TitanState s,Actor prey)
        {
            Vector2 delta=prey.current_position-s.Actor.current_position,velocity=PreyVelocity(prey);
            float speed=PounceSpeed(s),a=velocity.sqrMagnitude-speed*speed;
            float b=2*Vector2.Dot(delta,velocity),c=delta.sqrMagnitude;
            // Solve interception, including the extra travel needed to catch
            // someone flying away. Distance/speed alone always aims too short.
            float flight=delta.magnitude/speed;
            float discriminant=b*b-4*a*c;
            if(Mathf.Abs(a)>.001f&&discriminant>=0)
            {
                float root=(float)System.Math.Sqrt(discriminant);
                float t1=(-b-root)/(2*a),t2=(-b+root)/(2*a);
                if(t1>0)flight=t1;
                if(t2>0&&(t1<=0||t2<t1))flight=t2;
            }
            else if(Mathf.Abs(b)>.001f&&-c/b>0)flight=-c/b;
            flight=Mathf.Clamp(flight,0,PounceRange(s)/speed);
            return prey.current_position+velocity*flight;
        }

        // Sweep relative movement within the ACTIVE interval only. A fast ODM
        // pass between frames counts; crossing during windup does not. Height
        // and solid cover are checked at contact, before selecting hit victims.
        private static bool TouchesAttack(TitanState s, Actor a, Vector2 from, Vector2 to,
            float radius, float height, float activeStart, float activeEnd, bool arc)
        {
            float now=Main.SimulationTime;
            if (now<activeStart) return false;
            if (Horses.IsHorse(a) || Corps.IsMounted(a)) radius += .65f;
            SwingSample old;
            bool sampled=s.SwingSamples.TryGetValue(a.id,out old) && old.Actor==a && old.Time<=now &&
                now-old.Time<=.3f && (old.Position-(Vector2)a.current_position).sqrMagnitude<=SampleDisplacement*SampleDisplacement;
            if (!sampled && now>activeEnd || sampled && old.Time>activeEnd) return false;
            Vector2 pos = a.current_position;
            float travel=Vector2.Distance(from,to);
            float margin = radius + travel*.5f + (sampled ? SampleDisplacement : 0);
            if ((pos-(from+to)*.5f).sqrMagnitude > margin*margin)
                return false;
            Vector2 a0=sampled?old.Position:a.current_position, a1=a.current_position;
            float h1=PreyAltitude(a), h0=sampled?old.Altitude:h1;
            if (Mathf.Min(h0,h1)>height) return false;
            float span=sampled?now-old.Time:0;
            float t0=span>.00001f?Mathf.Clamp01((activeStart-old.Time)/span):0;
            float t1=span>.00001f?Mathf.Clamp01((activeEnd-old.Time)/span):1;
            int steps=Mathf.Clamp(Mathf.CeilToInt((Vector2.Distance(a0,a1)+travel)/.2f),1,256);
            float minArc=arc?MoveArc(s):0;
            for(int i=0;i<=steps;i++)
            {
                float t=Mathf.Lerp(t0,t1,(float)i/steps);
                Vector2 target=Vector2.Lerp(a0,a1,t),origin=Vector2.Lerp(from,to,t);
                Vector2 delta=target-origin;
                if (Mathf.Lerp(h0,h1,t)>height || delta.sqrMagnitude>radius*radius) continue;
                if (arc && delta.sqrMagnitude>.001f && Vector2.Dot(delta.normalized,s.AttackDirection)<=minArc) continue;
                if (ClearStrike(origin,target)) return true;
            }
            return false;
        }

        internal static bool BeginPounce(TitanState s, Vector2 target)
        {
            float now=Main.SimulationTime;
            if (s.Armored || s.Colossal || DefenseActive(s) || now<s.PounceReadyAt || s.PounceWindupUntil>0 || s.PounceUntil>0 ||
                s.AttackAt>0 || s.RushUntil>0 || s.RushWindupUntil>0 || now<s.NextHunt || now<s.ExposedUntil) return false;
            Vector2 delta=target-s.Actor.current_position;
            if (delta.sqrMagnitude<1) return false;
            CancelFootwork(s);ResetFlow(s);
            CoordinatePower.CommitAttack(s);
            ClearCombo(s);s.ComboStep=0;
            s.PounceDirection=s.Facing=delta.normalized;
            s.PounceRemaining=Mathf.Clamp(delta.magnitude+3,7,PounceRange(s));
            s.PouncePrey=CombatPrey(s,s.Prey)?s.Prey:null;
            s.PouncePreyId=s.PouncePrey==null?0:s.PouncePrey.id;
            s.PounceWindupUntil=now+PounceWindup(s);
            s.PounceVictims.Clear();s.SwingSamples.Clear();SamplePrey(s);
            Main.LogInfo("AOT_POUNCE windup id="+s.Id);
            return true;
        }

        internal static void CancelPounce(TitanState s)
        {
            s.PounceWindupUntil=s.PounceUntil=s.PounceHeight=s.PounceRemaining=0;
            s.PouncePrey=null;s.PouncePreyId=0;
            s.CoordinateVictim=null;s.CoordinateVictimId=0;
            s.PounceVictims.Clear();s.SwingSamples.Clear();s.Actor.position_height=0;
        }
        private static void EndPounce(TitanState s)
        {
            float now=Main.SimulationTime;
            int hits=s.PounceVictims.Count;
            CancelPounce(s);s.SwingAt=now;s.LandingAt=now;
            bool controlled=s.PlayerControlled||Shifters.IsForm(s.Actor);
            s.ExposedUntil=s.NextHunt=now+(controlled?(Agile(s)?1.5f:2.4f):(Agile(s)?2.1f:2.8f));
            s.PounceReadyAt=now+(controlled?(Agile(s)?7:11):(Agile(s)?10:14));
            Sounds.Play(Cue.HeavyStep, s.Actor.current_position);
            Main.LogInfo("AOT_POUNCE landed id="+s.Id+" hits="+hits);
        }
        private static bool TickPounce(TitanState s)
        {
            float now=Main.SimulationTime;
            if (s.PounceWindupUntil>0)
            {
                if(!s.PlayerControlled&&AttackPrey(s,s.PouncePrey)&&s.PouncePrey.id==s.PouncePreyId)
                {
                    Vector2 aim=PounceAim(s,s.PouncePrey)-s.Actor.current_position;
                    // Follow during crouch, then lock at launch. Never home
                    // midair, and keep the HUD telegraph on the actual lane.
                    if(aim.sqrMagnitude>.1f)
                    {
                        s.PounceDirection=s.Facing=aim.normalized;
                        s.PounceRemaining=Mathf.Clamp(aim.magnitude+3,7,PounceRange(s));
                    }
                }
                if (now<s.PounceWindupUntil) {SamplePrey(s);return true;}
                s.PounceWindupUntil=0;s.PounceStartedAt=s.PounceStepAt=now;
                s.PounceUntil=now+s.PounceRemaining/PounceSpeed(s);
                SamplePrey(s); Sounds.Play(Cue.TitanSwing, s.Actor.current_position);
                return true;
            }
            if (s.PounceUntil<=0) return false;
            float elapsed=Mathf.Max(0,Mathf.Min(now,s.PounceUntil)-s.PounceStepAt);
            Vector2 start=s.Actor.current_position;
            float distance=Mathf.Min(s.PounceRemaining,elapsed*PounceSpeed(s));
            bool clear=Advance(s,s.PounceDirection,distance);
            s.PounceRemaining-=Vector2.Distance(start,s.Actor.current_position);
            float progress=Mathf.Clamp01((now-s.PounceStartedAt)/(s.PounceUntil-s.PounceStartedAt));
            s.PounceHeight=Mathf.Sin(progress*Mathf.PI)*(Agile(s)?3.5f:2);
            s.Actor.position_height=s.PounceHeight;s.Running=true;
            bool controlled=s.PlayerControlled||Shifters.IsForm(s.Actor);
            int limit=controlled?2:1;
            if (elapsed>0 && now<=s.PounceUntil+.25f && s.PounceVictims.Count<limit)
            {
                Vector2 finish=s.Actor.current_position;
                float height=PounceReachHeight(s), impact=controlled?1.35f:1.15f;
                foreach(Actor a in AttackActors(s,start,finish,3.8f))
                {
                    if (s.PounceVictims.Count>=limit) break;
                    if (!AttackPrey(s,a) || s.PounceVictims.Contains(a.id)) continue;
                    if (TouchesAttack(s,a,start,finish,3.8f,height,
                        s.PounceStepAt,s.PounceUntil,false) && ClearStrike(finish,a.current_position))
                    {
                        s.PounceVictims.Add(a.id);
                        if(ContactDamage(s,a,SwipeDamage(s.Actor)*impact,true))return true;
                        if(!Valid(s))return true;
                    }
                }
            }
            s.PounceStepAt=now;
            // Horizontal collision is always the grounded collision sweep.
            // The visual jump must never permit skipping an intact wall.
            if (!clear || now>=s.PounceUntil || s.PounceRemaining<.05f) EndPounce(s);
            else if(s.PounceVictims.Count<limit)SamplePrey(s);
            return true;
        }
    }
}
