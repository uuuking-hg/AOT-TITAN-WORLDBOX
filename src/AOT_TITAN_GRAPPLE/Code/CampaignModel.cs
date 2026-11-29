using System;
using System.Runtime.Serialization;

namespace AotWings
{
    // Pure campaign rules. Only the runtime may decide whether a field objective
    // was completed: waiting out MissionSeconds never grants a reward itself.
    [Serializable]
    internal sealed class CampaignModel
    {
        public const int RegionCount = 8;
        internal const int MinimumSurveyRiders = 9;
        internal const int MaximumSurveyRiders = 24;

        /// <summary>
        /// How many survey troopers ride out.
        ///
        /// The corps sends nine tenths of its strength. A half-committed survey
        /// was never the point: the survey branch exists to go outside, so the
        /// people left in camp are the ones who cannot ride, not a deliberate
        /// reserve. Nine is the hard floor - below that there is no expedition at
        /// all, because a handful of riders outside the walls is a casualty list
        /// waiting to happen.
        /// </summary>
        internal static int SurveySize(int corpsSize)
        {
            if (corpsSize < MinimumSurveyRiders) return 0;
            int ninety = (corpsSize * 9 + 9) / 10;
            return Math.Min(MaximumSurveyRiders, Math.Max(MinimumSurveyRiders, ninety));
        }
        public const float StockLimit = 2000;
        public int Version = 1;
        public float Food = 160, Materials = 180, Gas = 70, Blades = 50, Intel, Recruits = 6;
        public int[] Facilities = { 1, 1, 1, 0, 0 };
        // Runtime observations, never persisted: owned upgrades survive the
        // destruction of their actual building, but production does not.
        [NonSerialized] public int[] OperationalFacilities;
        [NonSerialized] public int OperationalOutposts = -1;
        public int[] Tech = new int[3];
        public int[] Regions = new int[RegionCount];
        public int[] MissionMarks = new int[RegionCount];
        public float Elapsed;
        public int CompletedMissions, FailedMissions, MissionSerial;
        public int ScoutReports, PreparedDefenseWave;
        internal const int DefenseMaterials = 18;
        internal const int DefenseGas = 4;
        public string LastResult = "先建设学院，调查附近地区；粮食和工坊会持续生产。";
        public int QueueKind, QueueIndex = -1;
        public float QueueSeconds, QueueTotal;
        public int MissionRegion = -1, MissionKind = -1;
        public float MissionSeconds, MissionDuration;
        public bool MissionReady;
        public int Outposts
        {
            get { int n = 0; for (int i = 0; i < Regions.Length; i++) if (Regions[i] >= 3) n++; return n; }
        }
        public int Stage
        {
            get { return Outposts >= 5 ? 3 : Outposts >= 2 ? 2 : CompletedMissions >= 2 ? 1 : 0; }
        }
        public int EffectiveFacility(int index)
        {
            if(index<0 || index>=5 || Facilities==null || index>=Facilities.Length)return 0;
            int owned=Clamp(Facilities[index],0,3);
            if(OperationalFacilities==null)return owned;
            return index<OperationalFacilities.Length?Clamp(OperationalFacilities[index],0,owned):0;
        }
        public int EffectiveOutposts
        {get{return OperationalOutposts==-1?Outposts:Clamp(OperationalOutposts,0,Outposts);}}
        [OnDeserialized]
        private void AfterDeserialization(StreamingContext context)
        {OperationalFacilities=null;OperationalOutposts=-1;}

        private static float Clamp(float value, float low, float high)
        { return float.IsNaN(value) || float.IsInfinity(value) ? low : Math.Max(low, Math.Min(high, value)); }
        private static int Clamp(int value, int low, int high) { return Math.Max(low, Math.Min(high, value)); }
        private static int[] ValidateArray(int[] values, int size, int high)
        {
            int[] result = new int[size];
            if (values != null) for (int i = 0; i < Math.Min(size, values.Length); i++) result[i] = Clamp(values[i], 0, high);
            return result;
        }

