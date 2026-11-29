using UnityEngine;

namespace AotWings
{
    internal static partial class CampaignHud
    {
        internal static bool Visible;

        private static readonly Color32 Felt = new Color32(26, 38, 32, 255);
        private static readonly Color32 Canvas = new Color32(39, 56, 47, 255);
        private static readonly Color32 CanvasDark = new Color32(28, 43, 36, 255);
        private static readonly Color32 CanvasMuted = new Color32(189, 199, 176, 255);
        private static readonly Color32 Brass = new Color32(179, 152, 99, 255);
        private static readonly Color32 Gold = new Color32(235, 212, 159, 255);
        private static readonly Color32 PaperTone = new Color32(223, 205, 163, 255);
        private static readonly Color32 CardPaper = new Color32(239, 222, 185, 255);
        private static readonly Color32 Ink = new Color32(48, 43, 32, 255);
        private static readonly Color32 SoftInk = new Color32(81, 70, 49, 255);
        private static readonly Color32 Rule = new Color32(166, 143, 101, 255);
        private static readonly Color32 Red = new Color32(117, 48, 42, 255);
        private static readonly Color32 AlertPaper = new Color32(225, 184, 161, 255);
        private static readonly Color32 AlertInk = new Color32(91, 34, 30, 255);
        private static readonly Color32 Wash = new Color32(138, 123, 94, 255);

        private static readonly string[] Pages = { "总览", "建设", "研究", "兵团", "远征" };
        private static readonly string[] Stages = { "守护营地", "发展文明", "据点经营", "失地夺还" };
        private static readonly string[] Supplies = { "粮食", "建材", "燃气", "刀刃", "情报", "训练物资" };
        private static readonly string[] Stances = { "保守", "均衡", "进取" };
        private static readonly string[] RegionStates = { "待调查", "已调查", "已清剿", "已建据点" };
        private static readonly string[] BranchDuties = { "墙外调查", "三墙驻防", "城内警备" };
        private static readonly string[] FacilityDetails = { "粮食产出", "建材与刀刃", "燃气产出", "训练与研究", "伤员恢复" };
        private static readonly string[] TechDetails = {
            "每级提高士兵斩击伤害 8%。", "每级提高驻屯兵攻击 12%、生命 40。", "每级降低远征成本 10%。"
        };

        private static Rect panel;
        private static CampaignSave boundSave;
        private static bool positioned;
        private static int page, region = -1, rosterFilter;
        private static float viewStarted, ribbonStarted;
        private static bool dockOpen;
        private static Rect mapPointerOcclusion;
        private static readonly Vector2[] sheetScroll = new Vector2[8];
        private static GUIStyle window, title, label, small, heading, numerals, handwritten, hit;
        private static GUIStyle stampText, mutedStamp, pinText, tabText, mapText, mapKey, dangerText;

        internal static bool ContainsMouse(Vector2 pointer) => Visible && positioned && panel.Contains(pointer);

        internal static void Draw(float width, float height, Font font)
        {
            if (!Visible) return;
            Styles(font);
            float bottom = Mathf.Min(156, height * .18f);
            float w = Mathf.Min(1120, width - 16), h = Mathf.Min(800, height - bottom - 16);
            if (w < 294 || h < 236) { positioned = false; return; }
            if (!positioned)
            {
                panel = new Rect((width - w) * .5f, 20, w, h);
                positioned = true;
            }
            panel.width = w;
            panel.height = h;
            panel.x = Mathf.Clamp(panel.x, 0, width - w);
            panel.y = Mathf.Clamp(panel.y, 0, height - h - bottom);
            var color = GUI.color;
            var content = GUI.contentColor;
            var background = GUI.backgroundColor;
            try
            {
                GUI.color = GUI.contentColor = GUI.backgroundColor = Color.white;
                panel = GUI.Window(713209, panel, Window, "", window);
            }
            finally
            {
                GUI.color = color;
                GUI.contentColor = content;
                GUI.backgroundColor = background;
            }
        }

        private static void OpenSheet(int next, bool open = true)
        {
            if (next != page || dockOpen != open) viewStarted = Time.unscaledTime;
            if (next != page) ribbonStarted = Time.unscaledTime;
            page = next;
            dockOpen = open;
        }

