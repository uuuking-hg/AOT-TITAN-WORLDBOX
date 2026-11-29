using System.Collections.Generic;
using UnityEngine;

// ===== 防御事件的阶段机：和平、备战、交战、重建。 =====

namespace AotWings
{
    internal enum EventKind { None, Breach, Stampede, Nightfall, Relief }
    internal enum DefensePhase { Dormant, Preparation, Assault, Rest, Regroup }

    internal static class Events
    {
        internal static EventKind Current { get; private set; }
        internal static float Remaining { get; private set; }
        internal static float TitanSpeedMultiplier = 1;
        internal static int EventsRun, Wave, Supplies, Reserves, CivilianCount;
        internal static string Banner = "";
        internal static DefensePhase Phase;
        internal static Vector2 Center;
        internal static bool Enabled { get { return Phase != DefensePhase.Dormant; } }
        internal static float PhaseRemaining { get { return Mathf.Max(0, phaseUntil - Main.SimulationTime); } }
        internal static bool CanSetRaidTimer => !Campaign.Enabled &&
            (Phase == DefensePhase.Preparation || Phase == DefensePhase.Rest || Phase == DefensePhase.Regroup);

        internal static void SetRaidTimer(int seconds)
        {
            if (CanSetRaidTimer) phaseUntil = Main.SimulationTime + Mathf.Clamp(seconds, 1, 720);
        }

        private static float RaidInterval(float normal) => Main.Options.RaidIntervalSeconds > 0
            ? Main.Options.RaidIntervalSeconds : normal;
        private static float SpawnInterval => 5 / Main.Options.TitanSpawnRate;
        internal static int WaveAlive
        {
            get { int n = 0; foreach (TitanState a in waveActors) if (Titans.Valid(a)) n++; return n; }
        }
        private static readonly List<TitanState> waveActors = new List<TitanState>();
        private static float phaseUntil, overlayUntil, nextScan, nextSpawn, nextSupply, replacementAt;
        private static int pending;
        private static Actor player;
        private static bool replacePlayer;
        private static readonly Vector2[] SignalDirections = { Vector2.down, Vector2.right, Vector2.up, Vector2.left };
        private static readonly string[] SignalNames = { "南", "东", "北", "西" };

        internal static int IncomingWave => Campaign.Enabled && !SiegeEvents.Enabled && Enabled && Phase != DefensePhase.Assault &&
            PhaseRemaining <= Campaign.Data.WarningLead && Campaign.Save.SignalWave == Wave + 1 ? Wave + 1 : 0;
        internal static bool HasSignalLocation => SiegeEvents.Engaged || HasWaveSignal;
        private static bool HasWaveSignal => IncomingWave > 0 && Campaign.Save.SignalSide > 0;

        internal static bool CanPrepareDefense
        {
            get
            {
                int wave = IncomingWave;
                return HasWaveSignal && Campaign.Data.PreparedDefenseWave < wave &&
                    CampaignModel.WaveSize(wave) > 1 && Campaign.Data.ScoutReports > 0 &&
                    Campaign.Data.Materials >= CampaignModel.DefenseMaterials && Campaign.Data.Gas >= CampaignModel.DefenseGas &&
                    CorpsRecruitment.Serving(1) > 0;
            }
        }

        internal static string DefenseReport
        {
            get
            {
                if (!Campaign.Enabled) return "";
                if(SiegeEvents.Enabled)return SiegeEvents.Report;
                int wave = IncomingWave;
                string summary = "调查报告 " + Campaign.Data.ScoutReports + "/3 · 据点 " +
                    Campaign.Data.EffectiveOutposts + " · 提前 " + Campaign.Data.WarningLead + " 秒预警";
                if (wave == 0) return summary + "\n" + SiegeEvents.Report;
                string direction = HasWaveSignal ? "预计从" + SignalNames[Campaign.Save.SignalSide - 1] + "面来袭" : "方向不明";
                string preparation = Campaign.Data.PreparedDefenseWave == wave ? " · 已部署阻截" : "";
                return summary + "\n第 " + wave + " 波 · " + direction + " · 地面来袭 " +
                    Campaign.Data.OrdinaryTitans(wave) + " 只" + preparation;
            }
        }