        public void Validate()
        {
            ScoutReports = Clamp(ScoutReports, 0, 3);
            PreparedDefenseWave = Clamp(PreparedDefenseWave, 0, 1000000);
            Version = 1;
            Food = Clamp(Food, 0, StockLimit); Materials = Clamp(Materials, 0, StockLimit);
            Gas = Clamp(Gas, 0, StockLimit); Blades = Clamp(Blades, 0, StockLimit);
            Intel = Clamp(Intel, 0, StockLimit); Recruits = Clamp(Recruits, 0, 60);
            Facilities = ValidateArray(Facilities, 5, 3); Tech = ValidateArray(Tech, 3, 3);
            if(OperationalFacilities!=null)OperationalFacilities=ValidateArray(OperationalFacilities,5,3);
            if(OperationalOutposts < -1)OperationalOutposts=0;
            Regions = ValidateArray(Regions, RegionCount, 3);
            MissionMarks = ValidateArray(MissionMarks, RegionCount, 31);
            // A damaged/old save must retain a recovery economy.
            Facilities[0] = Math.Max(1, Facilities[0]); Facilities[1] = Math.Max(1, Facilities[1]); Facilities[2] = Math.Max(1, Facilities[2]);
            Elapsed = Clamp(Elapsed, 0, 36000000); CompletedMissions = Clamp(CompletedMissions, 0, 1000000);
            FailedMissions = Clamp(FailedMissions, 0, 1000000); MissionSerial = Clamp(MissionSerial, 0, 1000000);
            QueueSeconds = Clamp(QueueSeconds, 0, 3600); QueueTotal = Clamp(QueueTotal, 0, 3600);
            if ((QueueKind != 1 && QueueKind != 2 && QueueKind != 3) || QueueIndex < 0 || QueueIndex >= (QueueKind == 2 ? 3 : 5) ||
                QueueTotal <= 0 || QueueSeconds <= 0 || (QueueKind == 1 && Facilities[QueueIndex]>=3) ||
                (QueueKind == 2 && Tech[QueueIndex]>=3) || (QueueKind == 3 && Facilities[QueueIndex]<=0))
                ClearQueue();
            else QueueSeconds = Math.Min(QueueSeconds, QueueTotal);
            MissionSeconds = Clamp(MissionSeconds, 0, 3600); MissionDuration = Clamp(MissionDuration, 0, 3600);
            if (MissionRegion < 0 || MissionRegion >= RegionCount || MissionKind < 0 || MissionKind >= 5 || MissionDuration <= 0)
                ClearMission();
            else { MissionSeconds = Math.Min(MissionSeconds, MissionDuration); MissionReady = MissionSeconds <= 0; }
            if (string.IsNullOrEmpty(LastResult)) LastResult = "战役进度已恢复。";
        }

        public void Advance(float dt, int civilianCount, int wounded, int lostRings = 0,
            float districtShare = 1, float foodTimeScale = 1)
        {
            // No wall-clock/offline windfall, even if a paused frame is huge.
            dt = Clamp(dt, 0, 5); if (dt <= 0) return;
            Elapsed = Math.Min(36000000, Elapsed + dt);
            int population = Math.Max(0, civilianCount);
            float workers = (float)Math.Sqrt(population / 60f);
            float territory = (1f - .16f * Clamp(lostRings, 0, 3)) * (.5f + .5f * Clamp(districtShare, 0, 1));
            workers *= territory;
            float foodRate = 1.35f * EffectiveFacility(0) * workers - .12f * (float)Math.Sqrt(population / 60f);
            Food = Clamp(Food + foodRate * dt * Clamp(foodTimeScale, 1, 100), 0, StockLimit);
            float outposts = EffectiveOutposts * territory;
            Materials = Clamp(Materials + (.85f * EffectiveFacility(1) * workers + outposts * .12f) * dt, 0, StockLimit);
            float gas = (.58f * EffectiveFacility(2) * workers + outposts * .06f) * dt;
            float blades = .38f * EffectiveFacility(1) * workers * dt;
            // Refineries and workshops share the materials stockpile.
            float feed = gas * .15f + blades * .25f;
            float factor = feed > 0 ? Math.Min(1, Materials / feed) : 1;
            Materials -= feed * factor;
            Gas = Clamp(Gas + gas * factor, 0, StockLimit);
            Blades = Clamp(Blades + blades * factor, 0, StockLimit);
            Intel = Clamp(Intel + outposts * .04f * dt, 0, StockLimit);
            if (EffectiveFacility(3) > 0 && Food > 20)
                Recruits = Clamp(Recruits + EffectiveFacility(3) * .035f * workers * dt, 0, 60);
            if (EffectiveFacility(4) > 0 && wounded > 0)
                Food = Math.Max(0, Food - Math.Min(12, wounded) * .006f * dt);
            // A destroyed academy pauses paid research instead of silently
            // refunding, finishing or discarding it. Repairs may be handled by
            // the runtime while the queued study retains its remaining time.
            if (QueueKind != 0 && (QueueKind != 2 || EffectiveFacility(3) >= Tech[QueueIndex] + 1))
            {
                QueueSeconds = Math.Max(0, QueueSeconds - dt);
                if (QueueSeconds <= 0)
                {
                    if (QueueKind == 1) { Facilities[QueueIndex] = Math.Min(3, Facilities[QueueIndex] + 1); LastResult = FacilityName(QueueIndex) + "建设完成。"; }
                    else if(QueueKind==2) { Tech[QueueIndex] = Math.Min(3, Tech[QueueIndex] + 1); LastResult = TechName(QueueIndex) + "研究完成。"; }
                    else LastResult=FacilityName(QueueIndex)+"重建完成。";
                    ClearQueue();
                }
            }
            if (MissionRegion >= 0)
            { MissionSeconds = Math.Max(0, MissionSeconds - dt); MissionReady = MissionSeconds <= 0; }
        }

