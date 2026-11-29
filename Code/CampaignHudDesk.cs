using UnityEngine;

// ===== 战役面板各页签的具体内容排版。 =====

namespace AotWings
{
    internal static partial class CampaignHud
    {
        private enum BattlePaper { Calm, Threat, Battle, Torn, Lost }

        private const int TerrainColumns = 176, TerrainRows = 144;
        private static readonly byte[] Terrain = new byte[TerrainColumns * TerrainRows];
        private static readonly byte[] Districts = new byte[TerrainColumns * TerrainRows];
        private static Color32[] chartPixels = new Color32[0];
        private static int chartWidth, chartHeight;
        private enum Surface : byte { Open, Water, Hills, Ridge, Lava, Wall }
        private static readonly Color32[] BlotPixels = new Color32[112 * 80];
        private static readonly string[] RegionNumbers = { "1", "2", "3", "4", "5", "6", "7", "8" };
        private static readonly string[] WallNames = { "玛利亚", "罗塞", "希娜" };
        private static readonly Vector2[] SignalDirections = { Vector2.down, Vector2.right, Vector2.up, Vector2.left };
        private static readonly Vector2[] Markers = new Vector2[CampaignModel.RegionCount];
        private static readonly Rect[] LabelBounds = new Rect[CampaignModel.RegionCount];
        private static readonly Vector2[] LabelOffsets = {
            new Vector2(14, -9), new Vector2(-90, -9), new Vector2(-38, 14), new Vector2(-38, -30)
        };
        private static readonly string[] RegionCaptions = CreateRegionCaptions();
        private static CampaignSave chartSave;
        private static MapBox chartWorld;
        private static Texture2D chart, blot;
        private static Rect chartBounds;
        private static float refreshChart, refreshPaper, stateSince, hoverSince;
        private static int peakServing, paperWounded, recentLosses, hoverRegion = -1, blotFrame = -1;
        private static BattlePaper paperState, blotState;
        private static bool expeditionFighting;
        private static Vector2 blotDirection;

        private static void ResetMapState()
        {
            chartSave = null;
            chartWorld = null;
            refreshChart = refreshPaper = 0;
            peakServing = paperWounded = recentLosses = 0;
            paperState = BattlePaper.Calm;
            expeditionFighting = false;
            stateSince = Time.unscaledTime;
            blotFrame = -1;
            hoverRegion = -1;
            SealTimes.Clear();
            PinMarks.Clear();
        }

        private static bool TrySignal(out Vector2 position)
        {
            position = default;
            if (!Campaign.Enabled || Campaign.Data == null) return false;
            if (SiegeEvents.Confirmed)
            {
                position = SiegeEvents.Target;
                return true;
            }
            int side = Campaign.Save.SignalSide - 1;
            if (!Events.HasSignalLocation || side < 0 || side >= SignalDirections.Length) return false;
            var wall = CorpsOrders.OuterWall(Events.Center);
            Vector2 center = wall == null ? Events.Center : new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            position = center + SignalDirections[side] * (wall == null ? 30 : wall.Half);
            return true;
        }

        private static BattlePaper ObservePaper(CampaignSave save, bool signal)
        {
            if (save == null || Time.unscaledTime < refreshPaper) return paperState;
            refreshPaper = Time.unscaledTime + .25f;
            int serving = Corps.Alive;
            peakServing = Mathf.Max(serving, save.CommandPeak);
            paperWounded = Veterans.Wounded;
            recentLosses = Mathf.Max(0, peakServing - serving);
            expeditionFighting = MissionCombat();
            BattlePaper state;
            if (serving == 0 && peakServing > 0) state = BattlePaper.Lost;
            else if (recentLosses + paperWounded >= Mathf.Max(2, Mathf.CeilToInt(peakServing * .45f))) state = BattlePaper.Torn;
            else if (SiegeEvents.Confirmed || Events.Phase == DefensePhase.Assault || expeditionFighting) state = BattlePaper.Battle;
            else if (signal || Events.IncomingWave > 0) state = BattlePaper.Threat;
            else state = BattlePaper.Calm;
            if (state != paperState)
            {
                paperState = state;
                stateSince = Time.unscaledTime;
                blotFrame = -1;
            }
            return paperState;
        }

        private static bool MissionCombat()
        {
            if (!Campaign.MissionActive) return false;
            foreach (Corps.Member member in Corps.Squad)
            {
                if (member.Actor != null && member.Actor.isAlive() && member.Target != null &&
                    member.Target.isAlive() && Campaign.IsMissionEnemy(member.Target) &&
                    (member.Actor.current_position - member.Target.current_position).sqrMagnitude < 24 * 24) return true;
            }
            return false;
        }

