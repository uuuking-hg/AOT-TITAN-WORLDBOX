// Offline state-machine checks link the production Colossal.cs and TitanLooks.cs.
// Dependency doubles do not claim native WorldBox rendering or AI validation.
using System;
using System.Collections.Generic;
using UnityEngine;
using AotWings;

namespace UnityEngine
{
    public static class Random { public static float value=1; }
    public struct Vector2
    {
        public float x,y;
        public Vector2(float a,float b){x=a;y=b;}
        public float sqrMagnitude { get { return x*x+y*y; } }
        public float magnitude { get { return (float)Math.Sqrt(sqrMagnitude); } }
        public Vector2 normalized { get { return magnitude>0?this*(1/magnitude):new Vector2(); } }
        public static Vector2 operator +(Vector2 a,Vector2 b){return new Vector2(a.x+b.x,a.y+b.y);}
        public static Vector2 operator -(Vector2 a,Vector2 b){return new Vector2(a.x-b.x,a.y-b.y);}
        public static Vector2 operator *(Vector2 a,float b){return new Vector2(a.x*b,a.y*b);}
        public static float Distance(Vector2 a,Vector2 b){return (a-b).magnitude;}
        public static Vector2 down {get{return new Vector2(0,-1);}}
        public static float Dot(Vector2 a,Vector2 b){return a.x*b.x+a.y*b.y;}
        public static Vector2 Lerp(Vector2 a,Vector2 b,float t){return a+(b-a)*t;}
    }
    public static class Mathf
    {
        public const float Rad2Deg=57.29578f,Deg2Rad=.017453293f;
        public static float Atan2(float y,float x){return (float)Math.Atan2(y,x);}
        public static float Sin(float v){return (float)Math.Sin(v);}
        public static float Cos(float v){return (float)Math.Cos(v);}
        public static float Pow(float a,float b){return (float)Math.Pow(a,b);}
        public static int RoundToInt(float v){return (int)Math.Round(v);}
        public static int CeilToInt(float v){return (int)Math.Ceiling(v);}
        public static int FloorToInt(float v){return (int)Math.Floor(v);}
        public static int Max(int a,int b){return Math.Max(a,b);}
        public static float Max(float a,float b){return Math.Max(a,b);}
        public static float Min(float a,float b){return Math.Min(a,b);}
        public static float MoveTowardsAngle(float a,float b,float d){return a+Math.Max(-d,Math.Min(d,b-a));}
    }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static System.Reflection.MethodInfo Method(Type t,string name){return t.GetMethod(name);}
        public static System.Reflection.MethodInfo Method(Type t,string name,Type[] args){return t.GetMethod(name,args);}
    }
}
public enum AttackType { Weapon }
public class TileType {public bool can_be_set_on_fire=true;}
public class WorldTile
{
    public Vector2 posV3; public bool Custom,Blocked,Fire;public int x,y,Ring;public TileType Type=new TileType();
    public static int FireStarts;
    public bool isOnFire(){return Fire;}
    public bool startFire(bool force){Fire=true;FireStarts++;return true;}
}
public class ActorData
{
    Dictionary<string,object> values=new Dictionary<string,object>();
    public void set(string key,int value){values[key]=value;}
    public void set(string key,float value){values[key]=value;}
    public void get(string key,out int value,int fallback){object v;value=values.TryGetValue(key,out v)?(int)v:fallback;}
    public void get(string key,out float value,float fallback){object v;value=values.TryGetValue(key,out v)?(float)v:fallback;}
}
public class Actor
{
    public long id; public bool Titan,Alive=true,exists=true; public int Hp=10000,Hits; public float position_height;
    public Vector2 current_position; public ActorData data=new ActorData();
    public WorldTile current_tile;
    public bool isAlive(){return Alive;} public void stopMovement(){} public void clearAttackTarget(){}
    public bool hasHealth(){return Hp>0;}
    public void setName(string n,bool v){} public int getMaxHealth(){return 40000;}
    public void setHealth(int v){Hp=v;} public int getHealth(){return Hp;}
    public void getHit(float damage,bool a,AttackType b,Actor source,bool c,bool d,bool e){Hp-=(int)damage;Hits++;}
}
public class MapWorld
{
    public List<Actor> units=new List<Actor>(); public Dictionary<string,WorldTile> Tiles=new Dictionary<string,WorldTile>();
    public WorldTile GetTile(int x,int y)
    {
        WorldTile t;string key=x+","+y;
        if(Tiles.TryGetValue(key,out t))return t;
        return Tiles[key]=new WorldTile{x=x,y=y,posV3=new Vector2(x+.5f,y+.5f)};
    }
}
public static class World { public static MapWorld world=new MapWorld(); }
namespace AotWings
{
    internal static class SiegeEvents
    {
        internal static bool RestoreTarget(TitanState state) => false;
        internal static bool OwnsBoss(TitanState state) => false;
        internal static bool Withdrawing => false;
        internal static bool ApproachBreach(TitanState state, out UnityEngine.Vector2 point)
        {
            point = default(UnityEngine.Vector2);
            return false;
        }
        internal static void OnBreach(TitanState state, UnityEngine.Vector2 point) { }
    }
    internal static class Main
    {
        internal static float SimulationTime;
        internal class Settings {internal int TitanDamage=420,TitanHealth=2600;internal float TitanMoveRate=1;}
        internal static Settings Options=new Settings(); internal static void Notify(string s){} internal static void LogInfo(string s){}
    }
    internal static partial class Titans
    {
        internal static bool Clear=true; internal static TitanState Last;
        internal static ActorData Data(Actor a){return a.data;}
        internal static bool IsTitan(Actor a){return a!=null&&a.Titan;}
        internal static bool GroundPrey(Actor a){return HumanPrey(a);}
        internal static bool HumanPrey(Actor a){return a!=null&&!a.Titan&&a.Alive;}
        internal static Actor Spawn(WorldTile tile){return tile==null?null:new Actor{Titan=true,id=33,current_position=tile.posV3,current_tile=tile};}
        internal static TitanState Track(Actor a){return Last=new TitanState{Actor=a,Id=a.id};}
        internal static void Refresh(Actor a){} internal static bool Valid(TitanState s){return s.Actor!=null&&s.Actor.Alive;}
        internal static void Wander(TitanState state,float dt){}
        internal static Actor ChoosePrey(TitanState s){return World.world.units.Find(HumanPrey);}
        internal static bool ClearStrike(Vector2 a,Vector2 b){return Clear;}
        internal static float PreyAltitude(Actor a){return a.position_height;}
        internal static bool Land(WorldTile t){return t!=null&&!t.Blocked&&!t.Custom;}
        internal static Vector2 PursuitPoint(TitanState s,Actor a){return a.current_position;}
        internal static bool Advance(TitanState s,Vector2 d,float distance){s.Actor.current_position+=d*distance;return true;}
        internal static void UpdateFocus(TitanState s){s.Prey=ChoosePrey(s);s.PreyId=s.Prey==null?0:s.Prey.id;}
        internal static Vector2 Turn(Vector2 from,Vector2 toward,float degrees){return toward.normalized;}
        internal static bool CombatStep(TitanState s,Actor target,float dt){return false;}
        internal static void CancelFootwork(TitanState s){}
        internal static void ClearCombo(TitanState s){s.ComboTarget=null;s.ComboLeft=0;s.ColossalComboAt=0;}
        internal static Vector2 ClipMovement(Actor actor,Vector2 start,Vector2 end){return end;}
        internal static List<Actor> NearbyCombatActors(TitanState s,Vector2 origin,float radius)
        {return World.world.units.FindAll(a=>HumanPrey(a)&&(a.current_position-origin).sqrMagnitude<=radius*radius);}
    }
    internal static class Armored { internal static bool Is(Actor a){return false;} }
    internal static class Shifters { internal const float Height=1.32f;internal static bool IsForm(Actor a){return false;} }
    internal static class TitanNavigation {internal static Vector2 DesiredDirection(TitanState s,Vector2 p){return (p-s.Actor.current_position).normalized;}}
    internal static class TitanGrab {internal static bool Owns(Actor a){return false;}}
    internal enum Cue { Steam,SteamCharge,SteamJet,TitanSwing,TitanImpact,HeavyStep }
    internal static class Sounds {internal static void Play(Cue c,Vector2 p){}}
    internal static class TitanSteam {internal static void CombatBurst(Vector2 p,float w,float h){}}
    internal static class WallImpact {internal static void Emit(Vector2 p,Vector2 d,int n){}internal static void GroundDust(Vector2 p){}}
    internal static class Walls
    {
        internal class Wall {internal int CenterX,CenterY,Half,Ring;}
        internal static List<Wall> Built=new List<Wall>(); internal static WorldTile Target;
        internal static int Breaches;internal static float Width;
        internal static bool Custom(WorldTile t){return t!=null&&t.Custom;}
        internal static int RingOf(WorldTile t){return Custom(t)?t.Ring:-1;}
        internal static Wall SiegeBoundary(int ring){return Built.Find(w=>w.Ring==ring);}
        internal static bool WithinBoundary(Wall wall,Vector2 p)
        {return Math.Abs(p.x-wall.CenterX)<=wall.Half&&Math.Abs(p.y-wall.CenterY)<=wall.Half;}
        internal static WorldTile FirstSegment(Vector2 a,Vector2 b){return Custom(Target)?Target:null;}
        internal static WorldTile NearestSegment(Vector2 a){return Target;}
        internal static WorldTile NearestSegment(Vector2 a,int ring,Predicate<WorldTile> accept=null)
        {
            WorldTile best=null;float bestDistance=float.MaxValue;
            foreach(WorldTile tile in World.world.Tiles.Values)
            {
                if(!Custom(tile)||tile.Ring!=ring||(accept!=null&&!accept(tile)))continue;
                float distance=(tile.posV3-a).sqrMagnitude;
                if(distance<bestDistance){best=tile;bestDistance=distance;}
            }
            return best;
        }
        internal static int Breach(WorldTile t,Vector2 d,float width){Breaches++;Width=width;t.Custom=false;return 39;}
    }
}
internal static class ColossalBehaviorTests
{
    static int checks;
    static void Check(bool ok,string why){if(!ok)throw new Exception("FAIL "+why);checks++;}
    static void Reset(){World.world=new MapWorld();WorldTile.FireStarts=0;Titans.Clear=true;Walls.Target=null;Walls.Built.Clear();Walls.Breaches=0;AotWings.Main.SimulationTime=0;}
    static TitanState Boss()
    {
        Actor a=Colossal.Spawn(new WorldTile{posV3=new Vector2(.5f,.5f)});
        // Existing scenarios isolate steam/siege. New melee scenarios opt in.
        Titans.Last.ColossalMeleeReadyAt=float.MaxValue;
        return Titans.Last;
    }
    static Actor Human(float x,float altitude=0)
    {
        var a=new Actor{current_position=new Vector2(x,.5f),position_height=altitude};World.world.units.Add(a);return a;
    }
    static void Main()
    {
        try { Run(); }
        catch(Exception e) { Console.Error.WriteLine(e.Message); Environment.ExitCode=1; }
    }
    static int FullCastCost(int steps)
    {
        Reset();TitanState s=Boss();Human(3);
        AotWings.Main.SimulationTime=4;Colossal.Tick(s,0);
        AotWings.Main.SimulationTime=s.SteamWindupUntil;Colossal.Tick(s,0);
        int before=s.Actor.Hp;float start=AotWings.Main.SimulationTime,end=s.SteamUntil;
        for(int i=1;i<=steps;i++)
        {
            AotWings.Main.SimulationTime=start+(end-start)*i/steps;
            Colossal.Tick(s,0);
        }
        Check(s.SteamUntil==0,"full cast terminates at its exact duration");
        Check(s.SteamRegenUntil>=end+29.99f&&s.RegenFraction==0,"body mass expense blocks regeneration for thirty seconds");
        return before-s.Actor.Hp;
    }
    static void Run()
    {
        Reset();TitanState s=Boss();
        Check(Colossal.Is(s.Actor)&&s.Colossal&&!s.Armored&&!s.Abnormal,"spawn has distinct persistent kind");
        Check(Titans.HeightOf(s.Actor)==3.8f,"boss height survives ordinary height validation");
        Check(s.Actor.Hp==s.Actor.getMaxHealth(),"boss starts at full refreshed health");
        Check(Titans.HealthForHeight(3.8f)>Titans.HealthForHeight(1.38f)*4,"height gives boss health tier");
        Check(Colossal.Spawn(null)==null,"invalid placement rejected");
        var wall=new WorldTile{posV3=new Vector2(2.5f,.5f),Custom=true};
        World.world.Tiles["2,0"]=wall;Walls.Target=wall;
        s.SteamReadyAt=100;s.SiegeTarget=wall;s.KickDirection=new Vector2(1,0);
        s.Actor.current_position=new Vector2(-3,.5f);
        Check(Colossal.Kick(s)==0&&Walls.Breaches==0,"remote wall damage rejected");
        s.Actor.current_position=new Vector2(.5f,.5f);
        World.world.Tiles["1,0"]=new WorldTile{Blocked=true};
        Check(Colossal.Kick(s)==0,"intervening mountain blocks kick");
        World.world.Tiles.Remove("1,0");
        Actor ground=Human(3.5f),flying=Human(3.5f,5);
        Colossal.Tick(s,0);
        Check(s.KickAt>0&&Walls.Breaches==0,"kick visibly winds up before destruction");
        AotWings.Main.SimulationTime=s.KickAt+.01f;Colossal.Tick(s,0);
        Check(Walls.Breaches==1&&Walls.Width>6,"one connected wide breach");
        Check(s.Actor.Alive&&s.KickAt==0,"boss survives kick and clears pending attack");
        Check(ground.Hits==1&&flying.Hits==0,"kick hits ground but not high ODM flight");
        Check(s.ExposedUntil>AotWings.Main.SimulationTime&&s.KickReadyAt>AotWings.Main.SimulationTime+10,"recovery and siege cooldown");
        Colossal.Tick(s,0);Check(Walls.Breaches==1,"same kick cannot resolve twice");
        Reset();s=Boss();ground=Human(3);flying=Human(3,5);Actor outside=Human(11),high=Human(3,25);
        Check(WorldTile.FireStarts==0,"spawn steam does not trigger the combat ignition");
        AotWings.Main.SimulationTime=4;Colossal.Tick(s,0);
        Check(s.SteamWindupUntil>4&&ground.Hits==0,"steam announces windup without instant damage");
        Check(WorldTile.FireStarts==0,"steam windup leaves time to retreat before ignition");
        AotWings.Main.SimulationTime=s.SteamWindupUntil+.01f;Colossal.Tick(s,0);
        Check(WorldTile.FireStarts==317&&World.world.GetTile(10,0).Fire&&!World.world.GetTile(11,0).Fire,"steam ignition covers the radius-ten circle only");
        Check(ground.Hits==1&&flying.Hits==1,"steam reaches ground and ODM flight");
        Check(outside.Hits==0&&high.Hits==0,"steam respects radius and height bounds");
        for(int i=0;i<100;i++)Colossal.Tick(s,0);
        Check(WorldTile.FireStarts==317,"steam ignition cannot replay every rendered frame");
        Check(ground.Hits==1,"steam damage is rate limited independent of frame rate");
        AotWings.Main.SimulationTime+=.61f;Titans.Clear=false;Colossal.Tick(s,0);
        Check(ground.Hits==1,"solid cover prevents steam damage");
        Titans.Clear=true;AotWings.Main.SimulationTime+=.61f;Colossal.Tick(s,0);
        Check(ground.Hits==2,"next valid pulse damages again");
        AotWings.Main.SimulationTime=s.SteamUntil+.01f;Colossal.Tick(s,0);
        Check(s.SteamUntil==0&&s.ExposedUntil>AotWings.Main.SimulationTime+3,"steam ends with an attack window");
        Check(s.SteamReadyAt>AotWings.Main.SimulationTime+10,"steam cannot chain without cooldown");
        Check(Walls.Breaches==0,"steam ignition does not directly breach masonry");
        foreach(WorldTile tile in World.world.Tiles.Values)tile.Fire=false;
        AotWings.Main.SimulationTime=s.SteamReadyAt+.01f;Colossal.Tick(s,0);
        Check(WorldTile.FireStarts==317&&s.SteamWindupUntil>AotWings.Main.SimulationTime,"next steam cast must wind up again before ignition");
        AotWings.Main.SimulationTime=s.SteamWindupUntil+.01f;Colossal.Tick(s,0);
        Check(WorldTile.FireStarts==634,"next completed steam cast can reignite extinguished terrain");

        int coarse=FullCastCost(1),fine=FullCastCost(180);
        Check(Math.Abs(coarse-4800)<=1&&Math.Abs(fine-4800)<=1&&Math.Abs(coarse-fine)<=1,
            "full steam spends twelve percent of maximum health regardless of frame rate");
        Reset();s=Boss();Human(3);s.Actor.Hp=12800;
        AotWings.Main.SimulationTime=4;Colossal.Tick(s,0);
        Check(s.SteamWindupUntil>4,"exact thirty-two percent health funds one full cast");
        AotWings.Main.SimulationTime=s.SteamWindupUntil;Colossal.Tick(s,0);
        float began=AotWings.Main.SimulationTime;
        Check(s.Actor.Hp==12800,"windup and zero-time initial pulse do not spend elapsed health");
        s.RegenFraction=.9f;
        AotWings.Main.SimulationTime=began+1;Colossal.Tick(s,0);
        Check(Math.Abs(s.Actor.Hp-11200)<=1,"one second of steam spends four percent of maximum health");
        int paid=s.Actor.Hp,hits=World.world.units[0].Hits;
        for(int i=0;i<100;i++)Colossal.Tick(s,99);
        Check(s.Actor.Hp==paid&&World.world.units[0].Hits==hits,"same-time calls cannot replay health cost or damage");
        AotWings.Main.SimulationTime=s.SteamUntil+5;Colossal.Tick(s,0);
        Check(Math.Abs(s.Actor.Hp-8000)<=1&&s.SteamUntil==0,"late end tick charges only the remaining two seconds and preserves reserve");
        AotWings.Main.SimulationTime=s.SteamReadyAt;Colossal.Tick(s,0);
        Check(s.SteamWindupUntil==0,"exhausted boss cannot chain another steam cast");

        Reset();s=Boss();Human(3);s.Actor.Hp=12799;
        AotWings.Main.SimulationTime=4;Colossal.Tick(s,0);
        Check(s.SteamWindupUntil==0&&WorldTile.FireStarts==0,"insufficient full-cast budget prevents windup and ignition");
        Reset();s=Boss();Human(3);AotWings.Main.SimulationTime=4;Colossal.Tick(s,0);
        s.Actor.Hp=12000;AotWings.Main.SimulationTime=s.SteamWindupUntil;Colossal.Tick(s,0);
        Check(s.SteamUntil==0&&s.SteamWindupUntil==0&&WorldTile.FireStarts==0&&s.Actor.Hp==12000,
            "damage during warning cancels an unaffordable cast without fire or further health expense");

        Reset();s=Boss();ground=Human(3);AotWings.Main.SimulationTime=4;Colossal.Tick(s,0);
        AotWings.Main.SimulationTime=s.SteamWindupUntil;Colossal.Tick(s,0);
        s.Actor.Hp=8100;hits=ground.Hits;
        AotWings.Main.SimulationTime+=.2f;Colossal.Tick(s,0);
        Check(s.Actor.Hp==8000&&s.SteamUntil==0&&ground.Hits==hits,"incoming damage during steam forces early stop at reserve before another attack pulse");
        Check(s.SteamReadyAt==AotWings.Main.SimulationTime+12&&s.ExposedUntil==AotWings.Main.SimulationTime+4,
            "early interruption still gives defenders recovery and cooldown windows");

        Reset();s=Boss();Human(3);AotWings.Main.SimulationTime=4;Colossal.Tick(s,0);
        AotWings.Main.SimulationTime=s.SteamWindupUntil;Colossal.Tick(s,0);
        s.Actor.Hp=7000;Colossal.Tick(s,0);
        Check(s.Actor.Hp==7000&&s.SteamUntil==0,"reserve protection never heals external damage already below twenty percent");

        Reset();s=Boss();Human(3);int casts=0;
        for(int i=0;i<12;i++)
        {
            AotWings.Main.SimulationTime=Math.Max(4,s.SteamReadyAt);Colossal.Tick(s,0);
            if(s.SteamWindupUntil==0)break;
            AotWings.Main.SimulationTime=s.SteamWindupUntil;Colossal.Tick(s,0);casts++;
            AotWings.Main.SimulationTime=s.SteamUntil;Colossal.Tick(s,0);
            Check(AotWings.Main.SimulationTime<s.SteamRegenUntil,"every consecutive cast is followed by a regeneration lock");
        }
        Check(casts==6&&s.Actor.Hp>=8000&&s.Actor.Hp<12800,"continuous combat exhausts the boss after six full casts without regeneration");
        Reset();s=Boss();Titans.Clear=false;ShiftFire.IgniteSteam(s.Actor);
        Check(WorldTile.FireStarts==0,"solid cover blocks steam ignition");
        Titans.Clear=true;s.Actor.Alive=false;ShiftFire.IgniteSteam(s.Actor);ShiftFire.IgniteSteam(null);
        Check(WorldTile.FireStarts==0,"dead and null actors cannot ignite terrain");
        MeleeChecks();
        LayeredSiegeChecks();
        Console.WriteLine("PASS "+checks+" production Colossal state-machine checks (offline dependencies)");
    }

