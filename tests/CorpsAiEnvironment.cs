// Engine doubles; tests link the production Corps, orders and doctrine files.
using System;
using System.Collections.Generic;
using UnityEngine;
namespace UnityEngine
{
    public static class Random { public static float value = .99f; }
    public static class Time { public static float unscaledDeltaTime=.1f; }
    public struct Vector2
    {
        public float x,y;public Vector2(float x,float y){this.x=x;this.y=y;}
        public static Vector2 zero{get{return new Vector2();}}public static Vector2 right{get{return new Vector2(1,0);}}public static Vector2 up{get{return new Vector2(0,1);}}public static Vector2 down{get{return new Vector2(0,-1);}}
        public float sqrMagnitude{get{return x*x+y*y;}}public float magnitude{get{return (float)Math.Sqrt(sqrMagnitude);}}
        public Vector2 normalized{get{return magnitude>.00001f?this/magnitude:zero;}}
        public void Normalize() { this = normalized; }
        public static Vector2 operator +(Vector2 a,Vector2 b){return new Vector2(a.x+b.x,a.y+b.y);}public static Vector2 operator -(Vector2 a,Vector2 b){return new Vector2(a.x-b.x,a.y-b.y);}
        public static Vector2 operator -(Vector2 a){return new Vector2(-a.x,-a.y);}public static Vector2 operator *(Vector2 a,float b){return new Vector2(a.x*b,a.y*b);}public static Vector2 operator /(Vector2 a,float b){return new Vector2(a.x/b,a.y/b);}
        public static bool operator ==(Vector2 a, Vector2 b) => (a-b).sqrMagnitude < .0000000001f;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public override bool Equals(object other) => other is Vector2 v && x == v.x && y == v.y;
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode();
        public static float Distance(Vector2 a,Vector2 b){return (a-b).magnitude;}public static float Dot(Vector2 a,Vector2 b){return a.x*b.x+a.y*b.y;}
        public static Vector2 ClampMagnitude(Vector2 a,float max){return a.magnitude>max?a.normalized*max:a;}
        public static Vector2 MoveTowards(Vector2 a,Vector2 b,float max){return a+ClampMagnitude(b-a,max);}public static Vector2 Lerp(Vector2 a,Vector2 b,float t){return a+(b-a)*t;}
    }
    public struct Quaternion
    {
        float angle;public static Quaternion Euler(float a,float b,float c){return new Quaternion{angle=c*(float)Math.PI/180};}
        public static Vector2 operator *(Quaternion q,Vector2 p){return new Vector2(p.x*(float)Math.Cos(q.angle)-p.y*(float)Math.Sin(q.angle),p.x*(float)Math.Sin(q.angle)+p.y*(float)Math.Cos(q.angle));}
    }
    public struct Color {}
    public struct Color32
    {
        public Color32(byte r, byte g, byte b, byte a) {}
        public static implicit operator Color(Color32 value) => default;
    }
    public static class Mathf
    {
        public const float PI=(float)Math.PI;
        public static float Abs(float a){return Math.Abs(a);}public static int Abs(int a){return Math.Abs(a);}public static float Sign(float a){return Math.Sign(a);}
        public static float Min(float a,float b){return Math.Min(a,b);}public static int Min(int a,int b){return Math.Min(a,b);}public static float Max(float a,float b){return Math.Max(a,b);}
        public static int Max(int a,int b){return Math.Max(a,b);}
        public static float Clamp(float a,float b,float c){return Math.Max(b,Math.Min(c,a));}public static int Clamp(int a,int b,int c){return Math.Max(b,Math.Min(c,a));}public static float Clamp01(float a){return Clamp(a,0,1);}
        public static float Round(float a) => (float)Math.Round(a);
        public static int RoundToInt(float a){return (int)Math.Round(a);}public static float Atan2(float y,float x){return (float)Math.Atan2(y,x);}
        public static int FloorToInt(float a){return (int)Math.Floor(a);}public static int CeilToInt(float a){return (int)Math.Ceiling(a);}public static float Exp(float a){return (float)Math.Exp(a);}
        public static float Acos(float a){return (float)Math.Acos(a);}
        public static float Sin(float a){return (float)Math.Sin(a);}public static float Cos(float a){return (float)Math.Cos(a);}
        public static float Pow(float a,float b){return (float)Math.Pow(a,b);}
        public static float InverseLerp(float a,float b,float x){return a==b?0:Clamp01((x-a)/(b-a));}
        public static float SmoothDamp(float current,float target,ref float velocity,float time,float maxSpeed,float dt)
        {
            float rate=2/Max(.0001f,time);
            float x=rate*dt;
            float decay=1/(1+x+.48f*x*x+.235f*x*x*x);
            float change=Clamp(current-target,-maxSpeed*time,maxSpeed*time);
            float step=(velocity+rate*change)*dt;
            velocity=(velocity-rate*step)*decay;
            return current-change+(change+step)*decay;
        }
        public static float SmoothStep(float a,float b,float t){t=Clamp01(t);return Lerp(a,b,t*t*(3-2*t));}
        public static float Lerp(float a,float b,float t){return a+(b-a)*Clamp01(t);}
        public static float MoveTowards(float a,float b,float amount){return a+Clamp(b-a,-amount,amount);}
    }
}
namespace HarmonyLib
{
    public sealed class HarmonyPatch : Attribute { public HarmonyPatch(Type type, string name) {} }
    public static class AccessTools{public static System.Reflection.MethodInfo Method(Type t,string n){return t.GetMethod(n);}}
}
public class ActorData
{
    Dictionary<string,object> data=new Dictionary<string,object>();
    public void set(string key,int value){data[key]=value;}public void set(string key,float value){data[key]=value;}
    public void get(string key,out int value,int fallback){object v;value=data.TryGetValue(key,out v)?(int)v:fallback;}
    public void get(string key,out float value,float fallback){object v;value=data.TryGetValue(key,out v)?(float)v:fallback;}
}
public class GodPower{}
public class Asset { public string id = "human"; public bool storage = true; }
public class BuildingData { public string asset_id = "hall_human_0"; }
public class Subspecies { public int getMetabolicRate() => 10; }
public class ResourceAsset { public string id = "bread"; }
public static class AssetManager
{
    public static readonly Buildings buildings = new Buildings();
    public class Buildings { public Asset get(string id) => new Asset(); }
#if RECRUITMENT_TESTS
    public static readonly TopTiles top_tiles = new TopTiles();
    public class TopTiles { public readonly List<TopTileType> list = new List<TopTileType>(); }
#endif
}
#if RECRUITMENT_TESTS
public class TopTileType { public string id; public IEnumerable<WorldTile> getCurrentTiles() => new WorldTile[0]; }
namespace UnityEngine { public enum KeyCode { D, A, W, S } }
#endif
public class Building
{
    public Vector2 current_position;
    public bool exists = true;
    private int bread;
    public bool isAlive() => true;
    public bool isUsable() => exists;
    public BuildingData getData() => new BuildingData();
    public int getResourcesAmount(string id) => bread;
    public int addResources(string id, int units) => bread += units;
    public int takeResource(string id, int units) => bread -= units;
    public ResourceAsset getRandomSuitableFood(Subspecies subspecies) => bread > 0 ? new ResourceAsset() : null;
}
public class TileType{public bool lava,block,mountains;}
public class TileZone { public City city; }
public class WorldTile{public static float CenterOffset; public int x,y;public bool Fire,Wall,Liquid; public int Ring;public Building building;public TileZone zone=new TileZone();public TileType Type=new TileType();public Vector2 posV3{get{return new Vector2(x+CenterOffset,y+CenterOffset);}}public bool isOnFire(){return Fire;}}
public class City
{
    public WorldTile Tile;
    public bool Managed;
    public int Population;
    public readonly List<Building> buildings = new List<Building>();
    public WorldTile getTile() => Tile;
    public int getPopulationPeople() => Population;
    public bool isNeutral() => false;
}
public class Actor
{
    public long id;public bool exists=true,Alive=true,Scout=true,Titan,Injured,Shift,Horse;public int Level,Role,Hp=1000,HealthMax=1000,AttackClears,Walks;public float position_height;
    public City city;public bool Baby,King,Leader; public Vector2 current_position;public WorldTile current_tile,WalkTarget,UnreachableTile;public ActorData Data=new ActorData();
    public readonly List<WorldTile> current_path = new List<WorldTile>();
    public List<WorldTile> current_path_global;
    public int current_path_index;
    public bool is_moving;
    public bool isAlive(){return Alive;}public bool hasHealth(){return Hp>0;}public int getHealth(){return Hp;}public int getMaxHealth(){return HealthMax;}
    public float getHealthRatio(){return (float)Hp/HealthMax;}public void setHealth(int h){Hp=h;}public void restoreHealth(int h){Hp=Math.Min(HealthMax,Hp+h);}
    private readonly HashSet<string> traits = new HashSet<string>();
    public void addTrait(string trait) => traits.Add(trait);
    public bool hasTrait(string trait) => traits.Contains(trait);
    public void setName(string n,bool b){}
    public string getName()=>id.ToString();
    public int Nutrition=100;
    public readonly Asset asset = new Asset();
    public readonly Subspecies subspecies = new Subspecies();
    public int getNutrition() => Nutrition;
    public void updateNutritionDecay(bool damage = true) { Nutrition = Math.Max(0, Nutrition - subspecies.getMetabolicRate()); }
    public void consumeFoodResource(ResourceAsset meal) => addNutritionFromEating();
    public bool isHungry(){return Nutrition<=40;}
    public float getNutritionRatio(){return Nutrition/100f;}
    public void addNutritionFromEating(int pVal=100,bool pSetMaxNutrition=false,bool pSetJustAte=false){Nutrition=pSetMaxNutrition?100:Math.Min(100,Nutrition+pVal);}
    public bool isBaby(){return Baby;} public bool isKing(){return King;} public bool isCityLeader(){return Leader;} public void cancelAllBeh(){}
    public void stopMovement(){current_path.Clear();current_path_index=0;is_moving=false;}
    public void clearAttackTarget(){AttackClears++;}
    public void goTo(WorldTile tile)
    {
        Walks++;
        WalkTarget=tile;
        current_path.Clear();
        current_path_index=0;
        if (tile != UnreachableTile) current_path.Add(tile);
    }
    public void stopSleeping(){}
    public void findCurrentTile(bool force){current_tile=World.world.GetTile(WorldTile.CenterOffset > 0 ? Mathf.FloorToInt(current_position.x) : Mathf.RoundToInt(current_position.x),WorldTile.CenterOffset > 0 ? Mathf.FloorToInt(current_position.y) : Mathf.RoundToInt(current_position.y));}public void updatePos(){}public void setFlip(bool b){}
}
public class Units:List<Actor>
{
    public Actor get(long id){return Find(actor=>actor.id==id);}
    public Actor spawnNewUnit(string name,WorldTile tile,float pSpawnHeight,bool pAdultAge){Actor a=new Actor{id=Count+1,current_tile=tile,current_position=tile.posV3};Add(a);return a;}
}
public class MapWorld
{
    public Units units=new Units();public Dictionary<string,WorldTile> Tiles=new Dictionary<string,WorldTile>();
    public readonly List<City> cities = new List<City>();
    public Vector2 getMousePos(){return new Vector2(160,100);}
    public WorldTile GetTile(int x,int y)
    {
        if(x<0||y<0||x>=MapBox.width||y>=MapBox.height)return null;
        string key=x+","+y;WorldTile t;if(!Tiles.TryGetValue(key,out t)){t=new WorldTile{x=x,y=y};Tiles[key]=t;}return t;
    }
}
public static class World{public static MapWorld world=new MapWorld();}public static class MapBox{public static int width=300,height=300;}
public static class ControllableUnit{public static Actor Controlled;public static Actor getControllableUnit(){return Controlled;}public static bool isControllingUnit(Actor a)=>a==Controlled;public static void addStatus(Actor a){}}
namespace AotWings
{
    internal static class ScenarioPeace { internal static bool Protected(City city) => city?.Managed == true; }
    internal static class SiegeEvents
    {
        internal static bool Enabled => false;
        internal static bool Engaged => false;
        internal static bool Preparing => false;
        internal static bool MusterPoint(Walls.Wall assigned, long actorId, out Vector2 point)
        { point = Vector2.zero; return false; }
        internal static bool Fighting => false;
        internal static bool Rebuilding => false;
        internal static bool Fallen => false;
        internal static bool Withdrawing => false;
        internal static int FrontRing => 0;
        internal static UnityEngine.Vector2 Target => default(UnityEngine.Vector2);
        internal static WorldTile BreachOf(int ring) => null;
        internal static bool LockGate(int ring) => false;
        internal static bool GuardAlert(Corps.Member member, out Vector2 point, out bool intrusion)
        {
            point = AlertPoint;
            intrusion = Intrusion;
            return member != null && AlertGuards.Contains(member.Id);
        }
        internal static int GuardRetreatRing(Corps.Member member) =>
            RetreatingGuards.TryGetValue(member.Id, out int ring) ? ring : -1;
        internal static readonly HashSet<long> AlertGuards = new HashSet<long>();
        internal static readonly Dictionary<long, int> RetreatingGuards = new Dictionary<long, int>();
        internal static Vector2 AlertPoint;
        internal static bool Intrusion;
    }
#if PLAYER_ODM
    internal static class CorpsRecruitment
    {
        internal static int Serving(int role) => 0;
    }
#endif
    internal static class CampaignDirector
    {
        internal static bool CanAutoStaff;
    }
    internal static class SiegeEvacuation
    {
        internal static int Count => 0;
        internal static int GateTraffic => 0;
        internal static bool Owns(Actor actor) => false;
        internal static UnityEngine.Vector2 Refuge(int ring, long id = 0) => Campaign.Home;
    }
    internal static class StoryMap { internal static bool GateDestroyed(int ring) => false; }
    internal static class Story
    {
        internal static bool CanEngage(Corps.Member member,TitanState titan) => true;
        internal static bool DirectSoldier(Corps.Member member) => false;
    }

