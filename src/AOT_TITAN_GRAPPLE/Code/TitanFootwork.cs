using UnityEngine;

namespace AotWings
{
    internal static partial class Titans
    {
        // A short committed step between actions, never an extra dodge during
        // recovery, a teleport, or a moving hitbox during an active strike.
        internal static void CancelFootwork(TitanState s)
        { s.FootworkUntil=0;s.FootworkPrey=null;s.FootworkPreyId=0; }

        internal static bool CombatStep(TitanState s,Actor prey,float dt)
        {
            float now=Main.SimulationTime;
            bool busy=Reacting(s)||s.PlayerControlled||s.Captive!=null||s.AttackAt>0||
                s.PounceWindupUntil>0||s.PounceUntil>0||s.RushWindupUntil>0||s.RushUntil>0||
                s.KickAt>0||s.ColossalMeleeAt>0||s.ColossalComboAt>0||
                s.SteamWindupUntil>0||s.SteamUntil>0||DefenseActive(s)||
                now<s.NextHunt||now<s.ExposedUntil;
            if(busy||!CombatPrey(s,prey)||!CanReachSwing(s,prey))
            {CancelFootwork(s);return false;}
            Vector2 position=s.Actor.current_position;
            Vector2 offset=prey.current_position-position;
            float distance=offset.magnitude;
            float reach=s.Colossal?Colossal.SweepRadius:SwipeReach(s.Actor);
            // A target behind the nape remains an opportunity for the scout;
            // footwork does not instantly turn around to erase that opening.
            if(distance<.15f||distance>reach+2.5f||
                Vector2.Dot(offset.normalized,s.Facing)<.05f||
                !ClearStrike(position,prey.current_position))
            {CancelFootwork(s);return false;}

            if(s.FootworkUntil>0)
            {
                if(s.FootworkPrey!=prey||s.FootworkPreyId!=prey.id||now>=s.FootworkUntil||
                    Vector2.Distance(position,s.FootworkGoal)<.12f)
                {CancelFootwork(s);return false;}
                return TickCombatStep(s,prey,dt);
            }
            if(now<s.FootworkDecisionAt)return false;
            bool agile=Agile(s);
            s.FootworkDecisionAt=now+(s.Colossal?8:s.Armored?4:agile?2.8f:4.5f);
            float crowd=FootworkCrowd(s,position);
            bool close=distance<reach*.35f;
            bool crossing=agile&&Vector2.Dot(offset.normalized,s.Facing)<.55f&&
                PreyVelocity(prey).sqrMagnitude>49;
            // Reposition for space or a crossing opponent. Never delay a
            // clean attack with an unrelated random dance step.
            if(!close&&crowd<.7f&&!crossing)return false;
            s.PursuitVelocity=Vector2.zero;

            Vector2 forward=offset/distance,side=new Vector2(-forward.y,forward.x);
            float stride=s.Colossal?.8f:s.Armored?1.2f:agile?2.1f:1.4f;
            float sign=(s.Id+s.AttackSequence)%2==0?1:-1;
            Vector2 goal=position;float best=0;
            for(int i=0;i<6;i++)
            {
                float lateral=i%2==0?sign:-sign;
                // Side-and-back when crowded/too close; side-and-in when at
                // the edge of reach. Each choice is fixed for this one step.
                float radial=distance<reach*.4f?-.55f:distance>reach*.85f?.5f:0;
                if(i>=4)radial=-.7f;
                Vector2 direction=(side*lateral+forward*radial).normalized;
                Vector2 candidate=position+direction*stride*(i>=2?.75f:1);
                if(Vector2.Distance(ClipMovement(s.Actor,position,candidate),candidate)>.03f||
                    !ClearStrike(candidate,prey.current_position))continue;
                float gap=Vector2.Distance(candidate,prey.current_position);
                if(gap<Mathf.Min(distance,reach*.3f)||gap>reach+2.5f)continue;
                float newCrowd=FootworkCrowd(s,candidate);
                if(newCrowd>crowd+.2f)continue;
                float score=(crowd-newCrowd)*2+(close?(gap-distance):crossing?.6f:0)-
                    Mathf.Abs(gap-reach*.65f)*.12f;
                if(score>best){best=score;goal=candidate;}
            }
            if(best<=0)return false;
            s.FootworkPrey=prey;s.FootworkPreyId=prey.id;
            s.FootworkStart=position;s.FootworkGoal=goal;s.FootworkStartedAt=now;
            s.FootworkUntil=now+(s.Colossal?1.1f:agile?.85f:.95f);
            return TickCombatStep(s,prey,dt);
        }
        private static float FootworkCrowd(TitanState s,Vector2 point)
        {
            float crowd=0;
            foreach(TitanState other in Active)
            {
                if(other==s||!Valid(other)||Hostile(other.Actor)!=Hostile(s.Actor))continue;
                float spacing=s.Colossal||other.Colossal?3:2;
                crowd+=Mathf.Max(0,spacing-Vector2.Distance(point,other.Actor.current_position));
            }
            return crowd;
        }
        private static bool TickCombatStep(TitanState s,Actor prey,float dt)
        {
            float now=Main.SimulationTime;
            Vector2 position=s.Actor.current_position;
            Vector2 delta=s.FootworkGoal-position;
            float duration=Mathf.Max(.01f,s.FootworkUntil-s.FootworkStartedAt);
            float progress=Mathf.Clamp01((now-s.FootworkStartedAt)/duration);
            float total=Vector2.Distance(s.FootworkStart,s.FootworkGoal);
            // Smooth acceleration/deceleration; travel remains tied to dt and
            // the existing swept collision/footstep/walking animation path.
            float speed=total/duration*6*progress*(1-progress)*Events.TitanSpeedMultiplier;
            Vector2 next=position+delta.normalized*Mathf.Min(delta.magnitude,speed*Mathf.Max(0,dt));
            if(FootworkCrowd(s,next)>FootworkCrowd(s,position)+.08f)
            {CancelFootwork(s);return false;}
            s.Running=false;
            s.Facing=Turn(s.Facing,prey.current_position-position,(s.Colossal?45:Agile(s)?140:85)*Mathf.Max(0,dt));
            if(!Advance(s,delta,Mathf.Min(delta.magnitude,speed*Mathf.Max(0,dt))))
            {CancelFootwork(s);return s.Moving;}
            return true;
        }
    }
}