        private static void DrawDesk(BattlePaper state)
        {
            if (!Painting) return;
            var outer = new Rect(0, 0, panel.width, panel.height);
            Tiled(outer, feltGrain);
            var parchment = new Rect(12, 12, outer.width - 24, outer.height - 24);
            Fill(new Rect(parchment.x + 2, parchment.y + 3, parchment.width, parchment.height), CanvasDark);

            Tiled(new Rect(parchment.x + 3, parchment.y + 3, parchment.width - 6, parchment.height - 6), paperGrain);
            for (int i = 3; i < parchment.width - 3; i += 12)
            {
                uint grain = Grain(i, 11);
                int topInset = (int)(grain % 3);
                int bottomInset = (int)((grain >> 5) % 3);
                float run = Mathf.Min(12, parchment.width - 3 - i);
                Fill(new Rect(parchment.x + i, parchment.y + topInset, run, 4 - topInset), Rule);
                Fill(new Rect(parchment.x + i, parchment.yMax - 4, run, 4 - bottomInset), Rule);
            }
            for (int i = 3; i < parchment.height - 3; i += 12)
            {
                uint grain = Grain(19, i);
                float run = Mathf.Min(12, parchment.height - 3 - i);
                Fill(new Rect(parchment.x + grain % 3, parchment.y + i, 4 - grain % 3, run), Rule);
                Fill(new Rect(parchment.xMax - 4, parchment.y + i, 4 - (grain >> 4) % 3, run), Rule);
            }

            if (state == BattlePaper.Torn || state == BattlePaper.Lost)
            {
                Tear(new Vector2(parchment.xMax, parchment.y + parchment.height * .40f), 51, true);
                Tear(new Vector2(parchment.xMax, parchment.y + parchment.height * .73f), 28, true);
                Tear(new Vector2(parchment.x, parchment.y + parchment.height * .57f), 35, false);
            }
            int twitch = state == BattlePaper.Battle || state == BattlePaper.Torn
                ? (Mathf.FloorToInt(Time.unscaledTime * 9) % 3) - 1 : 0;
            Corner(new Vector2(15 + twitch, 15), 1, 1);
            Corner(new Vector2(panel.width - 16 - twitch, 15), -1, 1);
            Corner(new Vector2(15 - twitch, panel.height - 16), 1, -1);
            Corner(new Vector2(panel.width - 16 + twitch, panel.height - 16), -1, -1);
        }

        private static void Corner(Vector2 at, int xdir, int ydir)
        {
            for (int y = 0; y < 16; y++)
            {
                int w = y < 3 ? 16 : y < 8 ? 13 - y : 3;
                float x = xdir > 0 ? at.x : at.x - w + 1;
                Fill(new Rect(x, at.y + y * ydir, w, 1), y == 0 ? Gold : Brass);
            }
            Stroke(at + new Vector2(3 * xdir, 16 * ydir), at + new Vector2(16 * xdir, 3 * ydir), Wash);
        }

        private static void Tear(Vector2 at, int length, bool right)
        {
            for (int y = 0; y < length; y += 2)
            {
                int depth = Mathf.Min(y + 2, length - y) / 2 + (int)(Grain(y, length) % 6);
                float x = right ? at.x - depth : at.x;
                Fill(new Rect(x, at.y + y, depth, 2), CanvasDark);
                Fill(new Rect(right ? x - 1 : x + depth, at.y + y, 1, 2), Wash);
            }
        }

        private static bool mapOwnsPointer;

        private static void DrawLivingMap(Rect rect, CampaignModel data, BattlePaper state, bool signal, Vector2 signalPoint)
        {
            mapOwnsPointer = !mapPointerOcclusion.Contains(Event.current.mousePosition);
            GUI.BeginGroup(rect);
            try
            {
                var map = new Rect(0, 0, rect.width, rect.height);
                if (Painting) UpdateChart(map, signal, signalPoint);
                if (chart != null && Painting) GUI.DrawTexture(map, chart);
                if (data != null)
                {
                    Vector2 from = signal ? Project(map, signalPoint) : Campaign.MissionActive ? Project(map, Campaign.Goal) :
                        new Vector2(map.width, map.height * .55f);
                    if (state != BattlePaper.Calm) DrawBlot(map, state, from);
                    if (state != BattlePaper.Lost)
                    {
                        DrawMarch(map, data, signal, signalPoint);
                        DrawPins(map, data, signal, signalPoint);
                        MapWarningNote(map, state);
                    }
                    else
                    {
                        GUI.Label(new Rect(8, map.height - 58, map.width - 16, 27), "兵团已失联", dangerText);
                        if (Pin(new Rect(8, map.height - 31, 106, 26), "打开撤营档案", "lost", mapOwnsPointer)) OpenSheet(0);
                    }
                }
                MapTicks(map);
                Compass(new Vector2(29, 38));
                DrawScale(map);
            }
            finally { GUI.EndGroup(); }
        }

