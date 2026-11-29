using UnityEngine;

// ===== 超大型巨人的连招序列与节奏控制。 =====

namespace AotWings
{
    internal static partial class Colossal
    {
        private static int FollowKind(int kind)
        {return kind==1?2:kind==2?5:kind==6?2:0;}
        private static void PrepareMeleeCombo(TitanState s,Actor target)
        {
            Titans.ClearCombo(s);s.ComboStep=0;s.SwingAnimation=null;
            s.SwingConnected=false;
            float now=Main.SimulationTime;
            if(FollowKind(s.ColossalMeleeKind)==0||now<s.ComboReadyAt||!s.PlayerControlled&&Random.value>.35f)return;
            s.ComboTarget=target;s.ComboTargetId=target.id;s.ComboLeft=1;
            s.ComboReadyAt=now+16;
        }
        private static bool FollowMelee(TitanState s)
        {
            int next=FollowKind(s.LastColossalAttack);
            Actor target=s.ComboTarget;
            if(next==0||s.ComboLeft<=0||(s.PlayerControlled?!s.ComboQueued:!s.SwingConnected)||
                !Titans.GroundPrey(target)||!target.hasHealth()||target.id!=s.ComboTargetId||TitanGrab.Owns(target))return false;
            Vector2 delta=target.current_position-s.Actor.current_position;
            float range=GroundMelee(next)?6.5f:SweepRadius;
            if(Titans.PreyAltitude(target)>(GroundMelee(next)?3:SweepHeight)||delta.sqrMagnitude>range*range||
                delta.sqrMagnitude>.01f&&Vector2.Dot(delta.normalized,s.ColossalMeleeDirection)<.65f||
                !Titans.ClearStrike(s.Actor.current_position,target.current_position))return false;
            Vector2 direction=s.ColossalMeleeDirection;
            if(delta.sqrMagnitude>.01f)
            {
                float angle=Mathf.MoveTowardsAngle(Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg,
                    Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg,20)*Mathf.Deg2Rad;
                direction=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            }
            s.SwingAnimation="chain_"+MeleeAction(s.LastColossalAttack)+"_"+MeleeAction(next);
            s.ComboLeft=0;s.ComboStep=1;s.ColossalComboAt=0;
            s.SwingConnected=false;
            s.ColossalMeleeKind=next;s.ColossalMeleeDirection=s.Facing=direction;
            s.ColossalMeleePoint=s.Actor.current_position+direction*Mathf.Min(2.5f,delta.magnitude);
            s.ColossalMeleeStartedAt=Main.SimulationTime;
            s.SwingWindup=Mathf.Max(1,MeleeWindup(next)*.85f);
            s.ColossalMeleeAt=Main.SimulationTime+s.SwingWindup;
            s.NextHunt=s.ExposedUntil=0;
            Sounds.Play(Cue.TitanSwing,s.Actor.current_position);
            Main.Notify("超大型巨人追击！"+(next==5?"双拳砸地，离开落点！":"横扫，绕背躲避！"));
            return true;
        }
    }
}