    internal class TitanState
    {
        internal Actor Captive;
        internal Actor Actor,Prey;internal long Id;internal WorldTile SiegeTarget;internal bool Abnormal,Armored,Colossal,Running;
        internal float RushUntil,PounceUntil,SwingAt;
        internal Vector2 Facing=Vector2.right,AttackDirection=Vector2.right;internal float ExposedUntil,SteamUntil,SteamWindupUntil,AttackAt,ReactionStartedAt,ReactionUntil;
        internal Vector2 PounceDirection;internal float PounceWindupUntil;
        internal int ColossalMeleeKind;internal float ColossalMeleeAt;
        internal Vector2 ColossalMeleePoint,ColossalMeleeDirection;
    }
    internal static class Main
    {
        internal static bool Playing=true,PointerBlocked;internal static float SimulationTime;
        internal class Settings{internal float GasCapacity=100,NapeRange=7,HookRange=65,MaxSpeed=48,GasPerSecond=2.0416667f,BoostGasPerSecond=5;}
        internal static Settings Options=new Settings();internal static void Notify(string s){}internal static void LogInfo(string s){}
    }
    internal static class TitanGrab {internal static Actor Held;internal static bool Owns(Actor a){return a!=null&&a==Held;}}
    internal static class Titans
    {
#if RECRUITMENT_TESTS
        internal static void Refresh(Actor actor) {}
#endif
        internal static List<TitanState> Active=new List<TitanState>();
        internal static bool PracticeActive;
        internal static void CombatActorMoved(Vector2 from,Vector2 to){}
        internal static ActorData Data(Actor a){return a.Data;}internal static bool IsScout(Actor a){return a!=null&&a.exists&&a.Alive&&a.Scout&&!a.Titan&&!a.Shift;}
        internal static bool HumanPrey(Actor a){return a!=null&&a.exists&&a.Alive&&!a.Titan&&!a.Horse;}internal static bool Hostile(Actor a){return a!=null&&a.Titan;}
        internal static bool Valid(TitanState s){return s.Actor!=null&&s.Actor.exists&&s.Actor.Alive&&s.Actor.id==s.Id;}
        internal static Actor Nearest(Vector2 position,float range)
        {
            Actor best=null;float nearest=range*range;
            foreach(TitanState s in Active)
            {
                if(!Valid(s)||!Hostile(s.Actor))continue;
                float distance=(s.Actor.current_position-position).sqrMagnitude;
                if(distance<nearest){nearest=distance;best=s.Actor;}
            }
            return best;
        }
        internal static float MoveReach(TitanState s){return 6;}
        internal static bool Downed(TitanState s){return s.ReactionUntil>Main.SimulationTime;}
        internal static TitanState StateOf(Actor a){return a==null?null:Active.Find(s=>s.Actor==a&&s.Id==a.id);}internal static void PrepareRecruit(Actor a){}internal static void Equip(Actor a){a.Scout=true;}
        internal static float HeightOf(Actor actor) => 1f;
        internal static float SwipeReach(Actor actor) => 6.94f;
        internal static bool Land(WorldTile t){return t!=null&&!t.Type.block&&!t.Type.lava&&!t.Wall&&!t.Liquid;}
        internal static bool AtNape(TitanState s,Actor a)
        {Vector2 d=a.current_position-s.Actor.current_position;return CombatMath.IsRear(d.x,d.y,s.Facing.x,s.Facing.y,Main.Options.NapeRange,55)&&ClearStrike(a.current_position,s.Actor.current_position);}
        internal static bool ClearStrike(Vector2 a,Vector2 b)
        {int n=Math.Max(1,(int)(Vector2.Distance(a,b)*5));for(int i=1;i<n;i++){Vector2 p=Vector2.Lerp(a,b,(float)i/n);WorldTile t=World.world.GetTile(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));if(t==null||t.Type.block||t.Wall)return false;}return true;}
        internal static void HurtTitan(Actor target,Actor source,float damage){target.Hp-=(int)damage;}
        internal static void Strike(Actor source,TitanState target,float speed){target.Actor.Hp-=20;}
    }
    internal class CampaignSave{
        internal float HorseLossPressure, MissionElapsed, Hold;
        internal long[] SurveyRoster = Array.Empty<long>();
        internal bool SurveyDeparted, SurveyWithdrawing, TownProvisionsInitialized, InitialLeviPending;
        internal long CarrierId;
        internal bool HorseRally;
        internal int HorseRallyX,HorseRallyY; internal long[] Survivors = new long[0];internal bool Cargo,Scenario,InitialRosterPending,AutoMission,AutoEnabled=true;internal int WallX,WallY,WallRadius,OpenGates,WideGates,AutoStance=1;}
    internal static class Campaign
    {
        internal static CampaignModel Data = new CampaignModel();
        internal static void Persist(){}
        internal static bool Enabled,MissionActive,CanRefit=true;internal static int Refits;internal static CampaignSave Save=new CampaignSave();
        internal static Vector2 Home=new Vector2(100,100),Goal=new Vector2(200,100);internal static HashSet<long> Survivors=new HashSet<long>();
        internal static Actor Find(long id)
        {
            Actor actor = World.world.units.get(id);
            return actor != null && actor.exists && actor.isAlive() ? actor : null;
        }
        internal static void EndSurvey(bool success) { MissionActive = false; }
        internal static bool IsMissionEnemy(Actor a){return false;}
        internal static bool IsSurvivor(Actor a){return MissionActive&&a!=null&&Survivors.Contains(a.id);}
        internal static Vector2 OrderFor(Actor a){return a.Injured?Home:CorpsOrders.Duty(a);}internal static bool Refit(){Refits++;return CanRefit;}
    }
