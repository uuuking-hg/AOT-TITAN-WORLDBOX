// Directly invokes the production Harmony prefix/postfix around a small
// reproduction of native updateStats' health clamp. No game runtime is used.
using System;
using System.Collections.Generic;
using System.Reflection;
using AotWings;

namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public class HarmonyPatch : Attribute { public HarmonyPatch(Type t,string name){} }
    public static class AccessTools
    {
        public static FieldInfo Field(Type t,string name) { return t.GetField(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance); }
    }
}
namespace UnityEngine
{
    public static class Mathf
    {
        public static int RoundToInt(float x){return (int)Math.Round(x);}
        public static float Pow(float x,float y){return (float)Math.Pow(x,y);}
    }
}
public class BaseStats
{
    Dictionary<string,float> data=new Dictionary<string,float>();
    public float this[string key] { get {float v;return data.TryGetValue(key,out v)?v:0;} set {data[key]=value;} }
}
public class ActorData
{
    Dictionary<string,object> data=new Dictionary<string,object>();
    public void set(string k,int v){data[k]=v;} public void set(string k,float v){data[k]=v;}
    public void get(string k,out int v,int fallback){object x;v=data.TryGetValue(k,out x)?(int)x:fallback;}
    public void get(string k,out float v,float fallback){object x;v=data.TryGetValue(k,out x)?(float)x:fallback;}
}
public class Actor
{
    public long id=1;public int Hp=100,Kind;public bool Titan=true,Scout,Form;
    public BaseStats stats=new BaseStats();public ActorData data=new ActorData();
    public float target_scale,Scale;
    public int getHealth(){return Hp;} public int getMaxHealth(){return (int)stats["health"];}
    public void setHealth(int value){Hp=Math.Max(1,Math.Min(value,getMaxHealth()));}
    public void setActorScale(float scale){Scale=scale;}
}
namespace AotWings
{
    internal static class Main
    {
        internal static bool Ready=true;
        internal class Settings {internal int TitanHealth=2600,TitanDamage=280;internal float TitanScale=10;}
        internal static Settings Options=new Settings();
    }
    internal static partial class Titans
    {
        internal static bool IsTitan(Actor a){return a!=null&&a.Titan;}
        internal static bool IsScout(Actor a){return a!=null&&a.Scout;}
        internal static ActorData Data(Actor a){return a.data;}
    }
    internal static class Colossal {internal const float Height=3.8f;internal static bool Is(Actor a){return a.Kind==3;}}
    internal static class Armored {internal static bool Is(Actor a){return a.Kind==2;}}
    internal static class Shifters
    {
        internal const int FormHealth=16000;internal const float Height=1.32f;
        internal static bool IsForm(Actor a){return a.Form;}
    }
    internal static class HumanRoles {internal static int Calls;internal static void Apply(Actor a,BaseStats s){Calls++;}}
}
internal static class TitanVitalsBehaviorTests
{
    static int checks;
    static MethodInfo prefix=typeof(TitanHealthFloorPatch).GetMethod("Prefix",BindingFlags.NonPublic|BindingFlags.Static);
    static MethodInfo postfix=typeof(TitanHealthFloorPatch).GetMethod("Postfix",BindingFlags.NonPublic|BindingFlags.Static);
    static void Check(bool ok,string label){if(!ok)throw new Exception("FAIL "+label);checks++;}
    static void Refresh(Actor a,int nativeMaximum=2600)
    {
        object[] args={a,0};prefix.Invoke(null,args);
        // Native Actor.updateStats lines 2022-2025: clamp against the freshly
        // recalculated native maximum, before the mod's stats postfix runs.
        a.stats["health"]=nativeMaximum;
        if(a.Hp>a.getMaxHealth())a.setHealth(a.getMaxHealth());
        postfix.Invoke(null,new object[]{a,args[1]});
    }
    static Actor Spawn(int kind,float height,bool form=false)
    {
        var a=new Actor{Kind=kind,Form=form};a.data.set("aot_titan_height",height);
        Refresh(a);a.setHealth(a.getMaxHealth());return a;
    }
    static void Run()
    {
        foreach(float height in new[]{.78f,.90f,1.02f,1.14f,1.26f,1.38f})
        foreach(int kind in new[]{0,1,2,3})
        {
            Actor a=Spawn(kind,height);int maximum=a.getMaxHealth();
            Check(a.Hp==maximum,"new titan receives full final health");
            for(int i=0;i<8;i++)Refresh(a);
            Check(a.Hp==maximum,"placed titan stays full through repeated native stat refreshes");
            Check(a.Scale==a.target_scale&&a.Scale==Titans.HeightOf(a),"health fix preserves height and render scale");
            int injured=maximum*3/4;a.Hp=injured;Refresh(a);
            Check(a.Hp==injured,"wounded titan retains exact damage instead of refilling");
            a.Hp=maximum*88/100;int afterSteam=a.Hp;Refresh(a);
            Check(a.Hp==afterSteam,"steam health expense survives native stat refresh");
            a.Hp=1700;Refresh(a);
            Check(a.Hp==1700,"low-health titan is never healed by the fix");
            Refresh(a,maximum*2);
            Check(a.Hp==1700&&a.getMaxHealth()==maximum,"different native subspecies health leaves injuries and configured maximum intact");
        }
        Actor colossal=Spawn(3,3.8f);int bossMax=colossal.getMaxHealth();
        Check(bossMax==(int)(Titans.HealthForHeight(3.8f)*1.4f),"colossal uses final boss multiplier");
        colossal.Hp=bossMax-1234;
        for(int i=0;i<20;i++)Refresh(colossal);
        Check(colossal.Hp==bossMax-1234,"repeated UI/stat refresh cannot erase colossal damage or steam cost");
        Actor loaded=new Actor{Hp=19000,Kind=3};Refresh(loaded);
        Check(loaded.Hp==19000,"saved injured boss retains loaded health on first refresh");
        Actor form=Spawn(0,1.32f,true);Refresh(form);
        Check(form.Hp==Shifters.FormHealth&&form.getMaxHealth()==Shifters.FormHealth&&form.stats["armor"]==0,"attack titan keeps full form health and zero armor");
        form.Hp=11000;Refresh(form);Check(form.Hp==11000,"attack titan injuries remain exact");
        Actor changed=Spawn(3,3.8f);int oldSetting=AotWings.Main.Options.TitanHealth;
        AotWings.Main.Options.TitanDamage=560;Refresh(changed);
        Check(changed.stats["damage"]==560,"difficulty changes refresh native titan attack damage");
        AotWings.Main.Options.TitanHealth=oldSetting/2;Refresh(changed);
        Check(changed.Hp==changed.getMaxHealth()&&changed.Hp<bossMax,"lowered final health setting still clamps to the new maximum");
        AotWings.Main.Options.TitanHealth=oldSetting;
        Actor dead=new Actor{Hp=0};Refresh(dead);Check(dead.Hp==0,"stat refresh does not resurrect zero-health actor");
        Actor human=new Actor{Titan=false,Hp=4000};Refresh(human);
        Check(human.Hp==2600&&HumanRoles.Calls==0,"ordinary human retains native health behavior");
        Actor scout=new Actor{Titan=false,Scout=true,Hp=4000};Refresh(scout);
        Check(scout.Hp==2600&&HumanRoles.Calls==1,"existing scout role stats branch remains active");
        AotWings.Main.Ready=false;Actor disabled=new Actor{Hp=4000};Refresh(disabled);
        Check(disabled.Hp==2600&&disabled.getMaxHealth()==2600,"disabled mod leaves native health unchanged");
        Console.WriteLine("PASS "+checks+" production titan health patch checks (offline native clamp simulation)");
    }
    static void Main(){try{Run();}catch(Exception e){Console.Error.WriteLine(e.Message);Environment.ExitCode=1;}}
}
