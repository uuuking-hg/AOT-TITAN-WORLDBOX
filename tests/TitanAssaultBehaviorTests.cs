using System;
using AotWings;
using UnityEngine;
internal static class TitanAssaultBehaviorTests
{
    static int checks;static long next;
    static void Check(bool ok,string name){if(!ok)throw new Exception("FAIL "+name);checks++;}
    static void Reset()
    {
        TitanGrab.Clear();CoordinatePower.Clear();UnityEngine.Random.value=.99f;ControllableUnit.Controlled=null;Grapple.Gas=100;TitanSteam.Removed=0;
        World.world=new MapBox();Titans.Active.Clear();Corps.Members.Clear();next=1;
        TitanNavigation.Clear();Time.frameCount=0;Ramparts.Posted=null;
        Grapple.Scout=null;Grapple.Flying=false;Grapple.Altitude=0;Grapple.Velocity=Vector2.zero;
        AotWings.Main.SimulationTime=10;Events.TitanSpeedMultiplier=1;
    }
    static TitanState Giant(bool abnormal=false,bool form=false)
    {
        var a=new Actor{id=next++,Form=form,current_position=new Vector2(100,100)};
        a.asset.id=form?"human":Assets.TitanId;a.data.set("aot_titan_height",.78f);
        var s=new TitanState{Actor=a,Id=a.id,Abnormal=abnormal,Facing=Vector2.right};
        Titans.Active.Add(s);World.world.units.Add(a);return s;
    }
    static Actor Human(float x=5,float y=0,float height=3.2f,bool player=false)
    {
        var a=new Actor{id=next++,Scout=true,current_position=new Vector2(100+x,100+y),position_height=height};
        World.world.units.Add(a);
        if(player){Grapple.Scout=a;Grapple.Flying=true;Grapple.Altitude=height;Grapple.Velocity=Vector2.zero;}
        else Corps.Members.Add(new Corps.Member{Actor=a,Flying=height>0,Altitude=height,Velocity=Vector2.zero});
        return a;
    }
    static void Target(TitanState s,Actor a)
    {Titans.SetHuntPrey(s,a);s.NextPreyCheck=AotWings.Main.SimulationTime+10;}
    static void Tick(TitanState s,float time,float dt=.05f)
    {AotWings.Main.SimulationTime=time;Titans.GroundTitan(s.Actor);Titans.Hunt(s,dt);}
    static void Wall(int x)
    {for(int y=50;y<=150;y++)World.world.GetTile(x,y).Type.block=true;}
    static void Run()
    {
        foreach(bool player in new[]{false,true})
        {
            Reset();var s=Giant();Actor a=Human(player:player);Target(s,a);s.PounceReadyAt=100;
            Titans.Hunt(s,.05f);Check(s.AttackAt>10,"airborne soldier triggers actual hunting swing");
            float active=s.AttackAt;Tick(s,active+.01f,0);Check(a.Hits==1,"actual swing damages flying AI and possessed soldiers");
            int hp=a.Hp;for(int i=0;i<20;i++)Titans.Hunt(s,1);
            Check(a.Hp==hp,"one committed swipe never repeats damage on same-time calls");
            Tick(s,active+.1f,0);Check(a.Hits==1,"active swing damages a victim at most once");
            Tick(s,active+.21f,0);Check(s.AttackAt==0&&s.NextHunt>AotWings.Main.SimulationTime,"active interval terminates into recovery");

            Reset();s=Giant();a=Human(4,-8,3.2f,player);Target(s,a);
            Titans.BeginSwing(s,Vector2.right,.48f);Tick(s,10.47f,0);
            a.current_position=new Vector2(104,108);Tick(s,10.57f,0);
            Check(a.Hits==1,"fast ODM crossing between active frames is caught by swept contact");

            Reset();s=Giant();a=Human(4,-8,3.2f,player);Target(s,a);
            Titans.BeginSwing(s,Vector2.right,.48f);Tick(s,10.2f,0);
            a.current_position=new Vector2(104,108);Tick(s,10.3f,0);Tick(s,10.49f,0);
            Check(a.Hits==0,"crossing only during warning does not cause retrospective damage");

            Reset();s=Giant();a=Human(5,0,3.2f,player);Target(s,a);
            Titans.BeginSwing(s,Vector2.right,.48f);Tick(s,10.4f,0);
            Vector2 locked=s.AttackDirection;a.current_position=new Vector2(95,100);Tick(s,10.5f,0);
            Check(a.Hits==0&&Vector2.Dot(locked,s.AttackDirection)>.999f,"flying behind committed front attack dodges without late aim tracking");
        }

        Reset();var hunter=Giant();Actor high=Human(3,0,30);Target(hunter,high);Titans.Hunt(hunter,.05f);
        Check(hunter.AttackAt==0&&hunter.PounceWindupUntil==0,"units above vertical reach are not hit by grounded swipes");
        Titans.BeginSwing(hunter,Vector2.right,.48f);Tick(hunter,10.49f,0);
        Check(high.Hits==0,"forced swipe still rechecks vertical reach");

        Reset();hunter=Giant();var defender=Human(4,0,3);
        CoordinatePower.Set(defender);
        Target(hunter,defender);
        Titans.BeginSwing(hunter,Vector2.right,.48f);
        Ramparts.Posted=defender;
        Tick(hunter,10.49f,0);
        Check(!Titans.GroundPrey(defender) && !Titans.CombatPrey(hunter,defender) &&
            defender.Hits==0 && TitanGrab.Chance(hunter,defender)==0,
            "a soldier who boards the wall during a committed attack is protected from the strike, grab and coordinate order");
        Ramparts.Posted=null;
        Check(Titans.GroundPrey(defender) && Titans.CombatPrey(hunter,defender),
            "wall protection ends when the soldier leaves the deck");

        Reset();hunter=Giant();for(int i=1;i<4;i++)Human(i,0,40);
        Actor low=Human(4,0,3);Titans.BeginSwing(hunter,Vector2.right,.48f);Tick(hunter,10.49f,0);
        Check(low.Hits==1,"unreachable high units do not consume the two-victim attack budget");
        Reset();hunter=Giant();for(int i=1;i<=5;i++)Human(i);
        Titans.BeginSwing(hunter,Vector2.right,.48f);Tick(hunter,10.49f,0);int total=0;
        foreach(Actor a in World.world.units)total+=a.Hits;
        Check(total==2,"ordinary hostile swipe caps victims at two across the active window");

        Reset();hunter=Giant();low=Human(5);Target(hunter,low);Wall(102);Titans.Hunt(hunter,.05f);
        Check(hunter.AttackAt==0,"intact wall prevents hunting attack windup");
        Titans.BeginSwing(hunter,Vector2.right,.48f);Tick(hunter,10.49f,0);
        Check(low.Hits==0,"wall still blocks a forced active swing");

        Reset();hunter=Giant();low=Human(5);Target(hunter,low);Titans.BeginSwing(hunter,Vector2.right,.48f);
        low.current_position=new Vector2(103,104);Tick(hunter,10.2f,0);Vector2 tracking=hunter.AttackDirection;
        Check(tracking.y>.1f,"early warning follows a soldier's changing flight direction");
        Tick(hunter,10.35f,0);tracking=hunter.AttackDirection;
        low.current_position=new Vector2(95,95);Tick(hunter,10.46f,0);
        Check(Vector2.Dot(tracking,hunter.AttackDirection)>.999f,"last warning interval locks the aim before active damage");

        Reset();hunter=Giant();low=Human(12,0,3.2f,true);Grapple.Velocity=Vector2.zero;Target(hunter,low);
        UnityEngine.Random.value=0;
        Titans.Hunt(hunter,.05f);
        Check(hunter.PounceWindupUntil>10,"hovering airborne player is eligible for a pounce even at zero speed");
        Check(hunter.PounceUntil==0&&low.Hits==0,"pounce telegraph neither moves nor hits instantly");

        foreach(bool agile in new[]{false,true})
        foreach(bool player in new[]{false,true})
        {
            Reset();var s=Giant(agile);Actor a=Human(10,0,3.2f,player);Target(s,a);
            Check(Titans.BeginPounce(s,a.current_position),"pounce can start in valid combat state");
            float release=s.PounceWindupUntil;Vector2 start=s.Actor.current_position;
            Tick(s,release-.01f,0);Check(Vector2.Distance(start,s.Actor.current_position)<.001f&&a.Hits==0,"pounce holds position through warning");
            Tick(s,release,0);Check(s.PounceUntil>release&&a.Hits==0,"pounce launch establishes a simulation-clock interval");
            Tick(s,release+.15f);Check(s.Actor.position_height>0&&s.Actor.current_position.x>100,"pounce visibly rises while moving forward");
            Tick(s,release+.3f);Tick(s,release+.45f);int hp=a.Hp;
            Check(a.Hits==1,"pounce sweep catches a soldier in ODM flight");
            for(int i=0;i<20;i++)Titans.Hunt(s,99);
            Check(a.Hp==hp,"pounce contact cannot damage repeatedly on the same frame");
            Tick(s,release+1.0f);
            Check(s.PounceUntil==0&&s.Actor.position_height==0&&s.ExposedUntil>AotWings.Main.SimulationTime,"landing restores ground height and exposes nape");
            Check(s.PounceReadyAt>AotWings.Main.SimulationTime+6,"landed pounce has a real cooldown");
            Check(!Titans.BeginPounce(s,a.current_position),"cannot restart pounce during recovery");
        }

        Reset();hunter=Giant(true);low=Human(12);Target(hunter,low);Titans.BeginPounce(hunter,low.current_position);
        float at=hunter.PounceWindupUntil;Tick(hunter,at);low.current_position=new Vector2(112,111);
        for(int i=1;i<=20;i++)Tick(hunter,at+i*.05f);
        Check(low.Hits==0&&hunter.Actor.current_position.y==100,"sideways escape dodges locked pounce without midair homing");

        foreach(float step in new[]{.05f,.2f,3f})
        {
            Reset();hunter=Giant(true);low=Human(12);Target(hunter,low);Wall(104);
            Titans.BeginPounce(hunter,low.current_position);at=hunter.PounceWindupUntil;Tick(hunter,at);
            for(int i=1;i<=30&&hunter.PounceUntil>0;i++)Tick(hunter,at+i*step,step);
            Check(hunter.Actor.current_position.x<103.81f,"pounce sweep never crosses a one-tile wall including a long frame");
            Check(low.Hits==0&&hunter.Actor.position_height==0&&hunter.PounceUntil==0,"wall collision lands without damaging people behind masonry");
        }
        Reset();hunter=Giant(true);low=Human(12);Target(hunter,low);Wall(104);World.world.GetTile(104,100).Type.block=false;
        hunter.Actor.current_position=new Vector2(100,100.5f);low.current_position=new Vector2(112,100.5f);
        Titans.BeginPounce(hunter,low.current_position);at=hunter.PounceWindupUntil;Tick(hunter,at);
        for(int i=1;i<=20;i++)Tick(hunter,at+i*.05f);
        Check(hunter.Actor.current_position.x>105&&low.Hits==1,"pounce can pass an actual wall breach");

        Reset();hunter=Giant();low=Human(10,0,40);Target(hunter,low);Titans.BeginPounce(hunter,low.current_position);at=hunter.PounceWindupUntil;Tick(hunter,at);
        for(int i=1;i<=20;i++)Tick(hunter,at+i*.05f);
        Check(low.Hits==0,"pounce has finite vertical reach even when forced toward high target");
        Reset();hunter=Giant();low=Human(12);Target(hunter,low);Titans.BeginPounce(hunter,low.current_position);at=hunter.PounceWindupUntil;Tick(hunter,at);
        Tick(hunter,at+.15f);Titans.CancelPounce(hunter);
        Check(hunter.PounceUntil==0&&hunter.PounceWindupUntil==0&&hunter.Actor.position_height==0,"control handoff cancellation removes all airborne state");

        Reset();hunter=Giant();hunter.Armored=true;
        Check(!Titans.BeginPounce(hunter,new Vector2(112,100)),"armored siege unit keeps its wall charge instead of pouncing");
        hunter.Armored=false;hunter.Colossal=true;
        Check(!Titans.BeginPounce(hunter,new Vector2(112,100)),"colossal retains grounded heavy siege identity");
        Reset();hunter=Giant();hunter.Armored=true;low=Human(12);Target(hunter,low);Titans.Hunt(hunter,.1f);
        Check(hunter.Actor.current_position.x>100&&hunter.PounceWindupUntil==0,"armored fallback pursuit does not stall trying an unavailable pounce");

        Reset();hunter=Giant();hunter.PlayerControlled=true;
        Titans.Drive(hunter,0,Vector2.zero,Vector2.right*10,false,true,true);
        Check(hunter.PounceWindupUntil==0,"UI pointer blocking prevents unintended player pounce");
        Titans.Drive(hunter,0,Vector2.zero,Vector2.right*10,false,true,false);
        Check(hunter.PounceWindupUntil>10,"existing boost binding starts player pounce while stationary");
        Reset();hunter=Giant();hunter.PlayerControlled=true;
        Titans.Drive(hunter,.1f,Vector2.right,Vector2.right*10,false,true,false,true);
        Check(hunter.PounceWindupUntil==0&&hunter.Running&&hunter.Actor.current_position.x>100,"boost with movement preserves sprinting instead of forcing a pounce");

        foreach(float angle in new[]{0f,45f,90f,135f,180f,225f,270f,315f})
        {
            Reset();hunter=Giant();Vector2 facing=new Vector2(Mathf.Cos(angle*Mathf.Deg2Rad),Mathf.Sin(angle*Mathf.Deg2Rad));
            Vector2 tangent=new Vector2(-facing.y,facing.x);low=Human();
            low.current_position=new Vector2(100,100)+facing*4-tangent*8;
            Titans.BeginSwing(hunter,facing,.48f);Tick(hunter,10.47f,0);
            low.current_position=new Vector2(100,100)+facing*4+tangent*8;Tick(hunter,10.57f,0);
            Check(low.Hits==1,"swept airborne contact rotates correctly at heading "+angle);
        }

        Reset();hunter=Giant();low=Human(30);Target(hunter,low);hunter.Facing=Vector2.up;hunter.PounceReadyAt=100;
        Titans.Hunt(hunter,.1f);float normalX=hunter.Facing.x,normalMove=hunter.Actor.current_position.x-100;
        Reset();hunter=Giant(true);low=Human(30);Target(hunter,low);hunter.Facing=Vector2.up;hunter.PounceReadyAt=100;
        Titans.Hunt(hunter,.1f);
        Check(hunter.Facing.x>normalX,"abnormal turns faster against an airborne soldier");
        Reset();hunter=Giant(false,true);Actor enemy=Giant().Actor;enemy.current_position=new Vector2(130,100);Target(hunter,enemy);
        hunter.Facing=Vector2.up;hunter.PounceReadyAt=100;Titans.Hunt(hunter,.1f);
        Check(Titans.Agile(hunter)&&hunter.Facing.x>normalX,"attack titan form receives special agility");
        Actor ally=Human(10);Titans.BeginSwing(hunter,Vector2.right,.38f);Tick(hunter,10.39f,0);
        Check(ally.Hits==0,"attack titan attacks hostile titans without striking human allies");

        Reset();var giants=new[]{Giant(),Giant(),Giant()};Human(10,-6);Human(10,0);Human(10,6);
        var assigned=new System.Collections.Generic.HashSet<Actor>();
        foreach(var s in giants){s.PounceReadyAt=100;Titans.Hunt(s,0);assigned.Add(s.Prey);}
        Check(assigned.Count==3,"new attacks retain distributed prey allocation across flying soldiers");
        Reset();hunter=Giant();low=Human(30);Target(hunter,low);Corps.Members[0].Velocity=new Vector2(0,25);
        Vector2 lead=Titans.PursuitPoint(hunter,low);
        Check(lead.y>low.current_position.y&&Vector2.Distance(lead,low.current_position)<=6.001f,"airborne pursuit lead remains bounded");
        low.Alive=false;Actor alive=Human(20);Titans.Hunt(hunter,0);
        Check(hunter.Prey==alive,"dead target is replaced immediately while other soldier remains airborne");
        BurningGroundChecks();MovingPounceChecks();GrabChecks();CaptureRateChecks();PounceChanceChecks();FocusChecks();
        Console.WriteLine("PASS "+checks+" production titan assault checks (offline engine doubles)");
    }
    static void BurningGroundChecks()
    {
        Reset();
        var shifter = Giant(form: true);
        shifter.PlayerControlled = true;
        shifter.Actor.current_position = new Vector2(100.5f, 100.5f);
        for (int x = 97; x <= 103; x++)
            for (int y = 97; y <= 103; y++)
                if ((x - 100) * (x - 100) + (y - 100) * (y - 100) <= 9)
                    World.world.GetTile(x, y).Fire = true;

        for (int frame = 0; frame < 12; frame++)
        {
            AotWings.Main.SimulationTime += .1f;
            Titans.Drive(shifter, .1f, Vector2.right, Vector2.right, false, false, false);
        }
        Check(shifter.Actor.current_position.x > 104 && World.world.GetTile(100, 100).Fire,
            "the possessed Attack Titan walks out of the transformation fire while the ground keeps burning");

        foreach (bool lava in new[] { false, true })
        {
            WorldTile obstacle = World.world.GetTile(105, 100);
            obstacle.Type.block = !lava;
            obstacle.Type.lava = lava;
            obstacle.Fire = true;
            shifter.Actor.current_position = new Vector2(104.5f, 100.5f);
            Check(!Titans.Advance(shifter, Vector2.right, 2f) && shifter.Actor.current_position.x < 104.8f,
                (lava ? "lava" : "a wall") + " still blocks the Attack Titan on burning ground");
        }

        var ordinary = Giant();
        ordinary.Actor.current_position = new Vector2(96.5f, 100.5f);
        Check(!Titans.Advance(ordinary, Vector2.right, 2f) && ordinary.Actor.current_position.x < 96.8f,
            "ordinary titans still stop at fire");

        Reset();
        shifter = Giant(form: true);
        shifter.Actor.current_position = new Vector2(100.5f, 100.5f);
        World.world.GetTile(100, 100).Fire = true;
        for (int y = 0; y < MapBox.height; y++)
            World.world.GetTile(104, y).Type.block = y != 104;
        World.world.GetTile(104, 104).Fire = true;
        Vector2 goal = new Vector2(108.5f, 100.5f);
        for (int frame = 0; frame < 125 && shifter.Actor.current_position.x < 105; frame++)
        {
            Time.frameCount++;
            AotWings.Main.SimulationTime += .1f;
            Titans.Advance(shifter, TitanNavigation.DesiredDirection(shifter, goal), .35f);
        }
        Check(shifter.Actor.current_position.x >= 105 && World.world.GetTile(104, 104).Fire,
            "AI navigation leaves burning ground and routes through a burning gap in the wall");
    }