#if !RECRUITMENT_TESTS
    internal class CampaignModel { internal const int MinimumSurveyRiders = 9, MaximumSurveyRiders = 24; internal static int SurveySize(int total) => total < MinimumSurveyRiders ? 0 : Math.Min(MaximumSurveyRiders, Math.Max(MinimumSurveyRiders, (total + 1) / 2)); internal int[] Tech = new int[3]; internal int MissionKind, MissionSerial, MissionRegion; internal bool Spend(float food,float materials,float gas,float blades,float intel,float recruits){return false;} }
#endif
    internal static class CampaignBuildings
    {
        internal static Building Headquarters;
        internal static Building SurveyHeadquarters(){return Headquarters;}
        internal static int Level(int index){return 0;}
    }
    internal static class HorseLogistics
    {
        internal static WorldTile StableTile { get { return null; } }
        internal static WorldTile Paddock(WorldTile tile) { return tile; }
        internal static int LoadOn(Horses.Horse horse) { return 0; }
    }
    internal static partial class Horses
    {
        internal static bool IsHorse(Actor actor) { return actor != null && actor.Horse; }
        internal static Actor Spawn(WorldTile tile)
        {
            var a = new Actor { id = 200 + World.world.units.Count, Horse = true, Scout = false,
                current_position = tile.posV3, current_tile = tile };
            World.world.units.Add(a);
            return a;
        }
    }
    internal enum DefensePhase { Dormant, Preparation, Assault, Rest, Regroup }
    internal static class Events
    {
        internal static DefensePhase Phase;
        internal static bool Enabled;internal static Vector2 Center=new Vector2(100,100);
        internal static bool Resupply(bool notify){return false;}
        internal static WorldTile SafeNear(Vector2 p,int radius)
        {
            int cx=Mathf.RoundToInt(p.x),cy=Mathf.RoundToInt(p.y);
            for(int r=0;r<=radius;r++)for(int x=-r;x<=r;x++)for(int y=-r;y<=r;y++)
            {WorldTile t=World.world.GetTile(cx+x,cy+y);if(Titans.Land(t)&&!t.Fire)return t;}return null;
        }
    }
    internal static class Veterans{internal static bool Injured(Actor a){return a.Injured;}internal static int Level(Actor a){return a.Level;}internal static void Award(Actor a,int amount){}}
    internal static class HumanRoles{internal static int Of(Actor a){a.Data.get("aot_human_role",out int role,a.Role);return role;}internal static string Label(Actor a){return "soldier";}internal static string Branch(int role){return "branch";}internal static float Damage(Actor a){return 1;}internal static float GasBurn(Actor a){return 1;}}
    internal static class Colossal{internal const float SteamRadius=10,StompRadius=4.5f,SweepRadius=11,SweepHeight=12;}
    internal static class Shifters{internal static bool IsForm(Actor a){return a!=null&&a.Shift;}internal static bool Owns(Actor a){return IsForm(a);}internal static bool Pending(Actor a){return false;}internal static bool Eligible(Actor a){return a!=null&&a.Shift;}}
