using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

// ===== 自检：战役流程的基本不变量。 =====

namespace AotWings
{
    internal static class CampaignChecks
    {
        private static void Check(bool ok,string text,StringBuilder report)
        {report.AppendLine((ok?"PASS ":"FAIL ")+text);if(!ok)throw new InvalidOperationException(text);}
        internal static void Poll()
        {
            string flag=Path.Combine(Main.Folder,"run-campaign-checks.flag");
            if(!File.Exists(flag))return;
            File.Delete(flag);Run();
        }
        private static void Run()
        {
            var report=new StringBuilder();var created=new List<Actor>();
            CampaignSave original=Campaign.Save;
            var defense=new CampaignSave();Events.CaptureCampaign(defense);defense.HomeX=Events.Center.x;defense.HomeY=Events.Center.y;
            string payload=CampaignStorage.Read();bool suppressed=Campaign.Suppress;
            Actor control=ControllableUnit.getControllableUnit();float time=Main.SimulationTime;
            try
            {
                WorldTile home=null,goal=null;
                for(int x=15;x<MapBox.width-35&&home==null;x+=5)for(int y=15;y<MapBox.height-20;y+=5)
                {
                    WorldTile a=World.world.GetTile(x,y),b=World.world.GetTile(x+18,y);
                    if(Titans.Land(a)&&Titans.Land(b)&&!a.isOnFire()&&!b.isOnFire()&&Titans.Nearest(a.posV3,40)==null){home=a;goal=b;break;}
                }
                if(home==null||Corps.Alive>9)throw new InvalidOperationException("need two safe tiles and three free squad slots for isolated checks");
                Campaign.Suppress=false;
                Campaign.Save=new CampaignSave{HomeX=home.x+.5f,HomeY=home.y+.5f,AutoEnabled=false};
                Campaign.Save.RegionX[0]=goal.x+.5f;Campaign.Save.RegionY[0]=goal.y+.5f;Campaign.Save.Available[0]=true;
                Events.RestoreCampaign(new CampaignSave{HomeX=home.x+.5f,HomeY=home.y+.5f,DefensePhase=1,DefenseRemaining=240});
                Actor carrier=Corps.Recruit(goal,true),guard=Corps.Recruit(home,true);created.Add(carrier);created.Add(guard);
                Check(carrier!=null&&guard!=null,"real campaign recruits are initialized",report);
                Titans.Data(carrier).set("aot_human_role",0);
                Titans.Data(guard).set("aot_human_role",1);
                CampaignBuildings.Bind();Campaign.Build(3);
                Check(Campaign.Data.QueueKind==1&&CampaignBuildings.Get(3)!=null,"academy construction consumes resources and enters native queue",report);
                float materials=Campaign.Data.Materials;
                Check(!Campaign.Data.TryBuild(4)&&Campaign.Data.Materials==materials,"second construction cannot double spend",report);
                for(int i=0;i<600;i++)Campaign.Tick(.1f);
                Check(Campaign.Data.Facilities[3]==1&&Campaign.Data.QueueKind==0,"academy finishes through simulation time",report);
                Check(Campaign.Data.TryStartMission(0,0),"survey can start with a real region",report);
                for(int i=0;i<360;i++)Campaign.Tick(.1f);
                Check(Campaign.Save.Cargo&&Campaign.Save.CarrierId==carrier.id,"field survey assigns actual carrier",report);
                Check(Campaign.Data.CompletedMissions==0&&Campaign.MissionActive,"home garrison cannot deliver another soldier's cargo",report);
                carrier.current_position=Campaign.Home;Ramparts.Sync(carrier);Campaign.Tick(.1f);
                Check(Campaign.Data.CompletedMissions==1&&!Campaign.MissionActive&&Campaign.Data.Regions[0]==1,"actual carrier return completes survey exactly once",report);
                Campaign.Tick(.1f);Check(Campaign.Data.CompletedMissions==1,"completed task cannot grant a second reward",report);
                int health=carrier.getHealth();Veterans.Award(carrier,80);
                Check(Veterans.Level(carrier)>=1&&carrier.getHealth()==health,"real soldier promotion preserves current health",report);
                Campaign.Data.Intel=30;Check(Campaign.Data.TryResearch(0),"survey intel enables equipment research",report);
                float queue=Campaign.Data.QueueSeconds;
                Campaign.Persist();string json=CampaignStorage.Read();
                Check(!string.IsNullOrEmpty(json)&&json.Contains("QueueSeconds"),"campaign snapshot stored in native world custom data (length="+(json==null?-1:json.Length)+")",report);
                SavedMap native=SaveManager.currentWorldToSavedMap();
                SavedMap restored=Newtonsoft.Json.JsonConvert.DeserializeObject<SavedMap>(native.toJson(),JsonHelper.read_settings);
                string restoredJson;restored.mapStats.custom_data.get(CampaignStorage.Key,out restoredJson,null);
                CampaignSave loaded=Newtonsoft.Json.JsonConvert.DeserializeObject<CampaignSave>(restoredJson);
                Check(loaded.Progress.CompletedMissions==1&&Mathf.Abs(loaded.Progress.QueueSeconds-queue)<.01f&&loaded.Progress.Regions[0]==1,"actual SavedMap JSON round trip preserves mission and queue progress",report);
                Check(loaded.TrainingRemaining>0&&loaded.TrainingRemaining<=60,"training clock persists without reload windfall",report);
                int initial=Corps.Alive;
                Campaign.Data.QueueKind=0;Campaign.Data.QueueIndex=-1;
                Campaign.StartMission(0,3);
                Check(Campaign.MissionActive&&Campaign.Save.Survivors.Length>0,"rescue creates actual stranded soldiers",report);
                foreach(long id in Campaign.Save.Enemies)foreach(TitanState state in Titans.Active)if(state.Actor!=null&&state.Actor.id==id)created.Add(state.Actor);
                foreach(long id in Campaign.Save.Survivors)foreach(Actor a in World.world.units)if(a.id==id)created.Add(a);
                Campaign.CancelMission();
                int rescuedAlive=0;foreach(Actor a in created)if(a!=carrier&&a!=guard&&Titans.IsScout(a))rescuedAlive++;
                Check(rescuedAlive==0,"withdrawn rescue cannot farm free soldiers",report);
                Main.LogInfo("AOT_CAMPAIGN_CHECKS PASS\n"+report);
            }
            catch(Exception ex){report.AppendLine("FAIL "+ex);Main.LogError("AOT_CAMPAIGN_CHECKS FAIL "+ex);}
            finally
            {
                if(Campaign.Save!=null&&Campaign.Save!=original)
                    for(int i=0;i<13;i++)
                    {
                        Building b=CampaignBuildings.Get(i);
                        if(b!=null)AccessTools.Method(typeof(Building),"startDestroyBuilding").Invoke(b,null);
                    }
                foreach(Actor a in created)if(a!=null&&a.exists&&a.isAlive())a.dieAndDestroy(AttackType.None);
                Campaign.Save=original;Campaign.Suppress=suppressed;Main.SimulationTime=time;Events.RestoreCampaign(defense);CampaignBuildings.Reset();
                CampaignStorage.Write(payload??"");
                if(control!=null&&control.exists&&control.isAlive())ControllableUnit.setControllableCreature(control);
                File.WriteAllText(Path.Combine(Main.Folder,"campaign-checks-report.txt"),report.ToString());
            }
        }
    }
}
