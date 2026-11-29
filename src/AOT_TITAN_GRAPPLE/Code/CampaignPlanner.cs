using System;

namespace AotWings
{
    internal enum PlanAction { Wait, Build, Research, Recruit, Mission, Retreat, Repair, PrepareDefense, AbortMission }
    internal sealed class CampaignSituation
    {
        public int Alive, Ready, Garrison, FieldReady, SurveyReady, Wounded, Threats, Titans, WallDamage, Mounts;
        public int OpenBranch = -1;
        public bool TrainingOpen;
        public int DefenseWave;
        public float HorseLossPressure;
        public bool Assault, DefenseSoon, MissionActive, AutoMission, PlayerAway, WallCycle;
        public float MissionElapsed, MissionProgress, LowestHealth;
        public bool[] Available, UnsafeSurvey;
        public bool[] DamagedFacilities;
        public int Stance;
    }
    internal sealed class CampaignPlan
    {
        public PlanAction Action;
        public int Index = -1, Kind = -1;
        public string Reason;
    }

    // Recommendations only. Execution must recheck live world conditions and
    // call CampaignModel.Try*; this class never spends or settles a mission.
    internal static class CampaignPlanner
    {
        private static CampaignPlan Plan(PlanAction action,int index,int kind,string reason)
        { return new CampaignPlan { Action=action,Index=index,Kind=kind,Reason=reason }; }
        private static CampaignPlan Wait(string reason) { return Plan(PlanAction.Wait,-1,-1,reason); }