        private static void Window(int id)
        {
            CampaignModel data = Campaign.Enabled ? Campaign.Data : null;
            var save = data == null ? null : Campaign.Save;
            if (boundSave != save)
            {
                boundSave = save;
                region = -1;
                rosterFilter = 0;
                ResetMapState();
                System.Array.Clear(sheetScroll, 0, sheetScroll.Length);
                OpenSheet(0, false);
            }

            bool signal = TrySignal(out Vector2 signalPoint);
            BattlePaper state = ObservePaper(save, signal);
            DrawDesk(state);
            float foot = panel.height - 51;
            bool compact = panel.width < 768;
            float paperLeft = compact ? 76 : 94;
            float sheetW = compact ? Mathf.Min(324, panel.width - paperLeft - 19) : Mathf.Min(308, panel.width * .29f);
            var map = new Rect(paperLeft, 75, panel.width - paperLeft - 23, foot - 83);
            int sheet = data == null ? 7 : page;
            bool showSheet = (data == null || dockOpen) && (sheet != 4 || region >= 0 || Campaign.MissionActive);
            bool shortSheet = sheet == 7 || sheet == 5 || sheet == 6;
            if (showSheet && !shortSheet && !compact) map.width -= sheetW + 10;
            float sheetH = foot - 88;
            if (compact && !shortSheet) sheetH = Mathf.Min(sheetH, Mathf.Max(99, map.height * .67f));
            if (shortSheet || sheet == 4) sheetH = Mathf.Min(sheetH, SheetHeight(sheet) + 28);
            float sheetY = shortSheet ? 82 : compact ? foot - sheetH - 8 : 81;
            var sheetRect = new Rect(panel.width - sheetW - 23, sheetY, sheetW, sheetH);
            mapPointerOcclusion = showSheet && (shortSheet || compact) ? sheetRect : Rect.zero;
            DrawLivingMap(map, data, state, signal, signalPoint);
            if (showSheet && shortSheet)
                Fill(new Rect(sheetRect.x - 2, sheetRect.y + 3, sheetRect.width + 3, sheetRect.height), Wash);
            DrawTop(data, state);
            DrawRibbons(compact, data != null);
            DrawBottom(foot, data);
            if (showSheet) DrawSheet(sheetRect, sheet, data);

            GUI.DragWindow(new Rect(17, 18, Mathf.Max(0, panel.width - 167), 54));
        }

        private static void DrawTop(CampaignModel data, BattlePaper state)
        {
            Fill(new Rect(16, 15, panel.width - 32, 49), CanvasDark);
            Fill(new Rect(19, 64, panel.width - 38, 1), Brass);
            Insignia(new Vector2(48, 37));
            GUI.Label(new Rect(76, 20, Mathf.Min(panel.width - 206, 216), 38), "战役指挥",
                panel.width < 386 ? compactTitle : title);
            if (data != null && panel.width >= 935)
            {
                float left = panel.width * .42f;
                float slot = (panel.width - left - 148) / 3;
                LedgerStat(left, slot, "兵团", Corps.Alive + "/" + CorpsRecruitment.Capacity);
                LedgerStat(left + slot, slot, "据点", data.EffectiveOutposts.ToString());
                LedgerStat(left + slot * 2, slot, "伤员", paperWounded.ToString());
            }
            bool alert = state >= BattlePaper.Threat;
            if (data != null && HeaderSeal(new Rect(panel.width - 134, 24, 77, 30), "城防警报", alert))
                OpenSheet(5, !dockOpen || page != 5);
            if (HeaderSeal(new Rect(panel.width - 48, 24, 26, 30), "×", false)) Visible = false;
        }

        private static void DrawRibbons(bool compact, bool begun)
        {
            float width = compact ? 55 : 69;
            float step = Mathf.Min(48, (panel.height - 132) / 5f);
            for (int i = 0; i < Pages.Length; i++)
                if (Ribbon(new Rect(18, 91 + i * step, width, Mathf.Min(27, step - 6)), Pages[i], page == i, begun,
                    Time.unscaledTime - ribbonStarted < .055f))
                    OpenSheet(i, (!dockOpen || page != i) && (i != 4 || region >= 0 || Campaign.MissionActive));
        }

