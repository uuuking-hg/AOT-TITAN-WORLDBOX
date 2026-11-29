using UnityEngine;

namespace AotWings
{
    internal static partial class Titans
    {
        // A chain is one bounded commitment to the original opponent. Losing
        // that opponent never transfers a follow-up to a fresh victim.
        internal static void ClearCombo(TitanState s)
        {
            s.ComboLeft=0;s.ComboQueued=false;s.ComboTarget=null;s.ComboTargetId=0;
            s.ColossalComboAt=0;
        }
        private static void PrepareCombo(TitanState s)
        {
            ClearCombo(s);s.ComboStep=0;
            float now=Main.SimulationTime;
            if(s.Colossal||now<s.ComboReadyAt)return;
            Actor target=MoveTarget(s,s.AttackDirection);
            if(!s.PlayerControlled&&(target==null||Random.value>
                (Shifters.IsForm(s.Actor)?.85f:s.Armored?.6f:s.Abnormal?.55f:.3f)))return;
            s.ComboLeft=Shifters.IsForm(s.Actor)?2:1;
            s.ComboTarget=target;s.ComboTargetId=target==null?0:target.id;
            s.ComboReadyAt=now+(Shifters.IsForm(s.Actor)?5:s.Armored?8:s.Abnormal?7:9);
        }
        internal static string ComboLabel(TitanState s)
        {
            if(s.AttackAt<=0&&s.ColossalMeleeAt<=0&&s.ColossalComboAt<=0)return "";
            return s.ComboStep>0?"连招第 "+(s.ComboStep+1)+" 段":
                s.ComboLeft>0&&s.PlayerControlled?"连招准备":"";
        }
        internal static bool ComboAnticipating(TitanState s)
        {return s.ComboLeft>0&&(s.PlayerControlled?s.ComboQueued:s.SwingConnected);}
        private static Actor SwingTarget(TitanState s)
        {return s.CoordinateVictim??(s.ComboLeft>0||s.ComboStep>0?s.ComboTarget:s.Prey);}
        private static TitanMove NextComboMove(TitanState s,Actor target)
        {
            bool high=target!=null&&PreyAltitude(target)>3;
            if(Shifters.IsForm(s.Actor))
                return s.Move==TitanMove.Jab?TitanMove.Hook:s.Move==TitanMove.Hook?TitanMove.Uppercut:TitanMove.Hook;
            if(s.Armored)return s.Move==TitanMove.Shoulder?TitanMove.Rake:TitanMove.Shoulder;
            if(s.Abnormal)
                return s.Move==TitanMove.Lunge||s.Move==TitanMove.Reach?TitanMove.Rake:high?TitanMove.Reach:TitanMove.Palm;
            return s.Move==TitanMove.Swipe?TitanMove.Palm:s.Move==TitanMove.Palm?TitanMove.Swipe:TitanMove.Rake;
        }
        private static bool TryComboSwing(TitanState s)
        {
            if(!ComboAnticipating(s)||s.Captive!=null)return false;
            Actor target=s.ComboTarget;
            if(target!=null&&(!AttackPrey(s,target)||!target.hasHealth()||target.id!=s.ComboTargetId))return false;
            if(s.CoordinateVictim!=null&&CoordinatePower.For(s)!=s.CoordinateVictim)return false;
            if(target==null&&!s.PlayerControlled)return false;
            TitanMove next=NextComboMove(s,target),previous=s.Move;
            Vector2 direction=s.AttackDirection;
            s.Move=next;
            if(target!=null)
            {
                Vector2 delta=target.current_position-s.Actor.current_position;
                // A dodge behind the giant, a wall, or leaving the next move's
                // range ends the chain. No homing dash or 180-degree snap.
                if(delta.sqrMagnitude>MoveReach(s)*MoveReach(s)||PreyAltitude(target)>MoveHeight(s)||
                    delta.sqrMagnitude>.01f&&Vector2.Dot(delta.normalized,direction)<.65f||
                    !ClearStrike(s.Actor.current_position,target.current_position))
                {s.Move=previous;return false;}
                if(delta.sqrMagnitude>.01f)direction=Turn(direction,delta.normalized,25);
            }
            s.ComboStep++;s.ComboLeft--;s.ComboQueued=false;
            s.SwingConnected=false;
            s.SwingAnimation="chain_"+MoveAction(previous)+"_"+MoveAction(next);
            s.MoveTravel=0;s.SwingAt=-100;
            float now=Main.SimulationTime;
            // The follow-up needs a readable wind-up of its own. At 0.28 s the
            // second swing arrived almost the instant the first recovery ended,
            // so the punish window after a whiffed sweep disappeared entirely and
            // the chain read as unavoidable. This floor keeps a telegraph without
            // making the chain trivially dodged by walking; the tracking window
            // in TitanAssault gives it a fair chance to land.
            s.SwingWindup = Mathf.Max(s.PlayerControlled ? .32f : .42f,
                SwingWindupFor(s) * MoveWindupScale(next) * .85f);
            s.AttackDirection=s.Facing=direction;s.AttackAt=now+s.SwingWindup;s.SwingAimAt=now;
            s.SwingVictims.Clear();s.SwingSamples.Clear();SamplePrey(s);
            Main.LogInfo("AOT_COMBO id="+s.Id+" step="+(s.ComboStep+1)+" move="+next);
            return true;
        }
        private static float ComboDamageScale(TitanState s)
        {return s.ComboStep==0?1:Shifters.IsForm(s.Actor)?(s.ComboStep==1?.75f:.6f):.55f;}
    }
}
