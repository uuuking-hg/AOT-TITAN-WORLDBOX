using UnityEngine;

// ===== 超大型巨人的攻城行为：接近墙段、蓄力踢击、破口生成。 =====

namespace AotWings
{
    internal static partial class Colossal
    {
        private static void LoadSiege(TitanState state)
        {
            if(state.ColossalSiegeLoaded)return;
            state.ColossalSiegeLoaded=true;
            var data=Titans.Data(state.Actor);
            data.get("aot_colossal_breached_ring",out int ring,-1);
            if(ring<0||ring>2)return;
            state.ColossalBreachedRing=ring;
            data.get("aot_colossal_retreat_x",out float x,state.Actor.current_position.x);
            data.get("aot_colossal_retreat_y",out float y,state.Actor.current_position.y);
            state.ColossalRetreatPoint=new Vector2(x,y);
        }

        private static void RecordBreach(TitanState state,int ring)
        {
            state.ColossalBreachedRing=ring;
            state.ColossalDefenseCheckAt=0;
            Vector2 start=state.Actor.current_position;
            Vector2 away=state.KickDirection.normalized * -1f;
            Vector2 lateral=new Vector2(-away.y,away.x);
            Vector2 retreat=start;
            float bestDistance=0;
            for(int attempt=0;attempt<3;attempt++)
            {
                int side=attempt==2?-1:attempt;
                Vector2 candidate=Titans.ClipMovement(state.Actor,start,start+away*20f+lateral*(side*9f));
                float distance=Vector2.Dot(candidate-start,away);
                if(distance<=bestDistance)continue;
                retreat=candidate;
                bestDistance=distance;
            }
            state.ColossalRetreatPoint=retreat;
            var data=Titans.Data(state.Actor);
            data.set("aot_colossal_breached_ring",ring);
            data.set("aot_colossal_retreat_x",retreat.x);
            data.set("aot_colossal_retreat_y",retreat.y);
        }

        private static int NextRing(TitanState state)
        {
            int next=-1;
            foreach(Walls.Wall wall in Walls.Built)
                if(wall.Ring>state.ColossalBreachedRing&&(next<0||wall.Ring<next))
                    next=wall.Ring;
            return next;
        }

        private static bool HasDefenders(int breachedRing,int nextRing)
        {
            Walls.Wall boundary=Walls.SiegeBoundary(breachedRing);
            Walls.Wall inner=Walls.SiegeBoundary(nextRing);

            if(boundary==null)return true;
            foreach(Actor actor in World.world.units)
            {
                if(!Titans.HumanPrey(actor))continue;
                Vector2 position=actor.current_position;
                if(Walls.WithinBoundary(boundary,position) &&
                    (inner==null||!Walls.WithinBoundary(inner,position)))return true;
            }
            return false;
        }

        private static bool HoldOrRetreat(TitanState state,float dt)
        {
            if(state.ColossalBreachedRing<0)return false;
            if (SiegeEvents.OwnsBoss(state))
            {
                if (SiegeEvents.Withdrawing && Vector2.Distance(state.Actor.current_position,state.ColossalRetreatPoint)>1f)
                    Walk(state,state.ColossalRetreatPoint,dt);
                return SiegeEvents.Withdrawing;
            }
            float now=Main.SimulationTime;
            if(now>=state.ColossalDefenseCheckAt)
            {
                state.ColossalDefenseCheckAt=now+1.5f;
                int next=NextRing(state);
                bool hold=next<0 || HasDefenders(state.ColossalBreachedRing,next);
                if(hold!=state.ColossalHolding)
                {
                    state.ColossalHolding=hold;
                    state.SiegeTarget=null;
                    state.SiegeSearchAt=0;
                    Titans.CancelFootwork(state);
                    if(hold)Main.Notify(next<0?"超大型巨人踢开最后一道城墙后撤退。":"这层防区仍有人类，超大型巨人退到缺口外。");
                    else Main.Notify("这层防区已经清空，超大型巨人正向下一道城墙推进。");
                    Main.LogInfo("AOT_COLOSSAL siege id="+state.Id+" breached="+state.ColossalBreachedRing+" next="+next+" holding="+hold);
                }
            }
            if(!state.ColossalHolding)return false;
            if(Vector2.Distance(state.Actor.current_position,state.ColossalRetreatPoint)>1f)
                Walk(state,state.ColossalRetreatPoint,dt);
            return true;
        }
    }
}