        private static void DrawBottom(float y, CampaignModel data)
        {
            Fill(new Rect(20, y + 3, panel.width - 40, 1), Rule);
            string status = Campaign.Status;
            if (data != null && status == "建立聚居地后自动开始发展。")
                status = "营地已建立 · 点击地图标注查看远征地区";
            if (SiegeEvents.Enabled) status = SiegeEvents.Report;
            GUI.Label(new Rect(23, y + 11, panel.width - 145, 23), status ?? "", small);
            if (data != null && Pin(new Rect(panel.width - 116, y + 5, 89, 25), "自动指挥", "director"))
                OpenSheet(6, !dockOpen || page != 6);
        }

        private static void DrawSheet(Rect rect, int sheet, CampaignModel data)
        {
            int step = Mathf.Min(4, Mathf.FloorToInt((Time.unscaledTime - viewStarted) * 30));
            rect.x += (4 - Mathf.Max(0, step)) * 3;
            PaperSlip(rect, sheet == 5, sheet == 5 ? -1 : 0);
            if (sheet == 0)
            {
                BrassPin(new Vector2(rect.x + 9, rect.yMax - 9), false);
                BrassPin(new Vector2(rect.xMax - 9, rect.yMax - 9), false);
            }
            BrassPin(new Vector2(rect.x + 13, rect.y + 10), false);
            BrassPin(new Vector2(rect.xMax - 12, rect.y + 10), false);
            if (sheet != 7 && Seal(new Rect(rect.xMax - 34, rect.y + 16, 24, 24), "×", "sheet-close", true, false, true))
            {
                // This leaves the map and its pins available on both layouts.
                OpenSheet(page, false);
                return;
            }
            var viewport = new Rect(rect.x + 8, rect.y + 18, rect.width - 16, rect.height - 28);
            float w = viewport.width - 10;
            float contents = SheetHeight(sheet);
            float scrollMax = Mathf.Max(0, contents - viewport.height);
            float scroll = Mathf.Clamp(sheetScroll[sheet].y, 0, scrollMax);
            Event current = Event.current;
            if (current.type == EventType.ScrollWheel && rect.Contains(current.mousePosition))
            {
                if (scrollMax > 0) scroll = Mathf.Clamp(scroll + current.delta.y * 20, 0, scrollMax);
                current.Use();
            }
            if (scrollMax > 0)
                scroll = GUI.VerticalSlider(new Rect(viewport.xMax - 8, viewport.y, 8, viewport.height),
                    scroll, 0, scrollMax, scrollInk, scrollHandle);
            sheetScroll[sheet].y = scroll;
            GUI.BeginGroup(new Rect(viewport.x, viewport.y, w, viewport.height));
            GUI.BeginGroup(new Rect(0, -scroll, w, contents));
            try
            {
                switch (sheet)
                {
                    case 0: OverviewSheet(data, w); break;
                    case 1: ConstructionSheet(data, w); break;
                    case 2: ResearchSheet(data, w); break;
                    case 3: CorpsSheet(w); break;
                    case 4: RegionSheet(data, w); break;
                    case 5: DefenseSheet(w); break;
                    case 6: DirectorSheet(w); break;
                    default: StartSheet(w); break;
                }
            }
            finally
            {
                GUI.EndGroup();
                GUI.EndGroup();
            }
        }

        private static float SheetHeight(int sheet)
        {
            switch (sheet)
            {
                case 0: return 560;
                case 1: return 796;
                case 2: return 552;
                case 3: return 250 + Mathf.Max(1, RosterCount()) * 54;
                case 4: return ShowingActiveRegion() ? 554 : 432;
                case 5: return 177;
                case 6: return 240;
                default: return 210;
            }
        }

        private static void StartSheet(float w)
        {
            SheetTitle(w, "建立营地");
            GUI.Label(new Rect(5, 52, w - 10, 77), "选择安全的陆地建立营地。有城墙时优先使用墙内营地。", label);
            if (Seal(new Rect(6, 132, w - 12, 35), "建立营地", "found"))
            {
                Campaign.StartAtView();
                if (Campaign.Enabled) RecordSeal("found");
            }
        }

        private static readonly string[] StatNames = { "远征", "据点", "兵团", "伤员", "居民", "避难" };