        private static void MapWarningNote(Rect map, BattlePaper state)
        {
            if (state == BattlePaper.Calm || map.width < 245 || map.height < 152) return;
            string message;
            if (SiegeEvents.Confirmed) message = SiegeEvents.Withdrawing ? "向内城撤防" : "城墙接敌";
            else if (expeditionFighting) message = "墙外交战中";
            else if (Events.Phase == DefensePhase.Assault) message = "兵团接敌";
            else if (Events.IncomingWave > 0) message = "来袭预警";
            else return;
            var rect = new Rect(map.width - 100, 9, 92, 24);
            PaperSlip(rect, true, 1);
            int ink = 2 + Mathf.FloorToInt(Mathf.PingPong(Time.unscaledTime * 7, 4));
            for (int i = 0; i < 7; i++)
                Fill(new Rect(rect.x + 3 + i * 2, rect.y + 22 - i % 2, 2, Mathf.Max(1, ink - i / 2)), Red);
            GUI.Label(new Rect(rect.x + 8, rect.y + 3, 82, 20), message, dangerText);
        }

        private static void DrawScale(Rect map)
        {
            if (chartBounds.width <= 0 || map.height < 100) return;
            int distance = Mathf.Max(1, Mathf.RoundToInt(chartBounds.width * 40 / map.width));
            float y = map.height - 12;
            Fill(new Rect(10, y, 40, 1), SoftInk);
            Fill(new Rect(10, y - 5, 1, 5), SoftInk);
            Fill(new Rect(49, y - 5, 1, 5), SoftInk);
            GUI.Label(new Rect(55, y - 13, 60, 19), distance + " 格", handwritten);
        }

        private static void MapTicks(Rect map)
        {
            if (!Painting) return;
            int w = Mathf.RoundToInt(map.width), h = Mathf.RoundToInt(map.height);
            Fill(new Rect(0, 0, w, 1), Rule);
            Fill(new Rect(0, h - 1, w, 1), Rule);
            for (int x = 24; x < w - 16; x += 35)
            {
                int height = (x - 24) % 70 == 0 ? 6 : 3;
                Fill(new Rect(x, 1, 1, height), Rule);
                Fill(new Rect(x, h - height - 2, 1, height), Rule);
            }
        }

        private static void Compass(Vector2 at)
        {
            if (Painting)
            {
                Dot(at, 14, Rule);
                Dot(at, 13, CardPaper);
                Stroke(at + new Vector2(-10, 0), at + new Vector2(10, 0), Wash);
                Stroke(at + new Vector2(0, 10), at + new Vector2(0, -10), Wash);
                for (int i = 0; i <= 11; i++)
                    Fill(new Rect(at.x - i / 4, at.y - 11 + i, i / 4 + 1, 1), Ink);
                Stroke(at + new Vector2(0, -11), at + new Vector2(3, 1), Brass);
            }
            GUI.Label(new Rect(at.x - 7, at.y - 34, 19, 18), "北", mapText);
        }

        private static void DrawMarch(Rect map, CampaignModel data, bool signal, Vector2 signalPoint)
        {
            if (!Painting) return;
            var save = Campaign.Save;
            Vector2 home = Project(map, Campaign.Home);
            if (Campaign.MissionActive && RegionAvailable(data.MissionRegion))
            {
                Vector2 goal = Project(map, Campaign.Goal);
                Stroke(home, goal, SoftInk, 1, true);
                if (expeditionFighting) Burst(goal, Red);
            }
            if (signal)
            {
                Vector2 dangerPoint = Project(map, signalPoint);
                if (SiegeEvents.Confirmed || Events.Phase == DefensePhase.Assault) Burst(dangerPoint, Red);
                else
                {
                    Vector2 center = Project(map, save.WallRadius < 24 ? Campaign.Home : new Vector2(save.WallX, save.WallY));
                    Stroke(dangerPoint, dangerPoint + (dangerPoint - center).normalized * 34, Red, 2, true);
                }
            }

            if (ScenarioGates.Available)
            {
                for (int i = 0; i < WallNames.Length; i++)
                {
                    Vector2 gate = Project(map, ScenarioGates.Gate(save, i));
                    Color32 color = i < SiegeEvents.FrontRing ? Red : (save.OpenGates & (1 << i)) != 0 ? Brass : SoftInk;
                    Fill(new Rect(gate.x - 3, gate.y - 2, 7, 5), color);
                    if (map.width >= 300)
                        GUI.Label(new Rect(gate.x + 5, gate.y - 5, 57, 17), WallNames[i], mapText);
                }
            }

            foreach (Corps.Member member in Corps.Squad)
            {
                var actor = member.Actor;
                if (actor == null || actor.id != member.Id || !actor.isAlive() || !Titans.IsScout(actor)) continue;
                var world = actor.current_position;
                if (!chartBounds.Contains(world)) continue;
                Vector2 flag = Project(map, world);
                Color32 color = BranchInk(HumanRoles.Of(actor));
                Fill(new Rect(flag.x - 2, flag.y - 4, 1, 8), Ink);
                Fill(new Rect(flag.x - 1, flag.y - 4, 5, 1), color);
                Fill(new Rect(flag.x - 1, flag.y - 3, 4, 1), color);
                Fill(new Rect(flag.x - 1, flag.y - 2, 2, 1), color);
                if (member.Target != null && member.Target.isAlive() &&
                    (world - member.Target.current_position).sqrMagnitude < 24 * 24)
                    Dot(flag + new Vector2(4, 3), 1, Red);
            }
        }