        private bool Refuse(string message) { LastResult = message; return false; }
        public bool Spend(float food, float materials, float gas, float blades, float intel, float recruits)
        {
            if (food < 0 || materials < 0 || gas < 0 || blades < 0 || intel < 0 || recruits < 0 ||
                float.IsNaN(food + materials + gas + blades + intel + recruits) || float.IsInfinity(food + materials + gas + blades + intel + recruits)) return false;
            if (Food < food || Materials < materials || Gas < gas || Blades < blades || Intel < intel || Recruits < recruits) return false;
            Food -= food; Materials -= materials; Gas -= gas; Blades -= blades; Intel -= intel; Recruits -= recruits;
            return true;
        }
        public bool TryBuild(int facility)
        {
            if (facility < 0 || facility >= 5) return Refuse("无效设施。");
            if (QueueKind != 0) return Refuse("建设/研究正在进行，请等待当前工程完成。");
            int level = Facilities[facility]; if (level >= 3) return Refuse("该设施已达最高等级。");
            if(level>0 && OperationalFacilities!=null && EffectiveFacility(facility)<level)return Refuse("该设施已受损，请先重建，再进行升级。");
            if (level >= 2 && Outposts < 1) return Refuse("三级设施需要先建立一个墙外据点。");
            float materials = 40 + level * 40, food = 10 + level * 10;
            if (!Spend(food, materials, 0, 0, 0, 0)) return Refuse("建设需要粮食" + food + "、材料" + materials + "。");
            QueueKind = 1; QueueIndex = facility; QueueSeconds = QueueTotal = 55 + level * 40;
            LastResult = FacilityName(facility) + "开始建设。"; return true;
        }
        public bool TryRebuild(int facility)
        {
            if(facility<0 || facility>=5)return Refuse("无效设施。");
            if(QueueKind!=0)return Refuse("建设/研究正在进行，请等待当前工程完成。");
            int level=Facilities[facility];
            if(level<=0)return Refuse("该设施尚未建造，请先建设。");
            if(OperationalFacilities!=null && EffectiveFacility(facility)>=level)return Refuse("该设施仍可正常运行，无需重建。");
            float food=10+level*5,materials=25+level*20;
            if(!Spend(food,materials,0,0,0,0))return Refuse("重建需要粮食"+food+"、材料"+materials+"。");
            QueueKind=3;QueueIndex=facility;QueueSeconds=QueueTotal=35+level*20;
            LastResult=FacilityName(facility)+"开始重建，将保留原有等级。";return true;
        }
        public bool TryResearch(int tech)
        {
            if (tech < 0 || tech >= 3) return Refuse("无效研究。");
            if (QueueKind != 0) return Refuse("建设/研究正在进行，请等待当前工程完成。");
            int level = Tech[tech]; if (level >= 3) return Refuse("该科技已达最高等级。");
            if (EffectiveFacility(3) < level + 1) return Refuse("需要正常运行的" + (level + 1) + "级学院。");
            if (level > 0 && Outposts < level) return Refuse("需要" + level + "个墙外据点。");
            float material = 55 + level * 55, intel = 12 + level * 18;
            if (!Spend(10, material, 10, 5, intel, 0)) return Refuse("研究需要粮食10、材料" + material + "、燃气10、刀刃5、情报" + intel + "。");
            QueueKind = 2; QueueIndex = tech; QueueSeconds = QueueTotal = 100 + level * 80;
            LastResult = TechName(tech) + "开始研究。"; return true;
        }
        internal const int RecruitFood = 8;
        internal int RecruitGas => Recruits >= 1 ? 3 : 5;
        internal int RecruitBlades => Recruits >= 1 ? 1 : 2;