        private static void OverviewSheet(CampaignModel data, float w)
        {
            SheetTitle(w, Stages[Mathf.Clamp(data.Stage, 0, 3)]);
            float col = (w - 12) / 3;
            GUI.Label(new Rect(6, 42, w - 12, 23), "当前库存", heading);
            for (int i = 0; i < Supplies.Length; i++)
            {
                float x = 6 + (i % 3) * col, y = 67 + (i / 3) * 39;
                GUI.Label(new Rect(x, y, col, 17), Supplies[i], small);
                GUI.Label(new Rect(x, y + 15, col, 23), ResourceValue(data, i), numerals);
            }
            Fill(new Rect(6, 149, w - 12, 1), Rule);
            for (int i = 0; i < StatNames.Length; i++)
            {
                float x = 6 + (i % 3) * col, y = 158 + (i / 3) * 43;
                GUI.Label(new Rect(x, y, col, 17), StatNames[i], small);
                int value = i == 0 ? data.CompletedMissions : i == 1 ? data.Outposts : i == 2 ? Corps.Alive :
                    i == 3 ? paperWounded : i == 4 ? Campaign.CivilianCount : Residents.Sheltering;
                string count = value.ToString();
                if (i == 2) count += "/" + CorpsRecruitment.Capacity;
                GUI.Label(new Rect(x, y + 16, col, 24), count, numerals);
            }
            GUI.Label(new Rect(6, 252, w - 12, 50), Campaign.Objective ?? "守护营地，准备下一步行动。", small);
            float half = (w - 15) * .5f;
            if (Pin(new Rect(3, 306, half, 28), "查看营地", "camp")) Campaign.Focus(false);
            if (Pin(new Rect(10 + half, 306, half, 28), "查看目标", "goal", Campaign.MissionActive)) Campaign.Focus(true);
            if (Seal(new Rect(5, 342, half, 32), "修复城墙", "repair"))
            {
                string before = Campaign.Status;
                Campaign.Repair();
                if (before != Campaign.Status) RecordSeal("repair");
            }
            if (Pin(new Rect(10 + half, 345, half, 28), "保存快照", "snapshot")) Campaign.Persist();

            string horses = HorseLogistics.Summary;
            if (SiegeEvents.Enabled && !Campaign.MissionActive)
                horses += $"\n调查兵在编 {CorpsRecruitment.Serving(0)}/{CorpsRecruitment.Target(0)}";
            GUI.Label(new Rect(6, 410, w - 12, 54), horses, small);
            if (Seal(new Rect(5, 465, w - 10, 30), "修建马厩", "stable", HorseLogistics.StableTile == null))
            {
                if (HorseLogistics.BuildStable(true)) RecordSeal("stable");
                else Main.Notify("马厩需要粮食 8、材料 30，以及安全的墙内营地空地。");
            }
            if (Corps.Alive == 0 && Seal(new Rect(5, 507, w - 10, 30), "紧急撤营", "retreat", true, true))
                Campaign.Retreat();
        }

        private static string ResourceValue(CampaignModel data, int i)
        {
            float amount = i == 0 ? data.Food : i == 1 ? data.Materials : i == 2 ? data.Gas :
                i == 3 ? data.Blades : i == 4 ? data.Intel : data.Recruits;
            return amount.ToString("0.#");
        }

        private static void ConstructionSheet(CampaignModel data, float w)
        {
            SheetTitle(w, "施工图纸");
            for (int i = 0; i < 5; i++)
            {
                float y = 42 + i * 149;
                bool damaged = CampaignBuildings.IsDamaged(i);
                bool busy = (data.QueueKind == 1 || data.QueueKind == 3) && data.QueueIndex == i;
                var entry = new Rect(3, y, w - 6, 137);
                SheetEntry(entry, damaged);
                if (damaged) Singe(entry);
                FacilitySketch(new Vector2(24, y + 25), i);
                GUI.Label(new Rect(49, y + 10, w - 59, 23), CampaignModel.FacilityName(i), heading);
                GUI.Label(new Rect(49, y + 36, w - 56, 31), FacilityDetails[i], small);
                InkLevels(new Vector2(19, y + 58), data.Facilities[i]);
                GUI.Label(new Rect(10, y + 73, w - 20, 32),
                    damaged ? CampaignBuildings.Status(i) : data.BuildInfo(i), small);
                string text = busy ? "施工中 " + Mathf.CeilToInt(data.QueueSeconds) + " 秒" :
                    damaged ? "重建" : data.Facilities[i] >= 3 ? "已满级" : data.Facilities[i] == 0 ? "施工" : "升级";
                string key = "build-" + i;
                if (Seal(new Rect(w - 94, y + 104, 84, 27), text, key,
                    data.QueueKind == 0 && (damaged || data.Facilities[i] < 3), damaged, false, busy || data.Facilities[i] > 1))
                {
                    Campaign.Build(i);
                    if (Campaign.Data.QueueKind != 0) RecordSeal(key);
                }
            }
        }