        internal static bool PrepareDefense()
        {
            if (!CanPrepareDefense || !Campaign.Data.TryPrepareDefense(IncomingWave)) return false;
            Main.Notify("驻屯兵团已布置外围阻截，本波少一只来袭巨人。");
            Campaign.Persist();
            return true;
        }

        internal static void FocusSignal()
        {
            if (!HasSignalLocation || Camera.main == null) return;
            Vector2 target = SiegeEvents.Engaged ? SiegeEvents.Target :
                SignalCenter(out float extent) + SignalDirections[Campaign.Save.SignalSide - 1] * extent;
            MoveCamera mover = Camera.main.GetComponent<MoveCamera>();
            if (mover != null) mover.forceZoom(35);
            Camera.main.transform.position = new Vector3(target.x, target.y, Camera.main.transform.position.z);
        }

        private static Vector2 SignalCenter(out float extent)
        {
            Walls.Wall wall = CorpsOrders.OuterWall(Center);
            extent = wall == null ? 30f : wall.Half;
            return wall == null ? Center : new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
        }

        private static WorldTile SectorSpawnTile(int side, int stagger)
        {
            Vector2 center = SignalCenter(out float extent);
            Vector2 forward = SignalDirections[side];
            Vector2 across = new Vector2(forward.y, -forward.x);
            for (int depth = 12; depth <= 34; depth += 11)
            {
                for (int index = 0; index < 9; index++)
                {
                    int slot = (index + stagger) % 9;
                    int offset = slot == 0 ? 0 : (slot + 1) / 2 * (slot % 2 == 0 ? -1 : 1);
                    Vector2 point = center + forward * (extent + depth) + across * (offset * 6);
                    WorldTile tile = World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
                    if (CanSpawnAt(tile)) return tile;
                }
            }
            return null;
        }

        private static bool CanSpawnAt(WorldTile tile)
        {
            return Titans.Land(tile) && !tile.isOnFire() && tile.building == null &&
                Titans.Nearest(tile.posV3, 7) == null && CountPeople(tile.posV3, 10, false) == 0;
        }
        internal static void ExtendPreparation(float seconds)
        {
            if(Phase==DefensePhase.Preparation || Phase==DefensePhase.Rest || Phase==DefensePhase.Regroup)
                phaseUntil=Mathf.Max(phaseUntil,Main.SimulationTime+seconds);
        }
        internal static void CaptureCampaign(CampaignSave save)
        {
            save.Wave=Wave;save.DefenseRemaining=PhaseRemaining;save.DefensePhase=(int)Phase;
            save.Pending=pending;save.SpawnRemaining=Mathf.Max(0,nextSpawn-Main.SimulationTime);
            var ids=new List<long>();foreach(TitanState t in waveActors)if(Titans.Valid(t))ids.Add(t.Id);save.WaveActors=ids.ToArray();
        }
        internal static void RestoreCampaign(CampaignSave save)
        {
            Center=new Vector2(save.HomeX,save.HomeY);Wave=Mathf.Clamp(save.Wave,0,1000);
            pending=Mathf.Clamp(save.Pending,0,4);Supplies=3;Reserves=3;waveActors.Clear();
            if(save.WaveActors!=null)foreach(long id in save.WaveActors)
                foreach(TitanState t in Titans.Active)if(t.Id==id&&Titans.Valid(t)){waveActors.Add(t);break;}
            Phase=save.WallRadius >= 24 ? DefensePhase.Preparation : (DefensePhase)Mathf.Clamp(save.DefensePhase,0,4);
            phaseUntil=Main.SimulationTime+Mathf.Clamp(save.DefenseRemaining,1,600);
            nextSpawn=Main.SimulationTime+Mathf.Clamp(save.SpawnRemaining,0,SpawnInterval);
        }

        internal static void Clear()
        {
            Current = EventKind.None; Phase = DefensePhase.Dormant;
            Remaining = phaseUntil = overlayUntil = nextScan = nextSpawn = nextSupply = replacementAt = 0;
            TitanSpeedMultiplier = 1; Banner = "";
            EventsRun = Wave = Supplies = Reserves = CivilianCount = pending = 0;
            waveActors.Clear(); player = null; replacePlayer = false;
        }

