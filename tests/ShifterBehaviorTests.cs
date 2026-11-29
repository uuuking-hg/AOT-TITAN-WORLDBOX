using System;
using System.Collections.Generic;
using AotWings;
internal static class ShifterBehaviorTests
{
    static int count;
    static void Check(bool value,string label){if(!value)throw new Exception("FAIL "+label);count++;}
    static void Reset()
    {
        Shifters.Clear();World.world=new MapWorld();AotWings.Main.Playing=true;AotWings.Main.Paused=AotWings.Main.Typing=false;AotWings.Main.SimulationTime=0;
        Events.Safe=true;Veterans.Wounded=false;Titans.Enemy=null;Titans.ForgetCount=0;TitanSteam.Sheds=0;ControllableUnit.Controlled=null;
        Corps.Squad.Clear();Grapple.Reset();Grapple.ScoutId=0;Grapple.Blades=20;
    }
    static Actor Inheritor()
    {
        Actor a=new Actor();a.addTrait(Shifters.Trait);World.world.units.Add(a);return a;
    }
    static void Step(float dt){AotWings.Main.SimulationTime+=dt;Shifters.Tick(dt);}
    static void Activate(Actor a){Check(Shifters.Begin(a,false),"begin allowed");Step(1.3f);Check(Shifters.IsForm(a),"windup activates giant");}
    static void MainRun()
    {
        Reset();Actor ordinary=new Actor();World.world.units.Add(ordinary);
        Check(!Shifters.Eligible(ordinary)&&!Shifters.Begin(ordinary,false),"ordinary human cannot transform");
        Actor a=Inheritor();a.Alive=false;Check(!Shifters.Begin(a,false),"dead inheritor cannot transform");a.Alive=true;
        a.Health=299;Check(!Shifters.Begin(a,false),"low health blocks transformation");a.Health=700;
        Veterans.Wounded=true;Check(!Shifters.Begin(a,false),"wounded inheritor cannot transform");Veterans.Wounded=false;
        Events.Safe=false;Check(!Shifters.Begin(a,false),"unsafe terrain blocks transformation");Events.Safe=true;
        ActorData data=a.Data;long id=a.id;string name=a.Name,kingdom=a.Kingdom,equipment=a.Equipment;
        a.Data.set("aot_veteran_xp",234);a.Data.set("aot_gas",41f);a.Data.set("aot_blades",8);
        ControllableUnit.Controlled=a;Grapple.Scout=a;
        Check(Shifters.Begin(a,false)&&Shifters.Pending(a)&&!Shifters.IsForm(a),"preparation is distinct from giant form");
        Check(Grapple.Scout==null&&Shifters.Owns(a),"preparation releases ODM and owns movement");
        Step(.5f);Check(!Shifters.IsForm(a),"windup cannot activate early");
        Step(.8f);Check(Shifters.IsForm(a)&&a.Health==Shifters.FormHealth,"ready form gets shell health");
        Check(a.id==id&&ReferenceEquals(a.Data,data)&&a.Name==name&&a.Kingdom==kingdom&&a.Equipment==equipment,"identity inventory and kingdom survive activation");
        Check(ControllableUnit.Controlled==a,"possession stays on the same actor");
        Check(Shifters.FriendlyHit(ordinary,a)&&Shifters.FriendlyHit(a,ordinary),"human allies do not trade friendly damage");
        Actor hostile=new Actor{asset=new ActorAsset{id="aot_pure_titan"}};
        Check(!Shifters.FriendlyHit(a,hostile)&&!Shifters.FriendlyHit(hostile,a),"hostile giants can fight shifter");
        Check(Titans.IsTitan(a)&&!Titans.Hostile(a)&&Titans.Hostile(hostile),"form is giant but remains an ally");
        var friendlyState=new TitanState{Actor=a};var hostileState=new TitanState{Actor=hostile};
        Check(Titans.CombatPrey(friendlyState,hostile)&&!Titans.CombatPrey(friendlyState,ordinary),"shifter targets hostile giants and spares civilians");
        Check(Titans.CombatPrey(hostileState,a)&&Titans.CombatPrey(hostileState,ordinary),"hostile giants target both shifter and ordinary human");
        Check(!Titans.CombatPrey(friendlyState,a)&&!Titans.CombatPrey(friendlyState,null),"self and null cannot become combat prey");
        hostile.Alive=false;Check(!Titans.CombatPrey(friendlyState,hostile),"dead giant rejected as prey");hostile.Alive=true;
        Step(10);float remaining=Shifters.Remaining(a);
        Check(remaining<Shifters.Duration-9,"form duration advances with simulation");
        // Simulate unloading all transient caches and restoring the native data.
        var saved=new Dictionary<string,object>(a.Data.Values);Shifters.Clear();
        a.Data=new ActorData{Values=saved};Step(1.1f);
        Check(Shifters.IsForm(a)&&Shifters.Remaining(a)<remaining,"reload recovers saved form and remaining time");
        a.Health=5;Shifters.Return(a,false);
        Check(!Shifters.IsForm(a)&&a.Health==700&&a.MaxHealth==1000,"voluntary exit restores pre-form human health");
        Check(a.current_scale.x==.12f&&a.target_scale==.12f,"exit restores human scale and target scale");
        Check(TitanSteam.Sheds==1&&a.Alive,"shell steam does not destroy living human");
        Check(a.id==id&&a.Name==name&&a.Kingdom==kingdom&&a.Equipment==equipment,"identity inventory and kingdom survive return");
        Check((int)a.Data.Values["aot_veteran_xp"]==234&&(float)a.Data.Values["aot_gas"]==41f&&(int)a.Data.Values["aot_blades"]==8,"growth and ODM resources preserved");
        Check(!Shifters.Begin(a,false)&&Shifters.Rest(a)==Shifters.Cooldown,"repeated transformation gated by cooldown");
        Shifters.Clear();Step(1.1f);Check(Shifters.Rest(a)<Shifters.Cooldown&&Shifters.Rest(a)>118,"saved cooldown resumes without resetting");
        Step(130);Activate(a);a.Health=10;
        Check(!Shifters.BreakOnHit(a,100,AttackType.Divine)&&Shifters.IsForm(a),"divine damage never grants shell rescue");
        Check(!Shifters.BreakOnHit(a,9,AttackType.Weapon),"nonlethal shell hit is not intercepted");
        Check(Shifters.BreakOnHit(a,10,AttackType.Weapon)&&!Shifters.IsForm(a)&&a.Health==350,"fatal combat hit ejects wounded inheritor");
        Check(!Shifters.BreakOnHit(a,1000,AttackType.Weapon),"exposed human has no repeated shell rescue");
        Step(130);Activate(a);Step(91);
        Check(!Shifters.IsForm(a)&&Shifters.Rest(a)>0,"time limit forces exit and recovery");
        Step(130);Activate(a);a.Traits.Remove(Shifters.Trait);Step(.1f);
        Check(!Shifters.IsForm(a),"removing inheritance cannot leave a permanent giant");
        Reset();a=Inheritor();Titans.Enemy=hostile;Step(.1f);
        Check(Shifters.Pending(a),"AI inheritor reacts to nearby hostile giant");Step(1.3f);Check(Shifters.IsForm(a),"AI transformation completes");
        Reset();a=Inheritor();ControllableUnit.Controlled=a;Titans.Enemy=hostile;Step(.1f);
        Check(!Shifters.Pending(a)&&!Shifters.IsForm(a),"player inheritor requires deliberate transformation");
        a.Data.set("aot_shift_rest",float.NaN);Check(!Shifters.Begin(a,false),"corrupt cooldown cannot bypass recovery");

        Reset();a=Inheritor();ControllableUnit.Controlled=a;
        Check(!TitanHeat.Protected(a)&&!TitanHeat.BlocksDamage(a,AttackType.Fire),"untransformed inheritor remains vulnerable to fire");
        a.Statuses["burning"]=new Status();a.Statuses["poisoned"]=new Status();
        Check(Shifters.Begin(a,false),"burning inheritor can prepare on safe ground");
        Check(TitanHeat.Protected(a)&&a.Stats.Tags.Contains("immunity_fire")&&!a.Statuses.ContainsKey("burning"),"preparation clears burning and grants native fire immunity");
        Check(TitanHeat.BlocksStatus(a,"burning")&&!TitanHeat.BlocksStatus(a,"poisoned")&&a.Statuses.ContainsKey("poisoned"),"only burning status is blocked");
        Check(TitanHeat.BlocksDamage(a,AttackType.Fire)&&!TitanHeat.BlocksDamage(a,AttackType.Weapon)&&!TitanHeat.BlocksDamage(a,AttackType.Divine)&&!TitanHeat.BlocksDamage(a,AttackType.Explosion),"fire immunity leaves combat divine and explosion damage intact");
        Step(1.3f);Check(Shifters.IsForm(a)&&TitanHeat.Protected(a)&&a.Stats.Tags.Contains("immunity_fire"),"active Attack Titan retains heat protection");
        a.Statuses["burning"]=new Status();Shifters.Clear();Step(1.1f);
        Check(!a.Statuses.ContainsKey("burning")&&TitanHeat.Protected(a),"saved active form clears legacy burning after rediscovery");
        Shifters.Return(a,false);
        Check(!TitanHeat.Protected(a)&&!a.Stats.Tags.Contains("immunity_fire")&&!a.hasTrait("fire_proof"),"human exit removes only temporary immunity");
        Reset();a=Inheritor();a.addTrait("fire_proof");Activate(a);Shifters.Return(a,false);
        Check(a.hasTrait("fire_proof")&&a.Stats.Tags.Contains("immunity_fire"),"naturally fire-proof human keeps original protection after exit");
        Reset();a=Inheritor();Check(Shifters.Begin(a,false),"cancellation test begins preparation");
        Veterans.Wounded=true;Step(1.3f);
        Check(!Shifters.IsForm(a)&&!TitanHeat.Protected(a)&&!a.Stats.Tags.Contains("immunity_fire"),"failed activation removes preparation immunity");
        Reset();a=Inheritor();Check(Shifters.Begin(a,false),"trait removal test begins preparation");
        a.Traits.Remove(Shifters.Trait);Step(.1f);
        Check(!a.Stats.Tags.Contains("immunity_fire")&&!TitanHeat.Protected(a),"cancelled inheritance does not leave fire immunity behind");
        Actor colossal=new Actor{asset=new ActorAsset{id="aot_pure_titan"}};colossal.Data.set("aot_titan_kind",3);
        colossal.Statuses["burning"]=new Status();TitanHeat.ApplyStats(colossal,colossal.Stats);
        Check(TitanHeat.BlocksDamage(colossal,AttackType.Fire)&&TitanHeat.BlocksStatus(colossal,"burning")&&colossal.Stats.Tags.Contains("immunity_fire")&&!colossal.Statuses.ContainsKey("burning"),"Colossal Titan has native direct-hit and status protection with legacy burning removed");
        colossal.Data.set("aot_titan_kind",0);
        Check(!TitanHeat.Protected(colossal),"ordinary titans do not gain Colossal fire immunity");
        Check(!TitanHeat.Protected(null),"null actor is safe");

        Reset();a=Inheritor();ControllableUnit.Controlled=a;
        Check(Shifters.Begin(a,false)&&World.world.FireStarts==0,"preparation does not ignite the map before activation");
        Step(1.3f);
        Check(Shifters.IsForm(a)&&TitanHeat.BlocksDamage(a,AttackType.Fire)&&World.world.FireStarts==29,"successful transformation ignites radius-three disk after heat protection is active");
        Check(!World.world.GetTile(4,0).Fire,"transformation ignition stays inside initial radius");
        Step(2);Check(World.world.FireStarts==29,"active form does not ignite every update");
        Shifters.Clear();Step(1.1f);Check(World.world.FireStarts==29,"rediscovering saved form does not replay ignition");
        Shifters.Return(a,false);Check(World.world.FireStarts==29,"human exit does not ignite again");
        Reset();a=Inheritor();Check(Shifters.Begin(a,false),"failed ignition test begins");
        Veterans.Wounded=true;Step(1.3f);Check(World.world.FireStarts==0,"failed transformation never ignites the map");
        Reset();a=Inheritor();ShiftFire.Ignite(a);ShiftFire.Ignite(null);
        Check(World.world.FireStarts==0,"human and null cannot trigger transformation fire");
        a.Data.set("aot_attack_form",1);
        World.world.GetTile(1,0).Blocked=true;
        World.world.GetTile(0,1).Type.can_be_set_on_fire=false;
        World.world.GetTile(-1,0).Fire=true;
        World.world.GetTile(0,-1).Occluded=true;
        World.world.Tiles["2,0"]=null;
        ShiftFire.Ignite(a);
        Check(World.world.FireStarts==24,"water walls nonflammable existing fire occlusion and map edges are respected");
        Reset();Actor civilian=new Actor();civilian.Data.set("aot_blades",0);
        Check(!ScoutCombat.BlockNativeAttack(civilian)&&!ScoutCombat.BlockNativeAttack(null),"ordinary civilians and null keep native attack rules");
        a=new Actor();a.addTrait(Assets.ScoutTrait);
        Check(!ScoutCombat.BlockNativeAttack(a),"new scout with default supplies is not disarmed");
        a.Data.set("aot_blades",0);
        Check(ScoutCombat.BlockNativeAttack(a),"unadopted empty scout cannot fall back to native attacks");
        a.Data.set("aot_blades",20);
        var member=new Corps.Member{Actor=a,Id=a.id,Blades=0};Corps.Squad.Add(member);
        Check(ScoutCombat.BlockNativeAttack(a),"AI live empty blades override stale full saved supplies");
        member.Blades=4;a.Data.set("aot_blades",0);
        Check(ScoutCombat.BlockNativeAttack(a)&&ScoutCombat.BladeCount(a)==4,"AI refit restores supplies while autonomous combat retains sole ownership");
        ControllableUnit.Controlled=a;Grapple.Scout=a;Grapple.ScoutId=a.id;Grapple.Blades=0;
        member.Blades=20;a.Data.set("aot_blades",20);
        Check(ScoutCombat.BlockNativeAttack(a),"possessed live empty blades override both stale caches");
        Grapple.Blades=3;
        Check(!ScoutCombat.BlockNativeAttack(a),"possessed refit restores attack eligibility");
        Grapple.Reset();a.Data.set("aot_blades",0);
        Check(ScoutCombat.BlockNativeAttack(a),"new possession before grapple initialization uses saved supplies");
        ControllableUnit.Controlled=null;member.PlayerOwned=true;a.Data.set("aot_blades",5);
        member.Blades=0;
        Check(ScoutCombat.BlockNativeAttack(a)&&ScoutCombat.BladeCount(a)==5,"released possession uses saved supplies while AI resumes sole combat ownership");
        member.PlayerOwned=false;member.Blades=20;member.Id++;a.Data.set("aot_blades",0);
        Check(ScoutCombat.BlockNativeAttack(a),"stale squad actor identity cannot supply phantom blades");
        Grapple.Scout=a;Grapple.ScoutId=a.id+1;Grapple.Blades=20;ControllableUnit.Controlled=a;
        Check(ScoutCombat.BlockNativeAttack(a),"stale grapple actor identity cannot supply phantom blades");
        a.Data.set("aot_blades",-4);
        Check(ScoutCombat.BlockNativeAttack(a),"negative saved blades also count as exhausted");
        Actor giant=new Actor{asset=new ActorAsset{id=Assets.TitanId}};giant.addTrait(Assets.ScoutTrait);giant.Data.set("aot_blades",0);
        Check(!ScoutCombat.BlockNativeAttack(giant),"hostile titan attacks do not depend on human blades");
        Reset();a=Inheritor();a.addTrait(Assets.ScoutTrait);a.Data.set("aot_blades",0);
        Check(Shifters.Begin(a,false)&&ScoutCombat.BlockNativeAttack(a),"empty inheritor still prepares while native human attacks are blocked");
        Step(1.3f);
        Check(Shifters.IsForm(a)&&ScoutCombat.BlockNativeAttack(a),"giant form retains native weapon suppression for its independent fist combat");
        Shifters.Return(a,false);
        Check(ScoutCombat.BlockNativeAttack(a)&&(int)a.Data.Values["aot_blades"]==0,"returning human remains disarmed without creating blades");
        Console.WriteLine("PASS "+count+" production Shifters and scout-combat checks (offline dependencies)");
    }
    static void Main(){MainRun();}
}