    static WorldTile Segment(int x,int y,int ring)
    {
        WorldTile tile=World.world.GetTile(x,y);
        tile.Custom=true;
        tile.Ring=ring;
        return tile;
    }

    static void LayeredSiegeChecks()
    {
        Reset();
        TitanState s=Boss();
        s.SteamReadyAt=100;
        Walls.Built.Add(new Walls.Wall {Ring=0,CenterX=21,Half=19});
        Walls.Built.Add(new Walls.Wall {Ring=1,CenterX=21,Half=11});
        Walls.Built.Add(new Walls.Wall {Ring=2,CenterX=21,Half=5});
        WorldTile outer=Segment(2,0,0), middle=Segment(10,0,1), inner=Segment(16,0,2);
        WorldTile outerFlank=Segment(2,4,0);
        Actor civilian=Human(6), soldier=Human(8,12), innerResident=Human(12);

        s.SiegeTarget=outer;
        s.KickDirection=new Vector2(1,0);
        Check(Colossal.Kick(s)>0&&s.ColossalBreachedRing==0,"first connected kick records the outer layer");
        Check(middle.Custom&&inner.Custom,"one kick leaves the remaining walls intact");
        s.SiegeTarget=middle;
        s.Actor.current_position=new Vector2(9.5f,.5f);
        Check(Colossal.Kick(s)==0&&middle.Custom,"defenders prevent a second kick even at contact range");

        s.Facing=new Vector2(-1,0);
        AotWings.Main.SimulationTime=5;
        Colossal.Tick(s,.5f);
        Check(s.ColossalHolding&&s.Actor.current_position.x<9.5f,"a defended layer makes the giant retreat");
        civilian.Alive=false;
        AotWings.Main.SimulationTime=7;
        Colossal.Tick(s,0);
        Check(s.ColossalHolding,"an airborne soldier still defends the layer");
        soldier.current_position=new Vector2(3,22);
        AotWings.Main.SimulationTime=9;
        Colossal.Tick(s,0);
        Check(!s.ColossalHolding&&s.SiegeTarget==middle&&outerFlank.Custom,"cleared layer selects the next ring, not another section of the same wall");

        s.Actor.current_position=new Vector2(9.5f,.5f);
        s.SiegeTarget=middle;
        soldier.current_position=new Vector2(7,0);
        Check(Colossal.Kick(s)==0&&middle.Custom,"a returning defender stops a committed kick");
        soldier.Alive=false;
        s.SiegeTarget=middle;
        Check(Colossal.Kick(s)>0&&s.ColossalBreachedRing==1&&inner.Custom,"the middle wall can be breached after the outer ward clears");

        TitanState restored=new TitanState {Actor=s.Actor,Id=s.Id,Colossal=true};
        restored.SteamReadyAt=100;
        AotWings.Main.SimulationTime=11;
        Colossal.Tick(restored,0);
        Check(restored.ColossalHolding&&restored.ColossalBreachedRing==1,"reload remembers which ward is still defended");
        innerResident.current_position=new Vector2(18,0);
        restored.Actor.current_position=new Vector2(15.5f,.5f);
        restored.SiegeTarget=inner;
        restored.KickDirection=new Vector2(1,0);
        Check(Colossal.Kick(restored)>0&&restored.ColossalBreachedRing==2,"residents behind the next wall do not prevent the current ward clearing");
        AotWings.Main.SimulationTime=13;
        Colossal.Tick(restored,0);
        Check(restored.ColossalHolding&&restored.SiegeTarget==null&&outerFlank.Custom,"final breach leads to retreat rather than revisiting an outer ring");
    }
    static void MeleeChecks()
    {
        Reset();var s=Boss();s.ColossalMeleeReadyAt=0;s.SteamReadyAt=100;
        Actor ground=Human(3.5f),flying=Human(3.5f,3.2f);Colossal.Tick(s,0);
        Check(s.ColossalMeleeKind==1&&s.ColossalMeleeAt>0&&ground.Hits==0,"stomp warns before hitting a nearby ground target");
        AotWings.Main.SimulationTime=s.ColossalMeleeAt+.01f;Colossal.Tick(s,0);
        Check(ground.Hits==1&&flying.Hits==0,"stomp hits feet on the ground while cruise-altitude ODM clears it");
        Check(Walls.Breaches==0&&s.ExposedUntil>AotWings.Main.SimulationTime,"stomp leaves a counter window without breaking walls");
        Colossal.Tick(s,0);Check(ground.Hits==1,"stomp never repeats damage at the same timestamp");

        Reset();s=Boss();s.ColossalMeleeReadyAt=0;s.SteamReadyAt=100;ground=Human(3.5f);Colossal.Tick(s,0);
        ground.current_position=new Vector2(25,.5f);AotWings.Main.SimulationTime=s.ColossalMeleeAt+.01f;Colossal.Tick(s,0);
        Check(ground.Hits==0,"escaping the locked foot circle genuinely dodges stomp");

        Reset();s=Boss();s.ColossalMeleeReadyAt=0;s.SteamReadyAt=100;
        flying=Human(6,3.2f);Actor rear=Human(-5,3.2f),high=Human(6,14);Colossal.Tick(s,0);
        Check(s.ColossalMeleeKind==2&&s.ColossalMeleeAt>0&&flying.Hits==0,"nearby flying target provokes a telegraphed sweep");
        AotWings.Main.SimulationTime=s.ColossalMeleeAt+.01f;Colossal.Tick(s,0);
        Check(flying.Hits==1&&rear.Hits==0&&high.Hits==0,"sweep hits low ODM in its front cone but not its rear or higher altitude");

        Reset();s=Boss();s.ColossalMeleeReadyAt=0;s.SteamReadyAt=100;flying=Human(6,3.2f);Colossal.Tick(s,0);
        Titans.Clear=false;AotWings.Main.SimulationTime=s.ColossalMeleeAt+.01f;Colossal.Tick(s,0);
        Check(flying.Hits==0,"solid cover at contact blocks a committed sweep");
    }
}