        internal static string Label(EventKind kind)
        {
            switch (kind)
            {
                case EventKind.Breach: return "外围接敌";
                case EventKind.Stampede: return "巨人来袭";
                case EventKind.Nightfall: return "夜间反击";
                case EventKind.Relief: return "补给抵达";
                default: return "平静";
            }
        }

        internal static string Objective
        {
            get
            {
                if (Titans.PracticeActive) return "训练：J起飞 → A/D绕后 → 金色提示时L斩击";
                if (Campaign.Enabled) return SiegeEvents.Report;
                switch (Phase)
                {
                    case DefensePhase.Preparation: return "准备防御 · " + Mathf.CeilToInt(PhaseRemaining) + "秒后来袭 · 营地落地自动补给";
                    case DefensePhase.Assault: return "第" + Wave + "波 · 击退" + (WaveAlive + pending) + "只巨人 · 保护附近人类";
                    case DefensePhase.Rest: return "防御成功 · 休整" + Mathf.CeilToInt(PhaseRemaining) + "秒 · 返回绿色营地补给";
                    case DefensePhase.Regroup: return "整顿" + Mathf.CeilToInt(PhaseRemaining) + "秒 · 先清理残敌" + (Titans.ActiveCount >= 8 ? "（全图已达8只）" : "，暂缓新波");
                    default: return "沙盒待命 · 人类聚居或附身调查兵后，保卫战自动开始";
                }
            }
        }

        internal static void Tick(float dt)
        {
            Remaining = Mathf.Max(0, overlayUntil - Main.SimulationTime);
            if (Current != EventKind.None && Remaining <= 0)
            { Current = EventKind.None; TitanSpeedMultiplier = 1; Banner = ""; }
            if (Titans.PracticeActive) { if (Enabled) phaseUntil += dt; return; }
            if (Main.SimulationTime >= nextScan)
            {
                nextScan = Main.SimulationTime + 1;
                WorldTile enclosed;
                if (!Campaign.Enabled && Enabled && Walls.TryCamp(out enclosed)) Center = enclosed.posV3;
                if (!Enabled) TryStart();
                CivilianCount = CountPeople(Center, 42, true);
            }
            if (!Enabled) return;
            if (Campaign.Enabled)
            {
                Phase = DefensePhase.Preparation;
                phaseUntil = Main.SimulationTime + 240;
                pending = 0;
                waveActors.Clear();
                TrackPlayer();
                Resupply(false);
                return;
            }
            TrackPlayer(); Resupply(false);
            if (Phase == DefensePhase.Assault)
            {
                if (pending > 0 && Main.SimulationTime >= nextSpawn && Titans.ActiveCount < 8)
                {
                    nextSpawn = Main.SimulationTime + SpawnInterval;
                    bool abnormal = Wave >= 3 && pending == 1;
                    int side = Campaign.Enabled && Campaign.Save.SignalWave == Wave ? Campaign.Save.SignalSide : 0;
                    WorldTile lane = side > 0 ? SectorSpawnTile(side - 1, pending * 2) : null;
                    Actor titan = lane == null ?
                        SpawnPerimeter(Center, Mathf.Max(30 + pending * 2, Walls.OuterExtent(Center) + 10), abnormal) :
                        Titans.Spawn(lane, abnormal);
                    if (titan != null) { waveActors.Add(Titans.Track(titan)); pending--; }
                }
                if (pending == 0 && WaveAlive == 0) Rest(true);
                else if (Main.SimulationTime >= phaseUntil) Rest(false);
            }
            else if (Main.SimulationTime >= phaseUntil)
            {
                if (WaveAlive > 0 || Titans.Nearest(Center, 42) != null || Titans.ActiveCount >= 8)
                {
                    Phase = DefensePhase.Regroup; phaseUntil = Main.SimulationTime + (Campaign.Enabled?120:25); Supplies = Mathf.Max(2, Supplies);
                    WorldTile camp = SafeNear(Center, 8);
                    if (!Campaign.Enabled && camp != null && Corps.Alive < 3) Corps.Deploy(camp, 3 - Corps.Alive, 5);
                    Main.Notify("先清理旧威胁，暂停新增巨人。营地保底补给2份，兵团已补员。");
                }
                else StartWave();
            }
        }