#if !PLAYER_ODM
    internal static class Grapple{internal static bool Flying => false;internal static bool TryGetBlades(Actor a,out int blades){blades=0;return false;}internal static bool OwnsMovement(Actor a){return false;}}
    internal sealed class OdmHook{internal bool Attached;internal Actor Actor;internal long Id;internal float FiredAt,Length,Height,Level,Lateral;internal Vector2 Point;internal WorldTile Tile;internal Building Building;}
#endif
    internal static class ExpeditionBriefing
    {
        internal static void SurveyDeparted(int riders, int region) {}
        internal static void HeavyLosses(int alive, int lost) {}
    }
    internal enum Cue{Hook,Slash,Nape,Release,Flare}
    internal static class Sounds{internal static void Play(Cue c,Vector2 p){}}
    internal static class Motions
    {
        internal static Vector2 BodyPoint(Actor a){return a.current_position;}
        internal static Vector2 ModelSize(Actor a){return a.Titan?new Vector2(4,8):new Vector2(.55f,.8f);}
    }
    internal static class WallCannons { internal static void Leave(Actor a,bool land){} internal static bool Owns(Actor a){return false;} internal static bool ConsumesInput {get{return false;}} internal static WorldTile DeploymentTile(int index)=>null; }
    internal static class Residents { internal static bool Evacuating(Actor a){return false;} internal static bool Is(Actor a) => false; }
    internal static class ActorMotion
    {
        internal static void Sync(Actor a){a.findCurrentTile(false);a.updatePos();}
        internal static void Flip(Actor a,bool right){a.setFlip(right);}
    }
    internal static class Walls
    {
        internal class Wall{internal int CenterX=100,CenterY=100,Half=40,Radius=40;internal bool Circular=true; internal int Ring;}
        internal static List<Wall> Built=new List<Wall>();internal const float DeckElevation=5;
        internal static Wall SiegeBoundary(int ring){return Built.Find(w=>w.Ring==ring);}
        internal static bool Custom(WorldTile t){return t!=null&&t.Wall;}
        internal static bool IsWallTile(WorldTile t){return Custom(t);}
        internal static bool GateType(WorldTile t) => false;
        internal static int RingOf(WorldTile tile){return Custom(tile)?tile.Ring:-1;}
        internal static bool WithinBoundary(Wall wall,Vector2 position,int margin=0)
        {
            int x=Mathf.FloorToInt(position.x)-wall.CenterX,y=Mathf.FloorToInt(position.y)-wall.CenterY;
            return wall.Circular ? WallPlan.Inside(x,y,Mathf.Max(0,wall.Radius+margin)) :
                Mathf.Abs(x)<=wall.Half+margin&&Mathf.Abs(y)<=wall.Half+margin;
        }
        internal static bool Contains(Vector2 position,float margin)
        {
            foreach(Wall wall in Built)
            {
                float x=position.x-wall.CenterX,y=position.y-wall.CenterY;
                if(wall.Circular ? WallPlan.Inside(Mathf.RoundToInt(x),Mathf.RoundToInt(y),wall.Radius+Mathf.RoundToInt(margin)) :
                    Mathf.Abs(x)<=wall.Half+margin && Mathf.Abs(y)<=wall.Half+margin) return true;
            }
            return false;
        }
        internal static void UpgradeScenarioGates(){Campaign.Save.WideGates=7;}
        internal static bool GateOccupied;
        internal static bool SetScenarioGates(int gates,bool requireClear,bool apply=true)
        {
            int previous=Campaign.Save.OpenGates;
            if(gates==previous || GateOccupied && (previous&~gates)!=0) return false;
            if(apply) Campaign.Save.OpenGates=gates;
            return true;
        }
        internal static bool TryAim(Vector2 p,out Vector2 result){result=p;return false;}
    }
#if RECRUITMENT_TESTS
    internal static class Controls { internal static bool Held(KeyCode key) => false; }
#else
    internal static class Ramparts
    {
        internal static HashSet<long> Posts=new HashSet<long>();internal static int Stations;
        internal static bool Owns(Actor a){return Posts.Contains(a.id);}internal static void Leave(Actor a,bool land){if(Posts.Remove(a.id))a.position_height=0;}
        internal static WorldTile TileAt(Vector2 p){return World.world.GetTile(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));}
        internal static void Patrol(Actor a,float dt){}
        internal static bool Station(Actor a,WorldTile tile){Stations++;Posts.Add(a.id);a.current_position=tile.posV3;return true;}
    }
#endif
}