        private static void ResearchSheet(CampaignModel data, float w)
        {
            SheetTitle(w, "研究笔记");
            for (int i = 0; i < 3; i++)
            {
                float y = 42 + i * 164;
                int level = data.Tech[i];
                bool busy = data.QueueKind == 2 && data.QueueIndex == i;
                SheetEntry(new Rect(4, y, w - 8, 152), false);
                Quill(new Vector2(21, y + 27));
                GUI.Label(new Rect(44, y + 10, w - 54, 24), CampaignModel.TechName(i), heading);
                GUI.Label(new Rect(44, y + 36, w - 54, 34), TechDetails[i], small);
                InkLevels(new Vector2(17, y + 60), level);
                GUI.Label(new Rect(10, y + 75, w - 18, 31), data.ResearchInfo(i), small);
                string requirement = level == 3 ? "三阶完成" : "学院 " + data.EffectiveFacility(3) + "/" + (level + 1) +
                    (level > 0 ? "  据点 " + data.Outposts + "/" + level : "");
                GUI.Label(new Rect(10, y + 110, w - 97, 36), requirement, handwritten);
                string key = "research-" + i;
                if (Seal(new Rect(w - 85, y + 113, 75, 31), busy ? "研究中" : "研究", key, data.QueueKind == 0 && level < 3,
                    false, false, busy || level > 0))
                {
                    Campaign.Research(i);
                    if (Campaign.Data.QueueKind == 2) RecordSeal(key);
                }
            }
        }

        private static readonly string[] RosterFilters = { "全部", "调查", "驻屯", "宪兵", "训练", "阵亡" };

        private static bool RosterMember(Corps.Member member)
        {
            Actor actor = member.Actor;
            return Corps.OnRoster(member) &&
                (rosterFilter == 0 || rosterFilter <= 3 && HumanRoles.Of(actor) == rosterFilter - 1);
        }

        private static int RosterCount()
        {
            // The roll of the dead is its own page: it lists people who are no
            // longer in the squad, so it must not be counted among them.
            if (rosterFilter == 5) return Fallen.Count;
            int count = 0;
            foreach (Corps.Member member in Corps.Squad) if (RosterMember(member)) count++;
            if (rosterFilter == 0 || rosterFilter == 4) count += CorpsRecruitment.TrainingCount + CorpsRecruitment.GraduateCount;
            return count;
        }

        private static Color32 BranchInk(int role) => role == 0 ? Canvas : role == 1 ? Red : SoftInk;