        private static void TryStart()
        {
            WorldTile enclosed;
            if (Walls.TryCamp(out enclosed)) { StartAt(enclosed); return; }
            Actor scout = ControllableUnit.getControllableUnit();
            Actor seed = Titans.IsScout(scout) ? scout : null;
            if (seed == null)
            {
                Vector2 view = Camera.main == null ? Vector2.zero : (Vector2)Camera.main.transform.position;
                float nearest = float.MaxValue;
                foreach (Actor a in World.world.units)
                {
                    if (!Human(a) || !Titans.Land(a.current_tile)) continue;
                    float d = (a.current_position - view).sqrMagnitude;
                    if (d < nearest) { seed = a; nearest = d; }
                }
                if (seed == null || CountPeople(seed.current_position, 42, false) < 5) return;
            }
            Center = seed.current_position;
            WorldTile camp = SafeNear(Center, 8);
            if (camp == null) return;
            StartAt(camp);
        }

        internal static void StartAt(WorldTile camp)
        {
            Center = camp.posV3;
            if (Enabled) return;
            Phase = DefensePhase.Preparation; phaseUntil = Main.SimulationTime + RaidInterval(Campaign.Enabled ? 240 : 55);
            Supplies = 3; Reserves = 3; Wave = 0;
            Main.Notify("保卫战自动开始：55秒准备。绿色圆环是营地，落地可自动补给。");
            Main.LogInfo("AOT_DEFENSE preparation center=" + Center);
        }

        private static bool Human(Actor a)
        { return a != null && a.exists && a.isAlive() && a.asset != null && a.asset.id == "human"; }

        private static int CountPeople(Vector2 center, float radius, bool civiliansOnly)
        {
            int n = 0;
            foreach (Actor a in World.world.units)
                if (Human(a) && (!civiliansOnly || !Titans.IsScout(a)) && (a.current_position - center).sqrMagnitude <= radius * radius) n++;
            return n;
        }

        internal static WorldTile SafeNear(Vector2 position, int radius)
        {
            for (int r = 0; r <= radius; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        WorldTile t = World.world.GetTile(Mathf.RoundToInt(position.x) + dx, Mathf.RoundToInt(position.y) + dy);
                        if (Titans.Land(t) && !t.isOnFire() && t.building == null) return t;
                    }
            return null;
        }

        private static void StartWave()
        {
            waveActors.RemoveAll(s => !Titans.Valid(s)); Wave++;
            pending = Campaign.Enabled ? Campaign.Data.OrdinaryTitans(Wave) : CampaignModel.WaveSize(Wave);
            Phase = DefensePhase.Assault; phaseUntil = Main.SimulationTime + 100;
            nextSpawn = Main.SimulationTime + SpawnInterval;
            Begin(Wave % 3 == 0 ? EventKind.Nightfall : EventKind.Stampede);
            Main.Notify("第" + Wave + "波：" + pending + "只巨人从外围接近。优先保护人类，绕后斩颈！");
            ExpeditionBriefing.WaveStarted(Wave, pending);
            Main.LogInfo("AOT_DEFENSE wave=" + Wave + " count=" + pending);
        }

        private static void Rest(bool won)
        {
            Phase = won ? DefensePhase.Rest : DefensePhase.Regroup;
            phaseUntil = Main.SimulationTime + RaidInterval(Campaign.Enabled ? (won ? 240 : 180) : (won ? 35 : 50));
            pending = 0;
            Campaign.WaveResult(won);
            Supplies = Mathf.Min(5, Supplies + 2); Reserves = Mathf.Min(3, Reserves + 1);
            WorldTile camp = SafeNear(Center, 8);
            if (!Campaign.Enabled && camp != null && Corps.Alive < 3) Corps.Deploy(camp, 3 - Corps.Alive, 5);
            Begin(EventKind.Relief);
            ExpeditionBriefing.WaveResolved(Wave, won);
            Main.Notify(won ? "防御成功！补给与后备兵抵达，35秒后下一波。" : "战线整顿：暂停增加巨人，清理残敌并回营补给。");
        }