        private static void Burst(Vector2 at, Color tint)
        {
            if (!Painting) return;
            int pulse = Mathf.FloorToInt(Time.unscaledTime * 7) % 3;
            for (int i = 0; i < 9; i++)
            {
                float angle = i * (2 * Mathf.PI / 9);
                var ray = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Stroke(at + ray * (12 + i % 2), at + ray * (20 + (i % 3) * 2 + pulse), tint);
            }
        }

        private static void DrawPins(Rect map, CampaignModel data, bool signal, Vector2 signalPoint)
        {
            Vector2 home = Project(map, Campaign.Home);
            Vector2 warning = signal ? Project(map, signalPoint) : new Vector2(-500, -500);
            if (signal)
            {
                var hitBox = new Rect(warning.x - 10, warning.y - 10, 21, 21);
                Dot(warning + Vector2.one, 9, Wash);
                Dot(warning, 9, Red);
                Dot(warning, 6, AlertPaper);
                GUI.Label(hitBox, "!", mapKey);
                if (Click(hitBox, mapOwnsPointer))
                {
                    Events.FocusSignal();
                    OpenSheet(5);
                }
            }
            var camp = new Rect(home.x - 10, home.y - 10, 21, 21);
            BrassPin(home, PinMarks.Contains("camp"));
            if (map.width >= 300) GUI.Label(new Rect(home.x + 10, home.y - 9, 55, 19), "营地", mapText);
            if (Click(camp, mapOwnsPointer))
            {
                MarkPin("camp");
                Campaign.Focus(false);
                OpenSheet(0);
            }

            PlaceMarkers(map, home, warning);
            int hovered = -1;
            for (int i = 0; i < CampaignModel.RegionCount; i++)
            {
                Vector2 marker = Markers[i];
                var rect = new Rect(marker.x - 12, marker.y - 12, 25, 25);
                bool over = mapOwnsPointer && Hover(rect);
                if (over) hovered = i;
                int level = RegionAvailable(i) ? data.Regions[i] : 0;
                Vector2 raw = RegionPoint(map, i);
                if ((raw - marker).sqrMagnitude > 9) Stroke(raw, marker, Wash, 1, true);
                bool chosen = i == region && page == 4 && dockOpen;
                DrawRegionMark(marker, i, level, RegionAvailable(i), chosen, over &&
                    (hoverRegion == i && Time.unscaledTime - hoverSince > .034f));
                if (Click(rect, mapOwnsPointer))
                {
                    if (region != i) sheetScroll[4] = Vector2.zero;
                    region = i;
                    OpenSheet(4);
                }
            }
            if (Painting) DrawRegionCaptions(map, home, warning, hovered);
            if (hoverRegion != hovered)
            {
                hoverRegion = hovered;
                hoverSince = Time.unscaledTime;
            }
        }

        private static string[] CreateRegionCaptions()
        {
            var names = new string[CampaignModel.RegionCount];
            for (int i = 0; i < names.Length; i++) names[i] = CampaignModel.RegionName(i);
            return names;
        }

        private static void DrawRegionCaptions(Rect map, Vector2 home, Vector2 warning, int hovered)
        {
            System.Array.Clear(LabelBounds, 0, LabelBounds.Length);
            int chosen = page == 4 && dockOpen ? region : -1;
            if (chosen >= 0) PlaceCaption(map, chosen, home, warning, true);
            if (hovered >= 0 && hovered != chosen) PlaceCaption(map, hovered, home, warning, true);
            if (map.width < 350) return;
            for (int i = 0; i < Markers.Length; i++)
                if (i != chosen && i != hovered) PlaceCaption(map, i, home, warning, false);
        }

        private static void PlaceCaption(Rect map, int index, Vector2 home, Vector2 warning, bool featured)
        {
            if (!featured && !RegionAvailable(index)) return;
            Vector2 pin = Markers[index];
            foreach (Vector2 offset in LabelOffsets)
            {
                Vector2 at = pin + offset;
                var labelRect = new Rect(Mathf.Floor(at.x), Mathf.Floor(at.y), 76, 19);
                if (labelRect.x < 4 || labelRect.y < 7 || labelRect.xMax > map.xMax - 4 ||
                    labelRect.yMax > map.yMax - 23 || CaptionConflicts(labelRect, index, home, warning)) continue;
                LabelBounds[index] = labelRect;
                float nearX = Mathf.Clamp(pin.x, labelRect.xMin, labelRect.xMax);
                float nearY = Mathf.Clamp(pin.y, labelRect.yMin, labelRect.yMax);
                Vector2 to = new Vector2(nearX, nearY) - pin;
                if (to.sqrMagnitude > 14 * 14) Stroke(pin + to.normalized * 11, pin + to, Wash);
                float nameWidth = Mathf.Min(labelRect.width, RegionCaptions[index].Length * 14);
                Fill(new Rect(labelRect.x - 1, labelRect.y + 3, nameWidth + 2, 14), CardPaper);
                if (featured) Fill(new Rect(labelRect.x, labelRect.yMax - 2, nameWidth, 1), Brass);
                GUI.Label(labelRect, RegionCaptions[index], routeName);
                return;
            }
        }