        private static void CorpsSheet(float w)
        {
            SheetTitle(w, "兵团花名册");
            GUI.Label(new Rect(5, 43, w - 10, 34), "在役 " + Corps.Alive + "/" + CorpsRecruitment.Capacity +
                "  ·  训练 " + CorpsRecruitment.TrainingCount + "  ·  待分配 " + CorpsRecruitment.GraduateCount, small);
            if (Seal(new Rect(5, 79, w - 10, 29), "招收训练兵", "enroll", CorpsRecruitment.CanEnroll) && Campaign.Enroll())
                RecordSeal("enroll");
            float col = (w - 8) / 3;
            for (int i = 0; i < 3; i++)
            {
                float x = 4 + col * i;
                GUI.Label(new Rect(x, 122, col, 20), HumanRoles.Branch(i), small);
                GUI.Label(new Rect(x, 141, col, 18), BranchDuties[i], handwritten);
                string key = "assign-" + i;
                if (Seal(new Rect(x, 164, col - 3, 28), CorpsRecruitment.Serving(i) + "/" + CorpsRecruitment.Target(i),
                    key, CorpsRecruitment.CanAssign(i)) && Campaign.Recruit(i) != null)
                    RecordSeal(key);
            }

            float tabWidth = (w - 8) / RosterFilters.Length;
            for (int i = 0; i < RosterFilters.Length; i++)
                if (Ribbon(new Rect(4 + i * tabWidth, 208, tabWidth - 2, 23), RosterFilters[i], rosterFilter == i, true, false))
                    rosterFilter = i;

            int row = 0;
            if (rosterFilter == 5)
            {
                FallenSheet(w, ref row);
            }
            else
            {
                foreach (Corps.Member member in Corps.Squad)
                {
                    if (!RosterMember(member)) continue;
                    var actor = member.Actor;
                    // Two short facts, not two sentences: a dense roster row cannot
                    // show a full veteran report next to an order status without
                    // running past its column.
                    string detail = Shifters.IsForm(actor) ? Shifters.Status(actor) :
                        TitanGrab.Owns(actor) ? "被巨人抓住 · 等待救援" :
                        CorpsOrders.Status(member) + " · " + Veterans.Brief(actor);
                    RosterLine(w, row++, actor.getName(), detail,
                        BranchInk(HumanRoles.Of(actor)), actor.getHealth(), actor.getMaxHealth(),
                        Commanders.IsCommander(actor), HumanRoles.Of(actor));
                }
                if (rosterFilter == 0 || rosterFilter == 4)
                {
                    foreach (Actor actor in CorpsRecruitment.InTraining)
                        if (Titans.HumanPrey(actor)) RosterLine(w, row++, actor.getName(),
                            "训练中 · " + CorpsRecruitment.SecondsLeft(actor) + " 秒", Brass);
                    foreach (Actor actor in CorpsRecruitment.InReserve)
                        if (Titans.HumanPrey(actor)) RosterLine(w, row++, actor.getName(), "已毕业 · 等待选派", Brass);
                }
                if (row == 0) RosterLine(w, 0, "暂无编员", "", Rule);
            }
        }

        /// <summary>
        /// The roll of the dead.
        ///
        /// Newest first, because the loss the player is looking for is almost
        /// always the one that just happened. Each row carries the three facts
        /// that matter when a trooper is gone: who, what killed them, and when.
        /// </summary>
        private static void FallenSheet(float w, ref int row)
        {
            System.Collections.Generic.List<Fallen.Entry> entries = Fallen.All;
            if (entries.Count == 0)
            {
                RosterLine(w, 0, "尚无阵亡记录", "兵团尚未失去任何人", Rule);
                row = 1;
                return;
            }
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                Fallen.Entry entry = entries[i];
                string detail = entry.Role + (string.IsNullOrEmpty(entry.Rank) ? "" : " · " + entry.Rank) +
                    " · " + entry.Cause + " · " + Fallen.Elapsed(entry.Time);
                RosterLine(w, row++, entry.Name, detail, Red);
            }
        }

        private static void RosterLine(float w, int row, string name, string detail, Color color, int hp = 0, int max = 0,
            bool commander = false, int role = 0)
        {
            float y = 244 + row * 54;
            Fill(new Rect(4, y + 46, w - 8, 1), Rule);
            Outline(new Rect(5, y + 8, 15, 15), SoftInk);
            Fill(new Rect(8, y + 11, 9, 9), color);
            // The health block sits at the right edge; the text column has to
            // stop before it or the last characters clip.
            float reserve = max > 0 ? 104 : 12;
            float textWidth = Mathf.Max(60, w - 25 - reserve);
            // A commander gets a brass chevron ahead of the name, and the rank
            // plate moves to the far right of the name row so it cannot eat
            // into the health numbers.
            if (commander)
            {
                float bx = 25, by = y + 6;
                Fill(new Rect(bx, by + 8, 3, 3), Brass);
                Fill(new Rect(bx + 3, by + 5, 3, 3), Brass);
                Fill(new Rect(bx + 6, by + 2, 3, 3), Brass);
                float plate = 34;
                GUI.Label(new Rect(35, y + 4, Mathf.Max(40, textWidth - plate), 21), name, heading);
                GUI.Label(new Rect(35 + Mathf.Max(40, textWidth - plate) + 2, y + 5, plate, 18),
                    Commanders.Short(role), stampText);
            }
            else GUI.Label(new Rect(25, y + 4, textWidth, 21), name, heading);
            // The detail line gets the full column: the health numbers live on
            // the row above, so nothing is competing for this space.
            GUI.Label(new Rect(25, y + 25, Mathf.Max(60, w - 37), 21), detail, small);
            if (max <= 0) return;
            GUI.Label(new Rect(w - 74, y + 6, 72, 21), hp + "/" + max, numerals);
            Fill(new Rect(w - 74, y + 33, 61, 1), Rule);
            Fill(new Rect(w - 74, y + 32, 61 * Mathf.Clamp01((float)hp / max), 2), hp * 3 < max ? Red : Ink);
        }

