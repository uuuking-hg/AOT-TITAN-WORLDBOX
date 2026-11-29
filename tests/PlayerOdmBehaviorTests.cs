using System;
using System.Reflection;
using AotWings;
using UnityEngine;
internal static class PlayerOdmBehaviorTests
{
    static int count;
    static void Check(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);count++;}
    static Actor Start(bool lava,bool fire,bool launch=true)
    {
        TitanGrab.Held=null;
        Grapple.Reset();Corps.Clear();Titans.Active.Clear();World.world=new MapWorld();Campaign.Enabled=false;Campaign.MissionActive=false;
        AotWings.Main.SimulationTime=10;Events.Enabled=false;Ramparts.Posts.Clear();
        Actor actor=new Actor{id=1,current_position=new Vector2(135,100)};actor.findCurrentTile(false);World.world.units.Add(actor);ControllableUnit.Controlled=actor;
        for(int x=146;x<=230;x++)for(int y=40;y<=220;y++)
        {WorldTile t=World.world.GetTile(x,y);t.Type.lava=lava;t.Fire=fire;}
        Grapple.Tick(0);
        if(!launch)return actor;
        WorldTile anchor=World.world.GetTile(165,100);anchor.Type.block=true;anchor.Type.mountains=true;
        Grapple.FireAt(anchor.posV3,anchor);
        Check(Grapple.Flying&&Grapple.HookCount==2,"production player launches and attaches both hooks");
        return actor;
    }
    static void Step(int frames)
    {for(int i=0;i<frames;i++){AotWings.Main.SimulationTime+=.03f;Grapple.Tick(.03f);}}
    static void Run()
    {
        Actor actor=Start(true,false);float gas=Grapple.Gas;
        Step(100);
        Check(actor.current_position.x>149&&actor.current_tile.Type.lava,"production player simulation crosses onto coordinates above lava");
        Check(Grapple.Flying&&Grapple.HookCount==2&&Grapple.Altitude>1,"lava crossing neither releases hooks nor forces landing");
        Check(Grapple.Velocity.magnitude>1&&Grapple.Gas<gas,"lava crossing retains movement and ordinary gas consumption");
        Check(OdmTerrain.OwnsFlight(actor),"possessed airborne player qualifies for native ground-correction bypass");
        Vector2 safe=(Vector2)typeof(Grapple).GetField("safeLanding",BindingFlags.NonPublic|BindingFlags.Static).GetValue(null);
        Check(safe.x<146,"lava never becomes the saved player landing site");
        actor=Start(false,true);Step(100);
        Check(actor.current_tile.Fire&&Grapple.Attached&&Grapple.Flying&&Grapple.Velocity.magnitude>1,"production player flight also crosses ground fire without a forced stop");
        actor=Start(true,true);Step(100);
        Check(actor.current_tile.Type.lava&&actor.current_tile.Fire&&Grapple.HookCount==2,"lava and ground fire together remain traversable in flight");
        Grapple.Release();Grapple.Altitude=.5f;Vector2 before=actor.current_position;Step(1);
        Check(!Grapple.Attached&&Grapple.Flying&&Grapple.Altitude>0,"release above a large lava lake retains a glide toward safe ground");
        Check(Vector2.Distance(before,actor.current_position)<1,"low-altitude correction does not teleport back across the lake");
        Check(!OdmTerrain.CanTraverse(actor.current_tile,false,0),"lava remains invalid for ground travel and landing");
        ControllableUnit.Controlled=null;Check(!OdmTerrain.OwnsFlight(actor),"loss of possession revokes player movement ownership");
        actor=Start(false,false);TitanGrab.Held=actor;Vector2 heldPosition=actor.current_position;float heldGas=Grapple.Gas;
        Step(3);
        Check(Vector2.Distance(heldPosition,actor.current_position)<.001f&&!Grapple.Flying&&Grapple.HookCount==0,
            "captured possessed soldier cannot fly or keep attached hooks through the production input tick");
        float stored;Titans.Data(actor).get("aot_gas",out stored,0f);
        Check(Math.Abs(stored-heldGas)<.001f,"captured player reset preserves remaining gas");
        TitanGrab.Held=null;Grapple.Tick(0);
        Check(Grapple.Scout==actor&&!Grapple.Flying&&Math.Abs(Grapple.Gas-heldGas)<.001f,
            "rescued possessed soldier resumes ground controls without supply reset");
        actor=Start(false,false,launch:false);
        Corps.AdoptCampaign(actor);
        Corps.Member rider=Corps.StateOf(actor);
        Campaign.Enabled = Campaign.MissionActive = true;
        Campaign.Save = new CampaignSave();
        Campaign.Data.MissionKind = 1;
        ControllableUnit.Controlled = null;
        Actor horse = Horses.Spawn(World.world.GetTile(134,100));
        Horses.Tick(.03f);
        UnityEngine.Random.value = .1f;
        Horses.ApproachMount(rider, new Vector2(200,100));
        Check(Corps.IsMounted(actor) && Horses.HidesBody(horse), "autonomous soldier binds to a live mount");
        ControllableUnit.Controlled = actor;
        Corps.Tick(.03f);
        Check(rider.PlayerOwned && Corps.IsMounted(actor) && Horses.HidesBody(horse) && horse.isAlive(),
            "possession retains the mounted soldier and the same horse");
        WorldTile plains=World.world.GetTile(150,100);
        Grapple.FireAt(plains.posV3,plains);
        Check(!Grapple.Flying && Corps.IsMounted(actor), "an invalid hook shot leaves the player mounted");
        WorldTile wall=World.world.GetTile(155,100);
        wall.Type.block=true;
        Grapple.FireAt(wall.posV3,wall);
        Check(Grapple.Flying&&rider.Horse==null&&horse.isAlive(),"the possessed soldier dismounts only when launching a valid hook");
        actor = Start(false, false);
        Step(8);
        float ordinarySpeed = Grapple.Velocity.magnitude;
        Grapple.SlashAt(new Vector2(180, 100));
        float ordinaryCooldown = Grapple.Cooldown;
        actor = Start(false, false);
        actor.addTrait(Levi.Trait);
        Step(8);
        Check(Grapple.Velocity.magnitude > ordinarySpeed * 1.2f && Grapple.Flying,
            "ordinary inputs accelerate Levi faster during the same swing");
        int bladeCount = Grapple.Blades;
        Grapple.SlashAt(new Vector2(180, 100));
        Check(Grapple.Cooldown < ordinaryCooldown * .7f && Grapple.Blades == bladeCount - 1,
            "Levi swings sooner while paying the usual blade cost");
        Console.WriteLine("PASS "+count+" production player Grapple simulation checks (offline engine/input doubles)");
    }
    static int Main(){try{Run();return 0;}catch(Exception ex){Console.WriteLine(ex);return 1;}}
}