        private static void TrackPlayer()
        {
            Actor controlled = ControllableUnit.getControllableUnit();
            if (Titans.IsScout(controlled)) { player = controlled; replacePlayer = true; replacementAt = 0; }
            else if (player != null && player.exists && player.isAlive()) replacePlayer = false;
            if (!replacePlayer || player == null || player.exists && player.isAlive()) return;
            if (replacementAt == 0) { replacementAt = Main.SimulationTime + 6; Main.Notify("调查兵阵亡。6秒后由营地后备兵接替。"); }
            if (Main.SimulationTime < replacementAt || Reserves <= 0 || controlled != null && controlled.isAlive()) return;
            WorldTile camp = SafeNear(Center, 10);
            if (camp == null || Titans.Nearest(new Vector2(camp.x, camp.y), 10) != null) return;
            if(Campaign.Enabled)
            {
                Actor replacement = null;
                foreach (Corps.Member member in Corps.Squad)
                {
                    Actor actor = member.Actor;
                    if (!CorpsOrders.Autonomous(member, controlled) || HumanRoles.Of(actor) != 0 ||
                        member.Flying || ((Vector2)actor.current_position - Center).sqrMagnitude > 12 * 12) continue;
                    replacement = actor;
                    break;
                }
                if (replacement == null) replacement = Campaign.Recruit(0, true);
                if (replacement != null)
                {
                    player = replacement;
                    Titans.Possess(player);
                    replacePlayer = true;
                    replacementAt = 0;
                }
                else replacementAt = Main.SimulationTime + 15;
                return;
            }
            Reserves--; player = Titans.SpawnScout(camp, true); replacementAt = 0;
        }

        internal static bool Resupply(bool force)
        {
            if (Grapple.Scout == null || Grapple.Flying || (!Campaign.Enabled&&Supplies <= 0) || Main.SimulationTime < nextSupply ||
                (Grapple.Scout.current_position - Center).sqrMagnitude > 36 || Titans.Nearest(Center, 14) != null) return false;
            if (!force && Grapple.Gas >= Main.Options.GasCapacity * 0.8f && Grapple.Blades > 15) return false;
            if (Grapple.Gas >= Main.Options.GasCapacity - 1 && Grapple.Blades >= 20) return false;
            if(!Campaign.Refit())return false;
            Grapple.Gas = Main.Options.GasCapacity; Grapple.Blades = 20;
            Grapple.Scout.restoreHealth(40); if(!Campaign.Enabled)Supplies--; nextSupply = Main.SimulationTime + 10;
            Main.Notify("营地整备：气体、刀刃补满，恢复40生命。剩余补给" + Supplies);
            return true;
        }

        internal static void Begin(EventKind kind)
        {
            Current = kind; EventsRun++; Remaining = kind == EventKind.Nightfall ? 30 : 8;
            overlayUntil = Main.SimulationTime + Remaining;
            TitanSpeedMultiplier = kind == EventKind.Nightfall ? 0.55f : 1;
            Banner = Label(kind); Main.LogInfo("AOT_EVENT begin=" + kind);
        }

        private static Actor SpawnPerimeter(Vector2 center, float radius, bool abnormal)
        {
            float start = UnityEngine.Random.value * Mathf.PI * 2;
            for (int i = 0; i < 32; i++)
            {
                float angle = start + i * 2.399963f;
                WorldTile tile = World.world.GetTile(Mathf.RoundToInt(center.x + Mathf.Cos(angle) * radius), Mathf.RoundToInt(center.y + Mathf.Sin(angle) * radius));
                if (!Titans.Land(tile) || tile.isOnFire() || tile.building != null || CountPeople(new Vector2(tile.x, tile.y), 10, false) > 0) continue;
                return Titans.Spawn(tile, abnormal);
            }
            return null;
        }
    }
}