        private static bool ShowingActiveRegion() => Campaign.MissionActive && (region < 0 || region == Campaign.Data.MissionRegion);

        private static void RegionSheet(CampaignModel data, float w)
        {
            int i = region >= 0 ? region : data.MissionRegion;
            if (i < 0 || i >= CampaignModel.RegionCount) return;
            SheetTitle(w, CampaignModel.RegionName(i));
            int stage = Mathf.Clamp(data.Regions[i], 0, 3);
            bool available = RegionAvailable(i);
            GUI.Label(new Rect(8, 44, w - 16, 24), available ? RegionStates[stage] : "无安全落点", heading);
            InkLevels(new Vector2(12, 77), stage);
            GUI.Label(new Rect(8, 102, w - 16, 36), TitanWilderness.RegionStatus(i), handwritten);
            bool active = ShowingActiveRegion();
            if (active)
            {
                GUI.Label(new Rect(8, 145, w - 16, 43), Campaign.Objective ?? "", small);
                GUI.Label(new Rect(8, 189, w - 16, 27), Mathf.CeilToInt(data.MissionSeconds) + " 秒", numerals);
                if (Pin(new Rect(4, 218, w * .48f, 30), "定位目标", "goal")) Campaign.Focus(true);
                if (Seal(new Rect(w * .52f, 219, w * .46f, 28), "召回远征", "recall")) Campaign.CancelMission();
            }

            for (int kind = 0; kind < 5; kind++)
            {
                float y = (active ? 266 : 144) + kind * 58;
                bool signed = data.MissionStamped(i, kind);
                string key = "mission-" + i + "-" + kind;
                string text = CampaignModel.MissionName(kind);
                if (signed) text += " · 已盖章";
                bool repeat = SiegeEvents.Enabled && kind == 0;
                if (repeat && signed) text = "再次调查";
                bool enabled = available && SiegeEvents.CanExpedition && data.CanMission(i, kind, repeat);
                if (Seal(new Rect(8, y, w - 16, 29), text, key, enabled, false, false, signed && !repeat))
                {
                    int serial = data.MissionSerial;
                    Campaign.StartMission(i, kind);
                    if (data.MissionSerial != serial) RecordSeal(key);
                }
                if (!signed || repeat) GUI.Label(new Rect(10, y + 32, w - 20, 20), data.MissionInfo(i, kind), small);
            }
        }

        private static void DefenseSheet(float w)
        {
            SheetTitle(w, "城防警报");
            GUI.Label(new Rect(8, 53, w - 16, 83), Events.DefenseReport, dangerText);
            if (Pin(new Rect(8, 139, w - 16, 29), SiegeEvents.Enabled ? "定位防线" : "定位来袭点", "signal", Events.HasSignalLocation)) Events.FocusSignal();
            GUI.Label(new Rect(8, 111, w - 16, 22), "避难与转移中的居民 " + SiegeEvacuation.Count, small);
        }

        private static void DirectorSheet(float w)
        {
            SheetTitle(w, "自动指挥");
            float col = (w - 10) / 3;
            for (int i = 0; i < 3; i++)
                if (Ribbon(new Rect(5 + i * col, 57, col - 4, 27), Stances[i], CampaignDirector.Stance == i, true, false))
                    CampaignDirector.SetStance(i);
            GUI.Label(new Rect(6, 102, w - 12, 65), CampaignDirector.Summary ?? "", label);
            if (Seal(new Rect(6, 175, w - 12, 32), CampaignDirector.Enabled ? "暂停指挥" : "恢复指挥", "auto"))
                CampaignDirector.Toggle();
        }


        private static bool RegionAvailable(int index)
        {
            var regions = Campaign.Save?.Available;
            return regions != null && index >= 0 && index < regions.Length && regions[index];
        }
    }
}