        public bool TryRecruit()
        {
            if (!Spend(RecruitFood, 0, RecruitGas, RecruitBlades, 0, Recruits >= 1 ? 1 : 0))
                return Refuse("训练兵需粮食8、燃气5、刀刃2。训练物资可抵扣燃气和刀刃。");
            LastResult = "居民已入伍，开始训练。";
            return true;
        }
        public bool TrySupply()
        {
            if (!Spend(2, 0, 5, 2, 0, 0)) return Refuse("补给需要粮食2、燃气5、刀刃2。");
            return true;
        }

        internal int WarningLead => 40 + Math.Min(4, EffectiveOutposts) * 10;

        internal static int WaveSize(int wave)
        {
            return Clamp(1 + (wave - 1) / 2, 1, 4);
        }

        internal int OrdinaryTitans(int wave)
        {
            return Math.Max(1, WaveSize(wave) - (PreparedDefenseWave == wave ? 1 : 0));
        }

        internal bool TryPrepareDefense(int wave)
        {
            if (wave <= PreparedDefenseWave || wave > 1000000 || WaveSize(wave) < 2 || ScoutReports < 1)
                return false;
            if (!Spend(0, DefenseMaterials, DefenseGas, 0, 0, 0)) return false;
            ScoutReports--;
            PreparedDefenseWave = wave;
            return true;
        }

        internal bool MissionStamped(int region, int kind)
        {
            if (region < 0 || region >= RegionCount || kind < 0 || kind >= 5) return false;
            if (kind < 3) return Regions[region] > kind;
            return MissionMarks != null && region < MissionMarks.Length && (MissionMarks[region] & (1 << kind)) != 0;
        }

