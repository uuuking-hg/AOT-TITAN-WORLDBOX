using System;
using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    internal static partial class RequirementTests
    {
        internal static void Run(Actor scout,int x,int y,int radius,System.Text.StringBuilder report)
        {
            Action<bool,string> check=(ok,label)=>{report.AppendLine((ok?"PASS ":"FAIL ")+label);if(!ok)throw new InvalidOperationException(label);};
            bool bounded=true;WorldTile deck=null,neighbor=null;
            foreach(var c in WallPlan.Create(x,y,radius))
            {
                WorldTile tile=World.world.GetTile(c.X,c.Y);Sprite sprite=Walls.DeckSprite(tile);
                bounded &= sprite!=null && sprite.bounds.size.x<=1.001f && sprite.bounds.size.y<=1.001f &&
                    Mathf.Abs(sprite.bounds.center.x)<0.001f && Mathf.Abs(sprite.bounds.center.y)<0.001f;
                if(deck==null && Walls.Custom(tile.tile_right)){deck=tile;neighbor=tile.tile_right;}
            }
            check(bounded,"every rendered wall and gate fits its actual one-tile footprint, with no overhanging facade");
            check(radius>=32,"citadel placement uses the expanded radius range");
            WorldTile camp;check(Walls.TryCamp(out camp),"camp has a valid land tile inside the citadel");
            check(Vector2.Distance(camp.posV3,new Vector2(x,y))<WallPlan.Radius(radius,2)-3,
                "camp lies inside Sina, not between rings or outside Maria");
            Vector2 savedPosition=scout.current_position;
            int originalRole=HumanRoles.Of(scout);
            try
            {
                float[] health=new float[3],damage=new float[3];
                for(int role=0;role<3;role++)
                {
                    Titans.Data(scout).set("aot_human_role",role);Titans.Refresh(scout);
                    var stats=(BaseStats)AccessTools.Field(typeof(Actor),"stats").GetValue(scout);
                    health[role]=stats["health"];damage[role]=stats["damage"];
                }
                check(health[1]>health[0] && damage[2]>damage[0] && HumanRoles.GasBurn(scout)>0,
                    "garrison gains health and elite gains damage through native actor stats");
                Titans.Data(scout).set("aot_human_role",0);
                check(HumanRoles.GasBurn(scout)==0.8f,"survey scouts consume less ODM gas");
                Grapple.Reset();
                check(Ramparts.Station(scout,deck) && Ramparts.Owns(scout),"human soldier can stand on a real blocking wall tile");
                float altitude=scout.position_height;
                AccessTools.Method(typeof(Actor),"updateFall").Invoke(scout,null);
                AccessTools.Method(typeof(Actor),"updateMovement").Invoke(scout,new object[]{0.016f,0f});
                check(scout.position_height==altitude && Ramparts.Owns(scout),"native gravity and movement preserve a wall-top soldier");
                check(Ramparts.Walk(scout,Vector2.right) && Ramparts.TileAt(scout.current_position)==neighbor,
                    "player wall walking moves to the adjoining actual deck tile");
                Ramparts.Walk(scout,Vector2.up*100);
                check(Walls.Custom(Ramparts.TileAt(scout.current_position)),"wall walking cannot step into empty air");
                Ramparts.Station(scout,deck);
                TopTileType saved=deck.top_type;
                try
                {
                    // Use a known valid biome from the camp rather than an assumed native ID.
                    deck.setTopTileType(camp.top_type);
                    Ramparts.Tick(0);
                    check(!Ramparts.Owns(scout) && Titans.Land(scout.current_tile),"destroyed wall safely dismounts its standing soldier");
                }
                finally {deck.setTopTileType(saved);}
                Ramparts.Station(scout,deck);Grapple.Tick(0);
                Grapple.Gas=Main.Options.GasCapacity;
                // A second wall tile is a real ODM anchor.
                WorldTile far=null;
                foreach(var c in WallPlan.Create(x,y,radius))
                    if(Vector2.Distance(deck.posV3,World.world.GetTile(c.X,c.Y).posV3)>10){far=World.world.GetTile(c.X,c.Y);break;}
                Grapple.FireAt(far.posV3,far);
                check(Grapple.Flying && !Ramparts.Owns(scout),"ODM launch transfers wall standing ownership into flight");
                Grapple.Reset();
                int soldiersBefore=Corps.Alive, postsBefore=Ramparts.Count;
                Events.Clear();Events.StartAt(camp);
                check(Events.Phase==DefensePhase.Preparation && Vector2.Distance(Events.Center,camp.posV3)<1,
                    "automatic defense creates its camp inside the innermost wall");
                check(Corps.Alive==soldiersBefore && Ramparts.Count==postsBefore,"starting defense does not create soldiers before training");
            }
            finally
            {
                Ramparts.Leave(scout,true);Ramparts.Clear();Events.Clear();Corps.Clear();
                Titans.Data(scout).set("aot_human_role",originalRole);Titans.Refresh(scout);
                scout.current_position=savedPosition;Grapple.Reset();Grapple.Tick(0);
            }
        }
    }
}
