using UnityEngine;

namespace AotWings
{
    // A single-use siege threat. Only its impact changes custom AOT masonry;
    // normal movement and ordinary titans always use the same solid collision.
    internal static class Armored
    {
        internal static bool Is(Actor actor)
        {
            if (!Titans.IsTitan(actor)) return false;
            int kind; Titans.Data(actor).get("aot_titan_kind", out kind, 0);
            return kind == 2;
        }

        internal static Actor Spawn(WorldTile tile)
        {
            Actor actor = Titans.Spawn(tile);
            if (actor == null) return null;
            Titans.Data(actor).set("aot_titan_kind", 2);
            Titans.Data(actor).set("aot_titan_height", 1.38f);
            actor.setName("铠之巨人", false);
            TitanState state = Titans.Track(actor); state.Armored = true; state.Abnormal = false;
            Titans.Refresh(actor); actor.setHealth(actor.getMaxHealth());
            Main.Notify("铠之巨人出现！蓄力后撞开一段城墙并消失，趁冲撞前绕后斩颈！");
            Main.LogInfo("AOT_ARMORED spawn id=" + actor.id);
            return actor;
        }

        internal static Actor SpawnAssault()
        {
            Walls.Wall outer = null;
            foreach (Walls.Wall wall in Walls.Built) if (outer == null || wall.Half > outer.Half) outer = wall;
            if (outer == null) { Main.Notify("先建造城墙，铠巨才有攻城目标"); return null; }
            // Reuse a stable attack lane. Later siege waves enter an existing
            // opening and threaten the next ring instead of widening Maria forever.
            int first = (outer.CenterX + outer.CenterY) & 3;
            for (int i = 0; i < 4; i++)
            {
                Vector2 direction = new[] { Vector2.down, Vector2.right, Vector2.up, Vector2.left }[(first+i)%4];
                for (int extra = 10; extra <= 24; extra += 2)
                {
                    Vector2 p = new Vector2(outer.CenterX+.5f, outer.CenterY+.5f) + direction*(outer.Half+extra);
                    WorldTile tile = World.world.GetTile(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));
                    if (!Titans.Land(tile) || tile.isOnFire() || tile.building != null) continue;
                    Actor actor = Spawn(tile);
                    if (actor != null) Titans.Track(actor).Facing = -direction;
                    return actor;
                }
            }
            Main.Notify("城外没有安全陆地，无法生成攻城铠巨"); return null;
        }

        internal static void SpawnAssaultView()
        {
            Actor actor=SpawnAssault();if(actor==null || Camera.main==null)return;
            TitanState state=Titans.Track(actor);
            Tick(state,0);
            Vector2 view=actor.current_position;
            if(state.SiegeTarget!=null)view=(view+(Vector2)state.SiegeTarget.posV3)*.5f;
            MoveCamera mover=Camera.main.GetComponent<MoveCamera>();
            if(mover!=null)mover.forceZoom(28);
            Camera.main.transform.position=new Vector3(view.x,view.y,Camera.main.transform.position.z);
        }

        internal static bool CanTarget(WorldTile tile)
        {
            if (!Walls.Custom(tile) || Walls.GateType(tile)) return false;
            return !ScenarioGates.InGateArea(tile, Walls.RingOf(tile), 7);
        }

