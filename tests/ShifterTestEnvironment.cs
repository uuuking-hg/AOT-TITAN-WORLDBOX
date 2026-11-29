// Dependency doubles for offline production Shifters.cs state transitions.
using System;
using System.Collections.Generic;
using UnityEngine;
namespace UnityEngine
{
    public struct Vector2
    {
        public float x,y;public Vector2(float a,float b){x=a;y=b;}
        public float magnitude => (float)Math.Sqrt(x*x+y*y);
    }
    public struct Vector3 {public float x,y,z;public Vector3(float a,float b,float c){x=a;y=b;z=c;}}
    public struct Rect {}
    public struct Color {public Color(float r,float g,float b,float a){}}
    public enum FilterMode {Point}
    public class Texture2D {public FilterMode filterMode;}
    public class Sprite
    {
        public Texture2D texture=new Texture2D();public Rect rect;
        public static Sprite Create(Texture2D t,Rect r,Vector2 p,float ppu){return new Sprite();}
    }
    public static class Mathf
    {
        public static float Clamp(float v,float a,float b){return Math.Max(a,Math.Min(b,v));}
        public static int Clamp(int v,int a,int b){return Math.Max(a,Math.Min(b,v));}
        public static float Clamp01(float v){return Clamp(v,0,1);}
        public static int CeilToInt(float v){return (int)Math.Ceiling(v);}
        public static float Abs(float v){return Math.Abs(v);}
        public static float Max(float a,float b){return Math.Max(a,b);}
    }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public delegate ref U FieldRef<T, U>(T instance);
        private static ref float ActorSpeed(Actor actor) { return ref actor._current_combined_movement_speed; }
        public static FieldRef<T, U> FieldRefAccess<T, U>(string name)
        { return (FieldRef<T, U>)(object)(FieldRef<Actor, float>)ActorSpeed; }
        public static System.Reflection.FieldInfo Field(Type t,string n){return t.GetField(n);}
        public static System.Reflection.MethodInfo Method(Type t,string n,Type[] args){return t.GetMethod(n,args);}
    }
}
public enum AttackType {Weapon,Other,Divine,Age,Fire,Explosion}
public class BaseStats
{
    public HashSet<string> Tags=new HashSet<string>();
    public void addTag(string tag){Tags.Add(tag);}
}
public class Status {public bool is_finished;}
public class ActorAsset {public string id="human";}
public class ActorData
{
    public Dictionary<string,object> Values=new Dictionary<string,object>();
    public void set(string k,int v){Values[k]=v;} public void set(string k,float v){Values[k]=v;}
    public void get(string k,out int v,int fallback){object o;v=Values.TryGetValue(k,out o)?(int)o:fallback;}
    public void get(string k,out float v,float fallback){object o;v=Values.TryGetValue(k,out o)?(float)o:fallback;}
}
public class TileType {public bool can_be_set_on_fire=true;}
public class WorldTile
{
    public Vector2 posV3;public bool Fire,Blocked,Occluded;public int x,y,FireStarts;public TileType Type=new TileType();
    public bool isOnFire(){return Fire;}
    public bool startFire(bool force){Fire=true;FireStarts++;return true;}
}
public class Actor
{
    public bool is_moving;
    public float _current_combined_movement_speed;
    public bool hasHealth(){return Health>0;}
    public long id=5;public bool exists=true,Alive=true;public ActorAsset asset=new ActorAsset();
    public ActorData Data=new ActorData();public HashSet<string> Traits=new HashSet<string>();
    public BaseStats Stats=new BaseStats();public Dictionary<string,Status> Statuses=new Dictionary<string,Status>();
    public int Health=700,MaxHealth=1000;public float target_scale=.12f,position_height;
    public Vector3 current_scale=new Vector3(.12f,.12f,1);public Vector2 current_position;
    public WorldTile current_tile=new WorldTile();public string Name="Mikasa test",Kingdom="humans",Equipment="blades";
    public bool isAlive(){return Alive;}public bool hasTrait(string t){return Traits.Contains(t);}
    public void addTrait(string t){Traits.Add(t);} public void setName(string n,bool b){Name=n;}
    public void stopMovement(){}public void clearAttackTarget(){}public void finishStatusEffect(string s){Statuses.Remove(s);}
    public IReadOnlyDictionary<string,Status> getStatusesDict(){return Statuses;}
    public float getHealthRatio(){return (float)Health/MaxHealth;}
    public int getHealth(){return Health;}public int getMaxHealth(){return MaxHealth;}
    public void setHealth(int h){Health=h;}public void setActorScale(float s){current_scale=new Vector3(s,s,1);}
}
public class MapWorld
{
    public List<Actor> units=new List<Actor>();public Dictionary<string,WorldTile> Tiles=new Dictionary<string,WorldTile>();
    public WorldTile GetTile(int x,int y)
    {
        string key=x+","+y;WorldTile tile;
        if(Tiles.TryGetValue(key,out tile))return tile;
        tile=new WorldTile{x=x,y=y,posV3=new Vector2(x,y)};Tiles[key]=tile;return tile;
    }
    public int FireStarts {get {int count=0;foreach(var tile in Tiles.Values)if(tile!=null)count+=tile.FireStarts;return count;}}
}
public static class World {public static MapWorld world=new MapWorld();}
public static class SpriteTextureLoader {public static Sprite getSprite(string s){return new Sprite();}}
public static class ControllableUnit {public static Actor Controlled;public static Actor getControllableUnit(){return Controlled;}}
namespace AotWings
{
    internal static class TitanGrab {internal static bool Owns(Actor a){return false;}}
    public class TitanState {public float NextHunt;public Actor Actor,CoordinateVictim;}
    internal static class Horses
    {
        internal static bool Target(Actor actor){return false;}
        internal static float Speed(Actor actor){return 1;}
    }
    internal static class CoordinatePower
    {
        internal static Actor For(TitanState state){return state.CoordinateVictim;}
        internal static bool IsAttackTarget(TitanState state,Actor actor){return actor==state.CoordinateVictim;}
        internal static bool Live(Actor actor){return actor!=null && actor.isAlive();}
    }
    internal static class Assets {internal const string TitanId="aot_pure_titan",ScoutTrait="aot_scout_odm";}
    internal static class Main
    {
        internal static bool Playing=true,Paused,Typing;internal static float SimulationTime;
        internal class Settings {internal float TitanMoveRate=1;}
        internal static Settings Options=new Settings();
        internal static void Notify(string s){}internal static void LogInfo(string s){}
    }
    internal static class Corps
    {
        internal class Member {internal Actor Actor;internal long Id;internal int Blades=20;internal bool PlayerOwned;}
        internal static List<Member> Squad=new List<Member>();
        internal static Member StateOf(Actor a){return Squad.Find(m=>m.Actor==a&&m.Id==a.id);}
        internal static Actor Recruit(WorldTile t,bool equip)
        {
            if(t==null)return null;Actor a=new Actor{current_tile=t,current_position=t.posV3};World.world.units.Add(a);return a;
        }
        internal static void SuspendForShift(Actor a){}
    }
    internal static partial class Titans
    {
        private static bool Agile(TitanState state){return false;}
        private static bool IsAirbornePrey(Actor actor){return false;}
        private static Vector2 PreyVelocity(Actor actor){return default(Vector2);}
        private static bool EvadesSwipe(Actor actor,Actor titan){return false;}
        internal static void CombatActorMoved(Vector2 previous,Vector2 current){}
        internal static int ForgetCount;internal static Actor Enemy;
        internal static ActorData Data(Actor a){return a.Data;}
        internal static int HealthForHeight(float h){return 6000;}
        internal static void Refresh(Actor a)
        {
            a.MaxHealth=Shifters.IsForm(a)?Shifters.FormHealth:1000;
            a.Stats=new BaseStats();if(a.hasTrait("fire_proof"))a.Stats.addTag("immunity_fire");
            TitanHeat.ApplyStats(a,a.Stats);
        }
        internal static bool Land(WorldTile t){return t!=null&&!t.Blocked;}
        internal static bool ClearStrike(Vector2 start,Vector2 target){return !World.world.GetTile((int)target.x,(int)target.y).Occluded;}
        internal static void GroundTitan(Actor a){a.position_height=0;}
        internal static void Forget(Actor a){ForgetCount++;}
        internal static TitanState Track(Actor a){return new TitanState();}
        internal static Actor Nearest(Vector2 p,float radius){return Enemy;}
        internal static bool IsScout(Actor a){return a!=null&&a.exists&&a.isAlive()&&!IsTitan(a)&&a.hasTrait(Assets.ScoutTrait);}
    }
    internal static class Events
    {
        internal static bool Safe=true;
        internal static float TitanSpeedMultiplier=1;
        internal static WorldTile SafeNear(Vector2 p,int radius){return Safe?new WorldTile{posV3=p}:null;}
    }
    internal static class Veterans {internal static bool Wounded;internal static bool Injured(Actor a){return Wounded;}}
    internal static class Colossal
    {
        internal const float SteamRadius=10f;
        internal static bool Is(Actor a)
        {int kind;if(!Titans.IsTitan(a))return false;a.Data.get("aot_titan_kind",out kind,0);return kind==3;}
    }
    internal static class Grapple
    {
        internal static Actor Scout;internal static long ScoutId;internal static int Blades=20;
        internal static void Reset(){Scout=null;}
        internal static bool TryGetBlades(Actor actor,out int blades)
        {blades=Blades;return actor!=null&&actor.exists&&actor==Scout&&actor.id==ScoutId&&ControllableUnit.getControllableUnit()==actor;}
    }
    internal static class Ramparts
    {
        internal static bool Owns(Actor a){return false;}
        internal static void Leave(Actor a,bool land){}internal static void Sync(Actor a){}
    }
    internal static class TitanSteam
    {
        internal static int Sheds;internal static void Shed(Actor a){Sheds++;}
        internal static void CombatBurst(Vector2 p,float w,float h){}
    }
    internal static class Residents {internal static bool Evacuating(Actor a){return false;}}
    internal static class Motions {internal static void TrackScout(Actor a){}}
    internal static class WallCannons
    {
        internal static bool Owns(Actor a){return false;}
        internal static void Leave(Actor a,bool land){}
    }
    internal enum Cue {Wall,Steam,Transform}
    internal static class Sounds {internal static void Play(Cue c,Vector2 p){}}
    internal static class EffectCanvas {internal static void Sprite(Sprite s,Vector2 p,Vector2 scale,Color c){}}
    internal static class ShiftEffects
    {
        internal static void Burst(Actor a){}internal static void Tick(){}internal static void Draw(){}
        internal static void Charge(Actor a,float p){}internal static void Clear(){}
    }
}