        private static bool CaptionConflicts(Rect caption, int index, Vector2 home, Vector2 warning)
        {
            if (caption.Overlaps(new Rect(home.x - 9, home.y - 10, 52, 23)) ||
                caption.Overlaps(new Rect(warning.x - 12, warning.y - 12, 24, 24))) return true;
            for (int j = 0; j < Markers.Length; j++)
            {
                if (j != index && caption.Overlaps(new Rect(Markers[j].x - 11, Markers[j].y - 11, 22, 22))) return true;
                if (LabelBounds[j].width > 0 && caption.Overlaps(LabelBounds[j])) return true;
            }
            return false;
        }

        private static void PlaceMarkers(Rect map, Vector2 home, Vector2 warning)
        {
            for (int i = 0; i < CampaignModel.RegionCount; i++)
            {
                Vector2 raw = RegionPoint(map, i);
                Vector2 point = raw;
                for (int n = 0; n < 20; n++)
                {
                    if (n > 0)
                    {
                        float turn = n * 2.399963f;
                        point = raw + new Vector2(Mathf.Cos(turn), Mathf.Sin(turn)) * (12 + n * 4);
                    }
                    point.x = Mathf.Clamp(point.x, 14, map.width - 14);
                    point.y = Mathf.Clamp(point.y, 14, map.height - 38);
                    if ((point - home).sqrMagnitude < 28 * 28 || (point - warning).sqrMagnitude < 28 * 28) continue;
                    bool clear = true;
                    for (int j = 0; j < i; j++)
                        if ((point - Markers[j]).sqrMagnitude < (map.width >= 330 ? 39 * 39 : 25 * 25))
                        { clear = false; break; }
                    if (clear) break;
                }
                Markers[i] = point;
            }
        }

        private static Vector2 RegionPoint(Rect map, int index)
        {
            var save = Campaign.Save;
            if (RegionAvailable(index)) return Project(map, new Vector2(save.RegionX[index], save.RegionY[index]));
            float angle = index * Mathf.PI / 4 + Mathf.PI / 8;
            return map.center + new Vector2(Mathf.Cos(angle) * map.width * .415f, Mathf.Sin(angle) * map.height * .36f);
        }

        private static void DrawRegionMark(Vector2 p, int index, int level, bool available, bool selected, bool hover)
        {
            if (!Painting) return;
            Color32 edge = available ? SoftInk : Wash;
            if (hover || selected)
            {
                Dot(p, 13, selected ? Brass : Wash);
                Dot(p, 12, PaperTone);
            }
            Dot(p, 10, edge);
            Dot(p, 9, level == 0 ? PaperTone : CardPaper);
            if (level > 0)
                for (int dy = -5; dy <= 5; dy += 5)
                {
                    Stroke(p + new Vector2(-7, dy + 2), p + new Vector2(-4, dy), Rule);
                    Stroke(p + new Vector2(4, dy), p + new Vector2(7, dy - 2), Rule);
                }
            else
            {
                Stroke(p + new Vector2(-6, 12), p + new Vector2(-2, 11), Rule);
                Stroke(p + new Vector2(2, 11), p + new Vector2(7, 12), Rule);
            }
            if (level >= 3)
            {
                Fill(new Rect(p.x + 5, p.y + 5, 9, 9), Brass);
                Outline(new Rect(p.x + 5, p.y + 5, 9, 9), SoftInk);
                Fill(new Rect(p.x + 7, p.y + 7, 5, 1), Gold);
                Fill(new Rect(p.x + 8, p.y + 9, 3, 2), Ink);
            }
            GUI.Label(new Rect(p.x - 9, p.y - 9, 19, 19), RegionNumbers[index], mapKey);
        }

        private static Vector2 Project(Rect map, Vector2 world)
        {
            return new Vector2(map.x + Mathf.InverseLerp(chartBounds.xMin, chartBounds.xMax, world.x) * map.width,
                map.yMax - Mathf.InverseLerp(chartBounds.yMin, chartBounds.yMax, world.y) * map.height);
        }

        private static Rect ChartBounds(Rect map, bool signal, Vector2 threat)
        {
            var save = Campaign.Save;
            Vector2 center;
            Vector2 span;
            if (!Campaign.Enabled || save == null)
            {
                center = new Vector2(MapBox.width * .5f, MapBox.height * .5f);
                span = Vector2.one * Mathf.Max(40, Mathf.Max(MapBox.width, MapBox.height) * .60f);
            }
            else
            {
                center = Campaign.Home;
                float initial = 35;
                if (save.WallRadius >= 24)
                {
                    initial = save.WallRadius + WallPlan.District(save.WallRadius);
                    Vector2 wallCenter = new Vector2(save.WallX, save.WallY);
                    initial += Mathf.Max(Mathf.Abs(center.x - wallCenter.x), Mathf.Abs(center.y - wallCenter.y));
                }
                span = Vector2.one * initial;
                for (int i = 0; i < CampaignModel.RegionCount; i++)
                    if (RegionAvailable(i)) span = Vector2.Max(span, new Vector2(Mathf.Abs(save.RegionX[i] - center.x),
                        Mathf.Abs(save.RegionY[i] - center.y)));
                if (signal) span = Vector2.Max(span, new Vector2(Mathf.Abs(threat.x - center.x), Mathf.Abs(threat.y - center.y)));
                span *= 1.18f;
            }
            float ratio = Mathf.Max(.18f, map.width / map.height);
            span.x = Mathf.Max(span.x, span.y * ratio);
            span.y = Mathf.Max(span.y, span.x / ratio);
            return new Rect(center - span, span * 2);
        }