        internal static void Tick(TitanState state, float dt)
        {
            SiegeEvents.RestoreTarget(state);
            if(TitanGrab.Tick(state))return;
            state.Running=false;
            Actor actor = state.Actor; float now = Main.SimulationTime;
            // The charge remains committed. On approach the Armored may
            // briefly strike a close attacker instead of ignoring the fight.
            if(state.RushUntil<=0&&state.RushWindupUntil<=0&&Titans.SiegeSkirmish(state,dt))return;
            if (!CanTarget(state.SiegeTarget))
            {
                state.RushUntil = state.RushWindupUntil = 0;
                if (SiegeEvents.OwnsBoss(state)) { Titans.Hunt(state, dt); return; }
                if (now < state.SiegeSearchAt) return;
                state.SiegeSearchAt = now + 2;
                // Attack the innermost ring that still has wall standing, not the
                // physically largest one. Always picking the biggest half meant
                // every drop of an armoured titan reopened the same outer wall,
                // so the Maria breach grew wider and wider while the inner rings
                // were never tested at all. Outside a siege there is no front
                // line to advance, so the original outermost pick is kept.
                Vector2 center = actor.current_position;
                float radius = -1;
                if (SiegeEvents.Enabled)
                {
                    float nearest = float.MaxValue;
                    foreach (Walls.Wall wall in Walls.Built)
                    {
                        if (wall.Ring < SiegeEvents.FrontRing) continue;
                        if (wall.Half >= nearest) continue;
                        nearest = wall.Half;
                        center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
                    }
                    if (nearest < float.MaxValue) radius = nearest;
                }
                if (radius < 0)
                {
                    foreach (Walls.Wall wall in Walls.Built)
                        if (wall.Half > radius) { radius = wall.Half; center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f); }
                }
                state.SiegeTarget = radius > 0 ? Walls.FirstSegment(actor.current_position, center) : null;
                if (!CanTarget(state.SiegeTarget))
                    state.SiegeTarget = Walls.NearestSegment(actor.current_position, -1, accept: CanTarget);
                if (state.SiegeTarget == null) { Titans.Hunt(state,dt); return; }
            }
            Vector2 delta = (Vector2)state.SiegeTarget.posV3 - actor.current_position;
            if (state.RushWindupUntil > 0)
            {
                if (now < state.RushWindupUntil) return;
                state.RushWindupUntil = 0; state.RushUntil = now + 3;
                Main.LogInfo("AOT_ARMORED charge id=" + actor.id);
            }
            if (state.RushUntil > 0)
            {
                state.Running=true;
                if (delta.magnitude <= 1.8f) { Impact(state); return; }
                if (!Titans.Advance(state,state.RushDirection,14*Main.Options.TitanMoveRate*dt))
                {
                    // Never destroy a distant target because some other terrain
                    // blocked the charge. The actual first wall must be nearby.
                    WorldTile hit = Walls.NearestSegment(actor.current_position);
                    if (CanTarget(hit) && Vector2.Distance(hit.posV3,actor.current_position) < 2)
                    { state.SiegeTarget = hit; Impact(state); return; }
                    state.RushUntil=0;state.SiegeTarget=null;state.SiegeSearchAt=now+2;
                    return;
                }
                if (now >= state.RushUntil) { state.RushUntil=0;state.SiegeTarget=null; }
                return;
            }
            // Route around terrain on the approach instead of repeatedly
            // charging into an obstruction. The final rush stays committed.
            Vector2 approach = (Vector2)state.SiegeTarget.posV3 - delta.normalized * 1.45f;
            bool clearCharge = delta.magnitude <= 10 && Titans.ClearStrike(actor.current_position, approach);
            state.Facing = clearCharge ? delta.normalized :
                TitanNavigation.DesiredDirection(state, state.SiegeTarget.posV3);
            if (clearCharge)
            {
                Titans.CancelFootwork(state);
                state.RushDirection = state.Facing; state.RushWindupUntil=now+1.1f;
                Main.Notify("铠巨正在蓄力撞墙！城门守军准备迎击缺口！");
                return;
            }
            state.Running=delta.magnitude>16;
            if (!Titans.Advance(state,state.Facing,(state.Running?6.2f:4.2f)*Main.Options.TitanMoveRate*dt))
            {
                WorldTile hit=Walls.NearestSegment(actor.current_position);
                if(CanTarget(hit) && Vector2.Distance(hit.posV3,actor.current_position)<2)state.SiegeTarget=hit;
                else { state.SiegeTarget=null;state.SiegeSearchAt=now+2; }
            }
        }

        internal static int Impact(TitanState state)
        {
            if (!Titans.Valid(state) || !state.Armored || state.SiegeSpent || !CanTarget(state.SiegeTarget) ||
                Vector2.Distance(state.Actor.current_position,state.SiegeTarget.posV3)>2) return 0;
            int removed = Walls.Breach(state.SiegeTarget,state.RushDirection, protectGate: true);
            if (removed<=0) { state.SiegeTarget=null;state.RushUntil=0;return 0; }
            state.SiegeSpent=true;
            if(ControllableUnit.isControllingUnit(state.Actor))Titans.ReleasePossession();
            WallImpact.Emit(state.SiegeTarget.posV3,state.RushDirection,removed);
            SiegeEvents.OnBreach(state,state.SiegeTarget.posV3);
            TitanSteam.Departure(state.Actor);
            // Remove combat presence immediately, keep a fading visual body
            // inside the steam. This scripted exit is not a combat kill.
            state.Actor.dieAndDestroy(AttackType.None);
            Main.Notify("铠之巨人撞开城墙后消失！缺口已可通行，普通巨人正在逼近！");
            Main.LogInfo("AOT_ARMORED impact id="+state.Id+" removed="+removed);
            return removed;
        }
    }
}