        public bool CanMission(int region, int kind, bool recurringSurvey = false)
        {
            if (region < 0 || region >= RegionCount || kind < 0 || kind >= 5 || MissionRegion >= 0) return false;
            if (kind == 0 && recurringSurvey) return true;
            if (MissionStamped(region, kind)) return false;
            if (region > 0 && Regions[region - 1] < 2) return false;
            if (kind == 0) return Regions[region] == 0;
            if (kind == 1) return Regions[region] == 1;
            if (kind == 2) return Regions[region] == 2 && (region < 2 || Tech[2] > 0);
            return Regions[region] >= 1;
        }
        public bool TryStartMission(int region, int kind, bool recurringSurvey = false)
        {
            if (!CanMission(region, kind, recurringSurvey)) return Refuse("任务不可用：先调查、清理当前地区，再向下一区域推进；远方据点需要后勤科技。");
            float food = 8 + region * 2 + kind * 2;
            float gas = 6 + region + (kind == 1 ? 4 : 0);
            float blades = kind == 0 || kind == 3 ? 2 : 5 + region;
            float logistics = 1 - Tech[2] * .1f;
            food *= logistics; gas *= logistics; blades *= logistics;
            if (!Spend(food, 0, gas, blades, 0, 0)) return Refuse("出征需要粮食" + food + "、燃气" + gas + "、刀刃" + blades + "。");
            MissionRegion = region; MissionKind = kind; MissionSerial++;
            MissionSeconds = MissionDuration = 35 + region * 12 + (kind == 2 ? 35 : kind == 1 ? 15 : 0);
            MissionReady = false; LastResult = RegionName(region) + " · " + MissionName(kind) + "已开始：前往现场完成目标。"; return true;
        }
        public bool ResolveMission(bool success)
        {
            if (MissionRegion < 0) return false;
            if (success && !MissionReady) return Refuse("任务尚未达到最低行动时间，继续完成现场目标。");
            int region = MissionRegion, kind = MissionKind;
            if (success)
            {
                CompletedMissions++;
                bool filedReport = kind == 0 && ScoutReports < 3;
                if (filedReport) ScoutReports++;
                if (kind < 3) Regions[region] = Math.Max(Regions[region], kind + 1);
                else MissionMarks[region] |= 1 << kind;
                float multiplier = 1 + .12f * region;
                Food = Math.Min(StockLimit, Food + (kind == 3 ? 28 : 12) * multiplier);
                Materials = Math.Min(StockLimit, Materials + (kind == 4 ? 65 : kind == 1 ? 45 : 20) * multiplier);
                Gas = Math.Min(StockLimit, Gas + (kind == 4 ? 28 : 8) * multiplier);
                Blades = Math.Min(StockLimit, Blades + (kind == 1 || kind == 4 ? 14 : 6) * multiplier);
                Intel = Math.Min(StockLimit, Intel + (kind == 0 ? 18 : kind == 2 ? 12 : 6) * multiplier);
                Recruits = Math.Min(60, Recruits + (kind == 3 ? 3 : kind == 2 ? 2 : 0));
                LastResult = RegionName(region) + " · " + MissionName(kind) + "成功，资源与情报已入库。";
                if (filedReport) LastResult += " 获得一份防守调查报告。";
            }
            else { FailedMissions++; LastResult = RegionName(region) + "任务撤回；地区进度保留，可整备后重试。"; }
            ClearMission(); return true;
        }

        private void ClearQueue() { QueueKind = 0; QueueIndex = -1; QueueSeconds = QueueTotal = 0; }
        private void ClearMission() { MissionRegion = MissionKind = -1; MissionSeconds = MissionDuration = 0; MissionReady = false; }
        public static string FacilityName(int index)
        { return index >= 0 && index < 5 ? new[] { "农场", "工坊", "炼气所", "学院", "医务所" }[index] : "设施"; }
        public static string TechName(int index)
        { return index >= 0 && index < 3 ? new[] { "装备改良", "城防训练", "远征后勤" }[index] : "科技"; }
        public static string RegionName(int index)
        { return index >= 0 && index < RegionCount ? new[] { "近郊林地", "旧磨坊", "荒废村庄", "南部粮仓", "山口哨站", "废弃矿场", "外墙城区", "失落要塞" }[index] : "未知地区"; }
        public static string MissionName(int index)
        { return index >= 0 && index < 5 ? new[] { "实地调查", "清理巨人", "建立据点", "救援失散人员", "回收物资" }[index] : "任务"; }
        public string BuildInfo(int index)
        {
            if (index < 0 || index >= 5) return "";
            int level = Facilities[index];
            return FacilityName(index) + " Lv." + level + (level >= 3 ? "（已满）" : " → " + (level + 1) + "：粮" + (10 + level * 10) + " 材" + (40 + level * 40) + " / " + (55 + level * 40) + "秒");
        }
        public string ResearchInfo(int index)
        {
            if (index < 0 || index >= 3) return "";
            int level = Tech[index];
            return TechName(index) + " Lv." + level + (level >= 3 ? "（已满）" : "：材" + (55 + level * 55) + " 情报" + (12 + level * 18) + " / " + (100 + level * 80) + "秒");
        }
        public string MissionInfo(int region, int kind)
        {
            if (region < 0 || region >= RegionCount || kind < 0 || kind >= 5) return "";
            float logistics = 1 - Tech[2] * .1f;
            return MissionName(kind) + "：粮" + ((8 + region * 2 + kind * 2)*logistics).ToString("0.#") + " 气" + ((6 + region + (kind == 1 ? 4 : 0))*logistics).ToString("0.#") + " 刃" + ((kind == 0 || kind == 3 ? 2 : 5 + region)*logistics).ToString("0.#");
        }
    }
}
