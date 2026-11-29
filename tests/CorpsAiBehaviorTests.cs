using System;
using AotWings;
using UnityEngine;
internal static class CorpsAiBehaviorTests
{
    static int count;
    static void Check(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);count++;}
    static void Reset()
    {
        WorldTile.CenterOffset = 0;
        AotWings.Main.Options.HookRange = 65;
        TitanGrab.Held=null;UnityEngine.Random.value=.99f;
        Ramparts.Clear();Corps.Clear();Titans.Active.Clear();World.world=new MapWorld();Walls.Built.Clear();
        ScenarioGates.Reset();Walls.GateOccupied=false;Campaign.Enabled=true;Campaign.MissionActive=false;Campaign.Save=new CampaignSave();Campaign.CanRefit=true;Campaign.Refits=0;Campaign.Survivors.Clear();
        SiegeEvents.AlertGuards.Clear(); SiegeEvents.RetreatingGuards.Clear(); SiegeEvents.Intrusion = false;
        SurveyExpedition.Clear();
        Commanders.Clear();
        Campaign.Data.MissionKind = 1;
        CampaignDirector.CanAutoStaff = false;
        CampaignBuildings.Headquarters=null;Events.Phase=DefensePhase.Dormant;
        Campaign.Home=new Vector2(100,100);Campaign.Goal=new Vector2(200,100);Events.Enabled=false;ControllableUnit.Controlled=null;AotWings.Main.SimulationTime=10;
    }
    static Corps.Member Soldier(long id,int role,float x=100,float y=100)
    {
        Actor a=new Actor{id=id,Role=role,current_position=new Vector2(x,y)};a.findCurrentTile(false);World.world.units.Add(a);
        Corps.AdoptCampaign(a);return Corps.StateOf(a);
    }
    static TitanState Enemy(long id,float x,float y=100)
    {
        Actor a=new Actor{id=id,Titan=true,Scout=false,current_position=new Vector2(x,y)};a.findCurrentTile(false);
        var s=new TitanState{Actor=a,Id=id};Titans.Active.Add(s);return s;
    }
    static void Step(float dt=.1f){AotWings.Main.SimulationTime+=dt;Horses.Tick(dt);Corps.Tick(dt);}
    static int Main(string[] args)
    {
        try
        {
            if (args.Length == 1 && args[0] == "--survey-gates")
            {
                SurveyScalesWithCorps();
                SurveyMountingClearsThePaddock();
                SurveyReleasesAStalledMountClaim();
                AutomatedSurveyAvoidsPursuit();
                SurveyFormationWarnsAheadAndTurnsTogether();
                SurveyAvoidsBlockedTerrainAndRedContacts();
                SurveyFightsWhenPassageIsBlocked();
                SurveySendsOnlyADetachment();
                SurveyLinesUpInsideGate();
                SurveyLinesUpInsideGate(alreadyOpen: true);
                SurveyLinesUpInsideGate(missingMount: true);
                SurveyLinesUpInsideGate(stalledRider: true);
                SurveyQueuesPastOccupiedOuterGate();
                SurveyQueuesPastOccupiedOuterGate(narrow: true);
                SurveyRecoversFromStalledGateLanding();
                SurveyCrossesGatesBeforeResumingMarch();
                SurveyReturnCountsPossessedScouts();
                Console.WriteLine("Survey gate checks passed: " + count);
            }
            else if (args.Length == 1 && args[0] == "--survey-lanes")
            {
                SurveyQueuesPastOccupiedOuterGate();
                SurveyQueuesPastOccupiedOuterGate(narrow: true);
                SurveyRecoversFromStalledGateLanding();
                SurveyCrossesGatesBeforeResumingMarch();
                Console.WriteLine("Survey lane checks passed: " + count);
            }
            else if (args.Length == 1 && args[0] == "--levi")
            {
                LeviDeployment();
                Console.WriteLine("Levi deployment checks passed: " + count);
            }
            else
            {
                LeviDeployment();
                Run();
            }
            return 0;
        }
        catch (Exception ex) { Console.WriteLine(ex); return 1; }
    }
    static void LeviDeployment()
    {
        Reset();
        CampaignBuildings.Headquarters = new Building { current_position = new Vector2(110, 104) };
        Check(Levi.Seed(Campaign.Home), "campaign can deploy Levi near its headquarters");
        Actor actor = World.world.units[0];
        Check(Levi.Is(actor) && HumanRoles.Of(actor) == 0 && Corps.IsMember(actor) &&
            actor.current_tile == World.world.GetTile(110, 96),
            "Levi starts near HQ as a survey scout");
        Corps.Clear();
        Corps.AdoptCampaign(actor);
        Check(Levi.Seed(Campaign.Home) && World.world.units.Count == 1,
            "a living Levi who was readopted cannot be duplicated");
        Corps.Member member = Corps.StateOf(actor);
        actor.Hp -= 200;
        member.Blades = 4;
        member.Gas = 18;
        WorldTile destination = World.world.GetTile(130, 110);
        destination.building = new Building();
        Check(!Levi.Place(destination) && actor.current_tile != destination,
            "occupied tiles cannot be used as a deployment site");
        destination.building = null;
        TitanGrab.Held = actor;
        Check(!Levi.Place(destination), "deployment cannot release a captive Levi");
        TitanGrab.Held = null;
        Check(Levi.Place(destination) && Levi.Is(actor) && actor.current_tile == destination &&
            actor.Hp == 800 && member.Blades == 4 && member.Gas == 18 && World.world.units.Count == 1,
            "manual redeployment moves the same injured soldier with the same supplies");
    }
    static void TrainingAndWallDuties()
    {
        Reset();
        CorpsRecruitment.Clear();
        Campaign.Data = new CampaignModel();
        var guard = Soldier(1, 1);
        var civilian = new Actor { id = 10, Scout = false, current_position = new Vector2(100, 100) };
        civilian.findCurrentTile(false);
        World.world.units.Add(civilian);
        for (int id = 11; id <= 13; id++)
        {
            var child = new Actor { id = id, Scout = false, Baby = true, current_position = new Vector2(100, 100) };
            child.findCurrentTile(false);
            World.world.units.Add(child);
        }
        CorpsRecruitment.Tick();
        Check(CorpsRecruitment.Population == 5 && CorpsRecruitment.Capacity == 1 && !CorpsRecruitment.CanAssign(1),
            "total population includes children and serving soldiers, while fractional billets round down");
        Check(CorpsRecruitment.Enroll(false) && CorpsRecruitment.TrainingCount == 1 &&
            CorpsRecruitment.Assign(1, true) == null && !civilian.Scout,
            "intake continues with no active vacancy, and trainees cannot hold posts");
        for (int i = 0; i < 30; i++)
        {
            AotWings.Main.SimulationTime += 2;
            CorpsRecruitment.Tick();
        }
        Check(CorpsRecruitment.GraduateCount == 1 && !civilian.Scout && World.world.units.Count == 5,
            "graduated resident waits in reserve without spawning another human");
        CorpsRecruitment.Clear();
        guard.Actor.Alive = false;
        CorpsRecruitment.Tick();
        Check(CorpsRecruitment.GraduateCount == 1 && !civilian.Scout, "a saved graduate remains in reserve while automation is paused");
        CampaignDirector.CanAutoStaff = true;
        ControllableUnit.Controlled = civilian;
        AotWings.Main.SimulationTime += 2;
        CorpsRecruitment.Tick();
        Check(CorpsRecruitment.NeededRole() == -1 && !civilian.Scout,
            "unavailable graduates do not produce a staffing order");
        ControllableUnit.Controlled = null;
        AotWings.Main.SimulationTime += 2;
        CorpsRecruitment.Tick();
        Check(CorpsRecruitment.GraduateCount == 0 && civilian.Scout && Corps.IsMember(civilian) && HumanRoles.Of(civilian) == 1,
            "a returning graduate fills the actual vacancy at the next census");
        Check(CorpsRecruitment.Quota(100, 0) == 5 && CorpsRecruitment.Quota(100, 1) == 30 &&
            CorpsRecruitment.Quota(100, 2) == 15, "each branch has its own quota from the same total population");
        Check(CorpsRecruitment.Quota(500, 0) == 25 && CorpsRecruitment.Quota(500, 1) == 125 &&
            CorpsRecruitment.Quota(500, 2) == 75 && CorpsRecruitment.Quota(1000, 0) == 45 &&
            Corps.MaxSquad >= 45 + 125 + 75, "the independent branch caps can all be reached");

        Reset();
        for (int ring = 0; ring < 3; ring++)
        {
            int radius = WallPlan.Radius(80, ring);
            Walls.Built.Add(new Walls.Wall { Ring = ring, Radius = radius, Half = radius + WallPlan.District(radius) });
        }
        var outer = Soldier(2, 1, 193);
        var middle = Soldier(3, 1, 159);
        var inner = Soldier(4, 1, 126);
        var police = Soldier(5, 2, 174);
        CorpsOrders.UpdateTactics();
        Check(outer.GuardRing == 0 && middle.GuardRing + inner.GuardRing == 1 &&
            middle.GuardRing >= 0 && inner.GuardRing >= 0,
            "sparse garrison prioritizes the outer two rings");
        for (int i = 0; i < 9; i++) Soldier(10 + i, 1, 126 + i * 6);
        AotWings.Main.SimulationTime += 2.1f;
        CorpsOrders.UpdateTactics();
        int[] assignments = new int[3];
        foreach (var member in Corps.Squad)
            if (member.GuardRing >= 0) assignments[member.GuardRing]++;
        Check(assignments[0] > assignments[1] && assignments[1] > assignments[2] && assignments[2] > 0,
            "a larger garrison covers all three rings in proportion to patrol area");
        var innerGuard = Corps.Squad.Find(m => m.GuardRing == 2);
        var outside = Enemy(90, 200, 113);
        Check(float.IsPositiveInfinity(CorpsOrders.TargetScore(police, outside, 0)) &&
            float.IsPositiveInfinity(CorpsOrders.TargetScore(innerGuard, outside, 0)),
            "police and inner garrison do not pursue the outward siege");
    }

    static void Run()
    {
        TrainingAndWallDuties();
        Reset();
        CorpsRecruitment.Clear();
        Campaign.Data = new CampaignModel();
        for (int i = 0; i < 12; i++)
        {
            var adult = new Actor { id = 500 + i, Scout = false, current_position = new Vector2(100 + i, 100) };
            adult.findCurrentTile(false);
            World.world.units.Add(adult);
        }
        CorpsRecruitment.Tick();
        Check(CorpsRecruitment.Enroll(true) && CorpsRecruitment.TrainingCount == 2 && Campaign.Data.Food == 144,
            "one batch fills a small camp's available training places and charges for both residents");
        Check(!CorpsRecruitment.Enroll(true) && CorpsRecruitment.TrainingCount == 2,
            "the filled cohort cannot be charged again");
        int gateY = ScenarioLayout.GateY(100, 80, 0);
        Check(ScenarioLayout.GateArea(104, gateY, 100, 100, 80, 0, 4, 0) &&
            ScenarioLayout.GateArea(110, gateY, 100, 100, 80, 0, 4, 7) &&
            !ScenarioLayout.GateArea(114, gateY, 100, 100, 80, 0, 4, 7),
            "armored lane keeps the full gate and the breach clearance outside its target strip");

        Reset();
        CorpsRecruitment.Clear();
        for (int i = 0; i < 42; i++)
        {
            var resident = new Actor { id = 600 + i, Scout = false, current_position = new Vector2(100 + i / 4, 100) };
            resident.findCurrentTile(false);
            World.world.units.Add(resident);
        }
        Campaign.Save.InitialRosterPending = true;
        CorpsRecruitment.Tick();
        Check(!Campaign.Save.InitialRosterPending && World.world.units.Count == 42 && Corps.Alive == 8 &&
            CorpsRecruitment.Serving(0) == 2 && CorpsRecruitment.Serving(1) == 4 && CorpsRecruitment.Serving(2) == 2,
            "new scenarios open with existing residents in all three branches");
        var shifter = Corps.Squad[0];
        shifter.Actor.Shift = true;
        Check(Corps.Alive == 8 && Corps.OnRoster(shifter) && !CorpsOrders.ActiveMember(shifter),
            "a transformed soldier keeps their roster slot without joining ODM combat");
        Corps.Clear();
        Corps.AdoptCampaign(shifter.Actor);
        Check(Corps.Alive == 1 && Corps.IsMember(shifter.Actor),
            "a saved member can rejoin the roster while transformed");
        shifter.Actor.Shift = false;
        shifter.Actor.Nutrition = 0;
        Campaign.Data = new CampaignModel();
        CampaignFood.FeedBeforeDecay(shifter.Actor);
        shifter.Actor.updateNutritionDecay();
        Check(shifter.Actor.Nutrition == 90 && Campaign.Data.Food == 159,
            "a starving soldier gets a paid ration before native hunger damage");
        var capital = new City { Managed = true, Population = 10, Tile = shifter.Actor.current_tile };
        var granary = new Building();
        capital.buildings.Add(granary);
        World.world.cities.Add(capital);
        capital.Tile.zone.city = capital;
        Campaign.Save.Scenario = true;
        CampaignFood.ProvisionOldScenario();
        Check(granary.getResourcesAmount("bread") == 40, "existing inhabited district receives starter provisions");
        var monarch = new Actor { Scout = false, King = true, Nutrition = 0, city = capital, current_tile = capital.Tile };
        CampaignFood.FeedBeforeDecay(monarch);
        CampaignFood.ProvisionOldScenario();
        Check(monarch.Nutrition == 100 && Campaign.Data.Food == 159 && granary.getResourcesAmount("bread") == 39,
            "the monarch can eat from a local store, and reloading migration does not refill it");
        monarch.Nutrition = 0;
        granary.takeResource("bread", 39);
        Campaign.Data.Food = 0;
        CampaignFood.FeedBeforeDecay(monarch);
        Check(monarch.Nutrition == 0, "empty stores cannot produce a free ration");

        AssignedGroundOrders();
        GuardsCrossRoseOnTheWayToMaria();
        GuardsStayOutsideRoseAfterCrossing();
        LocalWallDefenseOrders();
        HeadquartersAndWallPatrol();
        GuardsReachTheirPatrolSectors();
        GuardsLeaveIsolatedPatrol();
        ExpeditionDoesNotInterruptCombat();
        AutomatedSurveyAvoidsPursuit();
        SurveyFormationWarnsAheadAndTurnsTogether();
        SurveyFightsWhenPassageIsBlocked();
        SurveySendsOnlyADetachment();
        SurveyMountingClearsThePaddock();
        SurveyReleasesAStalledMountClaim();
        SurveyLinesUpInsideGate();
        SurveyQueuesPastOccupiedOuterGate();
        SurveyQueuesPastOccupiedOuterGate(narrow: true);
        SurveyCrossesGatesBeforeResumingMarch();
        SurveyReturnCountsPossessedScouts();
        PlayerKeepsMount();
        HorseParkingAndCityPatrol();
        GroundBattleOrders();
        ReinforcementsAndHookHeights();
        FieldRetreat();
        RealTileCoordinates();
        Reset();var scout=Soldier(1,0);var guard=Soldier(2,1);var police=Soldier(3,2);
        Check(CorpsOrders.FieldMember(scout.Actor)&&!CorpsOrders.FieldMember(guard.Actor)&&!CorpsOrders.FieldMember(police.Actor),"single police remains home while survey handles missions");
        var second=Soldier(4,2);Check(!CorpsOrders.FieldMember(police.Actor)&&!CorpsOrders.FieldMember(second.Actor),"all police stay home even when scouts are understaffed");
        Soldier(5,0);Check(!CorpsOrders.FieldMember(police.Actor)&&!CorpsOrders.FieldMember(second.Actor),"sufficient survey force releases both police back to internal defense");
        Campaign.MissionActive=true;
        Check(Vector2.Distance(CorpsOrders.Duty(scout.Actor),Campaign.Goal)<.1f,"survey receives expedition objective");
        Check(Vector2.Distance(CorpsOrders.Duty(police.Actor),Campaign.Home)<12,"police retains internal patrol during expedition");
        Check(Vector2.Distance(CorpsOrders.Duty(guard.Actor),Campaign.Home)<16,"garrison holds home without walls");
        Campaign.Save.Cargo=true;Check(Vector2.Distance(CorpsOrders.Duty(scout.Actor),Campaign.Home)<.1f,"cargo changes field orders to home");
        Campaign.Survivors.Add(guard.Id);Check(CorpsOrders.FieldMember(guard.Actor),"rescued units are not stranded by their prior role");
        Reset();guard=Soldier(2,1);Walls.Built.Add(new Walls.Wall());
        Vector2 duty=CorpsOrders.Duty(guard.Actor);Check(Vector2.Distance(duty,Campaign.Home)>35,"garrison deploys toward wall perimeter");
        Enemy(80,140);duty=CorpsOrders.Duty(guard.Actor);Check(duty.x>135,"garrison shifts toward threatened wall sector");
        Walls.Built.Add(new Walls.Wall{CenterX=250,CenterY=250,Half=100});Check(CorpsOrders.DefenseRadius(Campaign.Home)==40,"unrelated distant walls cannot enlarge local pursuit leash");
        Reset();police=Soldier(3,2,125);Enemy(80,150);Check(Corps.SelectTarget(police)==null,"police does not pursue outside unwalled defense area");
        var close=Enemy(81,115);Check(Corps.SelectTarget(police)==close.Actor,"police intercepts intruders inside home area");
        Reset();scout=Soldier(1,0,105);var captive=Soldier(2,0,110);var captor=Enemy(80,111);
        captor.Captive=captive.Actor;var ordinary=Enemy(81,108);
        Check(Corps.SelectTarget(scout)==captor.Actor,"corps prioritize a nearby giant holding a fellow soldier for rescue");
        scout.Flying=true;scout.Altitude=3;scout.Target=captor.Actor;scout.TargetId=captor.Id;TitanGrab.Held=scout.Actor;
        Vector2 heldPosition=scout.Actor.current_position;float heldGas=scout.Gas;
        Step();Check(Vector2.Distance(heldPosition,scout.Actor.current_position)<.001f&&scout.Gas==heldGas,
            "restrained squad member cannot move or spend/refill gas through autonomous flight logic");
        Reset();police=Soldier(3,2,125);close=Enemy(81,115);
        Actor civilian=new Actor{Scout=false,current_position=new Vector2(120,100)};var rescue=Enemy(82,121);rescue.Prey=civilian;
        Check(Corps.SelectTarget(police)==rescue.Actor,"police favors civilian rescue over a slightly closer titan");
        Reset();scout=Soldier(1,0);var target=Enemy(80,115);
        for(int i=0;i<2;i++){var m=Soldier(10+i,0);m.Flying=true;m.Phase=Corps.FlightPhase.Orbit;m.Target=target.Actor;m.TargetId=target.Id;}
        Check(Corps.SelectTarget(scout)==target.Actor,"ordinary titan gets reinforcements when there is no uncovered target");
        var uncovered=Enemy(81,120);Check(Corps.SelectTarget(scout)==uncovered.Actor,"free soldiers spread to an uncovered target");
        target.Abnormal=true;uncovered.Actor.Alive=false;Check(Corps.SelectTarget(scout)==target.Actor,"abnormal permits a third attacker when no uncovered target needs help");
        Reset();scout=Soldier(1,0);target=Enemy(80,112);Step();Check(scout.Flying&&scout.Target==target.Actor,"ready survey launches through production squad tick");
        scout.Blades=0;Step();Check(scout.Phase==Corps.FlightPhase.Return&&scout.Retreating&&scout.Refitting,"empty blades commit to refit return");
        target.Actor.Alive=false;Step();Check(!scout.Flying&&scout.Target==null&&scout.Altitude==0,"released lines glide down without reentering combat");
        Reset();scout=Soldier(1,0);scout.Gas=22;Enemy(80,112);Step();Check(!scout.Flying,"low gas blocks a new sortie");
        scout.Gas=100;scout.Actor.Hp=151;scout.Actor.Injured=true;Step();
        Check(scout.Flying && !scout.Retreating, "a scout above 15% can launch even with a persisted injury");
        scout.Actor.Hp=150;Step();
        Check(scout.Phase==Corps.FlightPhase.Return&&scout.Retreating,"reaching exactly 15% triggers combat withdrawal");
        Reset();scout=Soldier(1,0,130);Campaign.MissionActive=true;Step();
        Check(!scout.Flying&&scout.Actor.WalkTarget.x==200&&scout.Gas==100,"open expedition terrain uses walking with no gas spend");
        Campaign.MissionActive=false;AotWings.Main.SimulationTime+=2.1f;Step();
        Check(scout.Actor.WalkTarget.x<115,"canceling expedition redirects walking orders home");
        Reset();scout=Soldier(1,0,190);Campaign.MissionActive=true;Campaign.Save.Cargo=true;Enemy(80,198);Step();
        Check(!scout.Flying&&scout.Target==null&&scout.Actor.WalkTarget.x<115,"cargo team walks home and ignores tempting targets");
        Reset();scout=Soldier(1,0,105);target=Enemy(80,100);target.Colossal=true;target.SteamWindupUntil=20;
        Vector2 escape;Check(CorpsOrders.HeatEscape(scout.Actor.current_position,out escape)&&escape.x>0,"steam warning produces an outward escape vector");
        Check(Corps.SelectTarget(scout)==null,"steam windup blocks offensive target selection");
        scout.Flying=true;scout.Phase=Corps.FlightPhase.Orbit;scout.Target=target.Actor;scout.TargetId=target.Id;scout.Altitude=3;scout.Left.Attached=true;
        Step();Check(scout.Phase==Corps.FlightPhase.Escape&&scout.Velocity.x>0&&!scout.StrikePending,"in-flight soldier breaks attack and evades steam");
        target.SteamWindupUntil=0;target.ExposedUntil=30;Check(Corps.SelectTarget(scout)==target.Actor,"steam recovery opens target selection again");
        Reset();scout=Soldier(1,0,112);target=Enemy(80,100);target.PounceWindupUntil=20;target.PounceDirection=Vector2.right;
        scout.Flying=true;scout.Phase=Corps.FlightPhase.Orbit;scout.Target=target.Actor;scout.TargetId=target.Id;scout.Altitude=3;scout.Left.Attached=true;
        for(int i=0;i<5;i++)Step();
        Check(scout.Phase==Corps.FlightPhase.Escape&&Math.Abs(scout.Velocity.y)>Math.Abs(scout.Velocity.x)&&!scout.StrikePending,
            "AI soldier evades across the committed pounce lane during its visible warning");
        Reset();scout=Soldier(1,0);ControllableUnit.Controlled=scout.Actor;Enemy(80,110);Step();
        Check(!scout.Flying&&scout.PlayerOwned,"AI yields to player possession");
        Check(!ScoutCombat.BlockNativeAttack(scout.Actor),"supplied player keeps manual native attack eligibility");
        ControllableUnit.Controlled=null;Step();Check(scout.NextLaunch>AotWings.Main.SimulationTime&&!scout.PlayerOwned,"release returns control with launch grace period");
        Check(ScoutCombat.BlockNativeAttack(scout.Actor),"AI native combat cannot bypass doctrine even with full blades");
        Reset();guard=Soldier(2,1,138);Walls.Built.Add(new Walls.Wall());World.world.GetTile(140,100).Wall=true;
        guard.Actor.current_position=CorpsOrders.Duty(guard.Actor);guard.Actor.findCurrentTile(false);
        WorldTile post=World.world.GetTile(Mathf.RoundToInt(guard.Actor.current_position.x)+1,Mathf.RoundToInt(guard.Actor.current_position.y));post.Wall=true;
        Step();
        Check(Ramparts.Owns(guard.Actor),"ready garrison stations only on a nearby actual wall tile");
        guard.Blades=0;guard.Gas=100;Campaign.CanRefit=false;Step();
        Check(guard.Blades==0&&!Ramparts.Owns(guard.Actor),"empty wall guard leaves post without conjuring blades");
        Reset();scout=Soldier(1,0);scout.Blades=0;Campaign.CanRefit=false;Step();Check(scout.Blades==0,"empty camp reserves cannot refill blades");
        Campaign.CanRefit=true;Step(1.3f);Check(scout.Blades==20&&Campaign.Refits>0,"available paid camp supply restores blades");
        Reset();scout=Soldier(1,0,135);scout.Gas=0;Step();Check(scout.Actor.Walks==0&&!scout.Flying&&scout.Gas>0,"safe healthy soldier replenishes empty gas in the field");
        Reset();guard=Soldier(2,1);Walls.Built.Add(new Walls.Wall());target=Enemy(80,118);
        Check(CorpsOrders.Duty(guard.Actor).x<115,"breached perimeter moves garrison to the inside interception line");
        Reset();guard=Soldier(2,1,140);Walls.Built.Add(new Walls.Wall());
        target=Enemy(80,148);target.SiegeTarget=World.world.GetTile(140,100);target.SiegeTarget.Wall=true;
        uncovered=Enemy(81,143);
        Check(Corps.SelectTarget(guard)==target.Actor,"garrison prioritizes a wall siege over a closer wandering titan");
        Reset();scout=Soldier(1,0);target=Enemy(80,112);target.Armored=true;
        for(int i=0;i<4;i++){var m=Soldier(10+i,0);m.Flying=true;m.Phase=Corps.FlightPhase.Orbit;m.Target=target.Actor;m.TargetId=target.Id;}
        Check(Corps.SelectTarget(scout)==target.Actor,"a lone boss can also get reinforcements");
        Corps.Squad.RemoveAt(Corps.Squad.Count-1);Check(Corps.SelectTarget(scout)==target.Actor,"boss permits a fourth attacker");
        Reset();scout=Soldier(1,0);target=Enemy(80,105);scout.Flying=true;scout.Altitude=3;scout.Phase=Corps.FlightPhase.Windup;
        scout.Target=target.Actor;scout.TargetId=target.Id;scout.Blades=1;scout.StrikePending=true;
        Check(Corps.ResolveStrike(scout)&&scout.Blades==0&&target.Actor.Hp<1000,"last AI blade resolves its paid strike through the production damage path");
        scout.StrikePending=true;Check(!Corps.ResolveStrike(scout),"empty blades cannot repeat an AI strike");
        Reset();scout=Soldier(1,0,195);Campaign.MissionActive=true;target=Enemy(80,200);Step();
        Campaign.Save.Cargo=true;scout.StrikePending=true;
        Check(!Corps.ResolveStrike(scout),"new cargo orders cancel a pending offensive strike");
        AotWings.Main.SimulationTime+=1;Step();Check(scout.Retreating&&scout.Phase==Corps.FlightPhase.Return,"active combat exits promptly after objective cargo is obtained");
        Reset();guard=Soldier(2,1,105);guard.Actor.current_tile.Wall=true;Ramparts.Station(guard.Actor,guard.Actor.current_tile);target=Enemy(80,100);target.Colossal=true;target.SteamWindupUntil=20;
        Step();Check(!Ramparts.Owns(guard.Actor)&&!guard.Flying&&guard.Actor.WalkTarget.x>105,"wall sentry evacuates steam on foot without an anchor");
        Reset();scout=Soldier(1,0,105);target=Enemy(80,100);target.Colossal=true;target.SteamUntil=20;
        scout.Flying=true;scout.Altitude=3;scout.Phase=Corps.FlightPhase.Orbit;scout.Target=target.Actor;scout.TargetId=target.Id;scout.Left.Attached=true;
        World.world.GetTile(105,100).Fire=true;World.world.GetTile(106,100).Fire=true;
        for(int i=0;i<5;i++)Step();Check(scout.Actor.current_position.x>105.3f,"soldier caught in a new fire patch can escape instead of freezing in fire");
        Reset();scout=Soldier(1,0,130);scout.Flying=true;scout.Phase=Corps.FlightPhase.Return;
        scout.Altitude=3;scout.Velocity=Vector2.right*10;scout.Actor.Hp=150;
        for(int i=0;i<8;i++)Step();
        Check(!scout.Flying&&scout.Actor.WalkTarget.x<115,"unhooked soldier descends before walking back to camp");
        Reset();scout=Soldier(1,0);scout.Gas=50;Check(CorpsOrders.Ready(scout),"normal capacity uses a fraction-based readiness reserve");
        AotWings.Main.Options.GasCapacity=200;Check(!CorpsOrders.Ready(scout),"custom capacity scales the readiness gas threshold");
        scout.Gas=150;Check(CorpsOrders.Ready(scout),"custom capacity refilled unit is ready");AotWings.Main.Options.GasCapacity=100;
        Reset();scout=Soldier(1,0,145);Campaign.MissionActive=true;target=Enemy(80,150);
        Check(Corps.SelectTarget(scout)==target.Actor,"survey can intercept threats along the expedition route, not only beside either endpoint");
        scout.Actor.current_position=new Vector2(150,140);target.Actor.current_position=new Vector2(160,140);
        Check(Corps.SelectTarget(scout)==null,"survey does not chase targets far off the expedition corridor");
        Reset();WorldTile fire=World.world.GetTile(150,100);fire.Fire=true;
        Check(OdmTerrain.CanTraverse(fire,true,3.2f),"shared player and AI terrain policy permits cruise above ground fire");
        Check(OdmTerrain.CanTraverse(fire,true,OdmTerrain.FireClearance),"minimum flying clearance can pass over fire");
        Check(!OdmTerrain.CanTraverse(fire,true,.5f)&&!OdmTerrain.CanTraverse(fire,false,3.2f),"low glide and grounded actors do not gain fire traversal");
        fire.Type.lava=true;Check(OdmTerrain.CanTraverse(fire,true,3.2f),"airborne ODM can cross lava as well as ground fire");
        Check(!OdmTerrain.CanTraverse(fire,false,0)&&!OdmTerrain.CanTraverse(fire,true,.5f),"lava remains unsafe for grounded and low-gliding actors");
        Check(!OdmTerrain.CanTraverse(null,true,3.2f),"airborne movement still respects map bounds");
        fire.Type.lava=false;fire.Fire=false;Check(OdmTerrain.CanTraverse(fire,true,.5f),"low glide on unlit ground remains available");
        Reset();WorldTile.CenterOffset=.5f;scout=Soldier(1,0,140.5f,100.5f);Campaign.MissionActive=true;
        Campaign.Goal = new Vector2(200.5f,100.5f);
        WorldTile anchor=World.world.GetTile(146,100);anchor.Wall=true;
        for(int x=147;x<=150;x++)World.world.GetTile(x,100).Type.lava=true;
        Step();
        Check(scout.Flying&&scout.Left.Attached&&scout.Left.Tile==anchor&&scout.Gas<100,
            "a nearby closed wall starts a real hooked crossing with a valid landing beyond lava");
        for(int i=0;i<9;i++)Step();
        Check(scout.Actor.current_position.x>149&&scout.Flying&&OdmTerrain.OwnsFlight(scout.Actor),
            "the wall hook carries the AI across the lava corridor");
        for(int i=0;i<20;i++)Step();
        Check(!scout.Flying&&!scout.Left.Attached&&scout.Actor.current_position.x>150&&scout.Actor.WalkTarget.x>=200,
            "crossing ends beyond the hazard and resumes the walk");

        Reset();scout=Soldier(1,0,140);Campaign.MissionActive=true;
        anchor=World.world.GetTile(146,100);anchor.Wall=true;Step();
        float startingAltitude=scout.Altitude;anchor.Wall=false;Step();
        Check(!scout.Left.Attached&&scout.Altitude<startingAltitude,
            "destroying the wall anchor immediately starts a descent");
        for(int i=0;i<10;i++)Step();
        Check(!scout.Flying&&!OdmTerrain.OwnsFlight(scout.Actor),"an invalidated anchor cannot sustain altitude");
        Reset();scout=Soldier(1,0,140);Campaign.MissionActive=true;
        anchor=World.world.GetTile(146,100);anchor.Wall=true;Step();scout.Gas=0;Step();
        Check(!scout.Left.Attached&&scout.Altitude<1,"an empty tank releases the terrain hook");
        Reset();scout=Soldier(1,0,140);target=Enemy(80,155);Step();
        World.world.GetTile(142,100).Fire=true;Step();
        Check(scout.Flying&&scout.Left.Attached&&scout.Left.Actor==target.Actor&&!scout.Retreating&&scout.Velocity.x>0,
            "real combat hooks let the soldier clear burning ground");
        scout.Actor.Scout=false;Step();
        Check(!scout.Flying&&!scout.Left.Attached&&!Corps.OwnsMovement(scout.Actor),
            "actor that loses its ODM trait cannot stay airborne");
        Reset();scout=Soldier(1,0,130);Campaign.MissionActive=true;Step();
        Check(!Corps.IsMounted(scout.Actor),"a long march does not create a horse");
        UnityEngine.Random.value=.1f;
        Actor distantHorse = Horses.Spawn(World.world.GetTile(140,100));
        Actor nearestHorse = Horses.Spawn(World.world.GetTile(135,100));
        Step(4);
        Check(!Corps.IsMounted(scout.Actor) && scout.Actor.WalkTarget == nearestHorse.current_tile,
            "soldier reserves the nearest real horse and moves to it first");
        scout.Actor.current_position = nearestHorse.current_position;
        scout.Actor.findCurrentTile(false);
        Step(1.3f);
        Check(Corps.IsMounted(scout.Actor) && scout.Horse.Actor == nearestHorse &&
            distantHorse.isAlive() && Horses.HidesBody(nearestHorse),
            "contact mounts the reserved horse and renders one body");
        float startingRate = Horses.Speed(scout.Actor);
        scout.Actor.is_moving = true;
        Horses.Tick(.05f);
        Check(Horses.Speed(scout.Actor) > startingRate && Horses.Speed(scout.Actor) <= startingRate + .121f,
            "a mounted scout accelerates gradually from the mounting pace");
        Horses.Tick(.3f);
        const float ordinarySpeed = 10f, fastNativeSpeed = 120f;
        Check(Horses.MovementTime(scout.Actor, ordinarySpeed, .02f) > .02f &&
            Horses.MovementTime(scout.Actor, fastNativeSpeed, .2f) * fastNativeSpeed <= 1.151f &&
            Horses.MovementTime(new Actor(), fastNativeSpeed, .2f) == .2f,
            "mounted travel is faster at normal cadence, caps fast native steps, and leaves foot travel alone");
        WorldTile turn = World.world.GetTile(139,100);
        WorldTile hookPost = World.world.GetTile(140,100);
        hookPost.Wall = true;
        float gasBefore = scout.Gas;
        Check(Horses.ShortHook(scout, hookPost, turn) && scout.Left.Attached && !scout.Flying &&
            scout.Gas < gasBefore - 6 && scout.Horse.Fear >= 30,
            "mounted hook uses more gas and provokes fear without taking flight");
        hookPost.Wall = false;
        scout.Horse.Fear = 99;
        target=Enemy(80,142);
        Step(.25f);
        Check(!Corps.IsMounted(scout.Actor) && !Horses.HidesBody(nearestHorse) && nearestHorse.isAlive() &&
            nearestHorse.WalkTarget != null && nearestHorse.WalkTarget.x < nearestHorse.current_tile.x,
            "panic throws the rider and sends the same live horse away from the titan");
        Reset();scout=Soldier(1,0,130);Campaign.MissionActive=true;Campaign.Goal=new Vector2(170,100);
        UnityEngine.Random.value=.1f;
        Actor combatHorse = Horses.Spawn(World.world.GetTile(129,100));Step();
        Check(Corps.IsMounted(scout.Actor),"a soldier takes a nearby horse for a long march");
        target=Enemy(80,152);Step();
        Check(!Corps.IsMounted(scout.Actor) && combatHorse.isAlive() && scout.Flying,
            "soldier dismounts before attaching combat hooks");
        var otherScout = Soldier(2, 0, 129);
        var garrison = Soldier(3, 1, 129);
        Titans.Active.Clear();
        Horses.ApproachMount(otherScout, Campaign.Goal);
        Horses.ApproachMount(garrison, Campaign.Goal);
        Check(otherScout.Horse == null && garrison.Horse == null,
            "the parked horse waits for its scout and garrison cannot claim expedition mounts");
        scout.Flying = false;
        scout.Actor.position_height = 0;
        UnityEngine.Random.value = .99f;
        Horses.ApproachMount(scout, Campaign.Goal);
        Check(Corps.IsMounted(scout.Actor) && scout.Horse.Actor == combatHorse,
            "a scout can reliably recover the same horse after battle");

        Reset();scout=Soldier(1,0,100,55);Campaign.MissionActive=true;Campaign.Goal=new Vector2(100,35);
        Campaign.Save.Scenario=true;Campaign.Save.WallX=100;Campaign.Save.WallY=100;Campaign.Save.WallRadius=40;
        Vector2 gate = new Vector2(100,52);
        WorldTile field = World.world.GetTile(100,35);
        Check(ScenarioGates.Waypoint(scout.Actor.current_position,field).y>gate.y,"closed gate leads soldiers to the inside waiting point");
        ScenarioGates.Tick();
        for(int i=0;i<8;i++)ScenarioGates.UpdateMotion();
        Check((Campaign.Save.OpenGates&1)==0&&ScenarioGates.Lift(0)>0&&ScenarioGates.Lift(0)<1,
            "rising portal remains physically closed until the door is fully lifted");
        for(int i=0;i<20;i++)ScenarioGates.UpdateMotion();
        Check((Campaign.Save.OpenGates&1)!=0 && ScenarioGates.Waypoint(scout.Actor.current_position,field).y<gate.y,
            "outbound field team opens the safe outer gate and routes through it");
        target=Enemy(80,95,44);AotWings.Main.SimulationTime+=2;ScenarioGates.Tick();
        for(int i=0;i<8;i++)ScenarioGates.UpdateMotion();
        Walls.GateOccupied=true;
        for(int i=0;i<44;i++)ScenarioGates.UpdateMotion();
        Check((Campaign.Save.OpenGates&1)!=0&&ScenarioGates.Lift(0)==1,"a pedestrian entering during descent causes the door to rise again");
        Walls.GateOccupied=false;AotWings.Main.SimulationTime+=2;ScenarioGates.Tick();
        for(int i=0;i<25;i++)ScenarioGates.UpdateMotion();
        Check((Campaign.Save.OpenGates&1)==0,"approaching giant triggers gate lockdown");
        ScenarioGates.Manual(0);Campaign.Save.OpenGates|=1;AotWings.Main.SimulationTime+=3;ScenarioGates.Tick();
        Check((Campaign.Save.OpenGates&1)!=0,"manual gate order temporarily takes precedence");
        CombatFlowChecks();
        Console.WriteLine("PASS "+count+" production Corps/CorpsOrders/CorpsDoctrine/ScoutCombat checks (offline engine doubles)");
    }

    static void HeadquartersAndWallPatrol()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        var scout = Soldier(3, 0, 100.5f, 100.5f);
        CampaignBuildings.Headquarters = new Building { current_position = new Vector2(86.5f, 115.5f) };
        Step();
        Check(scout.Actor.WalkTarget != null && Vector2.Distance(scout.Actor.WalkTarget.posV3,
            CampaignBuildings.Headquarters.current_position) <= 12, "idle survey soldier returns to headquarters");
        scout.Actor.current_position = scout.Actor.WalkTarget.posV3;
        scout.Actor.findCurrentTile(false);
        Step(1.4f);
        Check(scout.PatrolWaypoint != null, "survey soldier starts drills at headquarters");
        scout.Actor.current_position = scout.PatrolWaypoint.posV3;
        scout.Actor.findCurrentTile(false);
        Step();
        Check(scout.TrainingStrikeAt == AotWings.Main.SimulationTime && scout.Blades == 20 &&
            scout.SlashAt < 0, "practice swings preserve blades and combat cooldown");
        Campaign.MissionActive = true;
        Step(1.5f);
        Check(scout.Actor.WalkTarget != null && scout.Actor.WalkTarget.posV3.x > 160,
            "an expedition supersedes headquarters training");

        Reset();
        WorldTile.CenterOffset = .5f;
        var route = new System.Collections.Generic.List<WorldTile>();
        for (int x = 98; x <= 107; x++) World.world.GetTile(x, 60).Wall = true;
        World.world.GetTile(103, 60).Wall = false;
        WorldTile start = World.world.GetTile(100, 60);
        Vector2 wallCenter = new Vector2(100.5f, 100.5f);
        Check(WallPatrolRoute.Plan(start, wallCenter, 1, route) && route[route.Count-1].x == 102,
            "wall patrol advances along connected masonry and stops before an open gate");
        Check(!WallPatrolRoute.Plan(World.world.GetTile(102, 60), wallCenter, 1, route) &&
            WallPatrolRoute.Plan(World.world.GetTile(102, 60), wallCenter, -1, route) &&
            route[route.Count-1].x < 102, "wall patrol can reverse at the gate without stepping off the wall");
        World.world.GetTile(101, 60).Fire = true;
        Check(!WallPatrolRoute.Plan(start, wallCenter, 1, route), "wall patrol avoids burning tiles");
    }

    static void GuardsReachTheirPatrolSectors()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        Walls.Built.Add(new Walls.Wall());
        foreach (WallPlan.Cell cell in WallPlan.Create(100, 100, 40))
            if (cell.Ring == 0) World.world.GetTile(cell.X, cell.Y).Wall = true;
        var guard = Soldier(2, 1, 145.5f, 100.5f);
        var other = Soldier(3, 1, 55.5f, 100.5f);
        Ramparts.Station(other.Actor, World.world.GetTile(50, 100));
        other.GuardApproach = World.world.GetTile(60, 100);
        Step();
        Check(guard.HasPatrolSector && other.HasPatrolSector && Ramparts.Owns(guard.Actor),
            "an enlisted guard boards locally and a previously stationed guard is assigned a sector too");
        Vector2 center = new Vector2(100.5f, 100.5f);
        float before = Mathf.Abs(WallPatrolRoute.AngleTo(guard.Actor.current_position - center, guard.PatrolAngle));
        Check(before > guard.PatrolHalfWidth, "local boarding is outside the intended sector in this fixture");
        for (int i = 0; i < 170; i++) Step(.1f);
        float after = Mathf.Abs(WallPatrolRoute.AngleTo(guard.Actor.current_position - center, guard.PatrolAngle));
        Check(Ramparts.Owns(guard.Actor) && after <= guard.PatrolHalfWidth + .03f,
            "production patrol moves a locally boarded guard to its assigned sector");
        Vector2 atSector = guard.Actor.current_position;
        for (int i = 0; i < 80; i++) Step(.1f);
        after = Mathf.Abs(WallPatrolRoute.AngleTo(guard.Actor.current_position - center, guard.PatrolAngle));
        Check(Ramparts.Owns(guard.Actor) && after <= guard.PatrolHalfWidth + .03f &&
            Vector2.Distance(guard.Actor.current_position, atSector) > 2,
            "the guard continues patrolling within its sector");

        Reset();
        WorldTile.CenterOffset = .5f;
        Walls.Built.Add(new Walls.Wall());
        foreach (WallPlan.Cell cell in WallPlan.Create(100, 100, 40))
            if (cell.Ring == 0)
                World.world.GetTile(cell.X, cell.Y).Wall = cell.X < 125 || cell.Y < 104 || cell.Y > 115;
        guard = Soldier(2, 1, 145.5f, 100.5f);
        Soldier(3, 1, 55.5f, 100.5f);
        Step();
        float assignedAngle = guard.PatrolAngle;
        for (int i = 0; i < 150 && !guard.AvoidOldPatrol; i++) Step(.1f);
        Check(guard.AvoidOldPatrol && !Ramparts.Owns(guard.Actor) && guard.PatrolAngle == assignedAngle,
            "a breach triggers an interior ground detour without reassigning the sector");
        Step(.2f);
        Check(guard.GuardApproach != null && guard.GuardPost.y > 115 &&
            guard.MarchingToWall, "the guard starts along connected ground toward the far side of the breach");
        for (int i = 0; i < 240 && !Ramparts.Owns(guard.Actor); i++) Step(.1f);
        Check(Ramparts.Owns(guard.Actor) && !guard.AvoidOldPatrol && guard.PatrolAngle == assignedAngle,
            "arrival beyond the breach resumes the same patrol");
        for (int i = 0; i < 120; i++) Step(.1f);
        after = Mathf.Abs(WallPatrolRoute.AngleTo(guard.Actor.current_position - center, assignedAngle));
        Check(Ramparts.Owns(guard.Actor) && after <= guard.PatrolHalfWidth + .03f,
            "the guard reaches the original patrol sector after the detour");
    }

    static void GuardsLeaveIsolatedPatrol()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        Walls.Built.Add(new Walls.Wall());
        WorldTile isolated = World.world.GetTile(140, 100);
        isolated.Wall = true;
        for (int y = 105; y <= 112; y++) World.world.GetTile(140, y).Wall = true;
        var guard = Soldier(2, 1, 140.5f, 100.5f);
        CorpsOrders.UpdateTactics();
        guard.PatrolAngle = 0;
        guard.PatrolHalfWidth = .25f;
        guard.HasPatrolSector = true;
        Check(Ramparts.Station(guard.Actor, isolated), "the guard starts on an isolated piece of masonry");
        for (int i = 0; i <= 7 && Ramparts.Owns(guard.Actor); i++)
        {
            Ramparts.Patrol(guard.Actor, .1f);
            AotWings.Main.SimulationTime += 1.6f;
        }
        Check(!Ramparts.Owns(guard.Actor) && GuardGroundRoute.Walkable(guard.Actor.current_tile) &&
            guard.GuardPost != null && guard.GuardPost.y >= 105 && guard.PatrolAngle == 0,
            "the guard leaves for a connected stretch of the same patrol after the stall");
        for (int i = 0; i < 160 && !Ramparts.Owns(guard.Actor); i++) Step(.1f);
        Check(Ramparts.Owns(guard.Actor) && guard.Actor.current_position.y >= 105,
            "the guard reaches the replacement stretch using regular wall orders");
    }

    static void AssignedGroundOrders()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        Campaign.Save.WallX = Campaign.Save.WallY = 100;
        Campaign.Save.WallRadius = 40;
        int gateY = ScenarioLayout.GateY(100, 40, 0);
        WorldTile destination = World.world.GetTile(115, gateY + 17);
        var pass = new ScenarioGates.GuardPass();
        WorldTile landing = ScenarioGates.GuardWaypoint(new Vector2(113.5f, gateY - 6.5f),
            destination, ref pass, out bool waiting);
        Check(landing != null && landing.x == 100 && landing.y < gateY && !waiting,
            "a guard first aligns with the near side of a closed gate");
        Check(ScenarioGates.GuardWaypoint(landing.posV3, destination, ref pass, out waiting) == landing && waiting,
            "a guard waits at the safe landing during gate closure");
        Campaign.Save.OpenGates = 1;
        WorldTile farLanding = ScenarioGates.GuardWaypoint(landing.posV3, destination, ref pass, out waiting);
        Check(farLanding != null && farLanding.x == 100 && farLanding.y > gateY && !waiting,
            "an open gate releases the guard across the width of the wall");
        Check(ScenarioGates.GuardWaypoint(new Vector2(100.5f, gateY + 1.5f), destination,
            ref pass, out _) == farLanding, "crossing the geometric boundary does not cut the guard's corner");

        Reset();
        WorldTile.CenterOffset = .5f;
        var guard = Soldier(2, 1, 122, 100);
        Walls.Built.Add(new Walls.Wall { Circular = false });
        WorldTile post = World.world.GetTile(140, 100);
        post.Wall = true;
        // A fence of occupied tiles blocks a straight route. The guard must
        // temporarily move away from its destination to get around it.
        for (int y = 95; y <= 105; y++)
            World.world.GetTile(128, y).building = new Building();
        Step(.1f);
        Check(guard.GuardPost == post && guard.GuardApproach != null &&
            Corps.OwnsWallMarch(guard.Actor), "garrison follows its own ground route to an actual wall tile");
        WorldTile blocked = guard.GuardApproach;
        blocked.Fire = true;
        bool changed = false, detoured = false, onSafeTiles = true;
        for (int i = 0; i < 180 && !Ramparts.Owns(guard.Actor); i++)
        {
            Step(.1f);
            changed |= guard.GuardApproach != null && guard.GuardApproach != blocked;
            Vector2 position = guard.Actor.current_position;
            detoured |= position.y < 95 || position.y >= 106;
            WorldTile footing = Ramparts.TileAt(position);
            onSafeTiles &= Ramparts.Owns(guard.Actor) || GuardGroundRoute.Walkable(footing);
        }
        Check(changed && detoured && onSafeTiles,
            "the guard reroutes from a newly burning approach and walks around buildings on safe ground");
        Check(Ramparts.Owns(guard.Actor) && Vector2.Distance(guard.Actor.current_position, post.posV3) < .01f,
            "garrison walks from town and boards without relocating the soldier in the fixture");

        Reset();
        WorldTile.CenterOffset = .5f;
        Campaign.Save.WallX = Campaign.Save.WallY = 100;
        Campaign.Save.WallRadius = 40;
        Walls.Built.Add(new Walls.Wall());
        foreach (WallPlan.Cell cell in WallPlan.Create(100, 100, 40))
            if (cell.Ring == 0) World.world.GetTile(cell.X, cell.Y).Wall = true;
        guard = Soldier(4, 1, 110.5f, gateY - 19.5f);
        // This detour must cross the outer gate to an inside approach.
        guard.GuardRing = 0;
        guard.HasPatrolSector = guard.AvoidOldPatrol = true;
        guard.PatrolAngle = .65f;
        guard.OldPatrolEdge = new Vector2(100.5f, gateY + .5f);
        guard.GuardSector = CorpsOrders.Duty(guard.Actor);
        // Reserve an approach on the inside of the wall.
        guard.GuardPost = World.world.GetTile(136, 112);
        guard.GuardApproach = World.world.GetTile(132, 112);
        guard.GuardPost.Wall = true;
        for (int i = 0; i < 140 && !guard.WaitingAtGuardGate; i++) Step(.1f);
        Check(guard.WaitingAtGuardGate && !Ramparts.Owns(guard.Actor),
            "marching guard reaches and waits at the closed outer gate");
        var gateWaitPosition = guard.Actor.current_position;
        for (int i = 0; i < 30; i++) Step(.1f);
        Check(Vector2.Distance(guard.Actor.current_position, gateWaitPosition) < .01f,
            "the guard does not pace around a closed gate");
        Campaign.Save.OpenGates = 1;
        for (int x = 98; x <= 102; x++)
        for (int y = gateY; y <= gateY + 7; y++)
            World.world.GetTile(x, y).Wall = false;
        for (int i = 0; i < 400 && !Ramparts.Owns(guard.Actor); i++) Step(.1f);
        Check(Ramparts.Owns(guard.Actor) && Walls.RingOf(Ramparts.TileAt(guard.Actor.current_position)) == 0,
            "the guard passes the opened outer gate and reaches the assigned wall");

        Reset();
        WorldTile.CenterOffset = .5f;
        Walls.Built.Add(new Walls.Wall { Circular = false });
        guard = Soldier(18, 1, 120.5f, 100.5f);
        WorldTile originalPost = World.world.GetTile(140, 100);
        originalPost.Wall = true;
        Step();
        Check(guard.GuardPost == originalPost && guard.GuardApproach != null,
            "the guard originally marches to a distant reserved tile");
        WorldTile reachablePost = World.world.GetTile(140, 120);
        reachablePost.Wall = true;
        guard.Actor.current_position = World.world.GetTile(137, 120).posV3;
        guard.Actor.findCurrentTile(false);
        Step(1);
        Check(Ramparts.Owns(guard.Actor) && guard.Actor.current_position.x == reachablePost.posV3.x &&
            guard.Actor.current_position.y == reachablePost.posV3.y && guard.GuardApproach == null,
            "a guard that reaches a different stretch boards there and drops the stale approach");

        Reset();
        WorldTile.CenterOffset = .5f;
        for (int ring = 0; ring < 3; ring++)
        {
            int radius = WallPlan.Radius(80, ring);
            Walls.Built.Add(new Walls.Wall { Ring = ring, Radius = radius, Half = radius + WallPlan.District(radius) });
        }
        foreach (WallPlan.Cell cell in WallPlan.Create(100, 100, 80))
        {
            WorldTile tile = World.world.GetTile(cell.X, cell.Y);
            tile.Wall = true;
            tile.Ring = cell.Ring;
        }
        // At the foot of an outward city district, the circular radius alone
        // points far past the wall that the soldier should actually board.
        guard = Soldier(41, 1, 125.5f, 100.5f);
        guard.Actor.findCurrentTile(false);
        for (int i = 0; i < 8; i++) Soldier(50 + i, 1, 195.5f - i * 3, 100.5f);
        Step();
        Check(guard.GuardRing == 2 && Ramparts.Owns(guard.Actor) &&
            Walls.RingOf(Ramparts.TileAt(guard.Actor.current_position)) == 2 &&
            Vector2.Distance(guard.Actor.current_position, new Vector2(125.5f, 100.5f)) <= 7,
            "an inner district guard boards nearby intact masonry instead of marching to another ring");
        Step(2.1f);
        Check(Ramparts.Owns(guard.Actor), "guards keep their posts through the next assignment pass");
        float assignedAngle = guard.PatrolAngle;
        for (int i = 0; i < 5; i++) Soldier(70 + i, 1, 183.5f + i, 100.5f);
        Step(2.1f);
        Check(Ramparts.Owns(guard.Actor) && guard.HasPatrolSector && guard.PatrolAngle == assignedAngle,
            "recruiting more guards does not send existing deck patrols back down");

        Reset();
        var police = Soldier(3, 2);
        police.Actor.city = new City { Tile = World.world.GetTile(115, 106) };
        Step();
        Check(Corps.OwnsDuty(police.Actor) && police.Actor.WalkTarget != null &&
            Vector2.Distance(police.Actor.WalkTarget.posV3, police.Actor.city.Tile.posV3) < 10,
            "police receive a ground route to their own city");
        ControllableUnit.Controlled = police.Actor;
        Check(!Corps.OwnsDuty(police.Actor), "possession takes priority over duty orders");

        Reset();
        var scout = Soldier(1, 0);
        Campaign.MissionActive = true;
        scout.Actor.UnreachableTile = World.world.GetTile(200, 100);
        Step();
        Step(1.4f);
        Check(scout.Actor.WalkTarget != null && scout.Actor.WalkTarget.x > 100 && scout.Actor.WalkTarget.x < 200,
            "rejected long expedition route falls back to a forward leg");
    }
    static void GuardsCrossRoseOnTheWayToMaria()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        var save = Campaign.Save;
        save.WallX = save.WallY = 100;
        save.WallRadius = 80;
        save.WideGates = 7;
        const int rose = 1, sina = 2;
        int roseY = ScenarioLayout.GateY(100, 80, rose);
        int sinaY = ScenarioLayout.GateY(100, 80, sina);
        var cells = WallPlan.Create(100, 100, 80);
        for (int ring = 0; ring < 3; ring++)
        {
            int radius = WallPlan.Radius(80, ring);
            Walls.Built.Add(new Walls.Wall { Ring = ring, Radius = radius, Half = radius + WallPlan.District(radius) });
        }
        foreach (WallPlan.Cell cell in cells)
        {
            var tile = World.world.GetTile(cell.X, cell.Y);
            tile.Wall = true;
            tile.Ring = cell.Ring;
        }

        var mariaApproach = World.world.GetTile(117, 27);
        var pass = new ScenarioGates.GuardPass();
        save.OpenGates = 1 << rose;
        WorldTile entry = ScenarioGates.GuardWaypoint(new Vector2(111.5f, roseY + 15.5f),
            mariaApproach, ref pass, out _);
        WorldTile exit = ScenarioGates.GuardWaypoint(entry.posV3, mariaApproach, ref pass, out _);
        var offCentre = new Vector2(106.5f, roseY + 8.5f);
        Check(pass.Crossing && exit.y < roseY &&
            ScenarioGates.GuardWaypoint(offCentre, mariaApproach, ref pass, out _) == exit,
            "after lining up at Rose, an off-centre detour does not send the guard back to the entrance");
        Vector2 leavingRose = new Vector2(100.5f, roseY - 2.5f);
        Check(ScenarioGates.NearbyTraffic(leavingRose, mariaApproach.posV3) == 0 &&
            ScenarioGates.GuardTraffic(leavingRose, pass) == 1 << rose &&
            ScenarioGates.GuardWaypoint(leavingRose, mariaApproach, ref pass, out _) == exit,
            "a guard still reserves and follows the Rose crossing after passing its geometric boundary");

        // Open Sina and hold Rose closed until the guard has reached it.
        save.OpenGates = 1 << sina;
        foreach (WallPlan.Cell cell in cells)
            if (cell.Ring == sina && ScenarioLayout.GateCell(cell, 100, 100, 80))
                World.world.GetTile(cell.X, cell.Y).Wall = false;
        var guard = Soldier(20, 1, 109.5f, sinaY + 12.5f);
        guard.GuardRing = 0;
        guard.HasPatrolSector = true;
        guard.PatrolAngle = 4.95f;
        for (int x = 96; x <= 104; x++)
            World.world.GetTile(x, roseY + 8).building = new Building();
        bool passedSina = false, passedRose = false, safe = true;
        int waitedAtRose = 0;
        Vector2 roseQueue = Vector2.zero;
        for (int i = 0; i < 650 && !Ramparts.Owns(guard.Actor); i++)
        {
            Step(.1f);
            Vector2 position = guard.Actor.current_position;
            passedSina |= position.y < sinaY - 6;
            passedRose |= position.y < roseY - 6;
            safe &= Ramparts.Owns(guard.Actor) || GuardGroundRoute.Walkable(Ramparts.TileAt(position));
            if (!guard.WaitingAtGuardGate || guard.GuardGatePass.Ring != rose || waitedAtRose >= 25) continue;
            if (waitedAtRose == 0) roseQueue = position;
            Check(Vector2.Distance(roseQueue, position) < .01f, "the Rose gate queue does not pace");
            if (++waitedAtRose < 25) continue;
            save.OpenGates |= 1 << rose;
            foreach (WallPlan.Cell cell in cells)
                if (cell.Ring == rose && ScenarioLayout.GateCell(cell, 100, 100, 80))
                    World.world.GetTile(cell.X, cell.Y).Wall = false;
        }
        Check(safe && passedSina && waitedAtRose == 25 && passedRose && Ramparts.Owns(guard.Actor) && guard.GuardRing == 0,
            "a deployed guard leaves Sina, waits at Rose, crosses once open, and boards Maria on foot");
        Check(guard.PatrolAngle == 4.95f && !guard.GuardGatePass.Active,
            "boarding Maria clears the gate crossing and keeps the assigned patrol sector");
    }

    static void GuardsStayOutsideRoseAfterCrossing()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        int oldWidth = MapBox.width, oldHeight = MapBox.height;
        MapBox.width = 1920;
        MapBox.height = 1536;
        try
        {
            const int cx = 912, cy = 848, radius = 384;
            Campaign.Home = new Vector2(cx + .5f, cy + .5f);
            var save = Campaign.Save;
            save.WallX = cx;
            save.WallY = cy;
            save.WallRadius = radius;
            save.WideGates = 7;
            save.OpenGates = 6;
            for (int ring = 0; ring < 3; ring++)
            {
                int r = WallPlan.Radius(radius, ring);
                Walls.Built.Add(new Walls.Wall {
                    Ring = ring, CenterX = cx, CenterY = cy, Radius = r, Half = r + WallPlan.District(r)
                });
            }
            foreach (WallPlan.Cell cell in WallPlan.Create(cx, cy, radius))
            {
                WorldTile tile = World.world.GetTile(cell.X, cell.Y);
                tile.Ring = cell.Ring;
                tile.Wall = (save.OpenGates & (1 << cell.Ring)) == 0 ||
                    !ScenarioLayout.GateCell(cell, cx, cy, radius);
            }
            int roseY = ScenarioLayout.GateY(cy, radius, 1);
            // A barrier immediately outside Rose makes the open door look
            // like a shortcut between two points in the outer district.
            for (int depth = 1; depth <= 21; depth++)
                World.world.GetTile(cx, roseY - depth).building = new Building();
            var path = new System.Collections.Generic.List<WorldTile>();
            WorldTile outsideWest = World.world.GetTile(cx - 6, roseY - 3);
            WorldTile outsideEast = World.world.GetTile(cx + 6, roseY - 3);
            bool planned = GuardGroundRoute.Plan(outsideWest, outsideEast, path);
            Check(planned && path[0] == outsideEast && path.Exists(tile => tile.y < roseY - 21) &&
                path.TrueForAll(tile => (ScenarioGates.Enclosure(tile) & 2) == 0),
                "a route beside the open Rose gate goes around the barrier without reentering Rose");
            for (int depth = 1; depth <= 21; depth++)
                World.world.GetTile(cx, roseY - depth).building = null;

            var guard = Soldier(20, 1, cx + .5f, roseY + 18.5f);
            guard.GuardRing = 0;
            guard.HasPatrolSector = true;
            guard.PatrolAngle = 1.5f;
            bool crossed = false, returnedInsideRose = false;
            for (int frame = 0; frame < 5800 && !Ramparts.Owns(guard.Actor); frame++)
            {
                Step(.1f);
                WorldTile footing = Ramparts.TileAt(guard.Actor.current_position);
                bool outsideRose = (ScenarioGates.Enclosure(footing) & 2) == 0;
                if (crossed && !outsideRose) returnedInsideRose = true;
                crossed |= outsideRose;
            }
            Check(crossed && !returnedInsideRose, "a guard must not walk back through Rose to reach north Maria");
            Check(Ramparts.Owns(guard.Actor) && guard.GuardRing == 0,
                "the guard walks around Rose and boards Maria at full scenario scale: " + guard.Actor.current_position);
        }
        finally
        {
            MapBox.width = oldWidth;
            MapBox.height = oldHeight;
        }
    }

    static void LocalWallDefenseOrders()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        Walls.Built.Add(new Walls.Wall());
        foreach (WallPlan.Cell cell in WallPlan.Create(100, 100, 40))
            if (cell.Ring == 0) World.world.GetTile(cell.X, cell.Y).Wall = true;
        var east = Soldier(2, 1, 143.5f, 100.5f);
        var west = Soldier(3, 1, 57.5f, 100.5f);
        Step();
        SiegeEvents.AlertGuards.Add(east.Id);
        SiegeEvents.AlertPoint = new Vector2(138.5f, 107.5f);
        float westAngle = west.PatrolAngle;
        Check(CorpsOrders.PatrolSector(east, out float eastDuty, out _) && eastDuty < .3f &&
            CorpsOrders.PatrolSector(west, out float westDuty, out _) && westDuty == westAngle,
            "a damaged wall face redirects deck patrols only for its own guards");
        SiegeEvents.Intrusion = true;
        SiegeEvents.AlertPoint = new Vector2(110.5f, 108.5f);
        Step(.2f);
        Check(!Ramparts.Owns(east.Actor) && Ramparts.Owns(west.Actor),
            "the alerted guard leaves the deck to intercept an interior intruder while the other face patrols");
        SiegeEvents.RetreatingGuards.Add(east.Id, 0);
        SiegeEvents.AlertGuards.Clear();
        Step(2);
        Check(east.Retreating && !west.Retreating && Ramparts.Owns(west.Actor),
            "only the routed wall patrol receives the inner-line retreat order");
    }

    static void ExpeditionDoesNotInterruptCombat()
    {
        Reset();
        var scout = Soldier(1, 0, 145, 145);
        var titan = Enemy(80, 150, 145);
        int initialHealth = titan.Actor.Hp;
        for (int frame = 0; frame < 240 && titan.Actor.Hp == initialHealth; frame++) Step(.025f);
        Check(titan.Actor.Hp < initialHealth && scout.Flying,
            "the ground soldier lands its first strike before a new expedition starts");

        int healthAfterFirstStrike = titan.Actor.Hp;
        Campaign.MissionActive = true;
        Campaign.Goal = new Vector2(200, 100);
        var newcomer = Soldier(2, 0, 130, 145);
        Check(Corps.SelectTarget(newcomer) == null,
            "the investigation corridor still limits new engagements");
        for (int frame = 0; frame < 280 && titan.Actor.Hp == healthAfterFirstStrike && scout.Flying; frame++) Step(.025f);
        Check(scout.Flying && scout.Target == titan.Actor && titan.Actor.Hp < healthAfterFirstStrike,
            "a new investigation does not break the hook or suppress a second strike outside the corridor");

        titan.Actor.Hp = 0;
        for (int frame = 0; frame < 60 && scout.Flying; frame++) Step(.025f);
        Check(!scout.Flying && scout.Target == null,
            "a defeated titan releases the combat hook before native death cleanup");
        Step(.1f);
        Check(scout.Actor.WalkTarget != null && scout.Actor.WalkTarget.x == 200,
            "the soldier takes the waiting investigation order after landing");
    }

    static void AutomatedSurveyAvoidsPursuit()
    {
        Reset();
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        var scout = Soldier(1, 0, 100);
        var wing = Soldier(2, 0, 100);
        for (int id = 3; id <= 10; id++) Soldier(id, 0, 100);
        SurveyExpedition.Begin(SurveyExpedition.CollectRoster());
        for (int id = 1; id <= 8; id++) Horses.Spawn(World.world.GetTile(100,100));
        Step();
        SurveyExpedition.Update();
        Check(Corps.Squad.FindAll(m => Horses.Mounted(m)).Count == 8 && SurveyExpedition.Assembling,
            "eight mounted scouts do not meet the departure minimum");

        Horses.Spawn(World.world.GetTile(100,100));
        Step(4);
        SurveyExpedition.Update();
        Check(!SurveyExpedition.Assembling && Campaign.Save.SurveyRoster.Length == 9 &&
            Corps.Squad.TrueForAll(m => !SurveyExpedition.Includes(m.Actor) || Horses.Mounted(m)),
            "nine mounted scouts depart and the unmounted scout stays behind");
        scout = Corps.StateOf(World.world.units.get(Campaign.Save.SurveyRoster[0]));
        wing = Corps.StateOf(World.world.units.get(Campaign.Save.SurveyRoster[1]));
        Enemy(80,122);
        AotWings.Main.SimulationTime += 1;
        SurveyExpedition.Update();
        var bypass = SurveyExpedition.Waypoint(scout);
        Check(bypass != null && Math.Abs(bypass.y - 100) >= 12 && SurveyExpedition.InterceptionOrder(scout) == null,
            "the cavalry diverts around a visible titan without attacking");
        scout.NextOrderCheck = 0;
        // All recruits start on the same test tile. Give the rider time to
        // untangle from its neighbors before judging the direction it takes.
        for (int i = 0; i < 40 && (scout.Actor.current_position.y - 100) * Math.Sign(bypass.y - 100) < .5f; i++) Step();
        Check(!scout.Flying && Horses.Mounted(scout) &&
            Math.Sign(scout.Actor.current_position.y - 100) == Math.Sign(bypass.y - 100),
            $"the mounted scout takes the open bypass in its actual AI tick (tile {bypass.x},{bypass.y}; position {scout.Actor.current_position.x},{scout.Actor.current_position.y}; planned {scout.SurveyGateTarget?.x},{scout.SurveyGateTarget?.y})");
        Check(Corps.SelectTarget(scout) == null, "survey never uses normal pursuit targeting");

        Titans.Active.Clear();
        foreach (Corps.Member member in Corps.Squad)
            member.Actor.current_position = new Vector2(189, 100);
        wing.Actor.current_position = new Vector2(189,105);
        AotWings.Main.SimulationTime += 16;
        SurveyExpedition.Update();
        WorldTile first = SurveyExpedition.Waypoint(scout);
        AotWings.Main.SimulationTime += 4;
        SurveyExpedition.Update();
        WorldTile second = SurveyExpedition.Waypoint(scout);
        Check(first != null && second != null && first != second &&
            Vector2.Distance(second.posV3, Campaign.Goal) <= 18,
            "survey riders continue moving on a circuit at the site");

        Reset();
        Campaign.Save.WallX = 100;
        Campaign.Save.WallY = 100;
        Campaign.Save.WallRadius = 60;
        Campaign.Home = new Vector2(100, 82);
        Check(SurveyExpedition.NearRally(new Vector2(100, 84)) &&
            !SurveyExpedition.NearRally(new Vector2(100, 71)),
            "a soldier on the other side of a wall has not reached the rally");

        Reset();
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        scout = Soldier(1, 0, 180);
        for (int i = 2; i <= 10; i++) Soldier(i, 0, 180);
        SurveyExpedition.Begin(new long[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10 });
        Campaign.Save.SurveyDeparted = true;
        for (int i = 2; i <= 9; i++) World.world.units.get(i).Alive = false;
        SurveyExpedition.Update();
        Check(!Campaign.Save.SurveyWithdrawing, "exactly eighty percent losses do not trigger a forced retreat");
        World.world.units.get(10).Alive = false;
        AotWings.Main.SimulationTime += 1;
        SurveyExpedition.Update();
        Check(Campaign.Save.SurveyWithdrawing && SurveyExpedition.Duty().x == Campaign.Home.x,
            "loss exceeding eighty percent switches survivors to immediate return");
    }

    static void SurveyFormationWarnsAheadAndTurnsTogether()
    {
        Reset();
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        Campaign.Goal = new Vector2(270, 100);
        var front = Soldier(1, 0, 116, 100);
        var left = Soldier(2, 0, 103, 117);
        var right = Soldier(3, 0, 103, 83);
        for (int id = 4; id <= 8; id++) Soldier(id, 0, 84, 75 + id * 5);
        var commander = Soldier(9, 0, 90, 100);
        commander.Actor.Level = 6;
        Commanders.Tick();
        long[] roster = SurveyExpedition.CollectRoster();
        Check(roster.Length == 9 && roster[0] == commander.Id, "the survey includes the serving commander");
        SurveyExpedition.Begin(new[] { commander.Id, front.Id, left.Id, right.Id, 4L, 5L, 6L, 7L, 8L });
        Campaign.Save.SurveyDeparted = true;
        for (int i = 0; i < 5; i++)
        {
            AotWings.Main.SimulationTime += .25f;
            SurveyExpedition.Update();
        }
        Check(SurveyExpedition.FormationAnchor == commander.Actor.current_position,
            "the field formation is centered on the commander rather than the first scout");
        WorldTile lead = SurveyExpedition.Waypoint(front);
        WorldTile flankLeft = SurveyExpedition.Waypoint(left);
        WorldTile flankRight = SurveyExpedition.Waypoint(right);
        Check(lead.x > 107 && flankLeft.y > 108 && flankRight.y < 92,
            "the front scout and the two wings keep distinct positions around the commander");

        var titan = Enemy(80, 226, 100);
        AotWings.Main.SimulationTime += 1;
        SurveyExpedition.Update();
        Check(SurveyFlare.Current == SurveyFlare.Kind.Black && SurveyFlare.Point == front.Actor.current_position,
            "the front scout fires on an ordinary titan over one hundred tiles ahead");
        WorldTile turn = SurveyExpedition.Waypoint(commander);
        Check(turn != null && Math.Abs(turn.y - 100) >= 15 && SurveyExpedition.InterceptionOrder(commander) == null,
            "the commander turns the formation well before the titan reaches interception range");

        titan.Actor.Alive = false;
        AotWings.Main.SimulationTime += 8;
        SurveyExpedition.Update();
        Check(SurveyFlare.Current == SurveyFlare.Kind.Green && SurveyFlare.Point == commander.Actor.current_position &&
            SurveyExpedition.Waypoint(commander) != turn,
            "the commander signals all clear and resumes the survey route");
    }

    static void SurveyFightsWhenPassageIsBlocked()
    {
        Reset();
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        var lead = Soldier(1, 0, 145);
        var wing = Soldier(2, 0, 143);
        SurveyExpedition.Begin(new[] { lead.Id, wing.Id });
        Campaign.Save.SurveyDeparted = true;
        var mount = Horses.Spawn(lead.Actor.current_tile);
        Horses.Tick(.1f);
        UnityEngine.Random.value = 0;
        Horses.ApproachMount(lead, Campaign.Goal);
        UnityEngine.Random.value = .99f;
        Check(Horses.Mounted(lead) && !Horses.Mounted(wing), "blocked-route fixture has a mounted lead and a dismounted wing");
        for (int x = 95; x < 220; x++)
        for (int y = 48; y <= 151; y++)
            if (y < 96 || y > 104) World.world.GetTile(x, y).Liquid = true;
        var blocker = Enemy(80, 167);
        blocker.Facing = Vector2.right;
        int initialHealth = blocker.Actor.Hp;
        SurveyExpedition.Update();
        Step(.025f);
        Check(lead.Flying && !Horses.Mounted(lead) && lead.Target == blocker.Actor &&
            wing.Flying && wing.Target == blocker.Actor,
            "a blocker more than thirteen tiles away triggers combat for both mounted and dismounted scouts");
        for (int i = 0; i < 400 && blocker.Actor.Hp == initialHealth; i++) Step(.025f);
        Check(blocker.Actor.Hp < initialHealth, "interception stays active through the approach and lands a strike");

        blocker.Actor.Hp = 0;
        blocker.Actor.Alive = false;
        UnityEngine.Random.value = 0;
        for (int i = 0; i < 280 && (lead.Flying || !Horses.Mounted(lead)); i++)
        {
            SurveyExpedition.Update();
            Step(.025f);
        }
        float remountX = lead.Actor.current_position.x;
        for (int i = 0; i < 20; i++) { SurveyExpedition.Update(); Step(.05f); }
        Check(!lead.Flying && lead.Target == null && Horses.Mounted(lead) && lead.Horse.Actor == mount &&
            lead.Actor.current_position.x > remountX,
            "once the blocker falls the lead remounts and resumes the survey route");

        Campaign.Save.Cargo = true;
        SurveyExpedition.ReturnNow();
        lead.NextLaunch = 0;
        lead.Actor.current_position = new Vector2(182, 100);
        lead.Actor.findCurrentTile(false);
        var returnBlocker = Enemy(81, 144);
        SurveyExpedition.Update();
        Step(.025f);
        Check(!lead.Flying && Horses.Mounted(lead) && lead.Actor.current_position.x < 182,
            "a scout returning with cargo closes on a distant blocker before launching");
        for (int i = 0; i < 150 && !lead.Flying; i++) { SurveyExpedition.Update(); Step(.05f); }
        Check(lead.Flying && lead.Target == returnBlocker.Actor,
            "when the return route is blocked the scout engages after coming into range");
    }

    static void SurveySendsOnlyADetachment()
    {
        Reset();
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        Campaign.Goal = new Vector2(253, 100);
        var commander = Soldier(1, 0, 125, 100);
        commander.Actor.Level = 6;
        Commanders.Tick();
        var roster = new long[9];
        roster[0] = commander.Id;
        for (int i = 1; i < roster.Length; i++)
        {
            var rider = Soldier(i + 1, 0, i <= 3 ? 150 : 112 - i, 96 + i);
            roster[i] = rider.Id;
        }
        SurveyExpedition.Begin(roster);
        Campaign.Save.SurveyDeparted = true;
        for (int x = 60; x < 270; x++)
        for (int y = 50; y < 150; y++)
            if (y < 96 || y > 104) World.world.GetTile(x, y).Liquid = true;
        var blocker = Enemy(80, 169, 100);
        SurveyExpedition.Update();
        Step(.05f);
        var interceptors = Corps.Squad.FindAll(rider => rider.DetachedFromSurvey);
        Check(interceptors.Count == 3 && !commander.Flying,
            "a nine-rider survey sends only three interceptors and keeps the commander in formation");
        for (int i = 0; i < 22; i++)
        {
            SurveyExpedition.Update();
            Step(.05f);
        }
        Check(commander.Actor.current_position.x > 129 && !commander.Flying,
            "the commander leads the main formation onward during the engagement");
        blocker.Actor.Hp = 0;
        blocker.Actor.Alive = false;
        for (int i = 0; i < 200 && interceptors.Exists(rider => rider.DetachedFromSurvey || rider.Flying); i++)
        {
            SurveyExpedition.Update();
            Step(.05f);
        }
        Check(interceptors.TrueForAll(rider => !rider.DetachedFromSurvey && !rider.Flying && rider.Target == null) &&
            interceptors.Exists(rider => rider.SurveyRejoining),
            "the interceptors land after combat and switch to rejoining the marching formation");
    }

    static void SurveyScalesWithCorps()
    {
        Check(CampaignModel.SurveySize(8) == 0 && CampaignModel.SurveySize(9) == 9 &&
            CampaignModel.SurveySize(19) == 10 && CampaignModel.SurveySize(80) == 24,
            "survey strength scales from nine riders up to the formation capacity");
        foreach (bool legacyRoster in new[] { false, true })
        {
            Reset();
            Campaign.MissionActive = true;
            Campaign.Data = new CampaignModel { MissionKind = 0 };
            for (int id = 1; id <= 26; id++) Soldier(id, 0);
            for (int id = 27; id <= 32; id++) Soldier(id, 1);
            long[] roster = SurveyExpedition.CollectRoster();
            Check(roster.Length == 13 && Array.TrueForAll(roster, id => id <= 26),
                "a 26-person survey corps schedules thirteen scouts, excluding the garrison");
            if (legacyRoster) Campaign.Save.SurveyRoster = roster;
            else SurveyExpedition.Begin(roster);
            for (int i = 0; i < roster.Length; i++) Horses.Spawn(World.world.GetTile(100, 100));
            Step();
            SurveyExpedition.Update();
            Check(Campaign.Save.SurveyDeparted && Campaign.Save.SurveyRoster.Length == 13,
                "all thirteen mounted scouts can start, including on a loaded roster");
        }
        Reset();
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        for (int id = 1; id <= 26; id++) Soldier(id, 0);
        SurveyExpedition.Begin(SurveyExpedition.CollectRoster());
        for (int i = 0; i < 9; i++) Horses.Spawn(World.world.GetTile(100, 100));
        Step();
        SurveyExpedition.Update();
        Check(SurveyExpedition.Assembling, "the larger roster gets time to finish mounting");
        Step(31);
        SurveyExpedition.Update();
        Check(Campaign.Save.SurveyDeparted && Campaign.Save.SurveyRoster.Length == 9,
            "a sustained mounted quorum can depart when the remaining mounts are missing");
    }

    static void SurveyAvoidsBlockedTerrainAndRedContacts()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        var scout = Soldier(1, 0, 100.5f, 100.5f);
        Campaign.Goal = new Vector2(180.5f, 100.5f);
        SurveyExpedition.Begin(new[] { scout.Id });
        Campaign.Save.SurveyDeparted = true;
        for (int x = 108; x <= 112; x++)
        for (int y = 88; y <= 117; y++)
            World.world.GetTile(x, y).Liquid = true;
        scout.Actor.UnreachableTile = World.world.GetTile(180, 100);
        for (int i = 0; i < 220 && scout.Actor.current_position.x < 117; i++)
        {
            SurveyExpedition.Update();
            Step();
            Check(ScenarioGates.SurveyGround(scout.Actor.current_tile), "a survey marches only on safe land");
        }
        Check(scout.Actor.current_position.x >= 117, "a survey advances around a lake without needing a native path");

        for (int x = 20; x <= 205; x++)
        for (int y = 50; y <= 151; y++)
            World.world.GetTile(x, y).Liquid = y < 98 || y > 102;
        scout.Actor.current_position = new Vector2(120.5f, 100.5f);
        scout.Actor.findCurrentTile(false);
        var threat = Enemy(80, 143.5f, 100.5f);
        threat.Armored = true;
        SurveyExpedition.ReturnNow();
        for (int i = 0; i < 100; i++)
        {
            SurveyExpedition.Update();
            Step();
            Check(!scout.Flying && scout.Actor.current_position.x <= 120.5f,
                "a scout does not charge an armoured contact even after the flare fades");
        }
        Check(scout.Actor.current_position.x < 110, "a red contact on a narrow bank sends the scout away from danger");
    }

    static void SurveyMountingClearsThePaddock()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        Campaign.Save.WallX = Campaign.Save.WallY = 100;
        Campaign.Save.WallRadius = 40;
        WorldTile paddock = World.world.GetTile(100, 63);
        Campaign.Home = paddock.posV3;
        Campaign.Goal = World.world.GetTile(100, 30).posV3;
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        var lead = Soldier(1, 0, paddock.posV3.x, paddock.posV3.y);
        var others = new System.Collections.Generic.List<Corps.Member>();
        for (int i = 2; i <= CampaignModel.MinimumSurveyRiders; i++)
        {
            var scout = Soldier(i, 0, 103.5f, 68.5f);
            scout.NextMount = AotWings.Main.SimulationTime + 2.5f;
            others.Add(scout);
        }
        SurveyExpedition.Begin(SurveyExpedition.CollectRoster());
        Actor firstMount = Horses.Spawn(paddock);
        Step();
        SurveyExpedition.Update();
        for (int i = 0; i < 20; i++) Step();
        Check(Horses.Mounted(lead) && lead.Horse.Actor == firstMount &&
            (lead.Actor.current_position - (Vector2)paddock.posV3).sqrMagnitude > 9,
            "the first mounted survey rider clears the paddock instead of stopping at the mount point");
        Check(SurveyExpedition.Mounting && !SurveyExpedition.ReservesGate(0) && !SurveyExpedition.GateReady,
            "a rider staging inside the gate does not release the survey");

        // The nearest horse cannot be reached. The others stand beyond a row of buildings.
        for (int x = 106; x <= 108; x++)
        for (int y = 67; y <= 69; y++)
            if (x != 107 || y != 68) World.world.GetTile(x, y).Wall = true;
        Actor trapped = Horses.Spawn(World.world.GetTile(107, 68));
        WorldTile available = World.world.GetTile(115, 68);
        for (int y = 65; y <= 71; y++) World.world.GetTile(110, y).building = new Building();
        foreach (var rider in others)
        {
            rider.Actor.current_position = new Vector2(103.5f, 68.5f);
            rider.Actor.findCurrentTile(false);
            rider.Actor.UnreachableTile = available;
            Horses.Spawn(available);
        }
        // A mounted rider who no longer meets the initial recruitment threshold still counts.
        lead.Actor.Hp = 650;
        for (int i = 0; i < 160 && SurveyExpedition.Mounting; i++)
        {
            Step();
            SurveyExpedition.Update();
            Check(others.TrueForAll(rider => ScenarioGates.SurveyGround(rider.Actor.current_tile)),
                "the mount approach goes around buildings and blocked tiles");
        }
        Check(!SurveyExpedition.Mounting && SurveyExpedition.ReservesGate(0) &&
            Campaign.Save.SurveyRoster.Length == CampaignModel.MinimumSurveyRiders &&
            SurveyExpedition.Includes(lead.Actor) && !SurveyExpedition.Eligible(lead, null) && others.TrueForAll(rider =>
                Horses.Mounted(rider) && rider.Horse.Actor != trapped),
            "the quorum reaches the gate despite a blocked horse, failed native path, and the lead's reduced health");
    }

    static void SurveyReleasesAStalledMountClaim()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        var save = Campaign.Save;
        save.WallX = 150;
        save.WallY = 160;
        save.WallRadius = 80;
        save.OpenGates = 6;
        save.WideGates = 7;
        int gateY = ScenarioLayout.GateY(save.WallY, save.WallRadius, 0);
        Campaign.Home = World.world.GetTile(150, 146).posV3;
        Campaign.Goal = World.world.GetTile(150, gateY - 30).posV3;
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        var portals = new System.Collections.Generic.List<WallPlan.Cell>();
        foreach (var cell in WallPlan.Create(save.WallX, save.WallY, save.WallRadius))
        {
            bool portal = ScenarioLayout.GateCell(cell, save.WallX, save.WallY, save.WallRadius);
            World.world.GetTile(cell.X, cell.Y).Wall = !portal || (save.OpenGates & (1 << cell.Ring)) == 0;
            if (portal) portals.Add(cell);
        }
        var early = new System.Collections.Generic.List<Corps.Member>();
        for (int i = 0; i < 8; i++)
        {
            int x = 142 + (i % 4) * 5;
            int y = 143 + (i / 4) * 4;
            early.Add(Soldier(i + 1, 0, x + .5f, y + .5f));
            Horses.Spawn(World.world.GetTile(x, y));
        }
        var last = Soldier(9, 0, 150.5f, 149.5f);
        last.NextMount = AotWings.Main.SimulationTime + 1;
        for (int y = 149; y <= 157; y++)
            for (int x = 149; x <= 151; x += 2)
                World.world.GetTile(x, y).building = new Building();
        World.world.GetTile(150, 158).building = new Building();
        Vector2 blockedAt = World.world.GetTile(150, 150).posV3;
        Actor resident = new Actor { id = 99, Scout = false, current_position = blockedAt };
        resident.findCurrentTile(false);
        World.world.units.Add(resident);
        Actor blockedHorse = Horses.Spawn(World.world.GetTile(150, 155));
        Actor spare = Horses.Spawn(World.world.GetTile(150, 141));
        SurveyExpedition.Begin(SurveyExpedition.CollectRoster());
        bool stalled = false, clearedPaddock = false;
        for (int i = 0; i < 2000; i++)
        {
            Step();
            SurveyExpedition.Update();
            ScenarioGates.Tick();
            ScenarioGates.UpdateMotion();
            foreach (var portal in portals)
                World.world.GetTile(portal.X, portal.Y).Wall = (save.OpenGates & (1 << portal.Ring)) == 0;
            if (SurveyExpedition.Mounting && last.Horse?.Actor == blockedHorse && !Horses.Mounted(last))
            {
                stalled = true;
                clearedPaddock |= early.TrueForAll(rider => Horses.Mounted(rider)) &&
                    early.FindAll(rider => (rider.Actor.current_position - Campaign.Home).sqrMagnitude >= 64).Count >= 6;
            }
            if (save.SurveyDeparted && ScenarioGates.Outside(save, last.Actor.current_position, 0) &&
                early.TrueForAll(rider => ScenarioGates.Outside(save, rider.Actor.current_position, 0))) break;
        }
        Check(stalled, "the ninth scout initially claims the horse on the blocked lane");
        Check(save.SurveyDeparted && Horses.Mounted(last) && last.Horse.Actor == spare &&
            ScenarioGates.Outside(save, last.Actor.current_position, 0) &&
            early.TrueForAll(rider => ScenarioGates.Outside(save, rider.Actor.current_position, 0)),
            "the ninth scout releases the stalled claim, takes a spare and rides out with the other eight");
        Check(clearedPaddock, "mounted scouts clear the paddock even when the outer gate is across two inner walls");
        Check(resident.current_position == blockedAt, "the stalled mount claim is resolved without pushing the resident");
    }

    static void SurveyLinesUpInsideGate(bool alreadyOpen = false, bool missingMount = false, bool stalledRider = false)
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        Campaign.Save.WallX = 100;
        Campaign.Save.WallY = 100;
        Campaign.Save.WallRadius = 40;
        if (alreadyOpen)
        {
            Campaign.Save.OpenGates = 1;
            ScenarioGates.Manual(0);
        }
        Campaign.Home = new Vector2(100, 62);
        Campaign.Goal = new Vector2(100, 30);
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        const int corpsSize = 20;
        for (int i = 1; i <= corpsSize; i++) Soldier(i, 0, 100, 62);
        SurveyExpedition.Begin(SurveyExpedition.CollectRoster());
        for (int i = 1; i <= CampaignModel.SurveySize(corpsSize); i++)
            Horses.Spawn(World.world.GetTile(100, 62));
        Step();
        SurveyExpedition.Update();
        ScenarioGates.Tick();
        Check(SurveyExpedition.ReservesGate(0) && !SurveyExpedition.GateReady &&
            ScenarioGates.Lift(0) == (alreadyOpen ? 1 : 0),
            "mounting starts a lineup without releasing the team");

        if (!missingMount && !stalledRider)
        {
            Campaign.Save.MissionElapsed = 241 + Vector2.Distance(SurveyExpedition.Rally,
                ScenarioGates.Gate(Campaign.Save, 0)) * 1.5f;
            World.world.units.get(1).Alive = false;
            AotWings.Main.SimulationTime += 1;
            SurveyExpedition.Update();
            Check(Campaign.MissionActive && Campaign.Save.SurveyRoster.Length == CampaignModel.MinimumSurveyRiders &&
                Campaign.Save.MissionElapsed < 240 && !SurveyExpedition.GateReady,
                "losing a rider near the gate deadline gives the eligible survivors time to realign");
        }

        // Block the default first column. Riders still need distinct positions in connected space.
        for (int x = 94; x <= 97; x++)
            for (int y = 58; y <= 64; y++)
                World.world.GetTile(x, y).Wall = true;
        long[] roster = Campaign.Save.SurveyRoster;
        var slots = new System.Collections.Generic.HashSet<WorldTile>();
        for (int i = 0; i < roster.Length; i++)
        {
            Actor actor = Campaign.Find(roster[i]);
            Vector2 position = SurveyExpedition.Duty(actor);
            WorldTile tile = World.world.GetTile(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));
            Check(Horses.Safe(tile) && slots.Add(tile) && ScenarioGates.SurveyExit(tile.posV3, Campaign.Goal) == 0,
                "each rider is assigned a distinct position inside the outer gate");
            if (i == roster.Length - 1) continue;
            if (i == 0)
            {
                actor.current_position = World.world.GetTile(93, 61).posV3;
                actor.findCurrentTile(false);
                var member = Corps.StateOf(actor);
                int legs = 0;
                while (actor.current_tile != tile && legs < 30)
                {
                    WorldTile leg = SurveyExpedition.Waypoint(member);
                    Check(leg != null && leg != actor.current_tile, "a blocked survey lane still advances the rider");
                    Vector2 from = actor.current_position;
                    for (int sample = 1; sample <= 32; sample++)
                    {
                        Vector2 point = Vector2.Lerp(from, leg.posV3, sample / 32f);
                        Check(Horses.Safe(World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y))),
                            "the approach leg does not cut through masonry");
                    }
                    actor.current_position = leg.posV3;
                    actor.findCurrentTile(false);
                    legs++;
                }
                Check(legs > 1 && actor.current_tile == tile, "the rider rounds the wall and reaches the assigned slot");
            }
            actor.current_position = tile.posV3;
            actor.findCurrentTile(false);
        }
        Actor last = Campaign.Find(roster[roster.Length - 1]);
        Corps.Member lastRider = Corps.StateOf(last);
        Horses.Horse lastMount = lastRider.Horse;
        ControllableUnit.Controlled = last;
        Step(2);
        SurveyExpedition.Update();
        ScenarioGates.Tick();
        Check(!SurveyExpedition.GateReady && ScenarioGates.Lift(0) == (alreadyOpen ? 1 : 0) &&
            !Campaign.Save.SurveyDeparted, "the survey waits for the final rider even if the gate is already open");
        Check(lastRider.Horse == lastMount && Horses.Mounted(lastRider) && SurveyExpedition.Includes(last),
            "possessing the last rider during assembly preserves both the mount and the rider's place in the survey");

        if (missingMount || stalledRider)
        {
            if (missingMount) Horses.Release(lastRider);
            Step(13);
            SurveyExpedition.Update();
            ScenarioGates.Tick();
            ScenarioGates.UpdateMotion();
            Check(SurveyExpedition.GateReady && !Campaign.Save.SurveyDeparted && ScenarioGates.Lift(0) > 0,
                "a safe closed gate begins opening for the ready riders despite a straggler");
            for (int i = 0; i < 25; i++) ScenarioGates.UpdateMotion();
            Step(2);
            SurveyExpedition.Update();
            Check(Campaign.Save.SurveyDeparted && Campaign.Save.SurveyRoster.Length == CampaignModel.MinimumSurveyRiders,
                "the ready riders depart without the straggler once the gate is open");
            return;
        }

        last.current_position = SurveyExpedition.Duty(last);
        last.findCurrentTile(false);
        Step(2);
        SurveyExpedition.Update();
        if (alreadyOpen)
        {
            Check(Campaign.Save.SurveyDeparted, "an aligned survey can depart through an already open gate");
            return;
        }
        ScenarioGates.Tick();
        ScenarioGates.UpdateMotion();
        Check(SurveyExpedition.GateReady && ScenarioGates.Lift(0) > 0 && !Campaign.Save.SurveyDeparted,
            "lined up riders start lifting the gate and wait for full clearance");

        for (int i = 0; i < 25; i++) ScenarioGates.UpdateMotion();
        Step(2);
        SurveyExpedition.Update();
        Check(Campaign.Save.SurveyDeparted && !SurveyExpedition.ReservesGate(0),
            "the riders receive the departure order once the opening animation is complete");
    }

    static void SurveyQueuesPastOccupiedOuterGate(bool narrow = false)
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        var save = Campaign.Save;
        save.WallX = 150;
        save.WallY = 170;
        save.WallRadius = 80;
        save.WideGates = narrow ? 6 : 7;
        save.OpenGates = 6;
        int gateY = ScenarioLayout.GateY(save.WallY, save.WallRadius, 0);
        Campaign.Home = World.world.GetTile(150, gateY + 32).posV3;
        Campaign.Goal = World.world.GetTile(150, gateY - 40).posV3;
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        var gateTiles = new System.Collections.Generic.List<WorldTile>();
        foreach (var cell in WallPlan.Create(save.WallX, save.WallY, save.WallRadius))
        {
            bool portal = ScenarioLayout.GateCell(cell, save.WallX, save.WallY, save.WallRadius,
                ScenarioGates.HalfWidth(save, cell.Ring));
            World.world.GetTile(cell.X, cell.Y).Wall =
                cell.Ring == 0 || !portal;
            if (portal && cell.Ring == 0) gateTiles.Add(World.world.GetTile(cell.X, cell.Y));
        }
        var queue = new System.Collections.Generic.List<Corps.Member>();
        for (int i = 0; i < 9; i++)
        {
            WorldTile tile = World.world.GetTile(148 + i % 3 * 2, gateY + 30 + i / 3 * 2);
            queue.Add(Soldier(i + 1, 0, tile.posV3.x, tile.posV3.y));
            Horses.Spawn(tile);
        }
        // Occupy both the common entry and a preferred lineup position with stationary people.
        Vector2 entry = World.world.GetTile(150, gateY + 7).posV3;
        Vector2 slot = World.world.GetTile(146, gateY + 8).posV3;
        Actor resident = new Actor { id = 90, Scout = false, current_position = entry };
        resident.findCurrentTile(false);
        World.world.units.Add(resident);
        Corps.Member guard = Soldier(91, 1, slot.x, slot.y);
        ControllableUnit.Controlled = guard.Actor;
        SurveyExpedition.Begin(SurveyExpedition.CollectRoster());
        bool dispatched = false, noOverlap = true;
        int peakParallel = 0;
        var crossed = new System.Collections.Generic.HashSet<long>();
        for (int frame = 0; frame < 1600 && crossed.Count < queue.Count; frame++)
        {
            Step();
            SurveyExpedition.Update();
            ScenarioGates.Tick();
            ScenarioGates.UpdateMotion();
            foreach (WorldTile tile in gateTiles) tile.Wall = (save.OpenGates & 1) == 0;
            dispatched |= save.SurveyDeparted;
            int inPortal = 0;
            for (int i = 0; i < queue.Count; i++)
            {
                Corps.Member rider = queue[i];
                Vector2 position = rider.Actor.current_position;
                if (position.y >= gateY && position.y < gateY + 3 &&
                    Mathf.Abs(Mathf.FloorToInt(position.x) - save.WallX) <= ScenarioGates.HalfWidth(save, 0))
                    inPortal++;
                if (dispatched && position.y < gateY &&
                    ScenarioGates.Outside(save, position, 0) &&
                    (!rider.SurveyGatePass.Active || ScenarioGates.ClearedSurveyGate(save, position, rider.SurveyGatePass)))
                    crossed.Add(rider.Id);
                noOverlap &= (position - entry).sqrMagnitude >= .70f && (position - slot).sqrMagnitude >= .70f;
                for (int j = 0; j < i; j++)
                    noOverlap &= (position - queue[j].Actor.current_position).sqrMagnitude >= .70f;
            }
            peakParallel = Math.Max(peakParallel, inPortal);
        }
        Check(resident.current_position == entry && guard.Actor.current_position == slot && noOverlap,
            "the survey does not move stationary people or squeeze through their space");
        if (!dispatched || peakParallel < 2 || crossed.Count != queue.Count)
        {
            Console.WriteLine($"survey queue narrow={narrow} dispatched={dispatched} parallel={peakParallel} crossed={crossed.Count} gate={save.OpenGates} ready={SurveyExpedition.GateReady}");
            foreach (var m in queue)
                Console.WriteLine($"{m.Id} at {m.Actor.current_position.x},{m.Actor.current_position.y} duty {SurveyExpedition.Duty(m.Actor).x},{SurveyExpedition.Duty(m.Actor).y} " +
                    $"target {m.SurveyGateTarget?.x},{m.SurveyGateTarget?.y} pass {m.SurveyGatePass.Active}/{m.SurveyGatePass.Crossing} exit {m.SurveyGatePass.Exit?.x},{m.SurveyGatePass.Exit?.y} tiles {m.SurveyGatePath.Count}");
        }
        Check(dispatched && peakParallel >= 2 && peakParallel <= (narrow ? 2 : 3) && crossed.Count == queue.Count,
            "all nine riders clear the occupied approach in parallel lanes inside the gate's capacity");
    }

    static void SurveyRecoversFromStalledGateLanding()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        var save = Campaign.Save;
        save.WallX = save.WallY = 150;
        save.WallRadius = 60;
        save.OpenGates = 7;
        int gateY = ScenarioLayout.GateY(save.WallY, save.WallRadius, 0);
        var lead = Soldier(1, 0, 150.5f, gateY + 10.5f);
        var follower = Soldier(2, 0, 152.5f, gateY + 10.5f);
        SurveyExpedition.Begin(new[] { lead.Id, follower.Id });
        save.SurveyDeparted = true;
        Campaign.Goal = World.world.GetTile(150, gateY - 25).posV3;

        WorldTile Next(Corps.Member rider) => SurveyExpedition.Waypoint(rider);
        void StandAt(Corps.Member rider, WorldTile tile)
        {
            rider.Actor.current_position = tile.posV3;
            rider.Actor.findCurrentTile(false);
        }

        WorldTile entry = Next(lead), otherEntry = Next(follower);
        Check(entry != null && otherEntry != null && entry != otherEntry, "approaching riders reserve separate landing tiles");
        StandAt(lead, entry);
        StandAt(follower, otherEntry);
        WorldTile exit = Next(lead);
        Check(exit != null && lead.SurveyGatePass.Crossing, "the first rider reserves a lane");
        WorldTile secondExit = Next(follower);
        Check(secondExit != null && follower.SurveyGatePass.Crossing && secondExit.x != exit.x,
            "the second rider crosses independently in the adjacent lane");

        AotWings.Main.SimulationTime += 7;
        WorldTile retry = Next(lead);
        Check(retry != null && retry != entry && !lead.SurveyGatePass.Crossing,
            "a rider stalled before entering yields the portal and chooses a different approach");
        Check(follower.SurveyGatePass.Crossing && follower.SurveyGatePass.Exit == secondExit,
            "a stalled rider does not take another rider's lane");
    }

    static void SurveyCrossesGatesBeforeResumingMarch()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        var save = Campaign.Save;
        save.WallX = 100;
        save.WallY = 110;
        save.WallRadius = 64;
        save.OpenGates = 7;
        save.WideGates = 7;
        Campaign.Home = World.world.GetTile(100, 110).posV3;
        Campaign.Goal = World.world.GetTile(150, 25).posV3;
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        var scout = Soldier(1, 0, 100.5f, 110.5f);
        SurveyExpedition.Begin(new[] { scout.Id });
        Horses.Spawn(World.world.GetTile(100, 110));
        Horses.Tick(.1f);
        Horses.ApproachMount(scout, Campaign.Home);
        Check(Horses.Mounted(scout), "survey test rider is mounted");
        save.SurveyDeparted = true;
        foreach (var cell in WallPlan.Create(save.WallX, save.WallY, save.WallRadius))
            World.world.GetTile(cell.X, cell.Y).Wall =
                !ScenarioLayout.GateCell(cell, save.WallX, save.WallY, save.WallRadius);

        void At(WorldTile tile)
        {
            scout.Actor.current_position = tile.posV3;
            scout.Actor.findCurrentTile(false);
            scout.NextOrderCheck = 0;
        }

        void Cross(int ring, bool outbound)
        {
            WorldTile entry = SurveyExpedition.Waypoint(scout);
            Check(entry != null && scout.SurveyGatePass.Active && scout.SurveyGatePass.Ring == ring &&
                ScenarioGates.Outside(save, entry.posV3, ring) != outbound,
                "survey first aims for the correct side of gate " + ring);
            At(entry);
            if (ring == 0)
            {
                save.OpenGates &= ~1;
                Check(SurveyExpedition.Waypoint(scout) != null && !scout.SurveyGatePass.Crossing,
                    "a survey waits on the near side while the gate is closed");
                ScenarioGates.Request(0, true);
                Check(SurveyExpedition.Waypoint(scout) != null && !scout.SurveyGatePass.Crossing,
                    "a survey waits until the lifting gate is fully open");
                for (int i = 0; i < 25; i++) ScenarioGates.UpdateMotion();
            }
            AotWings.Main.SimulationTime += .4f;
            WorldTile exit = SurveyExpedition.Waypoint(scout);
            if (!scout.SurveyGatePass.Crossing && exit != null)
            {
                At(exit);
                exit = SurveyExpedition.Waypoint(scout);
            }
            Check(exit != null && scout.SurveyGatePass.Crossing && exit == scout.SurveyGatePass.Exit &&
                ScenarioGates.Outside(save, exit.posV3, ring) == outbound,
                "survey targets the far-side landing at gate " + ring);
            scout.Actor.UnreachableTile = exit;
            // Force the local route around a blocked centre tile of the opening.
            int y = ScenarioLayout.GateY(save.WallY, save.WallRadius, ring);
            WorldTile obstacle = World.world.GetTile(save.WallX, y);
            obstacle.building = new Building();
            bool crossed = false;
            for (int tick = 0; tick < 120 && (scout.Actor.current_position - (Vector2)exit.posV3).sqrMagnitude > .36f; tick++)
            {
                Step();
                Check(ScenarioGates.SurveyGround(scout.Actor.current_tile),
                    "the moving rider stays off blocked gate tiles");
                if (ScenarioGates.Outside(save, scout.Actor.current_position, ring) != outbound) continue;
                crossed = true;
                if ((scout.Actor.current_position - (Vector2)exit.posV3).sqrMagnitude > .36f)
                    Check(SurveyExpedition.Waypoint(scout) == exit,
                        "survey keeps the landing after crossing the ring boundary");
            }
            Check(crossed && (scout.Actor.current_position - (Vector2)exit.posV3).sqrMagnitude <= .36f,
                "the rider reaches the far side even when the native route rejects it");
            obstacle.building = null;
            scout.Actor.UnreachableTile = null;
        }

        for (int ring = 2; ring >= 0; ring--) Cross(ring, true);
        Check(SurveyExpedition.Waypoint(scout) != null && !scout.SurveyGatePass.Active,
            "survey leaves the gate route after clearing the outer landing");

        At(World.world.GetTile(100, 22));
        save.SurveyWithdrawing = true;
        for (int ring = 0; ring < 3; ring++) Cross(ring, false);
        Check(SurveyExpedition.Waypoint(scout) != null && !scout.SurveyGatePass.Active,
            "returning survey clears all three gates");
    }

    static void SurveyReturnCountsPossessedScouts()
    {
        Reset();
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        var first = Soldier(1, 0);
        var last = Soldier(2, 0, 130);
        SurveyExpedition.Begin(new[] { first.Id, last.Id });
        Campaign.Save.SurveyDeparted = Campaign.Save.SurveyWithdrawing = true;
        Campaign.Save.MissionElapsed = 150;
        ControllableUnit.Controlled = last.Actor;
        SurveyExpedition.Update();
        Check(Campaign.MissionActive && !SurveyExpedition.AtHome(),
            "a possessed scout outside camp still counts for the team's return");
        first.Actor.Alive = false;
        AotWings.Main.SimulationTime += 1;
        SurveyExpedition.Update();
        Check(Campaign.MissionActive, "temporarily losing autonomous riders does not inherit the mission's elapsed time");
        last.Actor.current_position = Campaign.Home;
        AotWings.Main.SimulationTime += 1;
        SurveyExpedition.Update();
        Check(SurveyExpedition.AtHome() && !Campaign.MissionActive,
            "a lone possessed survivor can finish withdrawing by reaching camp");
    }

    static void PlayerKeepsMount()
    {
        Reset();
        Campaign.MissionActive = true;
        var scout = Soldier(1, 0, 100);
        UnityEngine.Random.value = .1f;
        Actor horse = Horses.Spawn(World.world.GetTile(100, 100));
        Step();
        Check(Horses.Mounted(scout), "the scout begins the test riding");

        ControllableUnit.Controlled = scout.Actor;
        Step();
        Check(scout.PlayerOwned && Horses.Mounted(scout) && scout.Horse.Actor == horse,
            "possession keeps the same living mount");
        World.world.GetTile(101, 100).Wall = true;
        scout.Actor.current_position = new Vector2(100.8f, 100.5f);
        scout.Actor.findCurrentTile(false);
        float blocked = Horses.MovePossessed(scout.Actor, new Vector2(110, 100.5f), 10, .1f);
        Check(blocked == 0, "player steering respects the masonry");
        float moved = Horses.MovePossessed(scout.Actor, new Vector2(100.8f, 110), 10, .1f);
        Step();
        Check(moved > 0 && Horses.Mounted(scout) &&
            (horse.current_position - scout.Actor.current_position).sqrMagnitude < .001f,
            "player can steer the mounted scout and the same horse follows its position");

        ControllableUnit.Controlled = null;
        Step();
        Check(!scout.PlayerOwned && Horses.Mounted(scout), "returning control to the expedition keeps the mount");
    }

    static void HorseParkingAndCityPatrol()
    {
        Reset();
        var scout = Soldier(1, 0);
        for (int id = 2; id <= 8; id++) Soldier(id, 0);
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        SurveyExpedition.Begin(SurveyExpedition.CollectRoster());
        SurveyExpedition.Update();
        Check(!Campaign.MissionActive && !Campaign.Save.SurveyDeparted, "an assembling roster below nine cannot depart");
        Reset();
        Campaign.MissionActive = true;
        Campaign.Data = new CampaignModel { MissionKind = 0 };
        scout = Soldier(1, 0, 170);
        Soldier(2, 0, 169);
        SurveyExpedition.Begin(SurveyExpedition.CollectRoster());
        Campaign.Save.SurveyDeparted = true;
        SurveyExpedition.Update();
        Step();
        Check(scout.Actor.WalkTarget != null && scout.Actor.WalkTarget.x < 140,
            "an unmounted surveyor outside the rally rides no further outward");

        Reset();
        var yard = World.world.GetTile(100,100);
        var first = Horses.Spawn(yard);
        var second = Horses.Spawn(yard);
        var third = Horses.Spawn(yard);
        Step();
        var firstStand = first.WalkTarget;
        var secondStand = second.WalkTarget;
        var thirdStand = third.WalkTarget;
        Check(firstStand != null && secondStand != null && thirdStand != null &&
            firstStand != secondStand && firstStand != thirdStand && secondStand != thirdStand,
            "unridden horses at the same yard receive distinct ordered parking tiles");

        Reset();
        scout = Soldier(1, 0);
        var town = World.world.GetTile(115,100);
        scout.Actor.city = new City { Tile = town };
        CampaignBuildings.Headquarters = new Building { current_position = new Vector2(90,100) };
        AotWings.Main.SimulationTime = 55;
        Step();
        Check(scout.PatrolWaypoint != null && Vector2.Distance(scout.PatrolCenter, town.posV3) < .1f,
            "an off-duty survey soldier patrols a city district instead of staying at headquarters");
    }

    static void GroundBattleOrders()    {
        Reset();
        var scout = Soldier(1,0,175,145);
        Campaign.MissionActive = true;
        Campaign.Save.Cargo = true;
        var hunter = Enemy(80,183,145);
        hunter.Prey = scout.Actor;
        Step();
        Check(scout.Flying && scout.Target == hunter.Actor,
            "a ready soldier being hunted in close range intercepts even during cargo return off the expedition route");
        Step();
        Check(scout.Flying && scout.Target == hunter.Actor,
            "expedition restrictions do not invalidate the close threat immediately after takeoff");
        var newPrey = Soldier(2,0,190,145);
        hunter.Prey = newPrey.Actor;
        scout.NextTargetCheck = 0;
        Step();
        Check(scout.Flying && scout.Target == hunter.Actor,
            "a cargo escort keeps its defensive pass after the giant briefly switches prey");

        Reset();
        var police = Soldier(1,2,130);
        hunter = Enemy(80,135);
        hunter.Prey = police.Actor;
        var wall = World.world.GetTile(133,100);
        wall.Wall = true;
        Step();
        Check(!police.Flying, "a wall between the soldier and giant does not trigger close defense outside the district");
        wall.Wall = false;
        Step();
        Check(police.Flying && police.Target == hunter.Actor,
            "a giant close enough to attack triggers defense outside the normal patrol area");

        Reset();
        scout = Soldier(1,0,130);
        scout.Gas = 0;
        scout.Actor.Hp = 150;
        scout.Actor.Injured = true;
        scout.Actor.UnreachableTile = World.world.GetTile(100,100);
        Step();
        Check(!scout.Flying && scout.Actor.WalkTarget == scout.Actor.UnreachableTile &&
              scout.Actor.current_path.Count == 0, "a wounded soldier first tries to walk straight to camp");
        Step(1.3f);
        Step(1.3f);
        WorldTile detour = scout.Actor.WalkTarget;
        Check(!scout.Flying && detour != null && detour.y != 100 && scout.Actor.current_path.Count > 0,
            "a wounded soldier with no progress chooses a traversable detour away from the original blocked route");
        scout.Actor.current_position = detour.posV3;
        scout.Actor.findCurrentTile(false);
        scout.Actor.current_path.Clear();
        scout.Actor.UnreachableTile = null;
        Step(1.3f);
        Check(scout.Actor.WalkTarget.x == 100 && scout.Actor.WalkTarget.y == 100,
            "after the detour the wounded soldier continues toward camp");

        Reset();
        scout = Soldier(1,0,130);
        scout.Actor.Hp = 150;
        Step();
        int initialWalks = scout.Actor.Walks;
        scout.Actor.current_position += new Vector2(-2,0);
        scout.Actor.findCurrentTile(false);
        Step(1.3f);
        Check(initialWalks == scout.Actor.Walks && scout.Actor.current_path.Count > 0,
            "walking progress preserves the native route instead of restarting it");
    }

    static void RealTileCoordinates()
    {
        Reset();
        WorldTile.CenterOffset = .5f;
        var scout = Soldier(1,0,140.5f,101.5f);
        Campaign.Goal = new Vector2(200.5f,101.5f);
        Campaign.MissionActive = true;
        var wall = World.world.GetTile(145,101);
        wall.Wall = true;
        Step();
        Check(scout.Flying && scout.Left.Attached && scout.Left.Tile == wall,
            "WorldBox half-centered crossing actually sees the wall and anchors the hook");
        float start = scout.Actor.current_position.x;
        Step();
        Check(scout.Left.Attached && scout.Actor.current_position.x > start,
            "an odd-numbered wall tile remains the same tile when its hook position is read back");
        for(int i=0; i<40 && scout.Flying; i++) Step();
        Check(!scout.Flying && scout.Actor.current_position.x>146 && !scout.Actor.current_tile.Wall,
            "crossing lands and releases ground movement on the far side");

        foreach (int terrain in new[]{0,1,2,3})
        {
            Reset();
            WorldTile.CenterOffset = .5f;
            scout = Soldier(1,0,99.5f,100.5f);
            scout.Actor.current_position = new Vector2(101.5f,100.5f);
            scout.Actor.findCurrentTile(false);
            var tile = scout.Actor.current_tile;
            switch (terrain)
            {
                case 0: tile.Wall = true; break;
                case 1: tile.Liquid = true; break;
                case 2: tile.Type.lava = true; break;
                case 3: tile.Fire = true; break;
            }
            scout.Flying = true;
            scout.Phase = Corps.FlightPhase.Return;
            scout.Altitude = scout.Actor.position_height = .3f;
            scout.Gas = 10;
            Step();
            Check(scout.Flying && scout.Actor.position_height >= 1 && scout.Gas == 10,
                "a soldier coasts off unsafe terrain instead of grounding inside it");
            for(int i=0; i<20 && scout.Flying; i++) Step();
            Check(!scout.Flying && scout.Actor.current_tile != tile && Titans.Land(scout.Actor.current_tile) &&
                !scout.Actor.current_tile.Fire, "redirect completes on clear land before releasing the soldier");
        }

        Reset();
        WorldTile.CenterOffset = .5f;
        scout = Soldier(1,0,100.5f,100.5f);
        for(int x=92;x<=108;x++) for(int y=92;y<=108;y++) World.world.GetTile(x,y).Fire=true;
        scout.Flying = true;
        scout.Phase = Corps.FlightPhase.Return;
        scout.Altitude = scout.Actor.position_height = .3f;
        for(int i=0; i<20 && scout.Flying; i++) Step();
        Check(!scout.Flying && scout.Actor.position_height==0,
            "a soldier does not hover indefinitely if all nearby ground burns");
    }
    static void ReinforcementsAndHookHeights()
    {
        Reset();
        var first = Soldier(1, 0, 87);
        var second = Soldier(2, 0, 88);
        first.Actor.Level = second.Actor.Level = 2;
        var original = Enemy(80, 100);
        Step();
        Check(first.Target == original.Actor && second.Target == original.Actor, "both scouts engage the initial titan");
        Check(first.Left.Attached && first.Right.Attached &&
            Math.Min(first.Left.Level, first.Right.Level) == OdmGeometry.LowLevel &&
            Math.Max(first.Left.Level, first.Right.Level) == OdmGeometry.MidLevel,
            "a scout starts its approach with separate low and middle hooks");

        bool climbed = false, withdrewLow = false;
        for (int frame = 0; frame < 260 && !withdrewLow; frame++)
        {
            Step(.025f);
            climbed |= first.Flying && (first.Left.Level == OdmGeometry.NapeLevel || first.Right.Level == OdmGeometry.NapeLevel);
            withdrewLow = first.LastHitTargetId == original.Id && first.Phase == Corps.FlightPhase.Escape &&
                first.Left.Attached && first.Right.Attached && first.Left.Level < .61f && first.Right.Level < .61f;
        }
        Check(climbed && withdrewLow, "the rig climbs to nape height for a hit and drops back to lower hooks on the exit");

        var newcomer = Enemy(81, 108, 109);
        for (int frame = 0; frame < 165 && first.Target != newcomer.Actor && second.Target != newcomer.Actor; frame++)
            Step(.025f);
        Check(first.Target == newcomer.Actor && second.Target == original.Actor ||
            second.Target == newcomer.Actor && first.Target == original.Actor,
            "one scout intercepts a newly arrived titan while the other keeps the first covered");
        var reassigned = first.Target == newcomer.Actor ? first : second;
        var defending = reassigned == first ? second : first;
        Check(reassigned.Left.Actor == newcomer.Actor && reassigned.Right.Actor == newcomer.Actor && reassigned.Flying,
            "an airborne reassignment attaches both lines to the new titan");
        int newcomerHealth = newcomer.Actor.Hp;
        for (int frame = 0; frame < 300 && newcomer.Actor.Hp == newcomerHealth; frame++) Step(.025f);
        Check(newcomer.Actor.Hp < newcomerHealth && defending.Target == original.Actor,
            "the reassigned soldier completes a real strike while the other keeps covering the first titan");

        original.Actor.Hp = 0;
        Step();
        Check(first.Target == newcomer.Actor && second.Target == newcomer.Actor && first.Flying && second.Flying,
            "a defeated target triggers immediate reacquisition without a forced landing");

        Reset();
        var scout = Soldier(1, 0, 89);
        var large = Enemy(82, 100);
        AotWings.Main.Options.HookRange = 11.15f;
        Check(Corps.CombatHookInRange(scout, large), "an in-range low anchor can be selected when higher anchors are out of range");
        Step();
        Check(scout.Flying && (scout.Left.Attached || scout.Right.Attached) &&
            (!scout.Left.Attached || scout.Left.Level == OdmGeometry.LowLevel) &&
            (!scout.Right.Attached || scout.Right.Level == OdmGeometry.LowLevel),
            "a borderline hook shot attaches only to reachable height bands");
    }

    static void FieldRetreat()
    {
        Reset();
        Walls.Built.Add(new Walls.Wall{Circular=false});
        var scout = Soldier(1, 0, 143);
        scout.Actor.Hp = 150;
        Enemy(80, 150);
        Enemy(81, 143, 111);
        for (int y = 96; y <= 102; y++) World.world.GetTile(144,y).Liquid = true;
        scout.Actor.UnreachableTile = World.world.GetTile(141,100);
        scout.Actor.goTo(scout.Actor.UnreachableTile);
        Vector2 escapeStart = scout.Actor.current_position;
        AotWings.Main.SimulationTime += 2;
        Step();
        Check(!scout.Flying && scout.GroundEscaping && Corps.OwnsGroundEscape(scout.Actor) &&
            Vector2.Distance(escapeStart, scout.Actor.current_position) > .1f,
            "wounded scout moves even when the native route failed");
        for (int tick = 0; tick < 100 && Titans.Nearest(scout.Actor.current_position, 14) != null; tick++)
        {
            Step();
            if (!Corps.OutsideWalls(scout.Actor.current_position) || scout.Actor.current_tile.Liquid)
                throw new Exception("FAIL ground escape crossed the wall or water");
        }
        Check(Titans.Nearest(scout.Actor.current_position, 14) == null && scout.Actor.current_position.y < 100,
            "wounded scout reaches an exterior flank without crossing water or the wall");
        int health = scout.Actor.Hp;
        Step(2.1f);
        Check(scout.Actor.Hp > health && !Corps.OwnsGroundEscape(scout.Actor),
            "wounded scout stops to treat wounds after reaching exterior safety");

        Reset();
        Walls.Built.Add(new Walls.Wall{Circular=false});
        scout = Soldier(1, 0, 143);
        scout.Actor.Hp = 150;
        scout.Actor.current_tile.Fire = true;
        for (int tick = 0; tick < 10 && scout.Actor.current_tile.Fire; tick++) Step();
        Check(Corps.OutsideWalls(scout.Actor.current_position) && !scout.Actor.current_tile.Fire,
            "a burning tile does not send an exterior casualty inside");

        foreach (bool haveGas in new[] { true, false })
        {
            Reset();
            Walls.Built.Add(new Walls.Wall());
            scout = Soldier(1, 0, 150);
            var target = Enemy(80, 143);
            var hook = World.world.GetTile(154,100);
            hook.building = new Building();
            Step();
            Check(scout.Flying && scout.Target == target.Actor, "scout is in active combat before needing retreat");
            Vector2 start = scout.Actor.current_position;
            scout.Gas = haveGas ? 18f : 0f;
            Step();
            Check(scout.Phase == Corps.FlightPhase.Return && scout.Target == null &&
                scout.Actor.Hp == scout.Actor.HealthMax && scout.Refitting &&
                scout.FieldRefuge != null && Corps.OutsideWalls(scout.FieldRefuge.posV3),
                "healthy scout with low gas disengages toward nearby exterior safety");
            if (haveGas)
            {
                Check(scout.Left.Attached && scout.Left.Tile == hook && scout.Left.Actor == null && scout.Gas < 16,
                    "scout spends reserve gas on a real retreat anchor");
                for (int i = 0; i < 30 && scout.Flying; i++) Step();
                Check(!scout.Flying && scout.Actor.current_position.x > start.x + 4 &&
                    Corps.OutsideWalls(scout.Actor.current_position), "retreat hook moves away and lands outside");
            }
            else
            {
                Check(!scout.Left.Attached && !scout.Right.Attached && scout.Gas == 0,
                    "empty gas cannot create a retreat hook");
                for (int i = 0; i < 10 && scout.Flying; i++) Step();
                Step();
                Check(!scout.Flying && scout.Actor.WalkTarget != null && Corps.OutsideWalls(scout.Actor.WalkTarget.posV3),
                    "empty-gas scout continues the same exterior retreat on foot");
            }
        }
    }

    static void CombatFlowChecks()
    {
        Reset();var scout=Soldier(1,0,125);var target=Enemy(80,100);Step();
        Vector2 approach=Corps.SteerAround(scout,target);
        Check(Math.Abs(approach.y)>2&&approach.x<0,"front approach enters beside a shoulder instead of charging through the face");
        float side=scout.OrbitSign;
        for(int i=0;i<20;i++)
        {
            float angle=i*.15f;target.Facing=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
            Step(.03f);
        }
        Check(scout.OrbitSign==side,"turning titan does not make a soldier reverse orbit direction every frame");
        Reset();scout=Soldier(1,0,95);target=Enemy(80,100);Step();scout.Altitude=3.2f;
        scout.Actor.current_position=new Vector2(95,100);scout.SlashAt=AotWings.Main.SimulationTime;
        Vector2 cooling=Corps.SteerAround(scout,target);
        Check(cooling.x<0&&Math.Abs(cooling.y)>1,"cooling blades pull away from nape and keep moving rather than hovering in place");
        Reset();scout=Soldier(1,0,95);target=Enemy(80,100);Step();
        var alternative=Enemy(81,99);scout.NextTargetCheck=0;Step();
        Check(scout.Target==target.Actor,"slightly closer new titan does not interrupt an existing combat pass");
        Reset();scout=Soldier(1,0,105);target=Enemy(80,100);Step();scout.Altitude=3.2f;
        scout.Actor.current_position=new Vector2(105,100);scout.Velocity=Vector2.zero;
        target.AttackAt=AotWings.Main.SimulationTime+1;target.AttackDirection=Vector2.right;for(int i=0;i<5;i++)Step();
        Check(scout.Phase==Corps.FlightPhase.Escape&&!scout.StrikePending,"front swipe warning prioritizes evasion without starting and cancelling a sword windup");
        Reset();scout=Soldier(1,0,95);target=Enemy(80,100);Step();scout.Altitude=3.2f;
        scout.Actor.current_position=new Vector2(95,100);scout.Velocity=Vector2.zero;scout.StrikePending=true;
        World.world.GetTile(97,100).Wall=true;int hp=target.Actor.Hp;
        Check(!Corps.ResolveStrike(scout)&&target.Actor.Hp==hp,"committed blade cannot strike through an intact wall");
        foreach(bool moving in new[]{false,true})
        {
            Reset();scout=Soldier(1,0,125);target=Enemy(80,100);int strikes=0;bool escape=false;float closest=100;
            for(int i=0;i<220;i++)
            {
                if(moving)
                {
                    target.Actor.current_position+=new Vector2(.008f,.002f);
                    float angle=i*.004f;target.Facing=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
                }
                int before=target.Actor.Hp;Step(.025f);
                if(target.Actor.Hp<before)strikes++;
                if(strikes>0&&scout.Phase==Corps.FlightPhase.Escape)escape=true;
                closest=Math.Min(closest,Vector2.Distance(scout.Actor.current_position,target.Actor.current_position));
            }
            Check(strikes>0,"simulated "+(moving?"moving":"stationary")+" titan combat reaches a real rear-angle melee strike");
            Check(escape,"soldier performs a disengagement pass after striking "+(moving?"moving":"stationary")+" titan");
            Check(closest>1,"combat trajectory does not drive through titan center");
        }
    }
}