        // A mission that has made no measurable progress for this long is
        // treated as stuck rather than slow.
        private const float StalledMissionSeconds = 150f;
        private static int Bound(int n,int min,int max) { return Math.Max(min,Math.Min(max,n)); }
        private static bool Finite(float n) { return !float.IsNaN(n)&&!float.IsInfinity(n); }
        private static bool Valid(CampaignModel d,CampaignSituation s)
        {
            if(d==null||s==null||d.Facilities==null||d.Facilities.Length!=5||d.Tech==null||d.Tech.Length!=3||
                d.Regions==null||d.Regions.Length!=8||s.Available==null||s.Available.Length!=8)return false;
            foreach(float n in new[]{d.Food,d.Materials,d.Gas,d.Blades,d.Intel,d.Recruits,s.LowestHealth,s.HorseLossPressure})if(!Finite(n)||n<0)return false;
            foreach(int n in d.Facilities)if(n<0||n>3)return false;
            foreach(int n in d.Tech)if(n<0||n>3)return false;
            foreach(int n in d.Regions)if(n<0||n>3)return false;
            if(s.DamagedFacilities!=null&&s.DamagedFacilities.Length!=5)return false;
            if (s.UnsafeSurvey != null && s.UnsafeSurvey.Length != s.Available.Length) return false;
            return true;
        }
        private static bool Budget(CampaignModel d,int stance,float food,float materials,float gas,float blades,float intel,float recruits)
        {
            float reserveFood=stance==0?48:stance==1?36:26;
            float reserveGas=stance==0?24:stance==1?18:14;
            float reserveBlades=stance==0?16:stance==1?12:10;
            return d.Food-food>=reserveFood && d.Materials-materials>=16 && d.Gas-gas>=reserveGas &&
                d.Blades-blades>=reserveBlades && d.Intel>=intel && d.Recruits>=recruits;
        }
        /// <summary>
        /// Budget that never blocks restoring productive capacity.
        ///
        /// The normal budget holds back a large food reserve. That is fine while
        /// the economy is running, but when a farm has been destroyed the farm's
        /// output is exactly what is missing, so the reserve can never be filled
        /// again: rebuilding is unaffordable, unaffordable means no food, and the
        /// colony sits in "waiting for supplies" forever with no hint to the
        /// player. Restoration spends whatever is there.
        /// </summary>
        private static bool RestorationBudget(CampaignModel d,float food,float materials)
        {
            return d.Food-food>=0 && d.Materials-materials>=0;
        }
        private static bool CanBuild(CampaignModel d,int stance,int facility)
        {
            int level=d.Facilities[facility];
            return d.QueueKind==0&&level<3&&(level==0||d.EffectiveFacility(facility)>=level)&&(level<2||d.Outposts>0)&&Budget(d,stance,10+level*10,40+level*40,0,0,0,0);
        }
        private static bool CanRebuild(CampaignModel d,CampaignSituation s,int stance,int facility)
        {
            if(s.DamagedFacilities==null||!s.DamagedFacilities[facility]||d.Facilities[facility]<=0||d.QueueKind!=0)return false;
            int level=d.Facilities[facility];
            return RestorationBudget(d,10+level*5,25+level*20) || Budget(d,stance,10+level*5,25+level*20,0,0,0,0);
        }
        private static bool CanResearch(CampaignModel d,int stance,int tech)
        {
            int level=d.Tech[tech];
            return d.QueueKind==0&&level<3&&d.EffectiveFacility(3)>=level+1&&(level==0||d.Outposts>=level)&&
                Budget(d,stance,10,55+level*55,10,5,12+level*18,0);
        }
        private static bool MissionBudget(CampaignModel d,int stance,int region,int kind)
        {
            float rate=1-d.Tech[2]*.1f;
            return Budget(d,stance,(8+region*2+kind*2)*rate,0,(6+region+(kind==1?4:0))*rate,
                (kind==0||kind==3?2:5+region)*rate,0,0);
        }
        private static bool SquadReady(CampaignSituation s,int stance,int kind)
        {
            if (kind == 0 && s.WallCycle)
                return s.SurveyReady >= CampaignModel.MinimumSurveyRiders && s.Garrison >= 1;

            int total,ready,field;
            if(kind==1||kind==2){total=8-stance;ready=7-stance;field=stance==2?2:3;}
            else if(kind==0){field=CampaignModel.MinimumSurveyRiders;total=ready=field+1;}
            else {total=6-stance;ready=5-stance;field=2;}
            float health=stance==0?.85f:stance==1?.75f:.65f;
            // Ready is the runtime's count of healthy, sufficiently equipped
            // soldiers assembled at camp, not merely all surviving actors.
            return s.Alive>=total&&s.Ready>=ready&&s.FieldReady>=field&&s.Garrison>=1&&
                s.Wounded<=stance&&s.LowestHealth>=health;
        }
        private static bool CanMission(CampaignModel d,CampaignSituation s,int stance,int region,int kind)
        {
            if (kind == 0 && s.UnsafeSurvey != null && s.UnsafeSurvey[region]) return false;
            // The director waits for a viable mounted team before it spends supplies.
            if (kind == 0 && s.Mounts < CampaignModel.MinimumSurveyRiders || kind == 2 && s.Mounts == 0) return false;
            if(!s.Available[region]||!d.CanMission(region,kind,s.WallCycle)||!SquadReady(s,stance,kind)||!MissionBudget(d,stance,region,kind))return false;
            int enemies=kind==0?0:kind==1?Math.Min(3,1+region/3):kind==2?2:1;
            return kind == 0 || s.Titans + enemies <= 8;
        }

        private static CampaignPlan Staff(CampaignModel data, CampaignSituation situation, int stance)
        {
            if (situation.OpenBranch >= 0 && situation.OpenBranch < 3)
                return Plan(PlanAction.Recruit, situation.OpenBranch, -1, "从后备名单中选派训练兵团毕业生，补充兵力。");
            if (situation.TrainingOpen && Budget(data, stance, CampaignModel.RecruitFood, 0,
                data.RecruitGas, data.RecruitBlades, 0, 0))
                return Plan(PlanAction.Recruit, -1, -1, "招收成年居民，提前培养后备兵。");
            return null;
        }

