using System.Collections.Generic;
using UnityEngine;

// ===== 超大型巨人的近战判定：践踏、横扫、拍击的范围与命中。 =====

namespace AotWings
{
    internal static partial class Colossal
    {
        internal const float StompRadius=4.5f, SweepRadius=11f, SweepHeight=12f;
        internal const float StompWindup=1.25f, SweepWindup=1.4f;
        internal static bool GroundMelee(int kind){return kind==1||kind==5;}
        internal static float MeleeWindup(int kind){return kind==5?1.6f:kind==6?1.1f:kind==1?StompWindup:SweepWindup;}
        internal static string MeleeAction(int kind){return kind==5?"doubleslam":kind==6?"highswat":kind==1?"stomp":"sweep";}

        private static bool TryMelee(TitanState s)
        {
            float now=Main.SimulationTime;
            if(now<s.ColossalMeleeReadyAt||s.ColossalMeleeAt>0)return false;
            Actor target=null;float nearest=SweepRadius*SweepRadius;
            var nearbyActors=Titans.NearbyCombatActors(s,s.Actor.current_position,SweepRadius);
            foreach(Actor a in nearbyActors)
            {
                if(!Titans.GroundPrey(a)||TitanGrab.Owns(a)||Titans.PreyAltitude(a)>16)continue;
                float d=(a.current_position-s.Actor.current_position).sqrMagnitude;
                Vector2 to=a.current_position-s.Actor.current_position;
                if(d>.01f&&Vector2.Dot(to.normalized,s.Facing)<.55f)continue;
                if(d>=nearest||!Titans.ClearStrike(s.Actor.current_position,a.current_position))continue;
                nearest=d;target=a;
            }
            if(target==null)return false;
            Titans.CancelFootwork(s);
            Vector2 delta=target.current_position-s.Actor.current_position;
            Vector2 direction=delta.sqrMagnitude>.01f?delta.normalized:s.Facing;
            if(direction.sqrMagnitude<.01f)direction=Vector2.down;
            direction=Titans.Turn(s.Facing,direction,15);
            bool stomp=Titans.PreyAltitude(target)<=2.5f&&nearest<=6.5f*6.5f&&s.LastColossalAttack!=1;
            int nearby=0;
            foreach(Actor a in nearbyActors)
                if(Titans.GroundPrey(a)&&!TitanGrab.Owns(a)&&Titans.PreyAltitude(a)<=3&&
                    (a.current_position-s.Actor.current_position).sqrMagnitude<6*6&&
                    Titans.ClearStrike(s.Actor.current_position,a.current_position)&&++nearby==2)break;
            float altitude=Titans.PreyAltitude(target);
            s.ColossalMeleeKind=altitude>SweepHeight||altitude>4&&s.LastColossalAttack!=6?6:
                nearby>=2&&s.LastColossalAttack!=5?5:stomp?1:2;
            stomp=GroundMelee(s.ColossalMeleeKind);
            PrepareMeleeCombo(s,target);
            s.ColossalMeleeDirection=s.Facing=direction;
            s.ColossalMeleePoint=s.Actor.current_position+direction*Mathf.Min(2.5f,delta.magnitude);
            s.ColossalMeleeStartedAt=now;
            s.ColossalMeleeAt=now+MeleeWindup(s.ColossalMeleeKind);
            Sounds.Play(Cue.TitanSwing, s.Actor.current_position);
            Main.Notify(s.ColossalMeleeKind==5?"超大型巨人举起双拳：离开落点，或升高躲避！":s.ColossalMeleeKind==6?"超大型巨人抬手拍空：横向转移，避开前方扇形！":stomp?"超大型巨人抬脚践踏：离开红圈，或升高躲避！":"超大型巨人准备横扫：绕到身后，或退出扇形范围！");
            return true;
        }

        private static bool TickMelee(TitanState s)
        {
            if(s.ColossalComboAt>0)
            {
                if(Main.SimulationTime<s.ColossalComboAt)return true;
                if(FollowMelee(s))return true;
                Titans.ClearCombo(s);
            }
            if(s.ColossalMeleeAt<=0)return false;
            float now=Main.SimulationTime;
            if(now<s.ColossalMeleeAt)return true;
            bool stomp=GroundMelee(s.ColossalMeleeKind);
            bool slam=s.ColossalMeleeKind==5,high=s.ColossalMeleeKind==6;

            s.ColossalMeleeAt=0;s.LastColossalAttack=s.ColossalMeleeKind;s.SwingAt=now;
            s.ColossalMeleeReadyAt=now+(slam?10:high?9:stomp?8:9);
            s.ExposedUntil=s.NextHunt=now+(slam?3.4f:high?2.8f:stomp?2.6f:3f)+(s.ComboStep>0?1:0);
            var victims=new List<Actor>();
            Vector2 origin=s.Actor.current_position;
            foreach(Actor a in Titans.NearbyCombatActors(s,origin,SweepRadius))
            {
                if(!Titans.GroundPrey(a)||TitanGrab.Owns(a))continue;
                if(s.ComboStep>0&&(a!=s.ComboTarget||a.id!=s.ComboTargetId))continue;
                Vector2 offset=a.current_position-origin;
                if(stomp)
                {
                    if(Titans.PreyAltitude(a)>(slam?3:2.5f)||
                        (a.current_position-s.ColossalMeleePoint).sqrMagnitude>StompRadius*StompRadius)continue;
                }
                else if(Titans.PreyAltitude(a)>(high?16:SweepHeight)||offset.sqrMagnitude>SweepRadius*SweepRadius||
                    offset.sqrMagnitude>.01f&&Vector2.Dot(offset.normalized,s.ColossalMeleeDirection)<(high?.55f:.3f))continue;
                if(!Titans.ClearStrike(origin,a.current_position))continue;
                if(stomp&&!Titans.ClearStrike(s.ColossalMeleePoint,a.current_position))continue;
                victims.Add(a);
            }
            Vector2 contact=stomp?s.ColossalMeleePoint:origin;
            victims.Sort((a,b)=>(a.current_position-contact).sqrMagnitude.CompareTo((b.current_position-contact).sqrMagnitude));
            int hits=0,limit=s.ComboStep>0||high?1:stomp?3:2;
            foreach(Actor a in victims)
            {
                if(hits>=limit)break;
                if(!Titans.GroundPrey(a))continue;
                hits++;
                int health=a.getHealth();
                Hit.Invoke(a,new object[]{Main.Options.TitanDamage*(slam?1.05f:high?.9f:stomp?1f:.85f)*(s.ComboStep>0?.55f:1),true,AttackType.Weapon,s.Actor,false,false,false});
                if((s.ComboTarget==a&&s.ComboTargetId==a.id)&&
                    (!a.exists||!a.hasHealth()||a.getHealth()<health))s.SwingConnected=true;
                if(!Titans.Valid(s))return true;
            }
            if(stomp)WallImpact.GroundDust(contact);
            if (stomp) Sounds.Play(Cue.HeavyStep, contact);
            else if (hits > 0) Sounds.Play(Cue.TitanImpact, contact);
            Main.LogInfo("AOT_COLOSSAL "+MeleeAction(s.ColossalMeleeKind)+" id="+s.Id+" hits="+hits);
            if(s.ComboLeft>0&&(s.PlayerControlled||s.SwingConnected))s.ColossalComboAt=now+.8f*6/11f;
            else Titans.ClearCombo(s);
            return true;
        }
    }
}
