using UnityEngine;

// ===== 自动指挥。按当前局势决定建设、研究、招募还是出征。 =====

namespace AotWings
{

    internal static class CampaignDirector
    {
        internal static bool Enabled { get { return Campaign.Enabled&&Campaign.Save.AutoEnabled; } }
        internal static int Stance { get { return Campaign.Enabled?Campaign.Save.AutoStance:1; } }
        internal static bool CanAutoStaff => Enabled && ManualSeconds <= 0;
        internal static float ManualSeconds { get { return Campaign.Enabled?Campaign.Save.ManualHold:0; } }
        internal static string Summary
        {
            get
            {
                if(!Campaign.Enabled)return "建营后自动发展；可随时手动干预。";
                if(!Enabled)return "自动新决策已暂停，当前工程与行动继续；由你决定何时恢复。";
                if (SiegeEvents.Fallen) return "三道城墙已沦陷，调查暂停。";
                if (SiegeEvents.Engaged) return "城防优先，调查兵团正在回防。";
                if(ManualSeconds>0)return "优先执行玩家指令，"+Mathf.CeilToInt(ManualSeconds)+"秒后恢复自动新决策。";
                return Campaign.Save.AutoReason??"指挥部正在评估。";
            }
        }
        internal static void ManualOrder()
        {
            if(!Campaign.Enabled)return;
            Campaign.Save.ManualHold=120;
            Campaign.Save.AutoDelay=4;
        }
        internal static void Toggle()
        {
            if(!Campaign.Enabled)return;
            Campaign.Save.AutoEnabled=!Campaign.Save.AutoEnabled;
            if(Enabled){Campaign.Save.ManualHold=0;Campaign.Save.AutoDelay=1;}
            Campaign.Persist();
        }
        internal static void SetStance(int stance)
        {
            if(!Campaign.Enabled)return;
            Campaign.Save.AutoStance=Mathf.Clamp(stance,0,2);
            Campaign.Save.AutoDelay=1;Campaign.Persist();
        }
        internal static CampaignSituation Observe()
        {
            var s=new CampaignSituation{Available=Campaign.Save.Available,Stance=Stance,
                TrainingOpen=CorpsRecruitment.CanEnroll, WallCycle=SiegeEvents.Enabled,
                SurveyReady=SurveyExpedition.CountReady(),
                DefenseWave = Events.CanPrepareDefense ? Events.IncomingWave : 0,
                Assault=Events.Phase==DefensePhase.Assault || SiegeEvents.Fighting,
                DefenseSoon=SiegeEvents.Enabled && Campaign.Save.Siege.Cooldown < 70,
                MissionActive=Campaign.MissionActive,AutoMission=Campaign.Save.AutoMission,
                MissionElapsed=Campaign.Save.MissionElapsed,MissionProgress=Campaign.Save.Hold,
                LowestHealth=1, Mounts=Horses.Available, HorseLossPressure=Campaign.Save.HorseLossPressure};
            s.DamagedFacilities=new bool[5];
            for(int i=0;i<5;i++)s.DamagedFacilities[i]=CampaignBuildings.IsDamaged(i);
            s.Titans = TitanWilderness.ExpeditionThreats;
            if (s.WallCycle && !s.MissionActive)
            {
                s.UnsafeSurvey = new bool[CampaignModel.RegionCount];
                for (int region = 0; region < s.UnsafeSurvey.Length; region++)
                {
                    if (!s.Available[region]) continue;
                    Vector2 site = new Vector2(Campaign.Save.RegionX[region], Campaign.Save.RegionY[region]);
                    s.UnsafeSurvey[region] = Titans.Nearest(site, 24) != null;
                }
            }
            foreach (TitanState titan in Titans.Active)
                if (Titans.Valid(titan) && Titans.Hostile(titan.Actor) &&
                    Vector2.Distance(titan.Actor.current_position, Campaign.Home) < 28) s.Threats++;
            Actor player=ControllableUnit.getControllableUnit();bool playerCounted=false;
            foreach(Corps.Member m in Corps.Squad)
            {
                if (!Corps.OnRoster(m)) continue;
                if (m.Actor == player) playerCounted = true;
                if (Shifters.IsForm(m.Actor)) { s.Alive++; continue; }
                Count(s,m.Actor,m.Gas,m.Blades);
            }
            if(Titans.IsScout(player)&&!playerCounted)
            {
                float gas;int blades;Titans.Data(player).get("aot_gas",out gas,Main.Options.GasCapacity);Titans.Data(player).get("aot_blades",out blades,20);
                Count(s,player,gas,blades);
            }
            s.PlayerAway=CorpsOrders.FieldMember(player)&&s.FieldReady==0&&Vector2.Distance(player.current_position,Campaign.Home)>12;

            if(Campaign.Save.WallRadius>0&&s.Threats==0&&!s.Assault&&!SiegeEvents.RepairUnsafe&&
                !Campaign.Save.Siege.RepairOrdered)
                s.WallDamage=Walls.RepairCampaign(false,SiegeEvents.RepairBatch);
            return s;
        }
        private static void Count(CampaignSituation s,Actor actor,float gas,int blades)
        {
            s.Alive++;
            bool guard=!CorpsOrders.FieldMember(actor);
            if(s.WallCycle ? HumanRoles.Of(actor) == 1 : guard) s.Garrison++;
            if(Veterans.Injured(actor))s.Wounded++;
            float health = actor.getHealthRatio();
            bool healthy=!Veterans.Injured(actor)&&health>=(s.Stance == 0 ? .85f : s.Stance == 1 ? .75f : .65f);
            bool supplied=gas>=Main.Options.GasCapacity*.75f&&blades>=12;
            bool home=Vector2.Distance(actor.current_position,Campaign.Home)<12;

            bool readyField = !guard && actor != ControllableUnit.getControllableUnit() &&
                (home || CorpsOrders.InSurveyPatrolArea(actor.current_position));
            if(healthy&&supplied&&(guard||readyField))
            {
                s.Ready++;
                if (readyField)
                {
                    s.FieldReady++;
                    s.LowestHealth = Mathf.Min(s.LowestHealth, health);
                }
            }
        }
        internal static void Tick(float dt)
        {
            if(!Campaign.Enabled||dt<=0)return;
            CampaignSave save=Campaign.Save;
            if(!save.AutoEnabled)return;
            if(save.ManualHold>0)return;
            save.AutoDelay=Mathf.Max(0,save.AutoDelay-dt);
            if(save.AutoDelay>0)return;
            save.AutoDelay=10;
            CampaignSituation situation=Observe();
            CampaignPlan plan=CampaignPlanner.Decide(Campaign.Data,situation);
            save.AutoReason=plan.Reason;
            if (plan.Action == PlanAction.Recruit) save.AutoDelay = 4;
            if(SiegeEvents.Enabled && plan.Action == PlanAction.Retreat)
            {
                if(CorpsRecruitment.CanEnroll) Campaign.Enroll(true);
                return;
            }
            switch(plan.Action)
            {
                case PlanAction.Build: Campaign.Build(plan.Index,true);break;
                case PlanAction.Research: Campaign.Research(plan.Index,true);break;
                case PlanAction.Recruit:
                    Campaign.Enroll(true);
                    break;
                case PlanAction.Mission: Campaign.StartMission(plan.Index,plan.Kind,true);break;
                case PlanAction.Retreat:
                    if(save.RetreatCooldown<=0)Campaign.Retreat(true);
                    else save.AutoReason="正在恢复撤营组织，剩余"+Mathf.CeilToInt(save.RetreatCooldown)+"秒。";
                    break;
                case PlanAction.Repair: Campaign.Repair(true);break;
                case PlanAction.PrepareDefense: Events.PrepareDefense();break;
                case PlanAction.AbortMission:
                    if (SurveyExpedition.Active && situation.Assault) Campaign.RecallForSiege();
                    else Campaign.CancelMission(true);
                    break;
            }
            if(plan.Action!=PlanAction.Wait)
            {
                Main.LogInfo("AOT_DIRECTOR action="+plan.Action+" index="+plan.Index+" kind="+plan.Kind+" reason="+plan.Reason);
                Campaign.Persist();
            }
        }
    }
}