        internal static CampaignPlan Decide(CampaignModel d,CampaignSituation s)
        {
            if(!Valid(d,s))return Wait("战役或部队状态尚未就绪，等待重新检查。");
            int stance=Bound(s.Stance,0,2);
            if(s.Alive<=0)
            {
                if(s.MissionActive||d.MissionRegion>=0)return Wait("远征部队失联，等待现场撤回与损失结算。");
                if(s.Threats>0)return Plan(PlanAction.Retreat,-1,-1,"部队已全灭且营地受威胁，寻找安全地点重建。");
                foreach(int facility in new[]{0,1,2,3})if(CanRebuild(d,s,stance,facility))return Plan(PlanAction.Build,facility,3,"营地仍安全，重建"+CampaignModel.FacilityName(facility)+"以恢复兵团来源。");
                CampaignPlan staffing = Staff(d, s, stance);
                if (staffing != null) return staffing;
                if(d.Facilities[3]==0&&CanBuild(d,stance,3))return Plan(PlanAction.Build,3,-1,"营地仍安全，建设学院恢复新兵来源。");
                return Wait("营地仍安全，保留库存等待生产与新兵恢复，再重建兵团。");
            }
            if(s.Threats>0||s.Assault)
            {
                // Recall the column before hunkering down, but only for a real
                // assault. A single titan wandering near the wall sets Threats,
                // and cancelling on that meant every expedition was aborted in
                // the same tick it was ordered: start, recall, start again.
                if (s.Assault && (s.MissionActive || d.MissionRegion >= 0))
                    return Plan(PlanAction.AbortMission, -1, -1,
                        "营地受到袭击，正在撤回远征队集中防守。");
                return Wait("营地正在受威胁：停止出征和扩建，集中部队守住防线。");
            }

            if (s.DefenseWave > d.PreparedDefenseWave && CampaignModel.WaveSize(s.DefenseWave) > 1 &&
                s.Garrison > 0 && d.ScoutReports > 0 &&
                Budget(d, stance, 0, CampaignModel.DefenseMaterials, CampaignModel.DefenseGas, 0, 0, 0))
                return Plan(PlanAction.PrepareDefense, -1, -1, "使用调查报告和补给布置外围阻截。");

            if(s.WallDamage>0&&!s.MissionActive&&d.MissionRegion<0 && Budget(d,stance,5,Math.Min(120,20+s.WallDamage*2),0,0,0,0))
                return Plan(PlanAction.Repair,-1,-1,"敌情解除，优先修复缺口保护营地。");
            if(s.DamagedFacilities!=null)
                foreach(int facility in new[]{0,1,2,3,4})
                    if(CanRebuild(d,s,stance,facility))return Plan(PlanAction.Build,facility,3,"重建"+CampaignModel.FacilityName(facility)+"，恢复生产与战备能力。");
            if(s.Wounded>0&&d.Facilities[4]==0&&CanBuild(d,stance,4))
                return Plan(PlanAction.Build,4,-1,"部队出现伤员，建设医务所加快安全休养。");
            if (!s.WallCycle || s.MissionActive || d.MissionRegion >= 0)
            {
                CampaignPlan intake = Staff(d, s, stance);
                if (intake != null) return intake;
            }
            if(s.MissionActive||d.MissionRegion>=0)
            {
                // Report the mission's own progress instead of a flat "waiting".
                // The elapsed time was already collected but never used, so the
                // player had no way to tell an expedition that was working from
                // one that had been stuck against a wall for ten minutes.
                if (s.MissionElapsed > 0)
                {
                    string state = s.MissionProgress > 0
                        ? "远征进行中，进度" + (int)System.Math.Ceiling(System.Math.Min(1f, s.MissionProgress) * 100f) + "%，已用" +
                          (int)System.Math.Ceiling(s.MissionElapsed) + "秒。"
                        : "远征进行中，尚未抵达目标，已用" + (int)System.Math.Ceiling(s.MissionElapsed) + "秒。";
                    // Stalled long enough to be worth writing off. The mission
                    // timeout is minutes, so this only fires on a genuinely
                    // stuck expedition rather than a slow one.
                    // Surveys have separate deadlines for assembly, travel and return.
                    if (d.MissionKind != 0 && s.MissionElapsed > StalledMissionSeconds && s.MissionProgress <= 0.01f)
                        return Plan(PlanAction.AbortMission, -1, -1,
                            "远征长时间没有进展，撤回队伍以免继续消耗补给。");
                    return Wait(state);
                }
                return Wait("远征正在执行，等待队伍完成任务。");
            }

            bool horseRecovery = s.HorseLossPressure >= (stance == 2 ? 34 : 23) && s.Mounts < 2;
            if (s.WallCycle && !s.DefenseSoon && !horseRecovery)
                for (int region = 0; region < 8; region++)
                    if (d.Regions[region] == 0 && CanMission(d, s, stance, region, 0))
                        return Plan(PlanAction.Mission, region, 0, "调查兵已备妥，前往未调查的墙外地区。");

            if (s.WallCycle && (s.SurveyReady < CampaignModel.MinimumSurveyRiders || s.Garrison < 1))
            {
                CampaignPlan intake = Staff(d, s, stance);
                if (intake != null) return intake;
            }

            if(d.Facilities[3]==0&&CanBuild(d,stance,3))
                return Plan(PlanAction.Build,3,-1,"建设学院，加快训练并为研究做准备。");

            foreach(int tech in new[]{0,2,1})
                if(CanResearch(d,stance,tech))return Plan(PlanAction.Research,tech,-1,"利用调查情报研究"+CampaignModel.TechName(tech)+"，提高下一次行动的生存率。");

            // Expand a bottleneck instead of blindly purchasing every upgrade.
            // The target used to start at one, which is also the starting level
            // of every facility, so nothing was ever upgraded until the colony
            // had already won a mission - and winning needs the capacity that
            // the upgrade would have provided. Level two is always reachable;
            // the third tier still waits for outposts.
            int economicTarget=Math.Min(3,2+(d.Outposts>=2?1:0));
            int[] order=d.Gas<55?new[]{2,0,1}:d.Food<100?new[]{0,1,2}:new[]{1,0,2};
            foreach(int facility in order)
            {
                bool shortage=facility==0?d.Food<100:facility==1?d.Materials<120:d.Gas<55;
                if(shortage&&d.Facilities[facility]<economicTarget&&CanBuild(d,stance,facility))
                    return Plan(PlanAction.Build,facility,-1,"扩建"+CampaignModel.FacilityName(facility)+"，补足当前生产短板。");
            }
            if(d.Outposts>0&&d.Facilities[3]<3)
            {
                bool needed=false;
                foreach(int level in d.Tech)if(level<3&&level>=d.Facilities[3]&&d.Outposts>=level)needed=true;
                if(needed&&CanBuild(d,stance,3))return Plan(PlanAction.Build,3,-1,"升级学院，为下一阶段科技准备训练条件。");
            }
            if(s.Wounded>0&&d.Facilities[4]<Math.Min(3,1+d.Outposts)&&CanBuild(d,stance,4))
                return Plan(PlanAction.Build,4,-1,"加强医务所，让伤员恢复后再参与出征。");

            if(horseRecovery)
                return Wait("马群损失严重，优先补足墙内运输和守备，再组织新的远征。");
            if(s.DefenseSoon)return Wait("下一轮袭击临近，部队留营整备，不派出新的远征。");
            if(!s.WallCycle && s.PlayerAway)return Wait("等待行动人员返回营地集合，避免分散出征。");
            if(!s.WallCycle && (s.Ready<2||s.FieldReady<(stance==0?2:1)||s.Garrison<1||s.LowestHealth<(stance==0?.85f:stance==1?.75f:.65f)||s.Wounded>stance))
                return Wait("等待部队在营地补给、疗伤和集合：至少保留一名驻屯兵与两名可出征士兵。");

            // Prefer an unsurveyed district, then a permanent outpost. When
            // neither is within reach, revisit a district to bring back supplies.
            if (s.WallCycle)
            {
                for (int region = 0; region < 8; region++)
                {
                    int level = d.Regions[region];
                    if (level > 0 && level < 3 && CanMission(d, s, stance, region, level))
                        return Plan(PlanAction.Mission, region, level, "调查兵团为长期补给开辟墙外据点。");
                }
                int first = d.CompletedMissions % 8;
                for (int offset = 0; offset < 8; offset++)
                {
                    int region = (first + offset) % 8;
                    if (CanMission(d, s, stance, region, 0))
                        return Plan(PlanAction.Mission, region, 0, "调查兵团重访墙外补给点，带回物资与情报。");
                }
                if (s.Garrison < 1) return Wait("需留一名驻扎兵守墙，调查队暂缓出发。");
                if (s.SurveyReady < CampaignModel.MinimumSurveyRiders)
                    return Wait($"等候调查兵整备 · {s.SurveyReady}/{CampaignModel.MinimumSurveyRiders} 人。");
                CampaignPlan intake = Staff(d, s, stance);
                if (intake != null) return intake;
                if (s.Mounts < CampaignModel.MinimumSurveyRiders)
                    return Wait($"等候战马 · {s.Mounts}/{CampaignModel.MinimumSurveyRiders} 匹。");
                bool reachable = false;
                for (int region = 0; region < 8; region++)
                {
                    if (!s.Available[region] || !d.CanMission(region, 0, s.WallCycle)) continue;
                    if (s.UnsafeSurvey == null || !s.UnsafeSurvey[region]) { reachable = true; break; }
                }
                return Wait(reachable ? "墙外调查等待粮食、燃气和刀刃补给。" : "暂时没有安全的墙外调查地点。");
            }

            // Rescue and salvage repair an actual manpower/stock bottleneck.
            // They remain real field missions; the planner never grants stock.
            for(int r=0;r<8;r++)
            {
                if(d.Recruits<2&&CanMission(d,s,stance,r,3))
                    return Plan(PlanAction.Mission,r,3,"新兵储备不足，先救回失散人员再扩军。");
                if((d.Materials<75||d.Gas<35||d.Blades<22)&&CanMission(d,s,stance,r,4))
                    return Plan(PlanAction.Mission,r,4,"补给库存偏低，组织实地物资回收。");
            }
            for(int r=0;r<8;r++)
            {
                int stage=d.Regions[r],kind=stage<3?stage:-1;
                if(kind>=0&&CanMission(d,s,stance,r,kind))
                    return Plan(PlanAction.Mission,r,kind,"部队和补给已就绪，执行"+CampaignModel.RegionName(r)+" · "+CampaignModel.MissionName(kind)+"。");
            }
            // Extra intelligence is useful only while a research path remains.
            bool researchLeft=false;
            foreach(int level in d.Tech)if(level<3)researchLeft=true;
            if(researchLeft&&d.Intel<48)
                for(int r=0;r<8;r++)if(CanMission(d,s,stance,r,4))
                    return Plan(PlanAction.Mission,r,4,"主要区域暂不可推进，回收物资并补充研究情报。");

            bool allDone=true,hasFrontier=false,hasAvailable=false;
            for(int r=0;r<8;r++)if(s.Available[r]){hasAvailable=true;if(d.Regions[r]<3){allDone=false;hasFrontier=true;}}
            if(!hasAvailable)return Wait("当前地图没有可安全到达的远征地区，先经营营地。");
            if(allDone)return Wait("可用地区均已建立据点，继续经营和守卫现有领地。");
            if(s.FieldReady<2 || s.Garrison<1)return Wait("清剿尚未达到本方针的兵力门槛：继续招募、补给与训练。");
            if(d.QueueKind!=0)return Wait("工程正在推进，生产与训练继续，等待下一次出征条件成熟。");
            return Wait(hasFrontier?"当前前线尚缺兵力、科技或出征余粮，保留补给等待发展。":"当前地图没有可安全到达的远征地区，先经营营地。");
        }
    }
}
