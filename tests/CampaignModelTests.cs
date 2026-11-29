using System;
using System.IO;
using System.Runtime.Serialization.Formatters.Binary;
using AotWings;

internal static class CampaignModelTests
{
    private static int checks;
    private static void Check(bool condition, string message)
    { checks++; if (!condition) throw new Exception("FAIL "+message); }
    private static void Near(float actual,float expected,string message)
    { Check(Math.Abs(actual-expected)<.025f,message+" ("+actual+" vs "+expected+")"); }
    private static void Advance(CampaignModel c, float seconds)
    { while(seconds>0){float dt=Math.Min(1,seconds);c.Advance(dt,12,1);seconds-=dt;} }
    private static CampaignModel Rich()
    {return new CampaignModel{Food=2000,Materials=2000,Gas=2000,Blades=2000,Intel=2000,Recruits=60};}
    private static void Bounded(CampaignModel c)
    {
        foreach(float value in new[]{c.Food,c.Materials,c.Gas,c.Blades,c.Intel,c.Recruits,c.Elapsed,c.QueueSeconds,c.MissionSeconds})
            Check(!float.IsNaN(value)&&!float.IsInfinity(value)&&value>=0,"finite nonnegative campaign state");
        foreach(float value in new[]{c.Food,c.Materials,c.Gas,c.Blades,c.Intel})Check(value<=CampaignModel.StockLimit,"stock cap");
        Check(c.Recruits<=60,"recruit cap");
    }
    private static void DefenseReports()
    {
        var model = Rich();
        Check(model.TryStartMission(0, 0), "first survey starts");
        Check(!model.ResolveMission(true) && model.ScoutReports == 0, "no report before the survey is delivered");
        Advance(model, model.MissionDuration);
        Check(model.ResolveMission(false) && model.ScoutReports == 0, "failed survey yields no report");
        Check(model.TryStartMission(0, 0), "failed survey can be retried");
        Advance(model, model.MissionDuration);
        Check(model.ResolveMission(true) && model.ScoutReports == 1, "successful survey brings a report home");
        Check(!model.TryPrepareDefense(1) && model.ScoutReports == 1, "single-titan opening wave saves the report");
        model.Materials = CampaignModel.DefenseMaterials - 1;
        float gas = model.Gas;
        Check(!model.TryPrepareDefense(3) && model.ScoutReports == 1 && model.Gas == gas,
            "shortage leaves report and other supplies intact");
        model.Materials = CampaignModel.DefenseMaterials;
        Check(model.TryPrepareDefense(3) && !model.TryPrepareDefense(3), "each wave can be prepared once");
        Check(model.OrdinaryTitans(3) == 1 && model.OrdinaryTitans(4) == 2 && model.ScoutReports == 0,
            "interception reduces only the selected wave");
        Near(model.Gas, gas - CampaignModel.DefenseGas, "interception gas expense");
        model.Regions[0] = model.Regions[1] = 3;
        Check(model.WarningLead == 60, "two operational outposts give a minute of lead time");
        model.OperationalOutposts = 1;
        Check(model.WarningLead == 50, "destroyed outpost reduces warning coverage");
    }