    static void MovingPounceChecks()
    {
        foreach(bool agile in new[]{false,true})
        foreach(bool player in new[]{false,true})
        foreach(bool lateral in new[]{false,true})
        {
            Reset();var s=Giant(agile);Actor a=Human(lateral?12:7,0,3.2f,player);Target(s,a);
            Vector2 velocity=lateral?new Vector2(0,14):new Vector2(12,0);
            if(player)Grapple.Velocity=velocity;else Corps.StateOf(a).Velocity=velocity;
            Titans.BeginPounce(s,a.current_position);float began=AotWings.Main.SimulationTime;
            for(int i=1;i<=90&&a.Hits==0;i++)
            {
                a.current_position+=velocity*.02f;
                Tick(s,began+i*.02f,.02f);
            }
            Check(a.Hits==1,"pounce intercepts continuously moving "+(lateral?"sideways":"escaping")+" "+(player?"player":"AI")+" agile="+agile);
        }
        Reset();var hunter=Giant(true);Actor victim=Human(10);victim.Hp=5000;Target(hunter,victim);
        UnityEngine.Random.value=.54f;Titans.BeginPounce(hunter,victim.current_position);
        float beganAt=AotWings.Main.SimulationTime;
        for(int i=1;i<=80&&hunter.Captive==null;i++)Tick(hunter,beganAt+i*.02f,.02f);
        Check(hunter.Captive==victim&&TitanGrab.Owns(victim),"actual pounce contact can grab a vulnerable flying soldier");
        Check(hunter.PounceUntil==0&&hunter.PounceWindupUntil==0,"grabbing during pounce lands giant and clears movement before eating");
    }
    static void FocusChecks()
    {
        Reset();var hunter = Giant();Actor person = Human(71, 0, 0);
        Check(Titans.ChoosePrey(hunter) == null, "a person beyond 70 tiles is outside perception");
        person.Mounted = true;person.current_position = new Vector2(189,100);
        Check(Titans.ChoosePrey(hunter) == person, "mounted prey remains audible out to 90 tiles");
        person.current_position = new Vector2(191,100);
        Check(Titans.ChoosePrey(hunter) == null, "mounted prey also has a finite perception radius");
        person.current_position = new Vector2(106,100); Wall(103);
        Check(Titans.ChoosePrey(hunter) == null, "a wall prevents acquisition of an unseen target");

        Reset();hunter = Giant();Actor high = Human(15, 0, 12);
        Corps.StateOf(high).Velocity = Vector2.right * 20;
        Actor reachable = Human(30, 0, 0);
        Check(Titans.ChoosePrey(hunter) == reachable, "nearer prey at speed and altitude scores below reachable prey");
        reachable.Alive = false;
        Check(Titans.ChoosePrey(hunter) == high, "altitude and speed reduce priority without excluding a target");

        foreach (bool abnormal in new[] { false, true })
        {
            Reset();hunter = Giant(abnormal);person = Human(18, 0, 0);Actor other = Human(34, 0, 0);
            Titans.UpdateFocus(hunter);
            Check(hunter.Prey == person, "pursuer acquires the closer prey");
            float limit = abnormal ? 5 : 7;
            AotWings.Main.SimulationTime += limit - .1f;Titans.UpdateFocus(hunter);
            Check(hunter.Prey == person, "pursuer retains prey just before its timeout");
            hunter.Actor.current_position.x += .6f;Titans.UpdateFocus(hunter);
            AotWings.Main.SimulationTime += limit - .1f;Titans.UpdateFocus(hunter);
            Check(hunter.Prey == person, "closing more than half a tile refreshes pursuit progress");
            AotWings.Main.SimulationTime += .2f;Titans.UpdateFocus(hunter);
            Check(hunter.Prey == other && hunter.PreyId == other.id, "stalled pursuer replaces its prey immediately");
        }

        Reset();hunter = Giant();person = Human(16, 0, 0);
        Titans.UpdateFocus(hunter);
        Actor closer = Human(11, 0, 0);
        AotWings.Main.SimulationTime += .8f;Titans.UpdateFocus(hunter);
        Check(hunter.Prey == closer, "an unclaimed target within 12 bypasses the focus lock and hysteresis");
        Actor closest = Human(5, 0, 0);
        AotWings.Main.SimulationTime += .8f;Titans.UpdateFocus(hunter);
        Check(hunter.Prey == closer, "opportunity cooldown blocks consecutive switches");
        AotWings.Main.SimulationTime += .8f;Titans.UpdateFocus(hunter);
        Check(hunter.Prey == closest, "next opportunity becomes available after the cooldown");

        Reset();hunter = Giant();person = Human(16, 0, 0);
        Titans.UpdateFocus(hunter);
        var competitor = Giant();
        closer = Human(8, 0, 0);Titans.SetHuntPrey(competitor, closer);
        AotWings.Main.SimulationTime += .8f;Titans.UpdateFocus(hunter);
        Check(hunter.Prey == person, "a claimed nearby target does not bypass the current focus lock");

        Reset();hunter = Giant();person = Human(20, 0, 0);
        Titans.UpdateFocus(hunter);
        closer = Human(15, 0, 0);
        AotWings.Main.SimulationTime += 3.25f;Titans.UpdateFocus(hunter);
        Check(hunter.Prey == person, "recent pursuit keeps its current target against a slightly better candidate");
        AotWings.Main.SimulationTime += 2f;Titans.UpdateFocus(hunter);
        Check(hunter.Prey == closer, "five seconds of pursuit reduces target stickiness enough to switch");

        Reset();hunter = Giant();person = Human(12, 0, 0);Titans.SetHuntPrey(hunter,person);
        UnityEngine.Random.value = 0;Titans.Hunt(hunter,0);
        Check(hunter.PounceWindupUntil > AotWings.Main.SimulationTime,"ordinary titan can pounce at a grounded human");
    }
    static void PounceChanceChecks()
    {
        Reset();var s=Giant();Actor a=Human(3);a.Hp=5000;
        Check(Math.Abs(TitanGrab.Chance(s,a,true)-.25f)<.001f,"ordinary pounce grip is twenty-five percent for eligible contact");
        s.Abnormal=true;
        Check(Math.Abs(TitanGrab.Chance(s,a,true)-.55f)<.001f,"abnormal pounce grip remains higher at fifty-five percent");
        Check(TitanGrab.Chance(s,a)>=.70f,"grounded melee grip retains its separate probability");
        Reset();s=Giant();a=Human(12);Target(s,a);UnityEngine.Random.value=.21f;
        Check(!Titans.TryAutoPounce(s,a.current_position),"ordinary rejects a roll above twenty percent");
        UnityEngine.Random.value=0;
        Check(!Titans.TryAutoPounce(s,a.current_position),"rejected pounce is not rerolled immediately on the next frame");
        AotWings.Main.SimulationTime=s.PounceDecisionAt+.01f;
        Check(Titans.TryAutoPounce(s,a.current_position),"ordinary may choose a new pounce after the decision interval");
        Reset();s=Giant(true);a=Human(12);Target(s,a);UnityEngine.Random.value=.21f;
        Check(Titans.TryAutoPounce(s,a.current_position),"same roll launches an abnormal pounce below its sixty percent threshold");
    }
    static void CaptureRateChecks()
    {
        foreach(bool wounded in new[]{false,true})
        foreach(bool empty in new[]{false,true})
        foreach(bool crowded in new[]{false,true})
        foreach(bool fast in new[]{false,true})
        {
            Reset();var s=Giant();Actor a=Human(3);if(wounded)a.Hp=6000;if(empty)Corps.StateOf(a).Gas=0;
            if(crowded){Human(4,2);Human(4,-2);}if(fast)Corps.StateOf(a).Velocity=new Vector2(25,0);
            float chance=TitanGrab.Chance(s,a);
            float expected = (wounded ? (empty ? .85f : .70f) : (empty ? .65f : .45f)) -
                (crowded ? .10f : 0) - (fast ? .06f : 0);
            Check(Math.Abs(chance - expected) < .001f, "grounded grip chance reflects health, gas, speed and nearby scouts");
            s.Abnormal = true;
            Check(Math.Abs(TitanGrab.Chance(s, a) - (expected + .10f)) < .001f, "abnormal grip adds ten percentage points");
        }
        int captured=0;
        for(int i=0;i<100;i++)
        {
            Reset();var s=Giant();Actor a=Human(3);a.Hp=6000;Human(4,2);Human(4,-2);
            Corps.StateOf(a).Velocity=new Vector2(25,0);UnityEngine.Random.value=(i+.5f)/100;
            if(TitanGrab.TryCatch(s,a))captured++;
        }
        Check(captured == 54,"both penalties leave 54 successful grips out of 100 evenly spaced rolls");
        Reset();var hunter=Giant();Actor victim=Human(3);victim.Hp=7300;Target(hunter,victim);hunter.PounceReadyAt=100;
        UnityEngine.Random.value=.50f;Titans.Hunt(hunter,0);Tick(hunter,hunter.AttackAt+.01f,0);
        Check(victim.Hp<7000 && hunter.Captive==null && victim.Hits==1, "one contact cannot reroll a failed healthy grab after dealing damage");
    }
    static void GrabChecks()
    {
        Reset();var s=Giant(true);Actor a=Human();Target(s,a);s.PounceReadyAt=100;
        Titans.Hunt(s,0);
        Check(Math.Abs(s.AttackAt-10-.32f)<.001f,"hostile special giant leaves a 0.32-second swipe warning");
        float attack = s.AttackAt;
        Tick(s,attack+.01f,0);
        Tick(s,attack+.21f,0);
        Check(Math.Abs(s.NextHunt-AotWings.Main.SimulationTime-.95f)<.001f,"hostile special giant leaves 0.95 seconds for counterattack");
        Check(Titans.SwingRecovery(s)<Titans.SwingRecovery(Giant())*.5f,"special attacks still recover faster than ordinary giant");
        Reset();s=Giant(false,true);s.PlayerControlled=true;
        Titans.Drive(s,0,Vector2.zero,Vector2.right,true,false,false);
        Check(s.Move==TitanMove.Jab && Math.Abs(s.AttackAt-10-.23f*.9f)<.001f,"possessed attack titan starts its jab with the existing windup multiplier");

        Reset();s=Giant();a=Human(3);Target(s,a);
        Check(Math.Abs(TitanGrab.Chance(s,a)-.45f)<.001f,"healthy soldier with gas can be captured");
        a.Hp=6000;Check(TitanGrab.Chance(s,a)>0&&TitanGrab.Chance(s,a)<1,"low-health capture is conditional rather than guaranteed");
        a.Hp=20000;Corps.StateOf(a).Gas=0;Titans.Data(a).set("aot_gas",100f);
        Check(TitanGrab.Chance(s,a)>0,"live AI empty gas overrides stale saved supplies even at full health");
        float gasOnly=TitanGrab.Chance(s,a);a.Hp=6000;
        Check(TitanGrab.Chance(s,a)>gasOnly,"wounds plus exhausted gas raise capture chance");
        float alone=TitanGrab.Chance(s,a);Human(4,2);Human(4,-2);
        Check(TitanGrab.Chance(s,a)<alone,"surrounding active threats encourage quick attacks instead of eating");
        UnityEngine.Random.value=.99f;
        Check(!TitanGrab.TryCatch(s,a)&&!TitanGrab.Owns(a),"unfavorable choice falls back to direct attack without capture state");

        Reset();s=Giant();a=Human(3);a.Hp=200;Target(s,a);s.PounceReadyAt=100;
        UnityEngine.Random.value=.99f;Titans.Hunt(s,0);Tick(s,s.AttackAt+.01f,0);
        Check(a.Hp<=0&&s.Captive==null,"a vulnerable human can be killed directly when a grab is not chosen");
        Reset();s=Giant();a=Human(3);a.Hp=4000;Target(s,a);s.PounceReadyAt=100;
        UnityEngine.Random.value=0;Titans.Hunt(s,0);Tick(s,s.AttackAt+.01f,0);
        Check(s.Captive==a&&TitanGrab.Owns(a)&&a.Hp==4000,"real swipe contact can capture instead of applying its lethal damage");
        Check(a.position_height>0&&!Corps.StateOf(a).Flying&&s.AttackAt==0,"capture disconnects ODM and raises captive to giant hand");
        Actor other=Human(3,1);other.Hp=3000;
        Check(!TitanGrab.TryCatch(s,other)&&s.Captive==a,"each giant can hold only one human");
        TitanState second=Giant();second.Actor.current_position=new Vector2(101,100);
        Check(!TitanGrab.TryCatch(second,a)&&!Titans.CombatPrey(second,a),"a captive cannot be stolen or attacked by a second giant");
        int hp=a.Hp;float finish=s.EatAt,initialHeight=a.position_height;
        Tick(s,finish-1,0);
        Check(a.Hp==hp&&a.position_height>initialHeight&&s.Captive==a,"captive visibly rises toward mouth and remains alive during rescue window");
        int giantHp=s.Actor.Hp;
        s.Actor.getHit(1000,true,AttackType.Weapon,other,false,false,false);
        Check(s.Actor.Hp==giantHp-1000&&s.Captive==a,"eating giant remains damageable without immunity");
        s.Actor.Hp=0;TitanGrab.Removed(s.Actor);
        Check(!TitanGrab.Owns(a)&&s.Captive==null&&a.Hp==hp&&a.position_height==0,"killing an eating giant releases captive alive at ground height");
        Check(Vector2.Distance(a.current_position,s.CaptiveGround)<.01f,"rescued human returns to reachable original ground coordinate");

        Reset();s=Giant();a=Human(3);a.Hp=6000;UnityEngine.Random.value=0;
        Check(TitanGrab.TryCatch(s,a),"capture setup for eating timer");finish=s.EatAt;
        Actor next = Human(9, 0, 0);
        Tick(s,finish-.01f,0);Check(a.Hp==6000&&a.Hits==0,"no premature bite damage before eating countdown");
        Tick(s,finish,0);
        Check(a.Hp<=0&&a.Hits==1&&!TitanGrab.Owns(a)&&s.Captive==null,"completed meal uses native lethal damage once then clears restraint");
        Check(!a.Alive&&a.Deaths==1&&TitanSteam.Removed==1,"swallowing counts native death once before removing only the corpse");
        Check(s.Prey == next && Math.Abs(s.NextHunt - finish - 1) < .001f,
            "meal ends with immediate target selection and the original one-second recovery");
        Tick(s,finish+.1f,0);Check(a.Hits==1,"finished meal cannot replay death damage on later ticks");

        Reset();s=Giant();a=Human(3);a.Hp=5000;UnityEngine.Random.value=0;TitanGrab.TryCatch(s,a);
        TitanGrab.Release(s);
        Check(a.Hp==5000&&!TitanGrab.Owns(a)&&s.Captive==null,"nape-rescue release preserves health and clears ownership");
        Check(Titans.BeginPounce(s,new Vector2(115,100)),"released giant is not left in a permanent occupied state");

        Reset();s=Giant();a=Human(3);a.Hp=5000;UnityEngine.Random.value=0;TitanGrab.TryCatch(s,a);
        a.Hp=0;TitanGrab.Removed(a);
        Check(!TitanGrab.Owns(a)&&s.Captive==null&&a.Hp==0,"externally killed captive frees giant without healing or duplicate death");
        Reset();s=Giant();a=Human(3);a.Hp=5000;UnityEngine.Random.value=0;TitanGrab.TryCatch(s,a);
        s.Actor.Alive=false;TitanGrab.Tick(s);
        Check(a.Hp==5000&&s.Captive==null&&!TitanGrab.Owns(a),"death-check fallback rescues even before native death callback");

        Reset();s=Giant();a=Human(3,0,3,true);ControllableUnit.Controlled=a;Grapple.Gas=0;
        Corps.StateOf(a);Titans.Data(a).set("aot_gas",100f);
        Check(TitanGrab.Chance(s,a)>0,"live player exhausted gas overrides saved gas");
        UnityEngine.Random.value=0;TitanGrab.TryCatch(s,a);
        Check(Grapple.Scout==null&&!Grapple.Flying&&TitanGrab.Owns(a),"possessed captured soldier releases live player grapple state");
        float saved;Titans.Data(a).get("aot_gas",out saved,100f);
        Check(saved==0,"capture does not conjure gas while suspending player controls");
        TitanGrab.Release(s);Check(a.Hp==20000&&ControllableUnit.Controlled==a,"rescue preserves player possession and existing health");

        Reset();s=Giant();a=Human(3);a.Hp=6000;UnityEngine.Random.value=0;TitanGrab.TryCatch(s,a);a.Form=true;
        TitanGrab.Tick(s);Check(s.Captive==null&&!TitanGrab.Owns(a),"human transformation frees restraint instead of pinning giant form");
        Reset();s=Giant();a=Human(3);a.Hp=6000;UnityEngine.Random.value=0;TitanGrab.TryCatch(s,a);a.id++;
        TitanGrab.Tick(s);Check(s.Captive==null&&!TitanGrab.Owns(a),"identity mismatch clears stale captive reference safely");
        Reset();s=Giant();a=Human(3);a.Hp=6000;UnityEngine.Random.value=0;TitanGrab.TryCatch(s,a);TitanGrab.Clear();
        Check(s.Captive==null&&!TitanGrab.Owns(a)&&a.position_height==0,"world cleanup leaves no live captive floating or restrained");

        Reset();s=Giant();a=Human(3);a.Hp=5000;Wall(101);
        Check(TitanGrab.Chance(s,a)==0,"wall blocks capture even for a vulnerable victim");
        World.world.GetTile(101,100).Type.block=false;a.current_position=new Vector2(130,100);
        Check(TitanGrab.Chance(s,a)==0,"low health never permits ranged grabbing");
        a.current_position=new Vector2(103,100);Corps.StateOf(a).Altitude=30;
        Check(TitanGrab.Chance(s,a)==0,"high altitude still evades a grounded grab");
        Corps.StateOf(a).Altitude=3;a.Form=true;
        Check(TitanGrab.Chance(s,a)==0,"enemy giant form cannot be eaten as a human");
        a.Form=false;s.Colossal=true;
        Check(TitanGrab.Chance(s,a)==0,"colossal keeps its siege and steam skills without eating");
        s.Colossal=false;s.Actor.Form=true;
        Check(TitanGrab.Chance(s,a)==0,"human-controlled attack titan never eats human allies");
        Reset();s=Giant();a=Human(3);a.Hp=5000;a.Immune=true;UnityEngine.Random.value=0;TitanGrab.TryCatch(s,a);
        Tick(s,s.EatAt,0);
        Check(a.Hp==5000&&a.Alive&&a.Deaths==0&&TitanSteam.Removed==0&&!TitanGrab.Owns(a),
            "native damage immunity is respected without deleting a protected living captive");
    }
    static void Main(){try{Run();}catch(Exception ex){Console.Error.WriteLine(ex.Message);Environment.ExitCode=1;}}
}