        private static Texture2D ChartTexture(int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.hideFlags = HideFlags.HideAndDontSave;
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        private static void UpdateChart(Rect map, bool signal, Vector2 threat)
        {
            var save = Campaign.Enabled ? Campaign.Save : null;
            Rect bounds = ChartBounds(map, signal, threat);
            int width = Mathf.Clamp(Mathf.RoundToInt(map.width), 1, 1120);
            int height = Mathf.Clamp(Mathf.RoundToInt(map.height), 1, 800);
            bool resized = chart == null || chartWidth != width || chartHeight != height;
            if (!resized && chartSave == save && chartWorld == World.world && Time.unscaledTime < refreshChart &&
                (chartBounds == bounds || Time.unscaledTime < refreshChart - 2.3f)) return;
            if (resized)
            {
                if (chart != null) Object.Destroy(chart);
                chart = ChartTexture(width, height);
                chartPixels = new Color32[width * height];
                chartWidth = width;
                chartHeight = height;
            }
            chartSave = save;
            chartWorld = World.world;
            chartBounds = bounds;
            refreshChart = Time.unscaledTime + 2.5f;

            SampleTerrain(bounds, save);
            EngraveTerrain();
            SketchTerrain(bounds);
            chart.SetPixels32(chartPixels);
            chart.Apply(false);
        }

        private static void SampleTerrain(Rect bounds, CampaignSave save)
        {
            int outer = save == null ? 0 : save.WallRadius;
            int middle = WallPlan.Radius(outer, 1), inner = WallPlan.Radius(outer, 2);
            int limit = outer + WallPlan.District(outer);
            for (int y = 0; y < TerrainRows; y++)
            for (int x = 0; x < TerrainColumns; x++)
            {
                int wx = Mathf.FloorToInt(bounds.xMin + (x + .5f) * bounds.width / TerrainColumns);
                int wy = Mathf.FloorToInt(bounds.yMin + (y + .5f) * bounds.height / TerrainRows);
                var tile = World.world.GetTile(wx, wy);
                int i = x + y * TerrainColumns;
                Terrain[i] = (byte)SurfaceAt(tile);
                int district = 0;
                if (outer >= 24)
                {
                    int dx = wx - save.WallX, dy = wy - save.WallY;
                    if (Mathf.Abs(dx) <= limit && Mathf.Abs(dy) <= limit)
                    {
                        if (WallPlan.Inside(dx, dy, inner)) district = 3;
                        else if (WallPlan.Inside(dx, dy, middle)) district = 2;
                        else if (WallPlan.Inside(dx, dy, outer)) district = 1;
                    }
                }
                Districts[i] = (byte)district;
            }
        }

        private static Surface SurfaceAt(WorldTile tile)
        {
            if (tile == null || tile.Type == null) return Surface.Water;
            if (Walls.Custom(tile)) return Surface.Wall;
            if (tile.Type.lava) return Surface.Lava;
            if (tile.is_liquid) return Surface.Water;
            if (tile.Type.block) return Surface.Ridge;
            if (tile.Type == TileLibrary.soil_high || tile.top_type == TopTileLibrary.grass_high)
                return Surface.Hills;
            return Surface.Open;
        }

        private static float Field(byte[] grid, float x, float y, int threshold, bool surface = false)
        {
            int ix = Mathf.Clamp(Mathf.FloorToInt(x), 0, TerrainColumns - 2);
            int iy = Mathf.Clamp(Mathf.FloorToInt(y), 0, TerrainRows - 2);
            float tx = Mathf.Clamp01(x - ix), ty = Mathf.Clamp01(y - iy);
            int i = ix + iy * TerrainColumns;
            int j = i + TerrainColumns;
            float a = surface ? (grid[i] == threshold ? 1 : 0) : (grid[i] >= threshold ? 1 : 0);
            float b = surface ? (grid[i + 1] == threshold ? 1 : 0) : (grid[i + 1] >= threshold ? 1 : 0);
            float c = surface ? (grid[j] == threshold ? 1 : 0) : (grid[j] >= threshold ? 1 : 0);
            float d = surface ? (grid[j + 1] == threshold ? 1 : 0) : (grid[j + 1] >= threshold ? 1 : 0);
            return Mathf.Lerp(Mathf.Lerp(a, b, tx), Mathf.Lerp(c, d, tx), ty);
        }

        private static void EngraveTerrain()
        {
            float dx = (TerrainColumns - 1f) / Mathf.Max(1, chartWidth - 1);
            float dy = (TerrainRows - 1f) / Mathf.Max(1, chartHeight - 1);
            for (int y = 0; y < chartHeight; y++)
            for (int x = 0; x < chartWidth; x++)
            {
                float gx = x * dx, gy = y * dy;
                int point = Mathf.RoundToInt(gx) + Mathf.RoundToInt(gy) * TerrainColumns;
                Surface ground = (Surface)Terrain[point];
                int edge = Mathf.Min(Mathf.Min(x, chartWidth - 1 - x), Mathf.Min(y, chartHeight - 1 - y));
                uint grain = Grain(x, y);
                Color32 shade = edge < 8 && grain % 71 == 0 ? Rule :
                    (grain % 173 == 0 || y % 13 == 0 && x % 29 < 4 && grain % 13 < 3 ? PaperTone : CardPaper);

                int gridX = Mathf.FloorToInt(gx), gridY = Mathf.FloorToInt(gy);
                int nw = Mathf.Min(gridX, TerrainColumns - 2) + Mathf.Min(gridY, TerrainRows - 2) * TerrainColumns;
                bool shore = Mixed(Terrain, nw, (byte)Surface.Water);
                float water = shore ? Field(Terrain, gx, gy, (int)Surface.Water, true) : ground == Surface.Water ? 1 : 0;
                if (shore && (water > .36f && water < .64f || InkCrosses(Terrain, gx, gy, dx, dy,
                    (int)Surface.Water, true, water)))
                    shade = water < .52f ? SoftInk : Wash;
                else if (water >= .55f)
                {
                    shade = PaperTone;
                    int row = y / 19;
                    int wave = x + row * 23;
                    int phase = wave % 68;
                    uint pattern = Grain(wave / 68, row);
                    int crest = phase < 5 || phase > 17 ? 1 : 0;
                    if (y % 19 == crest && phase < 20 && pattern % 3 != 0)
                        shade = Rule;
                    else if (shore && water < .88f && (x + y) % 3 != 0) shade = Rule;
                }
                else if (ground == Surface.Ridge || ground == Surface.Hills)
                {
                    int pace = ground == Surface.Ridge ? 9 : 18;
                    int hatch = y / 24;
                    if ((x + y * 2) % pace == 0 && (y + x / 4) % 23 < 12 &&
                        Grain((x + y * 2) / pace, hatch) % 5 != 0) shade = Rule;
                }
                else if (ground == Surface.Lava && (x + y * 2) % 5 == 0) shade = Red;

                byte zone = Districts[point];
                if (Districts[nw] != Districts[nw + 1] || Districts[nw] != Districts[nw + TerrainColumns] ||
                    Districts[nw] != Districts[nw + TerrainColumns + 1])
                {
                    int line = System.Math.Max(Districts[nw], System.Math.Max(Districts[nw + 1],
                        System.Math.Max(Districts[nw + TerrainColumns], Districts[nw + TerrainColumns + 1])));
                    if (line > 0)
                    {
                        float cross = Field(Districts, gx, gy, line);
                        if (cross >= .36f && cross <= .62f || InkCrosses(Districts, gx, gy, dx, dy, line, false, cross))
                            shade = zone == 0 ? SoftInk : Ink;
                        else if (cross > .64f && cross < .89f && (x + y) % 4 == 0)
                            shade = Brass;
                    }
                }
                else if (zone > 0 && (x + y) % 11 == 0 && grain % 8 == 0) shade = Brass;
                if (ground == Surface.Wall && (x + y) % 5 == 0 && SamePigment(shade, CardPaper))
                    shade = Brass;
                chartPixels[x + y * chartWidth] = shade;
            }
        }

        private static bool InkCrosses(byte[] field, float x, float y, float stepX, float stepY,
            int threshold, bool surface, float sample)
        {
            bool above = sample >= .5f;
            return (Field(field, x + stepX, y, threshold, surface) >= .5f) != above ||
                (Field(field, x, y + stepY, threshold, surface) >= .5f) != above;
        }

        private static bool Mixed(byte[] grid, int index, byte category)
        {
            bool startsWater = grid[index] == category;
            return (grid[index + 1] == category) != startsWater ||
                (grid[index + TerrainColumns] == category) != startsWater ||
                (grid[index + TerrainColumns + 1] == category) != startsWater;
        }

        private static void SketchTerrain(Rect bounds)
        {
            const int spacing = 25;
            for (int y = 14; y < chartHeight - 15; y += spacing)
            for (int x = 14; x < chartWidth - 15; x += spacing)
            {
                uint seed = Grain(x, y);
                int sx = x + (int)(seed % 9) - 4;
                int sy = y + (int)((seed >> 8) % 9) - 4;
                var tile = World.world.GetTile(Mathf.FloorToInt(bounds.xMin + sx * bounds.width / chartWidth),
                    Mathf.FloorToInt(bounds.yMin + sy * bounds.height / chartHeight));
                Surface ground = SurfaceAt(tile);
                if (ground == Surface.Water || ground == Surface.Lava || ground == Surface.Wall) continue;
                var structure = tile.building == null ? null :
                    AssetManager.buildings.get(((BuildingData)tile.building.getData()).asset_id);
                if (structure?.city_building == true) EngraveHouse(sx, sy);
                else if (ground == Surface.Ridge)
                {
                    EngravePeak(sx - 5, sy - 2, 5);
                    EngravePeak(sx + 2, sy, 8);
                    if (seed % 2 == 0) EngravePeak(sx + 7, sy - 3, 4);
                }
                else if (structure?.flora == true)
                {
                    EngraveTree(sx - 3, sy, 6);
                    EngraveTree(sx + 4, sy - 2, 5);
                }
                else if (ground == Surface.Hills && seed % 3 == 0)
                    EngravePeak(sx, sy, 4);
            }
        }

        private static void EngravePeak(int x, int y, int height)
        {
            for (int row = 0; row < height; row++)
            {
                Plot(x - row, y + height - row, SoftInk);
                Plot(x + row, y + height - row, Ink);
                if (row > 2 && row % 2 == 0)
                    for (int ray = 1; ray < row / 2; ray++) Plot(x + row - ray, y + height - row - ray, Wash);
            }
        }

        private static void EngraveTree(int x, int y, int height)
        {
            Plot(x, y, SoftInk);
            Plot(x, y + 1, SoftInk);
            for (int row = 2; row <= height; row++)
            {
                int spread = (height - row) / 2;
                Plot(x - spread, y + row, Canvas);
                Plot(x + spread, y + row, SoftInk);
                if (row % 2 == 0) Plot(x, y + row, Canvas);
            }
        }

        private static void EngraveHouse(int x, int y)
        {
            for (int column = -3; column <= 3; column++) Plot(x + column, y, Ink);
            for (int row = 1; row <= 4; row++)
            {
                Plot(x - 3, y + row, SoftInk);
                Plot(x + 3, y + row, Ink);
                Plot(x - 4 + row, y + 3 + row, Ink);
                Plot(x + 4 - row, y + 3 + row, SoftInk);
            }
            Plot(x, y + 1, Ink);
            Plot(x, y + 2, Ink);
        }

        private static bool SamePigment(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b;

        private static void Plot(int x, int y, Color32 pigment)
        {
            if (x < 0 || y < 0 || x >= chartWidth || y >= chartHeight) return;
            int index = x + y * chartWidth;
            if (!SamePigment(chartPixels[index], Ink)) chartPixels[index] = pigment;
        }

        private static void DrawBlot(Rect map, BattlePaper state, Vector2 from)
        {
            if (!Painting) return;
            int frame = Mathf.FloorToInt((Time.unscaledTime - stateSince) * 7);
            bool lost = state == BattlePaper.Lost;
            frame = lost ? Mathf.Clamp(frame, 0, 17) : Mathf.Max(0, frame) % 8;
            Vector2 direction = new Vector2(from.x / map.width - .5f, from.y / map.height - .5f);
            if (direction.sqrMagnitude < .025f) direction = new Vector2(1, 0);
            direction = direction.normalized;
            if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.y)) direction = new Vector2(Mathf.Sign(direction.x), 0);
            else direction = new Vector2(0, Mathf.Sign(direction.y));
            if (blot == null) blot = ChartTexture(112, 80);

            if (blotFrame != frame || blotState != state || blotDirection != direction)
            {
                blotFrame = frame;
                blotState = state;
                blotDirection = direction;
                for (int y = 0; y < 80; y++)
                for (int x = 0; x < 112; x++)
                {
                    float nx = (x + .5f) / 112 - .5f, ny = .5f - (y + .5f) / 80;

                    uint grain = Grain(x / 3, y / 3);
                    float ripple = (grain % 31) * .0018f;
                    Color32 dot = default;
                    if (lost)
                    {
                        float r = Mathf.Sqrt(nx * nx + ny * ny);
                        float extent = .035f + frame * .042f + ripple;
                        if (r < extent) dot = r + .025f < extent ? CanvasDark : Ink;
                    }
                    else
                    {
                        float distance = .5f - (nx * direction.x + ny * direction.y);
                        float across = Mathf.Abs(nx * direction.y - ny * direction.x);
                        float reach = .043f + frame * .004f + (state >= BattlePaper.Battle ? .047f : 0) + ripple - across * .12f;
                        if (distance < reach)
                            dot = distance < reach * .29f ? (state == BattlePaper.Threat ? Wash : AlertInk) :
                                distance < reach * .62f ? (state == BattlePaper.Threat ? Rule : Red) : AlertPaper;
                    }
                    BlotPixels[x + y * 112] = dot;
                }
                blot.SetPixels32(BlotPixels);
                blot.Apply(false);
            }
            GUI.DrawTexture(map, blot);
            if (lost) Outline(new Rect(3, 3, map.width - 6, map.height - 6), Brass);
        }
    }
}
