using System;
using System.Collections.Generic;
using UnityEngine;
namespace UnityEngine
{
    public struct Vector2
    {
        public float x,y;public Vector2(float x,float y){this.x=x;this.y=y;}
        public static Vector2 zero{get{return new Vector2();}}public static Vector2 right{get{return new Vector2(1,0);}}
        public static Vector2 left{get{return new Vector2(-1,0);}}public static Vector2 up{get{return new Vector2(0,1);}}
        public static Vector2 down{get{return new Vector2(0,-1);}}
        public float sqrMagnitude{get{return x*x+y*y;}}public float magnitude{get{return (float)Math.Sqrt(sqrMagnitude);}}
        public Vector2 normalized{get{return magnitude>.00001f?this/magnitude:zero;}}
        public static Vector2 operator +(Vector2 a,Vector2 b){return new Vector2(a.x+b.x,a.y+b.y);}
        public static Vector2 operator -(Vector2 a,Vector2 b){return new Vector2(a.x-b.x,a.y-b.y);}
        public static Vector2 operator -(Vector2 a){return new Vector2(-a.x,-a.y);}
        public static Vector2 operator *(Vector2 a,float b){return new Vector2(a.x*b,a.y*b);}
        public static Vector2 operator /(Vector2 a,float b){return new Vector2(a.x/b,a.y/b);}
        public static bool operator ==(Vector2 a, Vector2 b) => (a - b).sqrMagnitude < 1e-10f;
        public static bool operator !=(Vector2 a, Vector2 b) => !(a == b);
        public override bool Equals(object other) => other is Vector2 v && x.Equals(v.x) && y.Equals(v.y);
        public override int GetHashCode() => x.GetHashCode() ^ y.GetHashCode();
        public static float Distance(Vector2 a,Vector2 b){return (a-b).magnitude;}
        public static float Dot(Vector2 a,Vector2 b){return a.x*b.x+a.y*b.y;}
        public static Vector2 Lerp(Vector2 a,Vector2 b,float t){return a+(b-a)*Mathf.Clamp01(t);}
        public static Vector2 MoveTowards(Vector2 from, Vector2 to, float delta) { return from + ClampMagnitude(to - from, delta); }
        public static Vector2 ClampMagnitude(Vector2 v,float max){return v.magnitude>max?v.normalized*max:v;}
    }
    public struct Vector2Int : IEquatable<Vector2Int>
    {
        private readonly int x, y;
        public Vector2Int(int x, int y) { this.x = x; this.y = y; }
        public bool Equals(Vector2Int other) { return x == other.x && y == other.y; }
        public override bool Equals(object obj) { return obj is Vector2Int other && Equals(other); }
        public override int GetHashCode() { return x * 397 ^ y; }
    }
    public static class Mathf
    {
        public const float PI=(float)Math.PI,Rad2Deg=180/PI,Deg2Rad=PI/180;
        public static float Sin(float v){return (float)Math.Sin(v);}public static float Cos(float v){return (float)Math.Cos(v);}
        public static float Atan2(float y,float x){return (float)Math.Atan2(y,x);}
        public static float Sqrt(float x){return (float)Math.Sqrt(x);}
        public static float Pow(float x,float y){return (float)Math.Pow(x,y);}
        public static int FloorToInt(float x){return (int)Math.Floor(x);}public static int CeilToInt(float x){return (int)Math.Ceiling(x);}
        public static int RoundToInt(float x){return (int)Math.Round(x);}public static float Abs(float x){return Math.Abs(x);}
        public static int Abs(int x){return Math.Abs(x);}
        public static float Sign(float x){return x<0?-1:1;}
        public static int Max(int a,int b){return Math.Max(a,b);}public static float Max(float a,float b){return Math.Max(a,b);}
        public static int Min(int a,int b){return Math.Min(a,b);}public static float Min(float a,float b){return Math.Min(a,b);}
        public static float Clamp(float x,float a,float b){return Max(a,Min(x,b));}
        public static int Clamp(int x,int a,int b){return Max(a,Min(x,b));}
        public static float InverseLerp(float a,float b,float value){return a==b?0:Clamp01((value-a)/(b-a));}
        public static float SmoothStep(float a,float b,float t){t=Clamp01(t);return Lerp(a,b,t*t*(3-2*t));}
        public static float Clamp01(float x){return Clamp(x,0,1);}public static float Lerp(float a,float b,float t){return a+(b-a)*Clamp01(t);}
        public static float MoveTowardsAngle(float a,float b,float d)
        {float delta=(b-a)%360;if(delta>180)delta-=360;if(delta<-180)delta+=360;return a+Clamp(delta,-d,d);}
    }
    public static class Random {public static float value=.99f;}
    public static class Time
    {
        public static int frameCount;
        // Start after the game has been running. A zero clock hides mistakes
        // that compare absolute uptime against an elapsed search budget.
        public static float realtimeSinceStartup => 10 + frameCount * .02f;
    }
}
namespace HarmonyLib
{
    public static class AccessTools
    {
        public static System.Reflection.MethodInfo Method(Type t,string name){return t.GetMethod(name);}
        public delegate ref U FieldRef<T,U>(T instance);
        private static ref float ActorSpeed(Actor actor) { return ref actor._current_combined_movement_speed; }
        public static FieldRef<T,U> FieldRefAccess<T,U>(string name)
        { return (FieldRef<T,U>)(object)(FieldRef<Actor,float>)ActorSpeed; }
        public static System.Reflection.FieldInfo Field(Type t,string name){return t.GetField(name);}
    }
}
public enum AttackType { Weapon,Other }
public class ActorAsset {public string id="human";}
public class ActorData
{
    Dictionary<string,object> data=new Dictionary<string,object>();
    public void set(string k,int v){data[k]=v;}public void set(string k,float v){data[k]=v;}
    public void get(string k,out int v,int fallback){object x;v=data.TryGetValue(k,out x)?(int)x:fallback;}
    public void get(string k,out float v,float fallback){object x;v=data.TryGetValue(k,out x)?(float)x:fallback;}
}
public class Actor
{
    public float _current_combined_movement_speed;
    public long id;public bool exists=true,Alive=true,Scout,Form,under_forces,Immune,is_moving,Mounted;public int Hp=20000,Hits,Deaths;public float position_height;
    public ActorAsset asset=new ActorAsset();public ActorData data=new ActorData();public Vector2 current_position;
    public bool isAlive(){return Alive;}public bool hasHealth(){return Hp>0;}public int getHealth(){return Hp;}public int getMaxHealth(){return 20000;}
    public void getHit(float amount,bool flash,AttackType type,Actor source,bool shake,bool metal,bool reduce){if(!Immune)Hp-=(int)amount;Hits++;}
    public void checkDeath(){if(Hp<=0&&Alive){Alive=false;Deaths++;}}
    public void stopMovement(){}public void clearAttackTarget(){}public void stopSleeping(){}
    public void stopForce(){position_height=0;under_forces=false;}
    public void findCurrentTile(bool neighbours){}public void updatePos(){}
}
public class TileType {public bool block,lava;}
public class WorldTile {public TileType Type=new TileType();public bool Fire;public bool isOnFire(){return Fire;}}
public class MapBox
{
    public const int width=251,height=251;
    public List<Actor> units=new List<Actor>();public Dictionary<string,WorldTile> Tiles=new Dictionary<string,WorldTile>();
    public WorldTile GetTile(int x,int y)
    {
        if(x<0||y<0||x>=width||y>=height)return null;
        string k=x+","+y;WorldTile t;if(!Tiles.TryGetValue(k,out t))Tiles[k]=t=new WorldTile();return t;
    }
    public Vector2 getMousePos(){return new Vector2(100,100);}
}
public static class World {public static MapBox world=new MapBox();}
public static class ControllableUnit
{
    public static Actor Controlled;public static Actor getControllableUnit(){return Controlled;}
    public static Vector2 getMovementVector(){return Vector2.zero;}public static void addStatus(Actor a){}
}
namespace AotWings
{
    internal static class Main
    {
        internal static float SimulationTime;internal static bool PointerBlocked;
        internal class Settings {internal int TitanHealth=2600;internal float TitanDamage=420,GasCapacity=100,TitanMoveRate=1;}
        internal static Settings Options=new Settings();internal static void LogInfo(string s){}internal static void Notify(string s){}
    }
    internal static partial class Titans
    {
        internal static readonly List<TitanState> Active=new List<TitanState>();
        private static readonly System.Reflection.MethodInfo HitMethod=typeof(Actor).GetMethod("getHit");
        internal static ActorData Data(Actor a){return a.data;}
        internal static TitanState StateOf(Actor a){return Active.Find(s=>s.Actor==a && s.Id==a.id);}
        internal static bool AtRear(TitanState s,Actor a){return Vector2.Dot((a.current_position-s.Actor.current_position).normalized,s.Facing)<-.7f;}
        internal static bool Reacting(TitanState s){return s.ReactionUntil>Main.SimulationTime;}
        internal static bool Downed(TitanState s){return s.KnockedDown&&Reacting(s);}
        internal static bool IsScout(Actor a){return a!=null&&a.Scout;}
        internal static bool Valid(TitanState s){return s.Actor!=null&&s.Actor.Alive&&s.Id==s.Actor.id;}
        internal static bool Land(WorldTile t){return t!=null&&!t.Type.block&&!t.Type.lava;}
    }
    internal static class Assets {internal const string TitanId="aot_pure_titan";}
    internal static class Shifters
    {
        internal const float Height=1.32f;internal static bool IsForm(Actor a){return a!=null&&a.Form;}
        internal static bool Pending(Actor a){return false;}
    }
    internal static class Colossal
    {
        internal const float Height=3.8f, SweepRadius=11;
        internal static bool Is(Actor a){int kind;Titans.Data(a).get("aot_titan_kind",out kind,0);return kind==3;}
    }
    internal static class Armored
    {
        internal static bool Is(Actor a){int kind;Titans.Data(a).get("aot_titan_kind",out kind,0);return kind==2;}
    }
    internal static class Corps
    {
        internal class Member {internal Actor Actor;internal bool Flying,PlayerOwned;internal float Altitude,Gas=100;internal Vector2 Velocity;internal bool StrikePending;internal Actor Target;}
        internal static List<Member> Members=new List<Member>();internal static Member StateOf(Actor a){return Members.Find(m=>m.Actor==a);}
        internal static bool IsMounted(Actor a){return a!=null && a.Mounted;}
        internal static void SuspendForShift(Actor a){Member m=StateOf(a);if(m==null)return;m.Flying=false;m.Altitude=0;m.Velocity=Vector2.zero;}
    }
    internal static class Grapple
    {
        internal static Actor Scout;internal static bool Flying;internal static Vector2 Velocity,SlashDirection;internal static float Altitude,Gas=100,SlashAtTime=-100;
        internal static void Reset(){if(Scout!=null)Titans.Data(Scout).set("aot_gas",Gas);Scout=null;Flying=false;Velocity=Vector2.zero;Altitude=0;}
    }
    internal static class ActorMotion
    {
        internal static void Sync(Actor a) { a.findCurrentTile(false); a.updatePos(); }
    }
    internal static class Horses
    {
        internal static bool IsHorse(Actor a) { return a != null && a.asset.id == "aot_horse"; }
        internal static bool Target(Actor a) { return IsHorse(a) && a.exists && a.isAlive() && a.hasHealth(); }
        internal static float Speed(Actor a) { return a.Mounted ? 1.65f : 1; }
    }
    internal static class Ramparts
    {
        internal static Actor Posted;
        internal static bool Owns(Actor a){return a!=null && a==Posted;}
        internal static void Leave(Actor a,bool land){if(a==Posted)Posted=null;}
    }
    internal static class WallCannons {internal static bool Owns(Actor a){return false;}}
    internal static class TitanSteam {internal static int Removed;internal static void RemoveBodyOnce(Actor a){Removed++;}}
    internal static class Motions {internal static Vector2 ModelSize(Actor a){return new Vector2(4,8);}}
    internal static class Controls
    {
        internal static int Slash,Boost,Release;internal static bool Down(int k){return false;}internal static bool Held(int k){return false;}
    }
    internal static class Events {internal static float TitanSpeedMultiplier=1;}
    internal static class SiegeEvents
    {
        internal static bool ApproachBreach(TitanState state, out UnityEngine.Vector2 opening)
        {
            opening = default(UnityEngine.Vector2);
            return false;
        }
    }
    internal enum Cue {Hit,TitanSwing,TitanImpact,HeavyStep}
    internal static class Sounds {internal static void Play(Cue cue,Vector2 position){}}
}
