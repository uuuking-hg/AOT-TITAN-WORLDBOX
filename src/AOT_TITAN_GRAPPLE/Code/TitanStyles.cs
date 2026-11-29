using UnityEngine;

namespace AotWings
{
    internal static partial class Titans
    {
        // Every move shares the existing one-contact-per-victim sweep. Its
        // profile changes reach/height/arc, not the native damage/death path.
        internal static string MoveAction(TitanMove move)
        {
            switch(move)
            {
                case TitanMove.Palm:return "palm";
                case TitanMove.Reach:return "reach";
                case TitanMove.Rake:return "rake";
                case TitanMove.Lunge:return "lunge";
                case TitanMove.Shoulder:return "shoulder";
                case TitanMove.Jab:return "jab";
                case TitanMove.Hook:return "hook";
                case TitanMove.Uppercut:return "uppercut";
                default:return "attack";
            }
        }
        internal static string MoveWindup(TitanMove move)
        {return move==TitanMove.Swipe?"windup":MoveAction(move)+"windup";}
        internal static string MoveLabel(TitanMove move)
        {
            switch(move)
            {
                case TitanMove.Palm:return "下拍";
                case TitanMove.Reach:return "上撩抓击";
                case TitanMove.Rake:return "反手横抓";
                case TitanMove.Lunge:return "突进扑击";
                case TitanMove.Shoulder:return "肩撞";
                case TitanMove.Jab:return "直拳";
                case TitanMove.Hook:return "摆拳";
                case TitanMove.Uppercut:return "上勾拳";
                default:return "挥抓";
            }
        }
        internal static string DefenseLabel(TitanDefense defense)
        {return defense==TitanDefense.NapeCover?"护住后颈":defense==TitanDefense.Sidestep?"侧闪":defense==TitanDefense.Brace?"架臂防御":"举臂格挡";}
        private static Actor MoveTarget(TitanState s,Vector2 aim,bool useTracked=true,float radius=14)
        {
            if(useTracked&&!s.PlayerControlled&&CombatPrey(s,s.Prey))return s.Prey;
            Actor best=null;float nearest=radius*radius;
            foreach(Actor a in World.world.units)
            {
                if(!CombatPrey(s,a))continue;
                Vector2 delta=a.current_position-s.Actor.current_position;
                if(delta.sqrMagnitude>=nearest||delta.sqrMagnitude>.01f&&Vector2.Dot(delta.normalized,aim)<.15f)continue;
                if(!ClearStrike(s.Actor.current_position,a.current_position))continue;
                best=a;nearest=delta.sqrMagnitude;
            }
            return best;
        }
        private static TitanMove ChooseMove(TitanState s,Vector2 aim)
        {
            Actor target=MoveTarget(s,aim);
            float distance=target==null?0:Vector2.Distance(s.Actor.current_position,target.current_position);
            bool high=target!=null&&PreyAltitude(target)>3;
            int sequence=s.AttackSequence++;
            if(Shifters.IsForm(s.Actor))
            {
                if(high)return TitanMove.Uppercut;
                if(distance>SwipeReach(s.Actor)*.85f)return TitanMove.Hook;
                return sequence%3==0?TitanMove.Jab:sequence%3==1?TitanMove.Hook:TitanMove.Uppercut;
            }
            if(s.Armored)return distance>4&&sequence%2==0?TitanMove.Shoulder:TitanMove.Rake;
            if(s.Abnormal)return high?TitanMove.Reach:distance>4.5f?TitanMove.Lunge:TitanMove.Rake;
            return high?TitanMove.Reach:sequence%2==1&&distance<=SwipeReach(s.Actor)*.8f?TitanMove.Palm:TitanMove.Swipe;
        }
        private static float MoveWindupScale(TitanMove move)
        {
            return move==TitanMove.Palm?1.25f:move==TitanMove.Shoulder?1.5f:
                move==TitanMove.Lunge?1.3f:move==TitanMove.Jab?.9f:move==TitanMove.Uppercut?1.2f:1;
        }
        internal static float MoveDuration(TitanState s)
        {return s.Move==TitanMove.Palm?.55f:s.Move==TitanMove.Shoulder?.48f:s.Move==TitanMove.Jab?.28f:s.Move==TitanMove.Hook?.38f:Agile(s)?.36f:.48f;}
        internal static float MoveReach(TitanState s)
        {return SwipeReach(s.Actor)*(s.Move==TitanMove.Palm?.8f:s.Move==TitanMove.Jab?.85f:s.Move==TitanMove.Uppercut?.85f:1);}
        private static float MoveHeight(TitanState s)
        {return s.Move==TitanMove.Palm?3:5.5f+HeightOf(s.Actor)*2+(s.Move==TitanMove.Reach?3:s.Move==TitanMove.Uppercut?2:0);}
        internal static float MoveArc(TitanState s)
        {return s.Move==TitanMove.Jab||s.Move==TitanMove.Lunge||s.Move==TitanMove.Shoulder?.65f:s.Move==TitanMove.Palm?.4f:s.Move==TitanMove.Hook||s.Move==TitanMove.Rake?-.15f:.1f;}
        private static float MoveDamage(TitanState s)
        {return SwipeDamage(s.Actor)*(s.Move==TitanMove.Jab?.8f:s.Move==TitanMove.Palm?1.15f:s.Move==TitanMove.Uppercut?1.1f:s.Move==TitanMove.Lunge?.9f:1);}
        private static bool MoveGrabs(TitanState s)
        {return s.Move==TitanMove.Swipe||s.Move==TitanMove.Reach||s.Move==TitanMove.Rake;}
        private static void MoveAdvance(TitanState s,float now)
        {
            float distance=s.Move==TitanMove.Lunge?1.8f:s.Move==TitanMove.Shoulder?1.2f:0;
            if(distance<=0)return;
            float progress=1-(s.AttackAt-now)/Mathf.Max(.01f,s.SwingWindup);
            float allowed=Mathf.Clamp01((progress-.65f)/.35f)*distance;
            if(allowed>s.MoveTravel)Advance(s,s.AttackDirection,allowed-s.MoveTravel);
            // Consume blocked travel too; never store a dash to apply later.
            s.MoveTravel=Mathf.Max(s.MoveTravel,allowed);
        }
        internal static bool SiegeSkirmish(TitanState s,float dt)
        {
            if(ResolveSwing(s))return true;
            float now=Main.SimulationTime;
            if(now<s.NextHunt||now<s.ExposedUntil)return true;
            if(s.RushUntil>0||s.RushWindupUntil>0||now<s.SkirmishReadyAt)return false;
            Actor prey=MoveTarget(s,s.Facing,false,6);
            if(prey==null||!CanReachSwing(s,prey))return false;
            s.Prey=prey;s.PreyId=prey.id;
            if(CombatStep(s,prey,dt))return true;
            Vector2 aim=(prey.current_position-s.Actor.current_position).normalized;
            s.Facing=Turn(s.Facing,aim,110*Mathf.Max(0,dt));
            if(Vector2.Dot(s.Facing,aim)<.65f)return true;
            BeginSwing(s,s.Facing,SwingWindupFor(s));s.SkirmishReadyAt=now+5;
            return true;
        }
        internal static bool CanReachSwing(TitanState s,Actor prey)
        {return PreyAltitude(prey)<=5.5f+HeightOf(s.Actor)*2+(Shifters.IsForm(s.Actor)?2:s.Armored?0:3);}

