using System;
using AotWings;

internal static class CampaignPlannerTests
{
    private static int count;
    private static void Check(bool condition,string message)
    {count++;if(!condition)throw new Exception("FAIL "+message);}
    private static CampaignSituation Squad(int stance=1)
    {return new CampaignSituation{Alive=12,Ready=12,Garrison=2,FieldReady=10,SurveyReady=10,Mounts=10,AutoMission=true,LowestHealth=1,Available=new[]{true,true,true,true,true,true,true,true},DamagedFacilities=new bool[5],Stance=stance};}
    private static CampaignModel Developed()
    {return new CampaignModel{Food=800,Materials=800,Gas=800,Blades=800,Intel=100,Recruits=20,Facilities=new[]{3,3,3,3,3},Tech=new[]{3,3,3}};}
    private static CampaignModel Copy(CampaignModel d)
    {
        return new CampaignModel{Food=d.Food,Materials=d.Materials,Gas=d.Gas,Blades=d.Blades,Intel=d.Intel,Recruits=d.Recruits,
            Facilities=(int[])d.Facilities.Clone(),Tech=(int[])d.Tech.Clone(),Regions=(int[])d.Regions.Clone(),
            OperationalFacilities=d.OperationalFacilities==null?null:(int[])d.OperationalFacilities.Clone(),OperationalOutposts=d.OperationalOutposts,
            QueueKind=d.QueueKind,QueueIndex=d.QueueIndex,QueueSeconds=d.QueueSeconds,QueueTotal=d.QueueTotal,
            MissionRegion=d.MissionRegion,MissionKind=d.MissionKind,MissionReady=d.MissionReady,MissionDuration=d.MissionDuration,MissionSeconds=d.MissionSeconds,
            LastResult=d.LastResult,CompletedMissions=d.CompletedMissions,FailedMissions=d.FailedMissions,MissionSerial=d.MissionSerial,Elapsed=d.Elapsed};
    }
    private static string Stamp(CampaignModel d)
    {return string.Join("/",new[]{d.Food.ToString(),d.Materials.ToString(),d.Gas.ToString(),d.Blades.ToString(),d.Intel.ToString(),d.Recruits.ToString(),
        string.Join(",",d.Facilities),string.Join(",",d.Tech),string.Join(",",d.Regions),d.QueueKind.ToString(),d.QueueIndex.ToString(),d.QueueSeconds.ToString(),
        d.MissionRegion.ToString(),d.MissionKind.ToString(),d.MissionReady.ToString(),d.MissionSeconds.ToString(),d.LastResult,d.CompletedMissions.ToString(),d.Elapsed.ToString()});}
    private static CampaignPlan Decide(CampaignModel d,CampaignSituation s)
    {
        string before=Stamp(d);var result=CampaignPlanner.Decide(d,s);
        Check(before==Stamp(d),"planning never modifies campaign state");
        Check(result!=null&&!string.IsNullOrEmpty(result.Reason),"every decision explains itself");
        var clone=Copy(d);bool valid=true;
        switch(result.Action)
        {
            case PlanAction.Build:valid=result.Kind==3?clone.TryRebuild(result.Index):clone.TryBuild(result.Index);break;
            case PlanAction.Research:valid=clone.TryResearch(result.Index);break;
            case PlanAction.Recruit:valid=result.Index>=0||clone.TryRecruit();break;
            case PlanAction.Mission:valid=clone.TryStartMission(result.Index,result.Kind,s.WallCycle);break;
        }
        Check(valid,"recommended purchase respects model prerequisites and available stock");
        if(result.Action==PlanAction.Build||result.Action==PlanAction.Research||result.Action==PlanAction.Recruit||result.Action==PlanAction.Mission)
        {
            int stance=Math.Max(0,Math.Min(2,s.Stance));
            Check(clone.Food>=(stance==0?48:stance==1?36:26),"food reserve retained");
            Check(clone.Gas>=(stance==0?24:stance==1?18:14),"gas reserve retained");
            Check(clone.Blades>=(stance==0?16:stance==1?12:10),"blade reserve retained");
            Check(clone.Materials>=16,"material reserve retained");
        }
        return result;
    }
    private static void Main()
    {
        var d=new CampaignModel();var s=Squad();s.Alive=s.Ready=3;s.Garrison=1;s.FieldReady=2;
        var p=Decide(d,s);Check(p.Action==PlanAction.Build&&p.Index==3,"fresh campaign builds academy first");
        d.QueueKind=1;d.QueueIndex=3;d.QueueSeconds=d.QueueTotal=55;
        s.TrainingOpen=true;
        p=Decide(d,s);Check(p.Action==PlanAction.Recruit,"troops train while construction progresses");
        Check(p.Index==-1,"intake creates unassigned trainees");
        d.Food=20;d.Gas=10;d.Blades=5;p=Decide(d,s);Check(p.Action==PlanAction.Wait,"critical reserves are not spent on recruitment or missions");
        d=new CampaignModel();s=Squad();s.Alive=s.Ready=1;s.Garrison=0;s.FieldReady=1;s.OpenBranch=1;
        p=Decide(d,s);Check(p.Action==PlanAction.Recruit&&p.Index==1,"core garrison recruited before nonurgent economy");
        d=Developed();s=Squad();s.Threats=1;
        Check(Decide(d,s).Action==PlanAction.Wait,"nearby threat cancels new spending and expeditions");
        s.Threats=0;s.Assault=true;Check(Decide(d,s).Action==PlanAction.Wait,"assault takes priority over frontier");
        s.Assault=false;s.Alive=0;s.TrainingOpen=true;Check(Decide(d,s).Action==PlanAction.Recruit,"safe annihilation rebuilds force without sacrificing stock");
        s.Threats=1;Check(Decide(d,s).Action==PlanAction.Retreat,"threatened annihilation recommends relocation");
        s.Threats=0;
        s.MissionActive=true;Check(Decide(d,s).Action==PlanAction.Wait,"active mission first settles losses before regroup");
        s.MissionActive=false;s.TrainingOpen=false;d.Recruits=0;d.Facilities[3]=0;
        p=Decide(d,s);Check(p.Action==PlanAction.Build&&p.Index==3,"safe empty manpower rebuilds academy");
        d.Facilities[3]=1;Check(Decide(d,s).Action==PlanAction.Wait,"safe empty manpower waits for academy recruits instead of destructive retreat");

        d=Developed();s=Squad();s.TrainingOpen=true;s.OpenBranch=-1;
        p=Decide(d,s);Check(p.Action==PlanAction.Recruit&&p.Index==-1,
            "full active corps still accepts intake for a separate reserve");
        d = Developed();
        s = Squad();
        d.ScoutReports = 1;
        s.DefenseWave = 3;
        Check(Decide(d, s).Action == PlanAction.PrepareDefense, "available early warning triggers interception");
        d.Gas = 20;
        Check(Decide(d, s).Action != PlanAction.PrepareDefense, "automatic interception protects the gas reserve");

        d=Developed();s=Squad();s.WallDamage=20;
        Check(Decide(d,s).Action==PlanAction.Repair,"repair precedes fresh expedition");
        s.Threats=1;Check(Decide(d,s).Action==PlanAction.Wait,"cannot repair under threat");
        d=Developed();d.Facilities[4]=0;s=Squad();s.Wounded=1;
        p=Decide(d,s);Check(p.Action==PlanAction.Build&&p.Index==4,"wounded soldiers trigger hospital development");
        d.QueueKind=1;d.QueueIndex=3;d.QueueSeconds=d.QueueTotal=40;s.MissionActive=true;
        p=Decide(d,s);Check(p.Action==PlanAction.Wait,"active mission never auto-claims rewards or starts another");
        Check(d.CompletedMissions==0,"planner cannot fabricate completed objectives");

        d=Developed();d.Facilities[3]=1;d.Tech=new[]{0,0,0};s=Squad();
        p=Decide(d,s);Check(p.Action==PlanAction.Research&&p.Index==0,"equipment research has first intelligence priority");
        d.Tech[0]=1;p=Decide(d,s);Check(p.Action==PlanAction.Research&&p.Index==2,"logistics follows initial equipment");
        d.Tech=new[]{1,1,1};d.Regions[0]=3;
        p=Decide(d,s);Check(p.Action==PlanAction.Build&&p.Index==3,"territorial progress upgrades academy for higher research");
        d=Developed();d.Facilities[0]=1;d.CompletedMissions=1;d.Food=99;s=Squad();
        p=Decide(d,s);Check(p.Action==PlanAction.Build&&p.Index==0,"food shortage expands farm after initial survey");

        d=Developed();s=Squad();p=Decide(d,s);
        Check(p.Action==PlanAction.Mission&&p.Index==0&&p.Kind==0,"prepared force surveys first real frontier");
        s.Mounts = 8;
        p = Decide(d, s);
        Check(p.Action != PlanAction.Mission || p.Kind != 0, "the director waits for at least nine horses");
        s.Mounts = 10;
        Check(d.TryStartMission(0, 0), "fixture can start a survey");
        s.MissionActive = true;
        s.MissionElapsed = 180;
        Check(Decide(d, s).Action == PlanAction.Wait, "a long survey uses its own deadline");
        d=new CampaignModel();s=Squad();s.DamagedFacilities[0]=true;d.OperationalFacilities=new[]{0,1,1,0,0};
        p=Decide(d,s);Check(p.Action==PlanAction.Build&&p.Index==0&&p.Kind==3,"damaged farm recommends rebuild before expansion");
        d.OperationalFacilities=new[]{1,1,1,0,0};s.DamagedFacilities[0]=false;s.DamagedFacilities[3]=true;d.Facilities[3]=1;
        p=Decide(d,s);Check(p.Action==PlanAction.Build&&p.Index==3&&p.Kind==3,"damaged academy recommends rebuild");
        s.DamagedFacilities=null;Check(Decide(d,s).Action!=PlanAction.Build,"missing damage observation does not invent rebuild");
        d=Developed();s=Squad();
        s.DefenseSoon=true;Check(Decide(d,s).Action==PlanAction.Wait,"defense warning blocks expeditions");
        s.DefenseSoon=false;s.PlayerAway=true;Check(Decide(d,s).Action==PlanAction.Wait,"no new expedition before team reassembles");
        s.PlayerAway=false;s.AutoMission=false;p=Decide(d,s);
        Check(p.Action==PlanAction.Mission&&p.Kind==0,"idle AutoMission false still allows automatic survey recommendation");
        s.AutoMission=true;s.Ready=1;Check(Decide(d,s).Action==PlanAction.Wait,"unequipped or absent soldiers cannot count as ready");
        s.Ready=9;s.FieldReady=8;s.Alive=10;
        p=Decide(d,s);Check(p.Action==PlanAction.Wait,"eight scouts are insufficient even with defenders at home");
        s.Ready=10;s.FieldReady=9;
        p=Decide(d,s);Check(p.Action==PlanAction.Mission&&p.Kind==0,"nine ready scouts meet the departure minimum");
        s.Alive=9;s.Ready=9;s.FieldReady=0;Check(Decide(d,s).Action==PlanAction.Wait,"garrison-heavy force cannot leave without a scout");
        s.FieldReady=7;s.Garrison=0;Check(Decide(d,s).Action==PlanAction.Wait,"at least one defender must remain");
        s.Garrison=2;s.LowestHealth=.5f;Check(Decide(d,s).Action==PlanAction.Wait,"badly damaged force stays home");
        s.LowestHealth=1;s.Wounded=3;Check(Decide(d,s).Action==PlanAction.Wait,"wounded force must recover before departure");

        for(int stance=0;stance<3;stance++)
        {
            d=Developed();d.Regions[0]=1;s=Squad(stance);s.Alive=8-stance;s.Ready=7-stance;s.FieldReady=3;s.Garrison=1;
            p=Decide(d,s);Check(p.Action==PlanAction.Mission&&p.Kind==1,"stance permits clearing at its explicit threshold "+stance);
            s.Ready--;Check(Decide(d,s).Action!=PlanAction.Mission,"stance refuses undermanned clearing "+stance);
            s.Ready++;s.LowestHealth=stance==0?.84f:stance==1?.74f:.64f;
            Check(Decide(d,s).Action!=PlanAction.Mission,"stance health threshold enforced "+stance);
        }
        d=Developed();d.Regions[0]=1;s=Squad();s.Titans=8;
        Check(Decide(d,s).Action!=PlanAction.Mission,"global titan capacity blocks spawning combat objectives");
        d=Developed();s=Squad();s.Available[0]=false;
        Check(Decide(d,s).Action==PlanAction.Wait,"unavailable first sector is not charged and later locked sectors aren't skipped");
        for(int i=0;i<8;i++)s.Available[i]=false;
        p=Decide(d,s);Check(p.Action==PlanAction.Wait&&p.Reason.Contains("没有"),"empty world explains unavailable frontier honestly");
        d=Developed();for(int i=0;i<8;i++)d.Regions[i]=3;s=Squad();
        Check(Decide(d,s).Action==PlanAction.Wait,"fully developed campaign does not spend or send pointless missions");
        s.WallCycle = true;
        d.CompletedMissions = 8;
        p = Decide(d, s);
        Check(p.Action == PlanAction.Mission && p.Kind == 0 && p.Index == 0,
            "three-wall cycle sends a repeat survey once the frontier is fully explored");
        s.TrainingOpen = true;
        s.Titans = 15;
        Check(Decide(d, s).Kind == 0, "repeat survey beats routine intake and does not consume the combat titan cap");
        d.Regions[0] = 0;
        Check(Decide(d, s).Index == 0 && Decide(d, s).Kind == 0,
            "a ready survey into new territory gets priority over intake");
        s.SurveyReady = 8;
        Check(Decide(d, s).Action == PlanAction.Recruit,
            "nominal field strength cannot replace nine fit scouts");
        s.SurveyReady = 9;
        Check(Decide(d, s).Kind == 0, "the three-wall cycle can start with nine fit scouts");
        d.Regions[0] = 3;
        s.TrainingOpen = false;
        s.UnsafeSurvey = new bool[8];
        s.UnsafeSurvey[0] = true;
        p = Decide(d, s);
        Check(p.Action == PlanAction.Mission && p.Kind == 0 && p.Index == 1,
            "an automatic survey selects another district when its preferred destination is occupied");
        s.UnsafeSurvey = null;
        float materialsBefore = d.Materials, foodBefore = d.Food, intelBefore = d.Intel;
        Check(d.TryStartMission(p.Index, p.Kind, s.WallCycle) && d.Food < foodBefore &&
            d.Materials == materialsBefore && d.Intel == intelBefore, "repeat survey pays its departure cost");
        Check(!d.ResolveMission(true) && d.Intel == intelBefore, "repeat survey grants no resources on departure");
        d.MissionReady = true;
        Check(d.ResolveMission(true) && d.Materials > materialsBefore && d.Intel > intelBefore &&
            d.Regions[0] == 3, "completed repeat survey delivers supplies and retains the outpost");
        s.DefenseSoon = true;
        Check(Decide(d, s).Action == PlanAction.Wait, "three-wall cycle keeps scouts home before a raid");
        d=Developed();d.Regions[0]=1;d.Recruits=0;s=Squad();
        p=Decide(d,s);Check(p.Action==PlanAction.Mission&&p.Kind==3,"manpower shortage triggers real rescue");
        s.Alive=11;s.Ready=11;Check(Decide(d,s).Kind==3,"rescuing civilians does not need military vacancies");
        d=Developed();d.Regions[0]=1;d.Materials=50;s=Squad();
        p=Decide(d,s);Check(p.Action==PlanAction.Mission&&p.Kind==4,"actual supply bottleneck triggers salvage");
        d=Developed();d.Regions[0]=2;s=Squad();
        p=Decide(d,s);Check(p.Action==PlanAction.Mission&&p.Kind==2,"cleared region becomes outpost before next frontier");

        // Broad stock/stance coverage asserts every returned action is legal and
        // reserve preserving, without executing it on the original state.
        for(int stance=0;stance<3;stance++)for(int stock=0;stock<=500;stock+=7)
            for(int stage=0;stage<4;stage++)
            {
                d=new CampaignModel{Food=stock,Materials=stock,Gas=stock,Blades=stock,Intel=stock,Recruits=stock/20};
                d.Facilities[3]=stage%3;d.Regions[0]=stage;d.CompletedMissions=stage;s=Squad(stance);
                s.Alive=3+stage;s.Ready=s.Alive;s.FieldReady=s.Alive-1;s.Garrison=1;
                Decide(d,s);
            }
        Check(CampaignPlanner.Decide(null,Squad()).Action==PlanAction.Wait,"null campaign safe wait");
        d=Developed();d.Food=float.NaN;Check(CampaignPlanner.Decide(d,Squad()).Action==PlanAction.Wait,"invalid stock safe wait");
        d=Developed();s=Squad();s.Available=null;Check(CampaignPlanner.Decide(d,s).Action==PlanAction.Wait,"missing world plan safe wait");
        Console.WriteLine("PASS "+count+" automatic director checks: reserve floors, safe staging, stance thresholds, priorities, unavailable regions, full-development idle and immutable recommendations.");
    }
}
