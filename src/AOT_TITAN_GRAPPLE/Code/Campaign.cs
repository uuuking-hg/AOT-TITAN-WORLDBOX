using System;
using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    [Serializable]
    internal sealed class CampaignSave
    {
        public int Schema=1;
        
        public SiegeProgress Siege = new SiegeProgress();
        public long WallsKingdomId;
        public long[] WallsDistrictIds = Array.Empty<long>();
        public CampaignModel Progress=new CampaignModel();
        public float HomeX,HomeY;
        public float[] RegionX=new float[8],RegionY=new float[8];
        public bool[] Available=new bool[8];
        public float Hold,MissionElapsed;
        public bool Cargo;
        public long[] SurveyRoster = Array.Empty<long>();
        public bool SurveyDeparted, SurveyWithdrawing;
        public long CarrierId;
        public long StableId, CargoHorseId, SurveyHeadquartersId;
        public float StableProgress, HorseLossPressure, HorseLureTravel;
        public int HorseCargo;
        public bool HorseRally, HorseLureResolved;
        public int HorseRallyX, HorseRallyY;
        public float TrainingRemaining=60,RaidRemaining=30;
        public float RetreatCooldown;
        public int CommandPeak, CommandSeals;
        public float WildernessDelay = TitanWilderness.InitialDelay;
        public int WildernessCursor, WildernessSector;
        public float[] WildernessCooldowns;
        public int WallX,WallY,WallRadius;
        public bool Scenario, InitialRosterPending, InitialLeviPending, RoundIsland;
        public int OpenGates, WideGates;
        public long[] Enemies=new long[0],Survivors=new long[0];
        public long[] WaveActors=new long[0];
        public int DefensePhase,Pending;
        public float SpawnRemaining;
        public int Wave;
        public int SignalWave, SignalSide;
        public float DefenseRemaining=240;
        public bool AutoEnabled=true,AutoMission;
        public int AutoStance=1;
        public float AutoDelay=4,ManualHold;
        public string AutoReason="指挥部正在评估营地与兵力。";
        public string CampKey;
        public bool NativeBuildingsInitialized;
        public bool ResidentsInitialized;
        public bool TownProvisionsInitialized;
        public long[] BuildingIds=new long[13];
        /// <summary>Roll of the dead: name, branch, rank, cause, time.</summary>
        public System.Collections.Generic.List<Fallen.Entry> Fallen = new System.Collections.Generic.List<Fallen.Entry>();
    }

    internal static class Campaign
    {
        internal static CampaignSave Save;
        internal static CampaignModel Data { get { return Save==null?null:Save.Progress; } }
        internal static bool Suppress;
        private static bool loadBlocked;
        internal static bool Enabled { get { return !Suppress && Save!=null; } }
        internal static bool MissionActive { get { return Enabled && Data.MissionRegion>=0; } }
        internal static Vector2 Home { get { return Save==null?Events.Center:new Vector2(Save.HomeX,Save.HomeY); } }
        internal static Vector2 Goal { get { int i=Data.MissionRegion;return new Vector2(Save.RegionX[i],Save.RegionY[i]); } }
        private static float nextSave;
        internal static int CivilianCount => CorpsRecruitment.LocalCivilians;
        internal static string Status="建立聚居地后自动开始发展。";
        internal static string Objective
        {
            get
            {
                if(!MissionActive)return Enabled?CampaignDirector.Summary:"在人类聚居地或三环城墙内建立营地。";
                int kind=Data.MissionKind;
                if (SurveyExpedition.Assembling) return SurveyExpedition.AssemblyStatus ?? "调查队正在前往马厩集结。";
                if (SurveyExpedition.Active && Save.SurveyWithdrawing) return "调查队正在撤回营地";
                if(Save.Cargo)return "已取得"+(kind==3?"救援人员":"调查/物资")+"，返回营地交付 · 距离"+DistanceHome()+"格";
                int enemies=EnemyCount();
                if(enemies>0)return "前往"+CampaignModel.RegionName(Data.MissionRegion)+"，击退现场巨人 "+enemies+"只";
                return CampaignModel.RegionName(Data.MissionRegion)+"："+(kind==1||kind==2?"驻守":"接近目标")+" · 现场进度 "+Mathf.FloorToInt(Save.Hold)+"/"+RequiredHold()+"秒";
            }
        }
        private static int DistanceHome()
        {
            Actor player=ControllableUnit.getControllableUnit();
            return player!=null?Mathf.RoundToInt(Vector2.Distance(player.current_position,Home)):0;
        }

        internal static void EnsureWorld()
        {
            CampaignStorage.BeforeSave=Persist;
            if(!CampaignStorage.Bind())return;
            ExpeditionBriefing.Reset();
            Horses.Clear();
            Save=null;loadBlocked=false;nextSave=0;CorpsRecruitment.Clear();SiegeEvacuation.Restore();
            Veterans.Clear();CampaignBuildings.Reset();Residents.Clear();
            string json=CampaignStorage.Read();
            if(string.IsNullOrEmpty(json)){loadBlocked=CampaignStorage.InvalidPayload;return;}
            try
            {
                CampaignSave loaded=Newtonsoft.Json.JsonConvert.DeserializeObject<CampaignSave>(json);
                if(loaded==null || loaded.Schema!=1 || loaded.Progress==null)throw new InvalidOperationException("unsupported campaign data");
                loaded.Progress.Validate();
                if(loaded.Siege==null)loaded.Siege=new SiegeProgress();
                loaded.Siege.Validate();
                loaded.CommandPeak = Mathf.Clamp(loaded.CommandPeak, 0, Corps.MaxSquad);
                loaded.CommandSeals &= 65535;
                if(loaded.Siege.Kind!=SiegeKind.None && (loaded.Siege.TargetX<0 || loaded.Siege.TargetX>=MapBox.width ||
                    loaded.Siege.TargetY<0 || loaded.Siege.TargetY>=MapBox.height))loaded.Siege.End(90);
                if(!Finite(loaded.HomeX)||!Finite(loaded.HomeY)||loaded.HomeX<0||loaded.HomeX>=MapBox.width||loaded.HomeY<0||loaded.HomeY>=MapBox.height)
                    throw new InvalidOperationException("invalid camp coordinate");
                Save=loaded;
                ScenarioPeace.Reset();
                foreach(Actor a in World.world.units)
                {
                    int member;Titans.Data(a).get("aot_campaign_member",out member,0);
                    if(member==1)Corps.AdoptCampaign(a);
                }
                if(Save.RegionX==null||Save.RegionX.Length!=8||Save.RegionY==null||Save.RegionY.Length!=8||Save.Available==null||Save.Available.Length!=8)
                {Save.RegionX=new float[8];Save.RegionY=new float[8];Save.Available=new bool[8];PlanRegions();}
                for(int i=0;i<8;i++)if(!Finite(Save.RegionX[i])||!Finite(Save.RegionY[i])||Save.RegionX[i]<0||Save.RegionY[i]<0||Save.RegionX[i]>=MapBox.width||Save.RegionY[i]>=MapBox.height)Save.Available[i]=false;
                Save.Hold=SafeFloat(Save.Hold,0,600);Save.MissionElapsed=SafeFloat(Save.MissionElapsed,0,3600);
                Save.Enemies=Save.Enemies??new long[0];Save.Survivors=Save.Survivors??new long[0];
                if(Save.Enemies.Length>8)Array.Resize(ref Save.Enemies,8);
                if(Save.Survivors.Length>2)Array.Resize(ref Save.Survivors,2);
                Save.RetreatCooldown=SafeFloat(Save.RetreatCooldown,0,600);
                RestoreWilderness();
                Save.AutoStance=Mathf.Clamp(Save.AutoStance,0,2);
                Save.AutoDelay=SafeFloat(Save.AutoDelay,0,120);Save.ManualHold=SafeFloat(Save.ManualHold,0,120);
                if(!MissionActive)Save.AutoMission=false;
                Save.SurveyRoster = Save.SurveyRoster ?? Array.Empty<long>();
                if (Save.SurveyRoster.Length > SurveyExpedition.MaxRiders)
                    Array.Resize(ref Save.SurveyRoster, SurveyExpedition.MaxRiders);
                Save.StableProgress = SafeFloat(Save.StableProgress, 0, 1);
                Save.HorseLossPressure = SafeFloat(Save.HorseLossPressure, 0, 45);
                Save.HorseLureTravel = SafeFloat(Save.HorseLureTravel, 0, 120);
                Save.HorseCargo = Mathf.Clamp(Save.HorseCargo, 0, 24);
                Save.HorseRally &= Save.HorseRallyX >= 0 && Save.HorseRallyX < MapBox.width &&
                    Save.HorseRallyY >= 0 && Save.HorseRallyY < MapBox.height;
                int maxWallRadius=Save.Scenario?ScenarioLayout.MaxWallRadius:128;
                Save.WallRadius=Save.WallRadius>=24&&Save.WallRadius<=maxWallRadius?Save.WallRadius:0;
                if(Save.WallX<0||Save.WallX>=MapBox.width||Save.WallY<0||Save.WallY>=MapBox.height)Save.WallRadius=0;
                Save.DefenseRemaining=SafeFloat(Save.DefenseRemaining,1,600);Save.SpawnRemaining=SafeFloat(Save.SpawnRemaining,0,5);
                if(MissionActive&&!Save.Available[Data.MissionRegion])Data.ResolveMission(false);
                Save.TrainingRemaining=SafeFloat(Save.TrainingRemaining,1,60);Save.RaidRemaining=SafeFloat(Save.RaidRemaining,1,30);
                Save.OpenGates &= 7;
                Save.WideGates &= 7;
                Save.SignalSide = Mathf.Clamp(Save.SignalSide, 0, 4);
                if (Save.SignalWave < Save.Wave || Save.SignalWave > Save.Wave + 1)
                    Save.SignalWave = Save.SignalSide = 0;
                Events.RestoreCampaign(Save);CampaignBuildings.Bind();
                ScenarioGates.Reset();
                if (Save.Scenario) ScenarioMap.RenameLegacyTowns();
                Status="战役已随世界存档恢复。";
                Main.LogInfo("AOT_CAMPAIGN loaded missions="+Data.CompletedMissions+" queue="+Data.QueueKind+" active="+Data.MissionRegion);
            }
            catch(Exception ex){Save=null;loadBlocked=true;Status="战役数据无法读取，已保留原数据，请勿覆盖此存档。";Main.LogWarning("AOT campaign load: "+ex.Message);}
        }
        private static bool Finite(float n){return !float.IsNaN(n)&&!float.IsInfinity(n);}
        private static float SafeFloat(float n,float min,float max){return Finite(n)?Mathf.Clamp(n,min,max):min;}
        internal static void Unbind(){Save=null;loadBlocked=false;CampaignStorage.Reset();Veterans.Clear();CampaignBuildings.Reset();Residents.Clear();ScenarioGates.Reset();CorpsRecruitment.Clear();}

        internal static void Tick(float dt)
        {
            if(Suppress||loadBlocked)return;
            if(Save==null)
            {
                if(!Events.Enabled || Titans.PracticeActive)return;
                Save=new CampaignSave{HomeX=Events.Center.x,HomeY=Events.Center.y,InitialLeviPending=true};
                foreach (Walls.Wall wall in Walls.Built)
                    if (wall.Ring == 0 && wall.Circular && Walls.WithinBoundary(wall, Home))
                    {
                        Save.WallX = wall.CenterX;
                        Save.WallY = wall.CenterY;
                        Save.WallRadius = wall.Radius;
                        SiegeEvents.ScheduleRaid(Save.Siege, wall.Radius, false);
                        break;
                    }
                PlanRegions();Events.ExtendPreparation(240);
                Status="营地已建立；指挥部会自主发展，玩家可随时干预。";
                Persist();
            }
            if(Titans.PracticeActive)return;
            CampaignFood.ProvisionOldScenario();
            Save.RetreatCooldown=Mathf.Max(0,Save.RetreatCooldown-dt);
            if(!SiegeEvents.Enabled && !MissionActive && Vector2.Distance(Events.Center,Home)>1)
            {Save.HomeX=Events.Center.x;Save.HomeY=Events.Center.y;PlanRegions();}
            CampaignBuildings.BeforeTick();
            CampaignBuildings.EnsureSurveyHeadquarters();
            if (Save.InitialLeviPending && Levi.Seed(Home))
            {
                Save.InitialLeviPending = false;
                Persist();
            }
            if (Save.AutoEnabled) Save.ManualHold = Mathf.Max(0, Save.ManualHold - dt);
            CorpsRecruitment.Tick();
            int oldQueue=Data.QueueKind,oldIndex=Data.QueueIndex;
            var speed = Config.time_scale_asset;
            Data.Advance(dt, CorpsRecruitment.Workers, Veterans.Wounded,
                SiegeEvents.Enabled ? SiegeEvents.FrontRing : 0, ScenarioPeace.DistrictShare,
                speed == null ? 1f : speed.multiplier * Mathf.Max(1, speed.ticks));
            if(oldQueue!=0&&Data.QueueKind==0){CampaignBuildings.Completed(oldQueue,oldIndex);Status=Data.LastResult;RefreshTeam();Main.Notify(Status);}
            Veterans.Tick(dt,Home,true,CampaignBuildings.Level(4));
            Save.TrainingRemaining-=dt;
            if(Save.TrainingRemaining<=0)
            {
                Save.TrainingRemaining=60;
                if(CampaignBuildings.Level(3)>0&&Titans.Nearest(Home,18)==null)
                    foreach(Corps.Member m in Corps.Squad)if(Titans.IsScout(m.Actor)&&(m.Actor.current_position-Home).sqrMagnitude<100)
                        Veterans.Award(m.Actor,CampaignBuildings.Level(3)*2);
            }
            Save.RaidRemaining-=dt;
            if(Save.RaidRemaining<=0)
            {
                Save.RaidRemaining=30;
                if(Titans.Nearest(Home,10)!=null)
                {Data.Food=Mathf.Max(0,Data.Food-8);Data.Materials=Mathf.Max(0,Data.Materials-5);Status="巨人侵入营地，生产库存正在遭受损失！";}
            }
            HorseLogistics.TickStable(dt);
            ScenarioPeace.Tick();
            SiegeEvents.Tick(dt);
            SiegeEvacuation.Tick();
            TickMission(dt);
            if (!SiegeEvents.Engaged && !SiegeEvents.Fallen) CampaignDirector.Tick(dt);
            ScenarioGates.Tick();
            if (Save.WildernessCooldowns == null) RestoreWilderness();
            TitanWilderness.Tick(dt);
            if(Main.SimulationTime>=nextSave){nextSave=Main.SimulationTime+5;Persist();}
        }

        private static void RestoreWilderness()
        {
            Save.WildernessDelay = SafeFloat(Save.WildernessDelay, 1, 32);
            Save.WildernessCursor = Mathf.Clamp(Save.WildernessCursor, 0, CampaignModel.RegionCount - 1);
            if (Save.WildernessCooldowns == null || Save.WildernessCooldowns.Length != CampaignModel.RegionCount)
            {
                Save.WildernessCooldowns = new float[CampaignModel.RegionCount];
                for (int i = 0; i < CampaignModel.RegionCount; i++)
                    if (Data.Regions[i] >= 2) Save.WildernessCooldowns[i] = TitanWilderness.ClearedDelay;
            }
            for (int i = 0; i < CampaignModel.RegionCount; i++)
                Save.WildernessCooldowns[i] = SafeFloat(Save.WildernessCooldowns[i], 0, TitanWilderness.ClearedDelay);
        }

        internal static void Persist()
        {
            if(!Enabled || !Main.Playing)return;
            Save.CommandPeak = Mathf.Max(Save.CommandPeak, Corps.Alive);
            Events.CaptureCampaign(Save);
            if(!CampaignStorage.Write(Newtonsoft.Json.JsonConvert.SerializeObject(Save)))Main.LogWarning("AOT campaign snapshot skipped: world binding changed");
        }
        internal static void StartAtView()
        {
            if(loadBlocked){Main.Notify(Status);return;}
            if(Enabled){Focus(false);return;}
            WorldTile camp;
            if(!Walls.TryCamp(out camp))camp=Events.SafeNear(Camera.main.transform.position,18);
            if(camp==null){Main.Notify("请把镜头移到安全陆地，再建立营地。");return;}
            Events.StartAt(camp);Tick(0);CampaignHud.Visible=true;
        }
        internal static void StartScenario(WorldTile camp,ScenarioLayout layout)
        {
            Events.StartAt(camp);
            Events.ExtendPreparation(240);
            ScenarioGates.Reset();
            Save=new CampaignSave
            {
                HomeX=Events.Center.x, HomeY=Events.Center.y, Scenario=true, InitialRosterPending=true, InitialLeviPending=true, RoundIsland=layout.RoundIsland,
                ResidentsInitialized=true, TownProvisionsInitialized=true,
                WallX=layout.CenterX, WallY=layout.CenterY, WallRadius=layout.OuterRadius, WideGates=7
            };
            SiegeEvents.ScheduleRaid(Save.Siege, Save.WallRadius, false);
            PlanRegions();
            CampaignBuildings.Bind();
            SiegeEvacuation.Restore();
            Persist();
        }
        private static void PlanRegions()
        {
            Array.Clear(Save.Available,0,Save.Available.Length);
            if(Save.Scenario)
            {
                ScenarioLayout layout=ScenarioLayout.ForWorld(MapBox.width,MapBox.height,Save.RoundIsland);
                var sites=layout.SurveySites;
                for(int i=0;i<sites.Length;i++)
                {
                    var source=sites[i];
                    var region=layout.Project(source.X,source.Y);
                    Save.RegionX[i]=region.X+.5f;
                    Save.RegionY[i]=region.Y+.5f;
                    Save.Available[i]=Titans.Land(World.world.GetTile(region.X,region.Y));
                }
                return;
            }
            float outer=Walls.OuterExtent(Home);
            for(int i=0;i<8;i++)
            {
                Vector2 desired=Home+new Vector2(Mathf.Cos(i*Mathf.PI/4),Mathf.Sin(i*Mathf.PI/4))*(outer>5?outer+20+i*2:24+i*4);
                WorldTile tile=FindOpen(desired,26);
                if(tile==null || Vector2.Distance(tile.posV3,Home)<16)continue;
                bool duplicate=false;
                for(int n=0;n<i;n++)if(Save.Available[n]&&Vector2.Distance(tile.posV3,new Vector2(Save.RegionX[n],Save.RegionY[n]))<10)duplicate=true;
                if(duplicate)continue;
                Save.RegionX[i]=tile.x+.5f;Save.RegionY[i]=tile.y+.5f;Save.Available[i]=true;
            }
            // Compact island worlds may have no land outside a ring. Keep a
            // nearby accessible frontier; unavailable sectors cannot charge fees.
            if(!Save.Available[0])
                for(int r=22;r<90&&!Save.Available[0];r+=8)
                    for(int i=0;i<16;i++)
                    {
                        Vector2 p=Home+new Vector2(Mathf.Cos(i*Mathf.PI/8),Mathf.Sin(i*Mathf.PI/8))*r;
                        WorldTile t=FindOpen(p,4);if(t==null)continue;
                        Save.RegionX[0]=t.x+.5f;Save.RegionY[0]=t.y+.5f;Save.Available[0]=true;break;
                    }
            int write=0;
            for(int i=0;i<8;i++)if(Save.Available[i])
            {Save.RegionX[write]=Save.RegionX[i];Save.RegionY[write]=Save.RegionY[i];Save.Available[write]=true;write++;}
            for(int i=write;i<8;i++)Save.Available[i]=false;
        }
        private static WorldTile FindOpen(Vector2 p,int radius)
        {
            // Search in rings, never scanning the entire map on a frame.
            int cx=Mathf.RoundToInt(p.x),cy=Mathf.RoundToInt(p.y);
            for(int r=0;r<=radius;r++)for(int dx=-r;dx<=r;dx++)for(int dy=-r;dy<=r;dy++)
            {
                if(r>0&&Mathf.Abs(dx)!=r&&Mathf.Abs(dy)!=r)continue;
                WorldTile t=World.world.GetTile(cx+dx,cy+dy);
                if(Titans.Land(t)&&!t.isOnFire()&&t.building==null&&Titans.Land(World.world.GetTile(cx+dx+1,cy+dy))&&Titans.Land(World.world.GetTile(cx+dx,cy+dy+1)))return t;
            }
            return null;
        }
        internal static void Build(int index,bool automatic=false){if(!Enabled)return;if(CampaignBuildings.Build(index)&&!automatic)CampaignDirector.ManualOrder();Tell();Persist();}
        internal static void Research(int index,bool automatic=false){if(!Enabled)return;if(Data.TryResearch(index)&&!automatic)CampaignDirector.ManualOrder();Tell();Persist();}
        private static void Tell(){Status=Data.LastResult;Main.Notify(Status);}
        internal static bool Enroll(bool automatic = false)
        {
            if (!Enabled || Titans.PracticeActive || !CorpsRecruitment.Enroll(automatic)) return false;
            if (!automatic) CampaignDirector.ManualOrder();
            Persist();
            return true;
        }
        internal static Actor Recruit(int role, bool automatic = false)
        {
            if (!Enabled || Titans.PracticeActive) return null;
            Actor soldier = CorpsRecruitment.Assign(role, automatic);
            if (soldier == null) return null;
            if (!automatic) CampaignDirector.ManualOrder();
            Persist();
            return soldier;
        }
        internal static bool Refit()
        {
            if(!Enabled)return true;
            return Data.TrySupply();
        }
        internal static float DamageBonus {get{return Enabled?1+Data.Tech[0]*.08f:1;}}
        internal static float GarrisonBonus {get{return Enabled?1+Data.Tech[1]*.12f:1;}}
        internal static float GasBonus {get{return Enabled?1-Data.Tech[2]*.06f:1;}}
        internal static int HealthBonus {get{return Enabled?Data.Tech[1]*40:0;}}
        private static void RefreshTeam(){foreach(Corps.Member m in Corps.Squad)if(Titans.IsScout(m.Actor))Titans.Refresh(m.Actor);Actor p=ControllableUnit.getControllableUnit();if(Titans.IsScout(p))Titans.Refresh(p);}

        internal static void StartMission(int region,int kind,bool automatic=false)
        {
            if(!Enabled || region<0 || region>=8 || !Save.Available[region]){Main.Notify("这个方向没有安全的陆地目标。");return;}
            if(Titans.PracticeActive){Main.Notify("先完成训练，再安排远征。");return;}
            if((!SiegeEvents.Enabled && Events.Phase==DefensePhase.Assault) || !SiegeEvents.CanExpedition){Main.Notify("营地正在遭受袭击，请先守住防线。");return;}
            if (!HasSurvey()) { Main.Notify("需要训练毕业的调查兵才能出征。"); return; }
            long[] surveyRoster = kind == 0 ? SurveyExpedition.CollectRoster() : null;
            if (surveyRoster != null && surveyRoster.Length < CampaignModel.MinimumSurveyRiders)
            {
                string reason = $"墙外调查至少需要 {CampaignModel.MinimumSurveyRiders} 名整备完毕的调查兵。";
                if (automatic) Save.AutoReason = reason;
                else Main.Notify(reason);
                return;
            }
            int count=kind==0?0:kind==1?Mathf.Min(3,1+region/3):kind==2?2:1;
            Vector2 goal=new Vector2(Save.RegionX[region],Save.RegionY[region]);
            var ids = new List<long>();
            if (kind == 1 || kind == 2) TitanWilderness.AddMissionTargets(goal, count, ids);
            int newEnemies = count - ids.Count;
            if (newEnemies > 0 && TitanWilderness.ExpeditionThreats + newEnemies > 8)
            { Main.Notify("附近巨人较多，先清理现有威胁。"); return; }
            var spots=new List<WorldTile>();
            for(int n=0;n<newEnemies;n++)
            {
                WorldTile t=FindOpen(goal+new Vector2(n*7-4,9+n*2),6);
                if(t==null){Main.Notify("任务现场没有足够的安全生成位置，未消耗资源。");return;}spots.Add(t);
            }
            if(!Data.TryStartMission(region,kind,SiegeEvents.Enabled)){Tell();return;}
            Save.AutoMission=automatic;if(!automatic)CampaignDirector.ManualOrder();
            Save.Hold=Save.MissionElapsed=0;Save.Cargo=false;Save.CarrierId=0;
            HorseLogistics.ResetTrip();
            if (surveyRoster != null)
            {
                SurveyExpedition.Begin(surveyRoster);
                ExpeditionBriefing.SurveyOrdered(region, surveyRoster.Length);
            }
            foreach(WorldTile t in spots)
            {
                Actor a=Titans.Spawn(t,region>=3&&ids.Count==count-newEnemies);
                if(a!=null){ids.Add(a.id);Titans.Data(a).set("aot_campaign_enemy",Data.MissionSerial);}
            }
            Save.Enemies=ids.ToArray();Save.Survivors=new long[0];
            if(kind==3)
            {
                ids.Clear();
                for(int n=0;n<2;n++)
                {
                    WorldTile t=FindOpen(goal+Vector2.right*(n*2),4);
                    Actor a=t==null?null:Residents.Spawn(t);
                    if(a!=null){ids.Add(a.id);a.setName("失散居民",false);}
                }
                Save.Survivors=ids.ToArray();
            }
            Events.ExtendPreparation(300);Tell();if(!automatic)Focus(true);Persist();
            Main.LogInfo("AOT_CAMPAIGN mission start region="+region+" kind="+kind+" enemies="+Save.Enemies.Length+
                " auto="+automatic+" roster="+(surveyRoster?.Length ?? 0)+" goal="+Goal);
        }
        internal static Actor Find(long id)
        {
            Actor saved=World.world.units.get(id);
            if(saved!=null&&saved.id==id&&saved.exists&&saved.isAlive())return saved;
            // Native unit containers commit new actors at a later update. Keep
            // same-frame mission spawns and carriers visible to the objective.
            foreach(Corps.Member m in Corps.Squad)if(m.Id==id&&m.Actor!=null&&m.Actor.id==id&&m.Actor.exists&&m.Actor.isAlive())return m.Actor;
            foreach(TitanState t in Titans.Active)if(t.Id==id&&Titans.Valid(t))return t.Actor;
            Actor controlled=ControllableUnit.getControllableUnit();if(controlled!=null&&controlled.id==id&&controlled.exists&&controlled.isAlive())return controlled;
            return null;
        }
        internal static int EnemyCount()
        {
            if (!MissionActive) return 0;
            int count = 0;
            foreach (long id in Save.Enemies)
                if (ThreatensMissionSite(Find(id))) count++;
            return count;
        }

        internal static bool IsMissionEnemy(Actor actor)
        {
            return MissionActive && actor != null && Array.IndexOf(Save.Enemies, actor.id) >= 0 &&
                ThreatensMissionSite(actor);
        }

        private static bool ThreatensMissionSite(Actor actor)
        {
            if (actor == null) return false;
            TitanState titan = Titans.StateOf(actor);
            // A wanderer driven from the area no longer holds up the local objective.
            return titan == null || (titan.WildernessRegion < 0 && !titan.FrontWanderer) ||
                (actor.current_position - Goal).sqrMagnitude <= 28 * 28;
        }
        private static int RequiredHold(){return Data.MissionKind==2?25:Data.MissionKind==1?12:10;}
        internal static bool IsSurvivor(Actor a)
        {if(!MissionActive||a==null)return false;foreach(long id in Save.Survivors)if(a.id==id)return true;return false;}
        private static bool HasSurvey()
        {
            Actor player = ControllableUnit.getControllableUnit();
            if (CorpsOrders.FieldMember(player) && !IsSurvivor(player)) return true;
            foreach (Corps.Member member in Corps.Squad)
                if (CorpsOrders.FieldMember(member.Actor) && !IsSurvivor(member.Actor)) return true;
            return false;
        }
        private static Actor TeamNear(Vector2 point,float radius,bool excludeSurvivors)
        {
            Actor p=ControllableUnit.getControllableUnit();
            if(CorpsOrders.FieldMember(p)&&(!excludeSurvivors||!IsSurvivor(p))&&(p.current_position-point).sqrMagnitude<radius*radius)return p;
            foreach(Corps.Member m in Corps.Squad)
                if(CorpsOrders.FieldMember(m.Actor)&&(!excludeSurvivors||!IsSurvivor(m.Actor))&&!Veterans.Injured(m.Actor)&&(m.Actor.current_position-point).sqrMagnitude<radius*radius)return m.Actor;
            return null;
        }
        private static float MissionTimeLimit()
        {
            // Allow for the actual gate route, with time for combat and the return leg.
            float distance = ScenarioGates.PlannedDistance(Home, Goal);
            return Mathf.Max(600 + Data.MissionRegion * 30, 180 + distance * 1.2f);
        }

        private static void TickMission(float dt)
        {
            if(!MissionActive)return;
            Save.MissionElapsed+=dt;
            if (SurveyExpedition.Active)
            {
                TickSurvey(dt);
                return;
            }
            if (Save.MissionElapsed > MissionTimeLimit()) { Finish(false); return; }
            if (!HasSurvey()) { Finish(false); return; }
            if(Data.MissionKind==3)
            {
                int live=0;foreach(long id in Save.Survivors)if(Find(id)!=null)live++;
                if(live==0){Finish(false);return;}
            }
            if(!Save.Cargo)
            {
                bool safe=EnemyCount()==0&&Titans.Nearest(Goal,12)==null;
                Actor mounted = HorseLogistics.RiderNear(Goal, 8);
                Actor participant = mounted ?? TeamNear(Goal, 8, true);
                if (safe && participant != null) Save.Hold += dt * (mounted == null ? 1 : 1.25f);
                if(Save.Hold>=RequiredHold())
                {
                    if(Data.MissionKind==1||Data.MissionKind==2)
                    {
                        if (!Data.MissionReady || !safe || participant == null) return;
                        if (mounted == null) { Finish(true); return; }
                    }
                    if (safe && participant != null)
                    {
                        Save.Cargo = true;
                        Save.CarrierId = participant.id;
                        HorseLogistics.BeginReturn(participant);
                        Main.Notify("现场目标完成！兵团开始返回营地。");
                    }
                }
            }
            else
            {
                Actor carrier=Find(Save.CarrierId);
                if(carrier==null){Finish(false);return;}
                HorseLogistics.TickReturn(carrier, dt);
                if(!Data.MissionReady||(carrier.current_position-Home).sqrMagnitude>=81||Titans.Nearest(Home,14)!=null)return;
                if(Data.MissionKind==3)
                {bool rescued=false;foreach(long id in Save.Survivors){Actor a=Find(id);if(a!=null&&(a.current_position-Home).sqrMagnitude<100)rescued=true;}if(!rescued)return;}
                Finish(true);
            }
        }
        private static void TickSurvey(float dt)
        {
            SurveyExpedition.Update();
            if (!SurveyExpedition.Active || SurveyExpedition.Assembling) return;
            if (SurveyExpedition.Returning && Save.MissionElapsed > MissionTimeLimit())
            {
                Main.Notify("调查队未能在时限内返回，本次调查结束。");
                Finish(false);
                return;
            }
            if (Save.SurveyWithdrawing) return;
            if (!Save.Cargo && Save.MissionElapsed > MissionTimeLimit())
            {
                SurveyExpedition.Withdraw("调查未能按期完成，全队撤回。");
                return;
            }
            if (Save.Cargo)
            {
                Actor carrier = Find(Save.CarrierId);
                if (carrier != null) HorseLogistics.TickReturn(carrier, dt);
                if (SurveyExpedition.AtHome()) Finish(carrier != null);
                return;
            }

            Actor surveyor = null;
            foreach (Corps.Member member in Corps.Squad)
            {
                Actor actor = member.Actor;
                // A rider at the site counts whether or not it is still walking.
                // Requiring "moved within the last half second" meant the moment
                // the column reached the target and stopped to hold the ground -
                // which is exactly what they are supposed to do - nobody qualified
                // any more and the mission could not complete at all.
                if (!SurveyExpedition.Includes(actor) || !CorpsOrders.ActiveMember(member) ||
                    !Horses.Mounted(member) ||
                    (actor.current_position - Goal).sqrMagnitude > 21 * 21) continue;
                if (Titans.Nearest(actor.current_position, 11) != null) continue;
                surveyor = actor;
                break;
            }
            if (surveyor == null) return;
            Save.Hold += dt;
            if (Save.Hold < RequiredHold() || !Data.MissionReady) return;
            Save.Cargo = true;
            Save.CarrierId = surveyor.id;
            Save.MissionElapsed = 0;
            HorseLogistics.BeginReturn(surveyor);
            SurveyExpedition.ReturnNow();
            Main.Notify("调查完成，全队立即骑马回营。");
        }

        internal static void EndSurvey(bool success) => Finish(success);

        private static void Finish(bool success)
        {
            int kind=Data.MissionKind,region=Data.MissionRegion;
            if(!Data.ResolveMission(success))return;
            if (success) HorseLogistics.Deliver();
            if(success&&kind==2)CampaignBuildings.EstablishOutpost(region);
            if (success && (kind == 1 || kind == 2))
            {
                if (Save.WildernessCooldowns == null) RestoreWilderness();
                Save.WildernessCooldowns[region] = TitanWilderness.ClearedDelay;
            }
            Save.AutoMission=false;Save.AutoDelay=Mathf.Max(Save.AutoDelay,success?20:60);
            if(success)Veterans.TeamAward(kind==1?25:15);
            bool surveyDeparted = Save.SurveyDeparted;
            Status=Data.LastResult;Save.Hold=Save.MissionElapsed=0;Save.Cargo=false;Save.CarrierId=0;
            Save.Enemies=Save.Survivors=new long[0];
            if (kind == 0)
            {
                // Dismount regardless of where the last rider stopped. Gating this
                // on "everybody is inside fifteen tiles of the camp" meant that one
                // trooper still walking in from the gate left the whole squad in the
                // saddle after the mission ended, so the city filled with riders
                // who never got off their horses and never resumed city duty.
                SurveyExpedition.ReleaseReturnedMounts();
                SurveyExpedition.Clear();
                Save.SurveyDeparted = Save.SurveyWithdrawing = false;
                ExpeditionBriefing.SurveyResolved(region, success, surveyDeparted);
            }
            Main.Notify(Status);Persist();
            Main.LogInfo("AOT_CAMPAIGN mission "+(success?"success":"withdraw")+" region="+region+" kind="+kind);
        }
        internal static void RecallForSiege()
        {
            if (!MissionActive) return;
            if (SurveyExpedition.Active && !SurveyExpedition.Assembling)
            {
                SurveyExpedition.Withdraw("城防告急，调查队返城。");
                return;
            }
            Finish(false);
            Main.Notify("城防备战 · 调查兵团回防");
        }

        internal static void CancelMission(bool automatic=false){if(MissionActive){Finish(false);if(!automatic)CampaignDirector.ManualOrder();}}
        internal static Vector2 OrderFor(Actor a)
        {
            if(!Enabled)return Events.Center;
            if(Veterans.Injured(a))return Home;
            if(IsSurvivor(a))return Save.Cargo?Home:Goal;
            return CorpsOrders.Duty(a);
        }
        internal static void Focus(bool mission)
        {
            if(!Enabled || Camera.main==null)return;
            Vector2 p=mission&&MissionActive?Goal:Home;
            MoveCamera mover=Camera.main.GetComponent<MoveCamera>();if(mover!=null)mover.forceZoom(35);
            Camera.main.transform.position=new Vector3(p.x,p.y,Camera.main.transform.position.z);
        }
        internal static void Repair(bool automatic=false, bool quiet=false)
        {
            if (!Enabled || SiegeEvents.RepairUnsafe || Events.Phase == DefensePhase.Assault ||
                (!SiegeEvents.Enabled && Titans.Nearest(Home,Walls.OuterExtent(Home)+12)!=null))
            {
                if (!quiet) Main.Notify("防线仍不安全，暂时无法修墙。");
                return;
            }
            int count=Walls.RepairCampaign(false);
            if(count==0){if (!quiet) Main.Notify("当前没有可修复的城墙缺口。");return;}
            if (Save.Siege.RepairOrdered) return;
            Save.Siege.RepairOrdered = true;
            Save.Siege.Rebuilding = true;
            if (!quiet) Main.Notify("已安排分段修墙，待防线安全后施工。");
            if (!automatic) CampaignDirector.ManualOrder();
            Persist();
        }
        internal static void WaveResult(bool won)
        {
            if(!Enabled)return;
            if(won){Data.Intel=Mathf.Min(2000,Data.Intel+4);Veterans.TeamAward(8);}
            else {Data.Food=Mathf.Max(0,Data.Food-12);Data.Materials=Mathf.Max(0,Data.Materials-12);}
        }
        internal static void RememberWalls(int x,int y,int radius)
        {
            if (!Enabled) return;
            bool newLayout = Save.WallRadius != radius || Save.WallX != x || Save.WallY != y;
            Save.WallX = x;
            Save.WallY = y;
            Save.WallRadius = radius;
            if (newLayout)
            {
                if (MissionActive) Finish(false);
                if (Walls.TryCamp(out WorldTile shelter)) MoveCampInside(Walls.SiegeBoundary(2), shelter.posV3);
                Save.Siege = new SiegeProgress();
                SiegeEvents.ScheduleRaid(Save.Siege, radius, false);
                Save.OpenGates = Save.WideGates = 0;
                SiegeEvacuation.Restore();
                ScenarioGates.Reset();
                PlanRegions();
            }
            Persist();
        }

        internal static void MoveCampInside(Walls.Wall line, Vector2 refuge)
        {
            if (line == null || Walls.WithinBoundary(line, Home, -4)) return;
            WorldTile tile = Events.SafeNear(refuge, 5);
            if (tile == null || !Walls.WithinBoundary(line, tile.posV3, -3)) return;
            Save.HomeX = tile.x + .5f;
            Save.HomeY = tile.y + .5f;
            Events.Center = Home;
            CampaignBuildings.Relocate();
        }

        internal static void Retreat(bool automatic=false)
        {
            if(!Enabled || SiegeEvents.Enabled)return;
            if(Corps.Alive>0||Titans.IsScout(ControllableUnit.getControllableUnit())){Main.Notify("仍有部队可以作战，先撤回远征、护送伤员。");return;}
            if(Save.RetreatCooldown>0){Main.Notify("应急撤营尚需"+Mathf.CeilToInt(Save.RetreatCooldown)+"秒恢复组织。");return;}
            WorldTile refuge=null;float nearest=float.MaxValue;
            for(int x=10;x<MapBox.width-10;x+=10)for(int y=10;y<MapBox.height-10;y+=10)
            {
                WorldTile t=World.world.GetTile(x,y);
                if(!Titans.Land(t)||t.isOnFire()||t.building!=null||Titans.Nearest(t.posV3,45)!=null)continue;
                float d=((Vector2)t.posV3-Home).sqrMagnitude;
                if(d<nearest){nearest=d;refuge=t;}
            }
            if(refuge==null){Main.Notify("尚无安全撤营地点，需先在沙盒中恢复一片安全陆地。");return;}
            if(MissionActive)Finish(false);
            Save.HomeX=refuge.x+.5f;Save.HomeY=refuge.y+.5f;Save.RetreatCooldown=600;
            Save.CommandPeak=0;
            CampaignBuildings.Relocate();
            Data.Food=Mathf.Max(45,Data.Food*.6f);Data.Materials*=.6f;Data.Gas=Mathf.Max(24,Data.Gas*.6f);Data.Blades=Mathf.Max(15,Data.Blades*.6f);Data.Recruits=Mathf.Max(2,Data.Recruits);
            Save.SignalWave = Save.SignalSide = 0;
            Events.RestoreCampaign(new CampaignSave{HomeX=Save.HomeX,HomeY=Save.HomeY,Wave=Save.Wave,DefensePhase=(int)DefensePhase.Preparation,DefenseRemaining=300});
            if(!automatic){Focus(false);CampaignDirector.ManualOrder();}Status="已付出四成库存撤往安全营地；重建兵团后可夺回旧防线。";Main.Notify(Status);Persist();
        }
    }
}