        internal static bool DefenseActive(TitanState s)
        {return s.Defense!=TitanDefense.None&&Main.SimulationTime<s.DefenseUntil;}
        private static bool DefenseBusy(TitanState s)
        {
            float now=Main.SimulationTime;
            return Reacting(s)||s.Captive!=null||s.AttackAt>0||s.PounceUntil>0||s.PounceWindupUntil>0||
                s.RushUntil>0||s.RushWindupUntil>0||s.KickAt>0||s.ColossalMeleeAt>0||
                s.SteamUntil>0||s.SteamWindupUntil>0||now<s.NextHunt||now<s.ExposedUntil;
        }
        internal static string DefenseAction(TitanDefense defense)
        {return defense==TitanDefense.NapeCover?"napecover":defense==TitanDefense.Sidestep?"sidestep":defense==TitanDefense.Brace?"brace":"guard";}
        internal static bool TickDefense(TitanState s)
        {
            float now=Main.SimulationTime;
            if(s.Defense!=TitanDefense.None)
            {
                if(now>=s.DefenseUntil)
                {
                    s.Defense=TitanDefense.None;
                    s.NextHunt=s.ExposedUntil=now+(s.Colossal?.9f:.4f);
                    return true;
                }
                s.Actor.stopMovement();s.Actor.clearAttackTarget();s.Running=false;
                if(s.Defense==TitanDefense.Sidestep)
                {
                    float progress=Mathf.Clamp01((now-s.DefenseStartedAt)/Mathf.Max(.01f,s.DefenseUntil-s.DefenseStartedAt));
                    // Readable crouch first, then a bounded step, then settle.
                    float allowed=Mathf.SmoothStep(0,1,Mathf.Clamp01((progress-.2f)/.6f))*s.DefenseStepDistance;
                    if(allowed>s.DefenseMoved)Advance(s,s.DefenseDirection,allowed-s.DefenseMoved);
                    s.DefenseMoved=allowed;
                }
                return true;
            }
            if(now<s.DefenseReadyAt||DefenseBusy(s))return false;
            bool manual=s.PlayerControlled&&!Main.PointerBlocked&&Controls.Down(Controls.Release);
            Actor threat=null;
            if(!manual)
            {
                if(s.PlayerControlled)return false;
                threat=ObserveDefense(s);
                if(threat==null)return false;
            }
            bool rear=threat!=null&&AtRear(s,threat);
            Vector2 input=manual?ControllableUnit.getMovementVector():Vector2.zero;
            s.Defense=s.Colossal?TitanDefense.Brace:s.Armored?TitanDefense.Guard:
                Shifters.IsForm(s.Actor)?(s.AttackSequence%2==0?TitanDefense.Guard:TitanDefense.Sidestep):
                !rear&&(s.Abnormal||s.AttackSequence%3==1)?TitanDefense.Sidestep:TitanDefense.NapeCover;
            if(manual&&input.sqrMagnitude>.01f&&!s.Colossal)s.Defense=TitanDefense.Sidestep;
            ResetFlow(s);
            s.DefenseStartedAt=now;s.DefenseMoved=0;
            CancelFootwork(s);
            s.DefenseUntil=now+(s.Defense==TitanDefense.Sidestep?(s.Armored?.85f:Agile(s)?.62f:.75f):s.Colossal?1.8f:1.15f);
            s.DefenseReadyAt=now+(s.Armored?7:Shifters.IsForm(s.Actor)?5:s.Colossal?12:8);
            Vector2 to=threat==null?s.Facing:threat.current_position-s.Actor.current_position;
            if(to.sqrMagnitude<.01f)to=s.Facing;
            Vector2 side=new Vector2(-to.y,to.x).normalized;
            if((s.Id&1)==1)side=-side;
            s.DefenseStepDistance=s.Armored?1.3f:Agile(s)?2.5f:1.75f;
            if(manual&&input.sqrMagnitude>.01f)side=input.normalized;
            if(s.Defense==TitanDefense.Sidestep)
            {
                Vector2 start=s.Actor.current_position;
                float free=Vector2.Distance(start,ClipMovement(s.Actor,start,start+side*s.DefenseStepDistance));
                if(free<.6f && !manual)
                {side=-side;free=Vector2.Distance(start,ClipMovement(s.Actor,start,start+side*s.DefenseStepDistance));}
                s.DefenseStepDistance=Mathf.Min(s.DefenseStepDistance,free);
                if(free<.6f)
                {s.Defense=s.Armored||Shifters.IsForm(s.Actor)?TitanDefense.Guard:TitanDefense.NapeCover;s.DefenseUntil=now+1.15f;}
            }
            s.DefenseDirection=side;
            Main.LogInfo("AOT_DEFENSE id="+s.Id+" action="+s.Defense);
            return true;
        }
        private static float DefenseDamage(TitanState s,Actor attacker,bool nape)
        {
            if(attacker==null||!DefenseActive(s)||s.Captive!=null)return 1;
            float age=Main.SimulationTime-s.DefenseStartedAt;
            float remaining=s.DefenseUntil-Main.SimulationTime;
            // Raising/lowering hands is a real opening. Sidestep only moves
            // the body and never grants an invisible invulnerability window.
            if(age<.25f||remaining<.18f||s.Defense==TitanDefense.Sidestep)return 1;
            if(s.Defense==TitanDefense.NapeCover)return nape?.6f:1;
            if(nape)return 1;
            Vector2 delta=attacker.current_position-s.Actor.current_position;
            if(delta.sqrMagnitude>.01f&&Vector2.Dot(delta.normalized,s.Facing)<.35f)return 1;
            return s.Defense==TitanDefense.Brace?.65f:s.Armored?.45f:.55f;
        }
    }
}
