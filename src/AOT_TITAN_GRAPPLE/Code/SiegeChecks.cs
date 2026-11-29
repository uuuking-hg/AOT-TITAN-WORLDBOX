using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    internal static class SiegeChecks
    {
        internal static void Run(int x,int y,System.Text.StringBuilder report)
        {
            Action<bool,string> check=(ok,label)=>{report.AppendLine((ok?"PASS ":"FAIL ")+label);if(!ok)throw new InvalidOperationException(label);};
            var terrain=new Dictionary<WorldTile,TopTileType>();
            Actor armor=null,regular=null;float time=Main.SimulationTime;
            try
            {
                for(int dx=1;dx<=3;dx++)for(int dy=-4;dy<=4;dy++)
                {
                    WorldTile tile=World.world.GetTile(x+dx,y+dy);terrain[tile]=tile.top_type;
                    tile.setTopTileType(AssetManager.top_tiles.get("aot_wall_maria"));
                }
                WorldTile inner=World.world.GetTile(x+5,y);terrain[inner]=inner.top_type;
                inner.setTopTileType(AssetManager.top_tiles.get("aot_wall_rose"));
                WorldTile native=World.world.GetTile(x+5,y+4);terrain[native]=native.top_type;
                native.setTopTileType(AssetManager.top_tiles.get("wall_order"));
                armor=Armored.Spawn(World.world.GetTile(x-3,y));
                TitanState state=Titans.Track(armor);
                check(Armored.Is(armor) && state.Armored,"armored titan registers a separate saved siege kind");
                regular=Titans.Spawn(World.world.GetTile(x-4,y-2));
                Titans.Data(regular).set("aot_titan_height",1.38f);Titans.Refresh(regular);
                check(armor.getMaxHealth()>regular.getMaxHealth()*2,"armored titan has greater health than an equally tall pure titan");
                state.Facing=Vector2.left;
                check(Motions.SpriteFor(armor).name.Contains("titan_armored_left/"),"armored titan uses its dedicated left-facing model");
                state.Facing=Vector2.right;
                check(Motions.SpriteFor(armor).name.Contains("titan_armored_right/"),"armored titan uses its dedicated right-facing model");
                Armored.Tick(state,0);
                check(state.RushWindupUntil>Main.SimulationTime && Walls.Custom(World.world.GetTile(x+1,y)),
                    "armored charge telegraphs before damaging a wall");
                check(Armored.Impact(state)==0 && armor.isAlive(),"a distant armored titan cannot remotely destroy its target");
                int steam=TitanSteam.TotalBursts;
                int departures=TitanSteam.Departures,impacts=WallImpact.TotalBursts;
                Main.SimulationTime=state.RushWindupUntil+0.01f;
                for(int i=0;i<12 && armor.isAlive();i++)Armored.Tick(state,.1f);
                check(!armor.isAlive() && state.SiegeSpent,"armored titan disappears once its real charge impacts the wall");
                bool clear=true;for(int dx=1;dx<=3;dx++)clear&=Titans.Land(World.world.GetTile(x+dx,y));
                check(clear,"armored impact clears a traversable opening through all three wall layers");
                check(Walls.Custom(inner) && native.top_type==AssetManager.top_tiles.get("wall_order"),
                    "armored impact preserves the next ring and native masonry");
                check(Armored.Impact(state)==0,"spent siege actor cannot damage the wall twice");
                check(TitanSteam.TotalBursts==steam+1 && TitanSteam.Departures==departures+1 && TitanSteam.ActivePuffs>=8,
                    "armored titan leaves a dense steam departure without a duplicate combat death");
                check(WallImpact.TotalBursts==impacts+1 && WallImpact.ActiveRocks>0 && WallImpact.ActiveDust>0,
                    "a real wall impact emits both flying masonry and ground dust");
                regular.current_position=new Vector2(x-3.5f,y+.5f);
                Titans.Advance(Titans.Track(regular),Vector2.right,7);
                check(regular.current_position.x>x+3.2f,"ordinary titan crosses the actual armored breach on the ground");
                check(Walls.FirstSegment(new Vector2(x-3.5f,y+.5f),new Vector2(x+5.5f,y+.5f))==inner,
                    "later siege scan passes the existing breach and finds the next intact ring");
                // Move the opening away from the direct pursuit line. A real
                // actor must turn into it rather than keep walking into masonry.
                for(int dx=1;dx<=3;dx++)for(int dy=-4;dy<=4;dy++)
                    World.world.GetTile(x+dx,y+dy).setTopTileType(dy==3?terrain[World.world.GetTile(x+dx,y+dy)]:AssetManager.top_tiles.get("aot_wall_maria"));
                regular.current_position=new Vector2(x-3.5f,y+.5f);
                TitanNavigation.Clear();bool crossed=false,walkable=true;
                for(int i=0;i<160;i++)
                {
                    Vector2 direction=TitanNavigation.DesiredDirection(Titans.Track(regular),new Vector2(x+4.5f,y+.5f));
                    Titans.Advance(Titans.Track(regular),direction,.2f);
                    WorldTile foot=World.world.GetTile(Mathf.FloorToInt(regular.current_position.x),Mathf.FloorToInt(regular.current_position.y));
                    walkable&=Titans.Land(foot);
                    if(regular.current_position.x>x+3.3f){crossed=true;break;}
                }
                check(crossed && walkable,"ordinary titan navigates to an off-axis breach without crossing intact masonry");
                check(Walls.FirstSegment(new Vector2(x-3.5f,y+3.5f),new Vector2(x+5.5f,y+.5f))!=null,
                    "siege target scan finds the first remaining wall along an advance");
                // Health baseline dropped from 2400 to 1800 (a 25% cut), so the
                // guard tracks the shipped value rather than the old balance.
                check(Main.Options.TitanDamage>=350 && Main.Options.BodyDamageMultiplier<=.05f && Main.Options.TitanHealth>=1800,
                    "default combat balance gives titans overwhelming frontal strength");
                check(Titans.SwipeDamage(regular)>=Main.Options.TitanDamage,"tall titan strength increases with height");
                check(TitanSteam.ShouldEmit(true,true,false,true,AttackType.Weapon) &&
                    !TitanSteam.ShouldEmit(true,true,true,false,AttackType.None) &&
                    !TitanSteam.ShouldEmit(false,true,false,true,AttackType.Weapon),
                    "death steam distinguishes a kill from cleanup and non-titan deaths");
                // Use the real native death method and its Harmony patch.
                steam=TitanSteam.TotalBursts;
                AccessTools.Method(typeof(Actor),"die").Invoke(regular,new object[]{false,AttackType.Weapon,true,false});
                check(TitanSteam.TotalBursts==steam+1 && TitanSteam.ActivePuffs>0,"real titan combat death emits visible world steam");
                AccessTools.Method(typeof(Actor),"die").Invoke(regular,new object[]{false,AttackType.Weapon,true,false});
                check(TitanSteam.TotalBursts==steam+1,"repeated death callback cannot duplicate steam");
                for(int i=0;i<20;i++)TitanSteam.Emit(new Vector2(x,y),3,5);
                check(TitanSteam.ActiveClouds<=12 && TitanSteam.ActivePuffs<=288,"large death bursts obey the bounded steam pool");
                for(int i=0;i<10;i++)WallImpact.Emit(new Vector2(x,y),Vector2.right,21);
                check(WallImpact.ActiveBursts<=6 && WallImpact.ActiveRocks<=240 && WallImpact.ActiveDust<=96,
                    "multiple wall impacts obey bounded debris and dust budgets");
                WallImpact.Tick(5);
                check(WallImpact.ActiveBursts==0 && WallImpact.ActiveRocks==0 && WallImpact.ActiveDust==0,
                    "wall destruction debris and dust expire completely");
                TitanSteam.Tick(11);
                check(TitanSteam.ActiveClouds==0 && TitanSteam.ActivePuffs==0,"death steam expires and releases every active renderer");
            }
            finally
            {
                foreach(var entry in terrain)entry.Key.setTopTileType(entry.Value);
                if(armor!=null && armor.exists)armor.dieAndDestroy(AttackType.None);
                if(regular!=null && regular.exists)regular.dieAndDestroy(AttackType.None);
                TitanSteam.Clear();WallImpact.Clear();TitanNavigation.Clear();Main.SimulationTime=time;
            }
        }
    }
}
