using System;
using System.Collections.Generic;
using System.Reflection;
using AotWings;

// Host stubs isolate the production binding logic; real assembly compilation is
// checked separately and the native serializer round-trip is an in-game check.
namespace HarmonyLib
{
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class HarmonyPatch : Attribute { public HarmonyPatch(Type type,string name){} }
    public static class AccessTools
    { public static FieldInfo Field(Type type,string name){return type.GetField(name,BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance);} }
}
namespace AotWings
{
    internal static class Main
    { internal static bool Playing;internal static int Warnings;internal static void LogWarning(string message){Warnings++;} }
}
public sealed class WorldTile { }
public sealed class SaveCustomData
{
    private Dictionary<string,string> dict=new Dictionary<string,string>();
    public void get(string key,out string value,string fallback=null){if(!dict.TryGetValue(key,out value))value=fallback;}
    public void set(string key,string value){dict[key]=value;}
}
public sealed class MapStats { public SaveCustomData custom_data=new SaveCustomData(); }
public sealed class MapBox
{
    internal MapStats map_stats=new MapStats();
    internal WorldTile tile=new WorldTile();
    public WorldTile GetTile(int x,int y){return tile;}
}
public static class World { public static MapBox world; }
public sealed class SaveManager { }

internal static class CampaignStorageTests
{
    private static int checks;
    private static void Check(bool value,string name)
    {checks++;if(!value)throw new Exception(name);}
    public static void Main()
    {
        AotWings.Main.Playing=true;World.world=new MapBox();
        Check(CampaignStorage.Bind(),"first world binds");
        Check(!CampaignStorage.Bind(),"same world does not reload");
        Check(CampaignStorage.Read()==null,"new world has no campaign");
        string oldJson="{\"Food\":42,\"MissionRemaining\":20}";
        Check(CampaignStorage.Write(oldJson),"native container accepts snapshot");
        Check(CampaignStorage.Read()==oldJson,"snapshot reads back");
        MapStats oldStats=World.world.map_stats;
        WorldTile oldTile=World.world.tile;
        World.world.map_stats=new MapStats();
        Check(!CampaignStorage.Write("old runtime"),"old runtime cannot overwrite incoming save");
        Check(CampaignStorage.Read()==null,"stale binding cannot read incoming save");
        Check(CampaignStorage.Bind(),"loaded save rebinds even when MapBox survives");
        Check(CampaignStorage.Read()==null,"different save starts independently");
        Check(CampaignStorage.Write("new save"),"second save stores separate snapshot");
        World.world.map_stats=oldStats;World.world.tile=new WorldTile();
        Check(CampaignStorage.Bind(),"return to older saved world rebinds");
        Check(CampaignStorage.Read()==oldJson,"older snapshot is restored, not latest runtime");
        World.world.tile=new WorldTile();
        Check(!CampaignStorage.Write("stale tile"),"tile replacement invalidates an identical stats binding");
        Check(CampaignStorage.Bind(),"same stats with changed tiles rebinds");
        int callbacks=0;
        CampaignStorage.BeforeSave=()=>{callbacks++;CampaignStorage.Write("native save refreshed");};
        CampaignStorage.OnBeforeSave();
        Check(callbacks==1 && CampaignStorage.Read()=="native save refreshed","save hook captures latest runtime");
        World.world=new MapBox();
        CampaignStorage.OnBeforeSave();
        Check(callbacks==1,"incoming world cannot run old before-save callback");
        CampaignStorage.Bind();
        CampaignStorage.BeforeSave=()=>{throw new Exception("callback test");};
        int warnings=AotWings.Main.Warnings;
        CampaignStorage.OnBeforeSave();
        Check(AotWings.Main.Warnings==warnings+1,"callback failure is caught for native save safety");
        CampaignStorage.Write("preserved");
        Check(!CampaignStorage.Write(null),"null snapshot rejected");
        Check(!CampaignStorage.Write(new string('x',CampaignStorage.MaxCharacters+1)),"oversize write rejected");
        Check(CampaignStorage.Read()=="preserved","rejected payloads preserve existing save");
        World.world.map_stats.custom_data.set(CampaignStorage.Key,new string('x',CampaignStorage.MaxCharacters+1));
        Check(CampaignStorage.Read()==null,"oversize incoming payload is refused");
        string stored;World.world.map_stats.custom_data.get(CampaignStorage.Key,out stored);
        Check(stored.Length==CampaignStorage.MaxCharacters+1,"oversize incoming payload is not deleted");
        AotWings.Main.Playing=false;
        Check(!CampaignStorage.Write("loading"),"loading cannot flush state");
        Check(!CampaignStorage.Bind(),"loading cannot bind an incomplete world");
        AotWings.Main.Playing=true;
        CampaignStorage.Reset();
        Check(!CampaignStorage.Write("reset"),"reset clears write authority");
        Check(CampaignStorage.Bind(),"explicit reset permits rebind");
        World.world.map_stats.custom_data=null;
        Check(CampaignStorage.Write(oldJson) && CampaignStorage.Read()==oldJson,"legacy save without custom_data is supported");
        Console.WriteLine("PASS "+checks+" campaign storage checks (save rollback, world separation, stale binding, native save failure safety)");
    }
}