    private static void Main()
    {
        DefenseReports();
        var c=new CampaignModel();
        Check(c.Facilities.Length==5 && c.Tech.Length==3 && c.Regions.Length==8,"complete fresh campaign");
        Check(c.MissionRegion==-1 && c.QueueKind==0,"fresh campaign has no dangling action");
        float old=c.Materials;
        Check(c.TryBuild(3),"academy can be first meaningful purchase");
        Near(c.Materials,old-40,"build charges correct material once");
        old=c.Materials;
        Check(!c.TryBuild(0) && !c.TryResearch(0),"one shared queue prevents simultaneous spending");
        Near(c.Materials,old,"rejected queue actions don't charge");
        Advance(c,54);Check(c.Facilities[3]==0 && c.QueueSeconds>0,"construction remains unfinished before duration");
        Advance(c,1);Check(c.Facilities[3]==1 && c.QueueKind==0,"construction completes at actual simulation duration");
        Advance(c,100);Check(c.Facilities[3]==1,"construction is not repeatedly granted");
        Check(!c.TryResearch(0),"research requires field intelligence");

        c=Rich();Check(!c.CanMission(1,0),"later region locked behind previous clearing");
        Check(!c.TryStartMission(0,1),"cannot skip survey");
        Check(c.TryStartMission(0,0),"first survey available");
        old=c.Food;Check(!c.TryStartMission(0,0),"one expedition at a time");Near(c.Food,old,"duplicate expedition doesn't charge");
        Check(!c.ResolveMission(true),"success cannot precede minimum activity time");
        Advance(c,200);Check(c.MissionReady && c.Regions[0]==0 && c.CompletedMissions==0,"timer alone never completes objective");
        Check(c.ResolveMission(true),"runtime may confirm completed field objective");
        Check(c.Regions[0]==1 && c.CompletedMissions==1,"survey advances exactly one stage");
        old=c.Intel;Check(!c.ResolveMission(true),"same mission cannot be settled twice");Near(c.Intel,old,"duplicate settlement grants nothing");
        Check(!c.TryStartMission(0,0),"completed survey can't be farmed again");
        Check(c.TryStartMission(0,1),"clearing follows survey");Check(c.ResolveMission(false),"retreat allowed immediately");
        Check(c.FailedMissions==1 && c.Regions[0]==1,"retreat preserves region progression");
        Check(c.TryStartMission(0,1),"failed mission can be retried");Advance(c,100);c.ResolveMission(true);
        Check(c.Regions[0]==2 && c.CanMission(1,0),"clearing opens next region");
        Check(c.TryStartMission(0,2),"cleared region supports outpost objective");Advance(c,100);c.ResolveMission(true);
        Check(c.Outposts==1,"outpost stage creates regional support");
        c.Regions[1]=2;c.Regions[2]=2;Check(!c.TryStartMission(2,2),"far outpost requires logistics research");
        c.Tech[2]=1;Check(c.TryStartMission(2,2),"logistics enables far outposts");c.ResolveMission(false);

        c=Rich();old=c.Materials;Check(!c.TryResearch(0),"richness cannot bypass academy prerequisite");Near(c.Materials,old,"failed prerequisite is free");
        c.Facilities[3]=1;Check(c.TryResearch(0),"first equipment research starts");Advance(c,100);Check(c.Tech[0]==1,"research applied after queue completion");
        Check(!c.TryResearch(0),"tier two needs upgraded academy");c.Facilities[3]=2;
        Check(!c.TryResearch(0),"tier two also needs territorial progress");c.Regions[0]=3;
        Check(c.TryResearch(0),"territory plus academy unlock tier two");Advance(c,180);Check(c.Tech[0]==2,"second research step applied once");
        c.Facilities[0]=2;c.Regions[0]=0;Check(!c.TryBuild(0),"tier three buildings require outpost");
        c.Regions[0]=3;Check(c.TryBuild(0),"outpost unlocks tier three facility");Advance(c,135);Check(c.Facilities[0]==3,"tier three completion");Check(!c.TryBuild(0),"maximum facility cannot overlevel");

        c=new CampaignModel{Food=1,Materials=2,Gas=3,Blades=4,Intel=5,Recruits=0};
        Check(!c.TryRecruit() && !c.TrySupply(),"insufficient resources refuse recruitment and supply");
        Near(c.Food,1,"failed purchase preserves food");Near(c.Materials,2,"failed purchase preserves material");
        Check(!c.Spend(-1,0,0,0,0,0) && !c.Spend(float.NaN,0,0,0,0,0) && !c.Spend(float.PositiveInfinity,0,0,0,0,0),"invalid charges cannot mint resources");
        Near(c.Food,1,"invalid charge leaves wallet unchanged");
        c=Rich();old=c.Recruits;Check(c.TryRecruit(),"recruit consumes stock and manpower");Near(c.Recruits,old-1,"one training kit spent");Near(c.Food,1992,"recruit food cost");

        var a=new CampaignModel();var b=new CampaignModel();a.Advance(1,12,0);for(int i=0;i<10;i++)b.Advance(.1f,12,0);
        Near(a.Food,b.Food,"production independent of normal timestep subdivision");Near(a.Materials,b.Materials,"feedstock independent of normal timestep subdivision");
        old=a.Elapsed;a.Advance(float.NaN,12,0);a.Advance(float.PositiveInfinity,12,0);a.Advance(-1,12,0);Near(a.Elapsed,old,"invalid or negative dt ignored");
        a.Advance(100000,12,0);Near(a.Elapsed,old+5,"long frame capped instead of awarding offline windfall");
        a=new CampaignModel{Food=0,Materials=0,Gas=0,Blades=0};Advance(a,60);Check(a.Food>0 && a.Materials>0 && a.Gas>0 && a.Blades>0,"empty economy can recover through base production");
        var normalSpeed = new CampaignModel { Food = 0 };
        var fastSpeed = new CampaignModel { Food = 0 };
        normalSpeed.Advance(5, 60, 0);
        fastSpeed.Advance(5, 60, 0, foodTimeScale: 6);
        Near(fastSpeed.Food, normalSpeed.Food * 6, "food replenishment keeps pace with faster native hunger");
        Near(fastSpeed.Materials, normalSpeed.Materials, "food timing does not accelerate other stock");
        var basic = new CampaignModel { Food=0, Materials=0, Gas=0, Blades=0 };
        var populous = new CampaignModel { Food=0, Materials=0, Gas=0, Blades=0 };
        var damaged = new CampaignModel { Food=0, Materials=0, Gas=0, Blades=0 };
        var upgraded = new CampaignModel { Food=0, Materials=0, Gas=0, Blades=0, Facilities=new[]{2,2,2,0,0} };
        basic.Advance(5,60,0); populous.Advance(5,120,0);
        damaged.Advance(5,60,0,1,.65f); upgraded.Advance(5,60,0);
        Check(basic.Food>6 && basic.Gas>2.8f && basic.Blades>1.8f, "starting buildings produce an actionable stock flow");
        Check(populous.Food>basic.Food && populous.Gas>basic.Gas && populous.Materials>basic.Materials,
            "a larger workforce raises farm and factory output");
        Check(damaged.Food<basic.Food && damaged.Gas<basic.Gas && damaged.Blades<basic.Blades,
            "occupied districts and ring losses lower production even when civilians escape");
        Check(upgraded.Food>basic.Food && upgraded.Blades>basic.Blades, "working building upgrades raise production");
        a=new CampaignModel();b=new CampaignModel();b.Regions[0]=3;Advance(a,60);Advance(b,60);Check(b.Materials>a.Materials && b.Gas>a.Gas && b.Intel>a.Intel,"outposts improve production and intelligence");

        c=new CampaignModel{Food=float.NaN,Materials=float.PositiveInfinity,Gas=-99,Blades=999999,Recruits=999999,
            Facilities=null,Tech=new[]{-5,999},Regions=new[]{-1,999},QueueKind=2,QueueIndex=999,QueueSeconds=float.NaN,
            MissionRegion=999,MissionKind=8,MissionSeconds=float.PositiveInfinity,MissionReady=true,Elapsed=-1};
        c.Validate();Bounded(c);Check(c.Facilities[0]==1 && c.Facilities[1]==1 && c.Facilities[2]==1,"corrupt save retains recovery production");
        Check(c.Tech.Length==3 && c.Tech[0]==0 && c.Tech[1]==3 && c.Regions.Length==8,"invalid arrays repaired and clamped");
        Check(c.QueueKind==0 && c.MissionRegion==-1 && !c.MissionReady,"corrupt queue/mission canceled safely");

        c=Rich();c.TryStartMission(0,0);c.TryBuild(3);Advance(c,12);
        CampaignModel restored;
        using(var stream=new MemoryStream())
        {var formatter=new BinaryFormatter();formatter.Serialize(stream,c);stream.Position=0;restored=(CampaignModel)formatter.Deserialize(stream);}
        restored.Validate();Near(restored.MissionSeconds,c.MissionSeconds,"serialization preserves mission remaining time");
        Near(restored.QueueSeconds,c.QueueSeconds,"serialization preserves construction remaining time");
        Check(restored.MissionSerial==c.MissionSerial && restored.MissionRegion==0 && restored.QueueIndex==3,"serialization preserves action identity");
        Advance(restored,100);Check(restored.MissionReady && restored.Facilities[3]==1,"loaded tasks continue rather than restart");
        Check(restored.ResolveMission(true),"loaded mission can complete exactly once");Check(!restored.ResolveMission(true),"loaded reward cannot duplicate");

        c=Rich();c.Tech[2]=3;
        for(int region=0;region<8;region++)
            for(int kind=0;kind<3;kind++)
            {
                Check(c.TryStartMission(region,kind),"all regions have reachable progression "+region+"/"+kind);
                Advance(c,c.MissionDuration+1);Check(c.ResolveMission(true),"all regional stages settle "+region+"/"+kind);Bounded(c);
            }
        Check(c.Outposts==8 && c.Stage==3 && c.CompletedMissions==24,"complete eight-region campaign remains reachable");
        Check(c.TryStartMission(0,3),"rescue available after territorial completion");
        Check(c.ResolveMission(false) && !c.MissionStamped(0,3),"failed rescue leaves no stamp");
        Check(c.TryStartMission(0,3),"failed rescue can be retried");
        Advance(c,100);
        Check(c.ResolveMission(true) && c.MissionStamped(0,3),"successful rescue leaves a regional stamp");
        Check(c.TryStartMission(0,4),"salvage available after territorial completion");
        Advance(c,100);
        Check(c.ResolveMission(true) && c.MissionStamped(0,4),"successful salvage leaves a regional stamp");
        using(var stream=new MemoryStream())
        {
            var formatter=new BinaryFormatter();
            formatter.Serialize(stream,c);
            stream.Position=0;
            restored=(CampaignModel)formatter.Deserialize(stream);
        }
        restored.Validate();
        Check(!restored.CanMission(0,3) && !restored.CanMission(0,4) && restored.CanMission(1,3),
            "stamps prevent repeat missions only in the completed region after reload");
        var legacy=new CampaignModel{Regions=new[]{3},MissionMarks=null};
        legacy.Validate();
        Check(legacy.MissionStamped(0,0) && legacy.MissionStamped(0,1) && legacy.MissionStamped(0,2) &&
            !legacy.MissionStamped(0,3) && !legacy.MissionStamped(0,4),"legacy saves recover known marks without inventing optional missions");

        // Ten simulated hours validate finite resource bounds and no unsolicited
        // objectives; this is not a claim of ten hours of content/playtesting.
        c=new CampaignModel();
        for(int second=0;second<36000;second+=5){c.Advance(5,60,8);if(second%60==0)Bounded(c);}
        Check(c.CompletedMissions==0 && c.MissionRegion==-1,"long idle simulation never fabricates campaign progress");
        c=new CampaignModel{OperationalFacilities=new[]{0,0,0,0,0},OperationalOutposts=0,Food=100,Materials=100,Gas=100,Blades=100,Recruits=1};
        old=c.Food;Advance(c,20);Check(c.Food<old,"destroyed farm stops food output while population still eats");
        Near(c.Materials,100,"destroyed workshop stops material production");Near(c.Gas,100,"destroyed refinery stops gas production");Near(c.Blades,100,"destroyed workshop stops blades");Near(c.Recruits,1,"destroyed academy stops recruitment");
        Check(c.TryRebuild(0)&&c.QueueKind==3,"destroyed facility enters paid rebuild queue");
        int owned=c.Facilities[0];Advance(c,55);Check(c.QueueKind==0&&c.Facilities[0]==owned,"rebuild preserves existing upgrade level");
        Check(c.EffectiveFacility(0)==0,"rebuild completion needs actual runtime building observation before production");
        c.OperationalFacilities[0]=1;Check(c.EffectiveFacility(0)==1,"live rebuilt structure restores effective operation");
        Check(!c.TryRebuild(0),"operational facility cannot waste stock on duplicate rebuild");
        c=Rich();c.Facilities[3]=1;c.OperationalFacilities=new[]{1,1,1,0,0};
        Check(!c.TryResearch(0),"destroyed academy cannot begin new research");
        c.OperationalFacilities[3]=1;Check(c.TryResearch(0),"operational academy allows research");c.Advance(5,0,0);float remaining=c.QueueSeconds;
        c.OperationalFacilities[3]=0;c.Advance(5,0,0);Near(c.QueueSeconds,remaining,"destroyed academy pauses existing research time");
        c.OperationalFacilities[3]=1;c.Advance(5,0,0);Near(c.QueueSeconds,remaining-5,"restored academy resumes paid research");
        c=Rich();c.Facilities[0]=3;c.OperationalFacilities=new[]{0,1,1,0,0};Check(c.TryRebuild(0),"maximum-level facility remains rebuildable");
        c.Validate();Check(c.QueueKind==3&&c.QueueIndex==0,"validate preserves max-level rebuild queue");
        c=Rich();c.Regions[0]=3;c.OperationalOutposts=0;c.OperationalFacilities=new[]{0,0,0,0,0};old=c.Intel;Advance(c,20);Near(c.Intel,old,"destroyed outposts stop passive intelligence");
        c.OperationalOutposts=99;Check(c.EffectiveOutposts==1,"operational outposts never exceed actually owned regions");
        c.OperationalFacilities=new[]{99,-1,1};Check(c.EffectiveFacility(0)==c.Facilities[0]&&c.EffectiveFacility(1)==0&&c.EffectiveFacility(4)==0,"effective levels clamp invalid runtime observations");
        Console.WriteLine("PASS "+checks+" campaign checks: atomic economy, prerequisites, queues, field settlement, recovery, serialization, eight-region progression and ten-hour bounds.");
    }
}
