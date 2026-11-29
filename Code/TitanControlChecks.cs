using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

// ===== 自检：巨人朝向与状态切换。 =====

namespace AotWings
{
    internal static class TitanControlChecks
    {
        internal static void Run(int x,int y,System.Text.StringBuilder report)
        {
            Action<bool,string> check=(ok,label)=>{report.AppendLine((ok?"PASS ":"FAIL ")+label);if(!ok)throw new InvalidOperationException(label);};
            var terrain=new Dictionary<WorldTile,TopTileType>();
            Actor previous=ControllableUnit.getControllableUnit(),titan=null,civilian=null;
            float time=Main.SimulationTime;
            try
            {

                titan=Titans.Spawn(World.world.GetTile(x-3,y));
                TitanState state=Titans.Track(titan);
                Vector2 start=titan.current_position;
                for(int dy=-4;dy<=4;dy++)
                {
                    WorldTile tile=World.world.GetTile(x+1,y+dy);terrain[tile]=tile.top_type;
                    tile.setTopTileType(AssetManager.top_tiles.get("aot_wall_maria"));
                }
                Titans.Possess(titan);state.PlayerControlled=true;
                check(ControllableUnit.getControllableUnit()==titan && !Titans.IsScout(titan),
                    "possessed titan stays a titan without receiving soldier ODM controls");
                Vector2 before=titan.current_position;
                AccessTools.Method(typeof(Actor),"updatePossessedMovementTowards").Invoke(titan,new object[]{1f,new Vector2(x+5,y+0.5f)});
                check(titan.current_position==before,"native possessed movement yields to the titan controller");
                Titans.Drive(state,0.2f,Vector2.right,Vector2.right*10,false,false,false);
                check(titan.current_position.x>before.x+0.1f,"player movement advances the real possessed titan");
                for(int i=0;i<20;i++)Titans.Drive(state,0.2f,Vector2.right,Vector2.right*10,false,false,false);
                check(titan.current_position.x<x+0.81f,"sustained player input stops before an intact wall");
                Titans.Drive(state,0,Vector2.zero,Vector2.left*10,false,false,false);
                check(state.Facing.x<-0.9f && Motions.SpriteFor(titan).name.Contains("_left/"),
                    "player aim selects the real left-facing titan animation");
                Titans.Drive(state,0,Vector2.zero,Vector2.right*10,false,false,false);
                check(state.Facing.x>0.9f && Motions.SpriteFor(titan).name.Contains("_right/"),
                    "player aim selects the real right-facing titan animation");
                state.PounceReadyAt=Main.SimulationTime;
                Titans.Drive(state,0,Vector2.zero,Vector2.right*10,false,true,false);
                check(state.PounceWindupUntil>Main.SimulationTime,"player pounce has a visible windup");
                Main.SimulationTime=state.PounceWindupUntil+0.01f;
                Titans.Drive(state,0,Vector2.zero,Vector2.right*10,false,false,false);
                Main.SimulationTime+=3;
                Titans.Drive(state,3,Vector2.zero,Vector2.right*10,false,false,false);
                check(state.PounceUntil==0 && state.ExposedUntil>Main.SimulationTime && titan.current_position.x<x+0.81f,
                    "player pounce cannot tunnel through a wall even with a long movement step");
                titan.position_height=100;
                Vector2 clipped=(Vector2)AccessTools.Method(typeof(Actor),"checkVelocityAgainstBlock").Invoke(titan,new object[]{new Vector2(x+5,y+0.5f)});
                check(clipped.x<x+0.81f,"native collision cannot bypass a wall when titan height exceeds its block height");
                AccessTools.Field(typeof(Actor),"velocity").SetValue(titan,new Vector3(100,0,100));
                AccessTools.Field(typeof(Actor),"under_forces").SetValue(titan,true);
                before=titan.current_position;
                AccessTools.Method(typeof(Actor),"updateVelocity").Invoke(titan,null);
                Titans.GroundTitan(titan);
                check(titan.current_position==before && titan.position_height==0,
                    "native jump and knockback velocity cannot carry a titan over the wall");
                foreach(string action in new[]{"jump","dash","backstep"})
                {
                    var field=AccessTools.Field(typeof(ControllableUnit),"_action_pressed_"+action);
                    object original=field.GetValue(null);field.SetValue(null,true);
                    try
                    {
                        string method="isActionPressed"+char.ToUpperInvariant(action[0])+action.Substring(1);
                        check(!(bool)AccessTools.Method(typeof(ControllableUnit),method).Invoke(null,null),
                            "native "+action+" action is suppressed only while controlling a titan");
                    }
                    finally {field.SetValue(null,original);}
                }
                titan.current_position=new Vector2(x-0.5f,y+0.5f);
                civilian=World.world.units.spawnNewUnit("human",World.world.GetTile(x+2,y),pSpawnHeight:0,pAdultAge:true);
                World.world.units.checkContainer();Titans.Refresh(civilian);civilian.setHealth(civilian.getMaxHealth());
                int health=civilian.getHealth();
                state.ExposedUntil=state.NextHunt=state.RushUntil=state.RushWindupUntil=0;
                state.AttackDirection=Vector2.right;state.AttackAt=Main.SimulationTime+0.1f;
                Main.SimulationTime+=0.2f;Titans.Drive(state,0,Vector2.zero,Vector2.right,false,false,false);
                check(civilian.getHealth()==health,"titan swipe cannot damage a human through an intact wall");
                WorldTile breach=World.world.GetTile(x+1,y);breach.setTopTileType(terrain[breach]);
                titan.current_position=start;state.ExposedUntil=state.NextHunt=0;
                bool crossed=Titans.Advance(state,Vector2.right,7);
                check(crossed && titan.current_position.x>x+2,"a real destroyed wall opening allows a grounded titan through");
            }
            finally
            {
                foreach(var entry in terrain)entry.Key.setTopTileType(entry.Value);
                if(titan!=null){ControllableUnit.remove(titan);if(titan.exists)titan.dieAndDestroy(AttackType.None);}
                if(civilian!=null && civilian.exists)civilian.dieAndDestroy(AttackType.None);
                if(previous!=null && previous.exists && previous.isAlive())ControllableUnit.setControllableCreature(previous);
                Main.SimulationTime=time;Grapple.Reset();Grapple.Tick(0);
            }
        }
    }
}
