using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    // Runtime restraint, never a permanent trait, status or saved health edit.
    internal static class TitanGrab
    {
        private static readonly List<Actor> NearbyScouts = new List<Actor>();
        // Seconds after a captive is freed during which the same titan cannot
        // grab again.
        private const float GrabGrace = 4f;
        private static readonly Dictionary<long,TitanState> Held = new Dictionary<long,TitanState>();
        private static readonly System.Reflection.MethodInfo Hit = AccessTools.Method(typeof(Actor),"getHit");
        internal static bool Owns(Actor a)
        {
            TitanState s;
            return a!=null && a.exists && Held.TryGetValue(a.id,out s) && s.Captive==a && s.CaptiveId==a.id;
        }
        internal static TitanState CaptorOf(Actor a)
        {
            TitanState s;
            return Owns(a)&&Held.TryGetValue(a.id,out s)?s:null;
        }
        internal static float GasOf(Actor a)
        {
            if (a==Grapple.Scout && ControllableUnit.getControllableUnit()==a) return Grapple.Gas;
            Corps.Member m=Corps.StateOf(a);
            if(m!=null && !m.PlayerOwned && ControllableUnit.getControllableUnit()!=a) return m.Gas;
            float gas;Titans.Data(a).get("aot_gas",out gas,Main.Options.GasCapacity);return gas;
        }
        internal static float Chance(TitanState s,Actor a,bool pounce=false)
        {
            // The armoured titan is a one-shot siege unit: its whole purpose is
            // to reach the wall and charge it. Letting it stop to grab and eat a
            // scout delayed the charge indefinitely and, on a bad roll, meant the
            // wall attack never happened at all. Excluding it here (Colossal was
            // already excluded) keeps the charge on its rails.
            if (!Titans.Valid(s) || !s.Actor.hasHealth() || s.Captive!=null || s.Colossal || s.Armored ||
                Shifters.IsForm(s.Actor) || !Titans.HumanPrey(a) || Titans.ProtectedOnWall(a) || !a.hasHealth() ||
                Shifters.IsForm(a) || Shifters.Pending(a) || Owns(a)) return 0;
            // Freshly rescued captives get a moment of grace; without it the
            // same soldier was snatched again a second after a nape strike freed
            // them, which made rescue pointless.
            float now = Main.SimulationTime;
            if (now < s.GrabBlockedUntil) return 0;
            bool wounded=a.getHealth()<=a.getMaxHealth()*.35f;
            bool empty=Titans.IsScout(a) && GasOf(a)<=.01f;
            float distance=Vector2.Distance(a.current_position,s.Actor.current_position);
            if(distance>Titans.SwipeReach(s.Actor) || Titans.EvadesSwipe(a,s.Actor) ||
                !Titans.ClearStrike(s.Actor.current_position,a.current_position))return 0;
            // A pounce must secure a grip while landing, unlike a planted swipe.
            // Keep one roll per actual contact; never multiply by a second roll.
            if(pounce)return s.Abnormal?.55f:.25f;
            float chance = wounded ? (empty ? .85f : .70f) : (empty ? .65f : .45f);
            if (s.Abnormal) chance += .10f;
            if (Titans.HorizontalPreySpeed(a) > 20) chance -= .06f;

            // Count other living ODM soldiers within ten tiles of the giant.
            int threats = 0;
            foreach (Actor other in Titans.NearbyCombatActors(s, s.Actor.current_position, 10, NearbyScouts))
            {
                if (other == a || !Titans.IsScout(other) || !other.hasHealth() || Owns(other)) continue;
                if (++threats < 2) continue;
                chance -= .10f;
                break;
            }
            return Mathf.Clamp(chance, .25f, .95f);
        }
        internal static bool TryCatch(TitanState s,Actor a,bool pounce=false)
        {
            float chance=Chance(s,a,pounce);
            if(chance<=0 || Random.value>=chance)return false;
            s.Captive=a;s.CaptiveId=a.id;s.CaptiveGround=a.current_position;
            s.GrabStartedAt=Main.SimulationTime;s.EatAt=Main.SimulationTime+(Titans.Agile(s)?4.6f:5.2f);
            Held[a.id]=s;
            Titans.ClearCombo(s);s.ComboStep=0;
            // Break flight through its owners, preserving blades and current gas.
            if(a==Grapple.Scout)Grapple.Reset();
            Corps.SuspendForShift(a);Ramparts.Leave(a,false);
            a.stopMovement();a.clearAttackTarget();
            s.AttackAt=s.RushUntil=s.RushWindupUntil=0;
            Titans.CancelPounce(s);s.Moving=s.Running=false;
            HoldPose(s);
            Main.Notify("有人被巨人抓住！趁它进食时斩后颈救人。");
            Main.LogInfo("AOT_GRAB titan="+s.Id+" captive="+a.id);
            return true;
        }
        internal static float Progress(TitanState s)
        {return Mathf.Clamp01((Main.SimulationTime-s.GrabStartedAt)/Mathf.Max(.01f,s.EatAt-s.GrabStartedAt));}
        internal static int HoldFrame(TitanState s)
        {
            return Mathf.Clamp(Mathf.RoundToInt(Progress(s)*11),0,11);
        }
        // Normalized pixel centres in redraw-titan-motion.py (80 px source).
        // The visible person and fingers
        // are one native sprite, so rendering order cannot separate the grip.
        private static readonly float[] HandTimes={0,.12f,.40f,.58f,.74f,1};
        private static readonly Vector2[] HandPoints={new Vector2(58,50),new Vector2(58,48),new Vector2(56,44),
            new Vector2(53,38),new Vector2(48,33),new Vector2(45,30)};
        private static Vector2 HandPoint(float p)
        {
            for(int i=1;i<HandTimes.Length;i++)if(p<=HandTimes[i])
            {
                float t=Mathf.InverseLerp(HandTimes[i-1],HandTimes[i],p);t=t*t*(3-2*t);
                return Vector2.Lerp(HandPoints[i-1],HandPoints[i],t);
            }
            return HandPoints[HandPoints.Length-1];
        }
        private static void HoldPose(TitanState s)
        {
            Actor a=s.Captive;
            Vector2 size=Motions.ModelSize(s.Actor);
            Vector2 hand=HandPoint(HoldFrame(s)/11f);
            float side=s.Facing.x<-.1f?-1:1;
            // Keep the restrained live actor beside its hand for targeting and
            // rescue. Only its normal sprite is hidden while in the grip pose.
            Vector2 previous=a.current_position;
            a.current_position=s.Actor.current_position+Vector2.right*(side*(hand.x-40)/80*size.x);
            Titans.CombatActorMoved(previous,a.current_position);
            a.position_height=Mathf.Max(1,size.y*(80-hand.y)/80);
            a.stopMovement();a.clearAttackTarget();
            ActorMotion.Sync(a);
        }
        internal static bool Tick(TitanState s)
        {
            if(s.Captive==null)return false;
            Actor a=s.Captive;
            if(!Titans.Valid(s)||!s.Actor.hasHealth()||!a.exists||a.id!=s.CaptiveId||!a.isAlive()||!a.hasHealth()||Shifters.IsForm(a))
            {Release(s);return false;}
            s.Actor.stopMovement();s.Actor.clearAttackTarget();s.Moving=s.Running=false;
            HoldPose(s);
            if(Main.SimulationTime>=s.EatAt)
            {
                // Native damage/death handling retains immunity, kill credit,
                // shifter escape and death counters; eating grants no immunity.
                Hit.Invoke(a,new object[]{(float)a.getMaxHealth()*4,true,AttackType.Weapon,s.Actor,false,false,false});
                if(!a.hasHealth())s.SwallowAt=Main.SimulationTime;
                if(a.exists&&!a.hasHealth())
                {
                    a.checkDeath();
                    // Count the native death first, then remove only its dead
                    // body: the captive is swallowed, not dropped as a corpse.
                    if(a.exists&&!a.isAlive())TitanSteam.RemoveBodyOnce(a);
                }
                Sounds.Play(Cue.Hit,s.Actor.current_position);
                Release(s);
                s.NextHunt = s.ExposedUntil = Main.SimulationTime + 1;
                if (!s.PlayerControlled && Titans.Valid(s))
                {
                    Titans.SetHuntPrey(s, null);
                    Titans.UpdateFocus(s);
                }
            }
            return true;
        }
        internal static void Release(TitanState s)
        {
            Actor a=s.Captive;long id=s.CaptiveId;
            s.Captive=null;s.CaptiveId=0;s.EatAt=0;
            // Only a real freed captive earns the grace. Release is also called
            // on stuns, nape hits and ownership changes with nobody in hand, and
            // granting immunity there handed the titan four free seconds of
            // can't-grab on every interrupt.
            if (a != null && a.exists && a.id == id)
                s.GrabBlockedUntil = Main.SimulationTime + GrabGrace;
            TitanState owner;
            if(Held.TryGetValue(id,out owner)&&owner==s)Held.Remove(id);
            if(a==null||!a.exists||a.id!=id)return;
            if(a.isAlive()&&a.hasHealth())
            {
                Vector2 safe=Titans.ClipMovement(a,s.Actor.current_position,s.CaptiveGround);
                Titans.CombatActorMoved(a.current_position,safe);
                a.current_position=safe;
            }
            a.position_height=0;ActorMotion.Sync(a);
        }
        internal static void Removed(Actor actor)
        {
            foreach(TitanState s in new List<TitanState>(Held.Values))
                if(s.Actor==actor||s.Captive==actor)Release(s);
        }
        internal static void Clear()
        {
            foreach(TitanState s in new List<TitanState>(Held.Values))Release(s);
            Held.Clear();
            NearbyScouts.Clear();
        }
    }
}
