using System.Collections.Generic;
using NCMS.Utils;
using NeoModLoader.General.UI.Tab;
using UnityEngine;

namespace AotWings
{
    internal static partial class Hud
    {
        internal static bool Visible;
        private static Rect panel = new Rect(16, 145, 360, 330);
        private static int selectedRole;
        private static int selectedScenarioSize=1;
        private static PowersTab nativeTab;
        private static readonly System.Collections.Generic.HashSet<string> configuredButtons = new System.Collections.Generic.HashSet<string>();
        private static GUIStyle text, small, title, button;
        private static Font font;
        private static Texture2D pixel;
        private static readonly Texture2D[] flareSmoke = new Texture2D[8];
        private const int FlareSmokeWidth = 56, FlareSmokeHeight = 100, FlareSmokeOrigin = 22;
        // Two buffers per colour, matching the four signal colours.
        private static readonly Color32[][] flareSmokePixels =
        {
            new Color32[FlareSmokeWidth * FlareSmokeHeight],
            new Color32[FlareSmokeWidth * FlareSmokeHeight],
            new Color32[FlareSmokeWidth * FlareSmokeHeight],
            new Color32[FlareSmokeWidth * FlareSmokeHeight],
            new Color32[FlareSmokeWidth * FlareSmokeHeight],
            new Color32[FlareSmokeWidth * FlareSmokeHeight],
            new Color32[FlareSmokeWidth * FlareSmokeHeight],
            new Color32[FlareSmokeWidth * FlareSmokeHeight]
        };
        private static readonly int[] flareSmokeFrame = { -1, -1, -1, -1, -1, -1, -1, -1 };
        private static readonly int[] flareSmokeTop = new int[8];
        private static GUIStyle flareCaption;
        private static readonly Color Gold = new Color(0.92f, 0.79f, 0.47f);
        private static readonly Color Red = new Color(1, 0.25f, 0.2f);
        private static float Scale { get { return Mathf.Clamp(Screen.height / 1080f, 1f, 2f); } }
        private static float Width { get { return Screen.width / Scale; } }
        private static float Height { get { return Screen.height / Scale; } }

        // The native powers bar changes visibility/interactivity in possession.
        // Keep the form action beside our possession HUD, outside that hierarchy.
        private static Rect PossessionShiftRect()
        {
            return new Rect(Mathf.Clamp(Width*.5f+185,8,Mathf.Max(8,Width-148)),Height-170,140,65);
        }

        private static Rect CannonControlRect()
        {return new Rect(Width*.5f-175,Height-216,350,40);}

        internal static bool ContainsMouse()
        {
            Vector2 pointer = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y) / Scale;
            return difficultyDraft != null || ScenarioMap.SelectorOpen && ScenarioPickerRect().Contains(pointer) ||
                ExpeditionBriefing.DialogueContains(pointer, Width, Height) ||
                CampaignHud.ContainsMouse(pointer) || Visible && panel.Contains(pointer) ||
                WallCannons.Available(ControllableUnit.getControllableUnit()) && CannonControlRect().Contains(pointer) ||
                Shifters.Eligible(ControllableUnit.getControllableUnit()) && PossessionShiftRect().Contains(pointer) ||
                (WallCannons.Owns(ControllableUnit.getControllableUnit()) || Grapple.Scout != null || Titans.IsTitan(ControllableUnit.getControllableUnit())) && new Rect(Width * 0.5f - 175, Height - 170, 350, 65).Contains(pointer);
        }

        internal static void CreateTab()
        {
            if(font==null)font=Font.CreateDynamicFontFromOSFont(new[]{"Microsoft YaHei","SimHei","Arial"},14);
            Localization.addLocalization("aot_tab_name", "进击的巨人");
            Localization.addLocalization("aot_tab_desc", "营地、兵团、城墙、巨人与操作说明");
            // A button may be created while its tab is inactive. Reuse the tab
            // on a retry instead of cloning a new tab entry every Update.
            if(nativeTab==null)
            {
                configuredButtons.Clear();
                nativeTab=NeoModLoader.General.PowerButtonCreator.GetTab("Tab_AotWings")??
                    TabManager.CreateTab("Tab_AotWings","aot_tab_name","aot_tab_desc",SpriteTextureLoader.getSprite("aot/icons/wings"));
            }
            var tab=nativeTab;
            Bottom(tab.transform,0,0,"campaign","战役","查看当前防线和兵团动向，也可干预建设、研究与远征。","wings",()=>CampaignHud.Visible=!CampaignHud.Visible);
            Bottom(tab.transform,1,0,"camp","营地","在当前视野建立营地；已有营地时定位。","wings",()=>Campaign.StartAtView());
            Bottom(tab.transform,2,0,"walls","城墙","在有足够平地的大陆建三环城墙；已有城墙时定位。","wings",BuildWall);
            Bottom(tab.transform,3,0,"recruit","征兵","选派毕业生并附身；没有毕业生时招收训练兵。","wings",RecruitAndPossess);
            Bottom(tab.transform,4,0,"possess","附身","附身视野中心附近的人类或巨人。","blades",PossessAtView);
            Bottom(tab.transform,5,0,"release","离身","退出当前附身，恢复观察世界。","blades",Titans.ReleasePossession);
            Bottom(tab.transform,6,0,"garrison","驻墙","让现有驻屯兵到各自负责的城墙上驻守。","wings",()=>Ramparts.Deploy(4));
            Bottom(tab.transform,7,0,"climb","登墙","附身士兵在附近城墙上落位或返回地面。","blades",Ramparts.TogglePlayer);
            Bottom(tab.transform,8,0,"repair","修墙","消耗营地资源修复城墙缺口。","wings",()=>Campaign.Repair());
            Bottom(tab.transform,0,1,"auto","自动","暂停或恢复自动指挥；建设、研究、招募和远征仍使用正常费用。","wings",()=>{CampaignDirector.Toggle();Main.Notify(CampaignDirector.Summary);});
            Bottom(tab.transform,1,1,"role","兵种","轮换招募兵种：调查兵、驻屯兵、宪兵。","wings",()=>{selectedRole=(selectedRole+1)%3;Main.Notify("招募兵种："+new[]{"调查兵","驻屯兵","宪兵"}[selectedRole]);});
            Bottom(tab.transform,2,1,"practice","训练","开启独立立体机动练习。","blades",Titans.Practice);
            Bottom(tab.transform,3,1,"titan","无垢","沙盒干预：在视野中心生成无垢巨人。","titan",()=>Titans.Spawn(CenterTile()));
            Bottom(tab.transform,4,1,"abnormal","奇行","沙盒干预：在视野中心生成奇行种。","titan",()=>Titans.Spawn(CenterTile(),true));
            Bottom(tab.transform,5,1,"armored","铠巨","投放铠之巨人，冲撞远离城门的墙段。","titan",Armored.SpawnAssaultView);
            Bottom(tab.transform,6,1,"sound","音效","开启或关闭模组音效。","wings",()=>{Main.Options.EnableSoundEffects=!Main.Options.EnableSoundEffects;Main.Notify(Main.Options.EnableSoundEffects?"模组音效已开启":"模组音效已关闭");});
            Bottom(tab.transform,7,1,"help","帮助","查看附身和立体机动按键说明；F8也可打开。","wings",()=>Visible=!Visible);
            Bottom(tab.transform,8,1,"supply","补给","附身士兵在安全营地补充燃气和刀刃。","blades",()=>Events.Resupply(true));
            Bottom(tab.transform,9,0,"place_soldier","放兵","点击安全陆地放兵，或点击城墙直接驻守墙顶；使用当前兵种，不自动附身。","wings",()=>{Titans.ReleasePossession();Main.Notify("点击陆地放兵，点击城墙驻守墙顶；可连续放置，选择其他权能结束。");},PlaceSoldier);
            Bottom(tab.transform,9,1,"place_titan","放巨","选中后点击地图放置一只无垢巨人，不自动附身。","titan",()=>{Titans.ReleasePossession();Main.Notify("点击安全陆地放置无垢巨人，可连续点击；选择其他权能结束放置。");},PlaceTitan);
            Bottom(tab.transform,10,0,"place_colossal","超巨","点击安全陆地放置超大型巨人：慢速攻城、踢出宽阔缺口；蒸汽每秒消耗最大生命4%，最多3秒，需留足20%生命，喷汽后30秒暂停再生。","colossal",()=>{Titans.ReleasePossession();Main.Notify("点击安全陆地放置超大型巨人；它会自主攻城和战斗。");},PlaceColossal);
            Bottom(tab.transform,10,1,"place_inheritor","继承者","点击陆地放置拥有进击之力的特殊人类。普通兵团士兵无法变身。","attack",()=>{Titans.ReleasePossession();Main.Notify("点击安全陆地放置进击之力继承者；占用一个兵团名额。");},PlaceInheritor);
            Bottom(tab.transform,11,0,"shift","变身","附身特殊继承者后，点击变为进击的巨人；再次点击从后颈脱离。","attack",Shifters.TogglePlayer);
            Bottom(tab.transform,11,1,"place_cannon","装炮","点击完整城墙安装固定炮，炮位相距至少6格。附近驻屯兵会自动操作，无人时停火。","cannon",()=>{Titans.ReleasePossession();Main.Notify("点击城墙安装固定炮，再用驻墙或放兵提供驻屯炮手。");},WallCannons.Place);
            Bottom(tab.transform,12,0,"use_cannon","用炮","附身附近7格内的人类后接管火炮。鼠标瞄准，原斩击键开火，原松索键离炮；也可用附身界面的按钮。","cannon",WallCannons.TogglePlayer);
            Bottom(tab.transform,12,1,"place_resident","居民","点击安全陆地放置普通居民。保留原生外观与生活行为，遇险避难；没有立体机动装备，不占兵团名额。","resident",()=>{Titans.ReleasePossession();Main.Notify("点击安全陆地放置普通居民；可在墙内营地附近安置。");},PlaceResident);
            Bottom(tab.transform,13,0,"coordinate","坐标之力","标记一个生物，指挥无垢巨人和奇行种追击。","attack",null,SelectCoordinateTarget);
            Bottom(tab.transform,13,1,"coordinate_clear","解除坐标","解除坐标指令，让巨人恢复自由行动。","blades",CoordinatePower.Dismiss);
            Bottom(tab.transform,14,0,"scenario","三墙世界","选择 3 倍、5 倍或 40 倍面积，生成居民和兵团会自行活动的三墙世界。","wings",ScenarioMap.OpenSelector);
            Bottom(tab.transform,14,1,"scenario_gate","城门","点选南门接管 45 秒。守军会为远征和疏散开门，巨人接近时关门。","cannon",null,Walls.ToggleScenarioGate);
            Bottom(tab.transform,15,0,"log","日志","打开兵团日志，查看战况和最近的模组消息。","wings",()=>BattleLogWindow.Show(font));
            Bottom(tab.transform,15,1,"place_horse","放置马匹","在安全陆地投放一匹独立马。兵团长途行军时会自行征用。","horse",null,Horses.Place);
            Bottom(tab.transform,16,0,"place_levi","利威尔","点击安全空地部署利威尔·阿克曼。若他已经在地图上，则调动本人。","levi",()=>{Titans.ReleasePossession();Main.Notify("点击安全空地部署或调动利威尔。");},PlaceLevi);
            Bottom(tab.transform,16,1,"horse_rally","马匹集结","点击空地让空闲马匹集结。再次点击同一格撤销。","horse_rally",null,Horses.SetRally);
            Bottom(tab.transform,17,0,"difficulty","难度","调整袭击倒计时、巨人生成频率和巨人属性。","titan",OpenDifficulty);
            Bottom(tab.transform,17,1,"credits","关于","查看模组作者与版本信息。","wings",ShowCredits);
            Main.LogInfo("AOT_UI_READY native bottom tab | 34 labeled controls");
        }

        /// <summary>
        /// The credits card. Uses the battle dialogue window so it carries the same
        /// frame, portrait and accent as the rest of the mod's messages instead of
        /// being a bare text box.
        /// </summary>
        private static void ShowCredits()
        {
            ExpeditionBriefing.Credits("进击的巨人 · 作者",
                "模组作者：uuu\n" +
                "版本：" + Main.Version + "\n" +
                "适配：WorldBox 0.51.2\n\n" +
                "感谢游玩。",
                "B站 UID：699663756",
                "https://space.bilibili.com/699663756");
        }
        private static bool CoordinateBody(Actor actor,out Vector2 feet,out Vector2 body,out Vector2 top,out float radius)
        {
            Vector2 basePoint=actor.current_position+Vector2.up*actor.position_height;
            bool custom=Titans.IsTitan(actor)||Titans.IsScout(actor);
            Vector2 size=custom?Motions.ModelSize(actor):new Vector2(.65f,.85f);
            Vector2 center=custom?Motions.BodyPoint(actor):basePoint+Vector2.up*size.y*.5f;
            Vector2 highest=center+Vector2.up*Mathf.Min(size.y*.42f,Mathf.Max(.15f,center.y-basePoint.y));
            bool projected=Project(basePoint,out feet)&Project(center,out body)&Project(highest,out top);
            radius=Mathf.Clamp(Vector2.Distance(feet,top)*.45f,7,28);
            return projected;
        }
        private static bool SelectCoordinateTarget(WorldTile tile,GodPower power)
        {
            if(!Main.Playing||tile==null)return false;
            Vector2 mouse=new Vector2(Input.mousePosition.x,Screen.height-Input.mousePosition.y)/Scale;
            Actor best=null;
            float score=float.MaxValue;
            foreach(Actor actor in World.world.units)
            {
                if(!CoordinatePower.Live(actor))continue;
                Vector2 feet,body,top;float radius;
                if(!CoordinateBody(actor,out feet,out body,out top,out radius))continue;
                Vector2 span=top-feet;
                float t=Mathf.Clamp01(Vector2.Dot(mouse-feet,span)/Mathf.Max(.001f,span.sqrMagnitude));
                float distance=(mouse-(feet+span*t)).sqrMagnitude;
                if(distance>radius*radius)continue;
                float candidate=distance+(mouse-body).sqrMagnitude*.2f;
                if(candidate<score){best=actor;score=candidate;}
            }
            if(best==null){Main.Notify("没有选中生物。");return false;}
            return CoordinatePower.Set(best);
        }
        private static void DrawCoordinate()
        {
            Actor actor=CoordinatePower.Target;
            if(actor==null)return;
            Vector2 feet,body,top;float radius;
            if(!CoordinateBody(actor,out feet,out body,out top,out radius))return;
            if(top.x<0||top.x>Width||top.y<0||top.y>Height)return;
            Vector2 mark=top+Vector2.up*11;
            Vector2 tip=mark+Vector2.down*6;
            Line(mark+new Vector2(-7,-2),tip,2,Gold);
            Line(mark+new Vector2(7,-2),tip,2,Gold);
        }
        private static void Bottom(Transform parent,int column,int row,string id,string name,string help,string icon,UnityEngine.Events.UnityAction action,PowerAction placement=null)
        {
            string powerId="aot_bottom_"+id;
            if(configuredButtons.Contains(powerId))return;
            if(placement!=null)
            {
                GodPower asset=AssetManager.powers.get(powerId);
                if(asset==null)asset=AssetManager.powers.add(new GodPower{id=powerId,name=name,type=PowerActionType.PowerSpecial,
                    hold_action=false,ignore_fast_spawn=true,can_drag_map=true,track_activity=false,surprises_units=false});
                asset.click_power_action=placement;
                Localization.addLocalization(powerId,name);
                Localization.addLocalization(powerId+" Description",help);
            }
            Transform existing=parent.Find(powerId);
            PowerButton power=existing==null?null:existing.GetComponent<PowerButton>();
            if(power==null)
                power=placement==null?
                    PowerButtons.CreateButton(powerId,SpriteTextureLoader.getSprite("aot/icons/"+icon),name,help,new Vector2(72+column*36,row==0?18:-18),ButtonType.Click,parent,action):
                    NeoModLoader.General.PowerButtonCreator.CreateGodPowerButton(powerId,SpriteTextureLoader.getSprite("aot/icons/"+icon),parent,new Vector2(72+column*36,row==0?18:-18));
            Transform label=power.transform.Find("AotLabel");
            GameObject labelObject=label==null?new GameObject("AotLabel",typeof(RectTransform),typeof(UnityEngine.UI.Text)):label.gameObject;
            if(label==null)labelObject.transform.SetParent(power.transform,false);
            var rect=labelObject.GetComponent<RectTransform>();rect.sizeDelta=new Vector2(34,12);rect.anchoredPosition=new Vector2(0,-10);
            var caption=labelObject.GetComponent<UnityEngine.UI.Text>();caption.font=font;caption.fontSize=7;caption.alignment=TextAnchor.MiddleCenter;caption.color=Color.white;caption.raycastTarget=false;caption.text=name;
            power.icon.rectTransform.anchoredPosition=new Vector2(0,4);power.icon.rectTransform.sizeDelta=new Vector2(18,18);
            // The native _button field is assigned in OnEnable, which has not
            // run for a child of an inactive tab. The component already exists.
            if(placement!=null && action!=null)power.GetComponent<UnityEngine.UI.Button>().onClick.AddListener(action);
            configuredButtons.Add(powerId);
        }
        private static bool PlacementSite(WorldTile tile)
        {
            if(!Main.Playing)return false;
            if(!Titans.Land(tile)||tile.isOnFire())
            {Main.Notify("请点击安全陆地；水面、城墙、山地和火场不能放置单位。");return false;}
            return true;
        }
        private static bool PlaceSoldier(WorldTile tile,GodPower power)
        {
            if (Campaign.Enabled && CorpsRecruitment.AtBranchLimit(selectedRole))
            {
                Main.Notify(HumanRoles.Branch(selectedRole) + "已达人数上限。");
                return false;
            }
            bool wall=Walls.Custom(tile);
            if(wall)
            {if(!Main.Playing || tile.isOnFire()){Main.Notify("燃烧中的城墙不能驻守。");return false;}}
            else if(!PlacementSite(tile))return false;
            // Native recruitment starts on legal ground, then moves onto the
            // selected deck in this same click before simulation can advance.
            WorldTile spawn=wall?Events.SafeNear(tile.posV3,8):tile;
            if(spawn==null){Main.Notify("城墙附近没有安全落脚点，无法部署士兵。");return false;}
            Actor soldier=Corps.Recruit(spawn,true);
            if(soldier==null){Main.Notify("兵团已达 "+Corps.MaxSquad+" 人上限，无法继续放置。");return false;}
            Titans.Data(soldier).set("aot_human_role",selectedRole);Titans.Refresh(soldier);
            soldier.setHealth(soldier.getMaxHealth());soldier.setName(HumanRoles.Label(soldier),false);
            if(wall && !Ramparts.Station(soldier,tile))
            {Main.Notify("驻守位置已失效，士兵留在附近安全陆地。");return true;}
            Main.Notify("已放置"+HumanRoles.Label(soldier)+" · 兵团 "+Corps.Alive+"/"+Corps.MaxSquad);
            Main.LogInfo("AOT_PLACE soldier id="+soldier.id+" role="+selectedRole+" tile="+tile.x+","+tile.y);
            return true;
        }
        private static bool PlaceTitan(WorldTile tile,GodPower power)
        {
            if(!PlacementSite(tile))return false;
            Actor titan=Titans.Spawn(tile);
            if(titan==null)return false;
            Main.LogInfo("AOT_PLACE titan id="+titan.id+" tile="+tile.x+","+tile.y);
            return true;
        }
        private static bool PlaceResident(WorldTile tile,GodPower power)
        {
            if(!PlacementSite(tile))return false;
            if(tile.building!=null){Main.Notify("请选择建筑旁的空地放置居民。");return false;}
            Actor resident=Residents.Spawn(tile);
            if(resident==null){Main.Notify("暂时无法放置居民；模组居民上限为 "+Residents.Limit+" 人。");return false;}
            Main.LogInfo("AOT_PLACE resident id="+resident.id+" tile="+tile.x+","+tile.y);
            return true;
        }
        private static bool PlaceColossal(WorldTile tile,GodPower power)
        {
            return PlacementSite(tile) && Colossal.Spawn(tile)!=null;
        }
        private static bool PlaceLevi(WorldTile tile,GodPower power)
        {
            return PlacementSite(tile) && Levi.Place(tile);
        }
        private static bool PlaceInheritor(WorldTile tile,GodPower power)
        {
            return PlacementSite(tile) && Shifters.Spawn(tile)!=null;
        }
        private static void RecruitAndPossess()
        {
            if (Campaign.Enabled)
            {
                if (!CorpsRecruitment.CanAssign(selectedRole) && CorpsRecruitment.GraduateCount == 0)
                {
                    Campaign.Enroll();
                    return;
                }
                Actor graduate = Campaign.Recruit(selectedRole);
                if (graduate != null) Titans.Possess(graduate);
                return;
            }
            Actor soldier = Titans.SpawnScout(CenterTile(), false);
            if (soldier == null) return;
            Titans.Data(soldier).set("aot_human_role", selectedRole);
            Titans.Refresh(soldier);
            soldier.setHealth(soldier.getMaxHealth());
            soldier.setName(HumanRoles.Label(soldier), false);
            Titans.Possess(soldier);
        }
        private static void PossessAtView()
        {
            Actor best=null;float distance=35*35;Vector2 view=Camera.main.transform.position;
            foreach(Actor a in World.world.units)
            {
                if(a==null||!a.exists||!a.isAlive()||(!Titans.IsTitan(a)&&a.asset.id!="human")||!a.canBePossessed())continue;
                float d=(a.current_position-view).sqrMagnitude;if(d<distance){best=a;distance=d;}
            }
            if(best==null){Main.Notify("视野中心附近没有可附身单位，请先把镜头移到人物或巨人旁。");return;}
            Titans.Possess(best);
        }

        private static WorldTile CenterTile()
        {
            Vector3 p = Camera.main.ScreenToWorldPoint(new Vector3(Screen.width * 0.5f, Screen.height * 0.5f, 0));
            WorldTile tile = World.world.GetTile(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y));
            if (Titans.Land(tile)) return tile;
            for (int r = 1; r <= 12; r++)
                for (int x = -r; x <= r; x++)
                    for (int y = -r; y <= r; y++)
                    {
                        if (Mathf.Abs(x) != r && Mathf.Abs(y) != r) continue;
                        tile = World.world.GetTile(Mathf.RoundToInt(p.x) + x, Mathf.RoundToInt(p.y) + y);
                        if (Titans.Land(tile)) return tile;
                    }
            return null;
        }

        private static void Styles()
        {
            if (text != null) return;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "Arial" }, 14);
            text = new GUIStyle(GUI.skin.label) { font = font, fontSize = 14, wordWrap = true, richText = false };
            text.normal.textColor = new Color(0.9f, 0.91f, 0.88f);
            small = new GUIStyle(text) { fontSize = 12 };
            title = new GUIStyle(text) { fontSize = 18, fontStyle = FontStyle.Bold };
            title.normal.textColor = Gold;
            button = new GUIStyle(GUI.skin.button) { font = font, fontSize = 14, fixedHeight = 29 };
            pixel = new Texture2D(1, 1); pixel.SetPixel(0, 0, Color.white); pixel.Apply();
        }

        internal static void Draw()
        {
            Styles();
            if(Event.current.type==EventType.Repaint){CampaignMap.Draw();WallImpact.DrawGUI();TitanSteam.DrawGUI();Shifters.Draw();}
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(Scale, Scale, 1));
            try
            {
                DrawScaled();
                CampaignHud.Draw(Width,Height,font);
                DrawSiegeAlert();
                if (Event.current.type == EventType.Repaint && !ScenarioMap.SelectorOpen)
                    ExpeditionBriefing.Draw(Width, Height, font);
                else ExpeditionBriefing.TickOut();
                ExpeditionBriefing.DrawDialogue(Width, Height, font);
                if(ScenarioMap.SelectorOpen)GUI.ModalWindow(713210,ScenarioPickerRect(),DrawScenarioPicker,"");
                else if (difficultyDraft != null) DrawDifficulty();
            }
            finally { GUI.matrix = old; }
        }

        private static GUIStyle siegeAlert;
        private static void DrawSiegeAlert()
        {
            if (Event.current.type != EventType.Repaint || ScenarioMap.SelectorOpen) return;
            bool confirmed = SiegeEvents.Confirmed;
            if (!confirmed && !SiegeEvents.Preparing) return;
            if (siegeAlert == null) siegeAlert = new GUIStyle(small)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                wordWrap = false,
                normal = { textColor = new Color32(235, 212, 159, 255) }
            };
            float width = Mathf.Min(440, Width - 24);
            var strip = new Rect((Width - width) * .5f, 12, width, 29);
            Box(new Rect(strip.x + 2, strip.y + 2, strip.width, strip.height), new Color32(26, 38, 32, 255));
            Box(strip, confirmed ? new Color32(117, 48, 42, 255) : new Color32(39, 56, 47, 255));
            Box(new Rect(strip.x, strip.yMax - 1, strip.width, 1), new Color32(179, 152, 99, 255));
            GUI.Label(strip, SiegeEvents.Report, siegeAlert);
        }

        private static Rect ScenarioPickerRect()
        {
            return new Rect((Width-414)*.5f,(Height-235)*.5f,414,235);
        }

        private static void DrawScenarioPicker(int id)
        {
            Box(new Rect(1,1,412,233),new Color(.045f,.065f,.065f,.98f));
            GUI.Label(new Rect(17,13,360,26),"三墙世界大小",title);
            GUI.Label(new Rect(17,44,380,24),"面积倍率以原来的 384 × 384 地图为基准",small);
            for(int i=0;i<ScenarioLayout.Sizes.Length;i++)
            {
                ScenarioLayout size=ScenarioLayout.Sizes[i];
                float x=17+i*129;
                bool selected=selectedScenarioSize==i;
                if(selected)Box(new Rect(x-2,75,126,53),Gold);
                if(GUI.Button(new Rect(x,77,122,29),size.Multiplier+" 倍面积",button))
                    selectedScenarioSize=i;
                if(selected)Box(new Rect(x,106,122,20),new Color(.12f,.16f,.17f,1));
                GUI.Label(new Rect(x+15,105,105,23),size.Width+" × "+size.Height,small);
            }
            GUI.Label(new Rect(17,131,380,24),"世界自动发展 · 和平、攻城、撤防与重建循环",small);
            GUI.Label(new Rect(17,159,380,22),"生成会开始新世界，请先保存当前进度。",small);
            if(GUI.Button(new Rect(180,191,94,29),"取消",button))ScenarioMap.CloseSelector();
            if(GUI.Button(new Rect(282,191,115,29),"生成新地图",button))
                ScenarioMap.Begin(ScenarioLayout.Sizes[selectedScenarioSize]);
        }

        private static void DrawScaled()
        {
            if (Event.current.type == EventType.Repaint)
            {
                DrawDefenseMarkers();
                DrawHorseRally();
                DrawTitans();
                DrawOdm();
                DrawCoordinate();
                DrawSurveyFlare();
            }
            DrawFlightStatus();
            DrawCannonControls();
            DrawPossessionShift();
            if (!Visible) return;
            panel.x = Mathf.Clamp(panel.x, 0, Mathf.Max(0, Width - panel.width));
            panel.y = Mathf.Clamp(panel.y, 0, Mathf.Max(0, Height - panel.height));
            panel = GUI.Window(713208, panel, DrawPanel, "");
        }

        private static void DrawPanel(int id)
        {
            Box(new Rect(1,1,panel.width-2,panel.height-2),new Color(.045f,.065f,.065f,.98f));
            GUI.Label(new Rect(15,12,216,30),"立体机动 · 操作说明",title);
            if (GUI.Button(new Rect(panel.width - 112, 10, 64, 26), "难度", button)) OpenDifficulty();
            if(GUI.Button(new Rect(panel.width-38,10,26,26),"×",button))Visible=false;
            GUI.Label(new Rect(15,52,panel.width-30,125),Controls.Help,text);
            GUI.Label(new Rect(15,185,panel.width-30,74),"人物或巨人附身：底栏“附身” / F9\n巨人：WASD移动，鼠标瞄准，L挥击，V冲撞\n营地建设、兵团和远征：底栏“战役”",small);
            GUI.Label(new Rect(15,271,panel.width-30,45),"全部常用操作已集中在游戏底栏的翅膀图标分页。F8只开关本说明。",small);
            GUI.DragWindow(new Rect(0,0,panel.width-115,40));
        }

        internal static void BuildWall()
        {
            if (Walls.Built.Count > 0)
            { Walls.Focus(); Main.Notify("已定位城墙；现有墙体保留"); return; }
            int cx, cy, radius;
            if (!Walls.FindCitadelSite(out cx, out cy, out radius))
            { Main.Notify("三环城墙需要连续陆地；当前没有足够安全空地，请在更大的陆地建造"); return; }
            if (!Walls.BuildCitadel(cx, cy, radius)) return;
            WorldTile camp;if(Walls.TryCamp(out camp))Events.StartAt(camp);
            Walls.Focus();
            Main.Notify("玛利亚、罗塞、希娜三环城墙已建成 · 四向突出城区 · 城门暂时封闭");
        }

        internal static void DeployCorps()
        {
            if(Campaign.Enabled){Campaign.Enroll();return;}
            WorldTile tile = CenterTile();
            if (tile == null) { Main.Notify("视野中心没有可用陆地"); return; }
            int placed = Corps.Deploy(tile, 6, 5);
            if (placed > 0) Main.Notify("调查兵团已就位：" + Corps.Alive + " 名");
        }

        internal static void TriggerEvent() { RallyToCamp(); }

        private static void RallyToCamp()
        {
            Main.Notify(Events.Objective + " · 绿色圆环为营地；14格内无巨人时可安全补给。");
        }

        private static void DrawHorseRally()
        {
            WorldTile tile = Horses.RallyTile();
            if (tile == null || !Project(tile.posV3, out Vector2 point) ||
                point.x < 0 || point.x > Width || point.y < 0 || point.y > Height) return;
            Color green = new Color(.55f, .86f, .53f, .9f);
            Circle(point, 7, green, 2);
            Line(point, point + Vector2.up * 21, 2, green);
            Line(point + Vector2.up * 20, point + new Vector2(10, -15), 3, green);
            GUI.Label(new Rect(point.x + 12, point.y - 27, 110, 22), "马匹集结", small);
        }

        private static void DrawDefenseMarkers()
        {
            if (Events.Enabled && !Titans.PracticeActive)
            {
                Vector2 camp, edge;
                if (Project(Events.Center, out camp) && Project(Events.Center + Vector2.right * 6, out edge))
                {
                    Color green = new Color(0.38f, 0.95f, 0.65f, 0.8f);
                    Circle(camp, Vector2.Distance(camp, edge), green, 2);
                    Line(camp, camp + Vector2.up * 25, 2, green);
                    GUI.Label(new Rect(camp.x + 7, camp.y - 25, 160, 24), "营地 · 落地自动补给", small);
                }
            }
            foreach (Corps.Member m in Corps.Squad)
            {
                bool mountedHook = m.HorseHookUntil > Main.SimulationTime && Horses.Mounted(m);
                if (!mountedHook && !Corps.OwnsMovement(m.Actor)) continue;
                DrawRig(m.Actor, m.Altitude, m.Facing, m.Left, m.Right, m.Flying,
                    m.Boosting, m.SlashAt, m.SlashDirection);
                if (Main.SimulationTime < m.HitUntil) DrawHit(m.HitPoint, true);
            }
            Actor danger = Titans.Nearest(Grapple.Scout != null ? Grapple.Scout.current_position : Events.Center, 80);
            if (danger != null)
            {
                Vector2 target; Project(Motions.BodyPoint(danger), out target);
                if (target.x < 30 || target.x > Width - 30 || target.y < 130 || target.y > Height - 185)
                {
                    Vector2 marker = new Vector2(Mathf.Clamp(target.x, 390, Width - 100), Mathf.Clamp(target.y, 145, Height - 190));
                    Vector2 direction = (target - marker).normalized, normal = new Vector2(-direction.y, direction.x);
                    Line(marker - direction * 12, marker + direction * 12, 3, Red);
                    Line(marker + direction * 12, marker + direction * 3 + normal * 7, 3, Red);
                    Line(marker + direction * 12, marker + direction * 3 - normal * 7, 3, Red);
                    GUI.Label(new Rect(marker.x - 55, marker.y + 14, 130, 24), "附近巨人 · " + Mathf.CeilToInt(Vector2.Distance(danger.current_position, Grapple.Scout != null ? Grapple.Scout.current_position : Events.Center)) + "格", small);
                }
            }
        }

        private static void DrawSurveyFlare()
        {
            // Several rockets can burn at once: a red sighting, a black abnormal
            // report and a green route marker are three different facts, and the
            // old single-colour model could only ever show one of them.
            List<SurveyFlare.Plume> plumes = SurveyFlare.Active;
            if (plumes.Count == 0) return;
            // Captions are laid out bottom-up and each one records its own height,
            // so two plumes that land close together do not print their labels on
            // top of each other.
            float captionFloor = float.NegativeInfinity;
            for (int i = 0; i < plumes.Count; i++)
                captionFloor = DrawSurveyPlume(plumes[i], captionFloor);
        }

        private static float DrawSurveyPlume(SurveyFlare.Plume plume, float captionFloor)
        {
            SurveyFlare.Kind kind = plume.Colour;
            float age = plume.DrawnAge;
            if (kind == SurveyFlare.Kind.None || age < 0f || age >= SurveyFlare.SmokeLife) return captionFloor;
            if (!Project(plume.Point, out Vector2 foot)) return captionFloor;
            if (foot.x < -118 || foot.x > Width + 118 || foot.y < -75 || foot.y > Height + 330) return captionFloor;

            // This overlay has a screen-space size floor, with a small boost for the island overview.
            float size = Mathf.Lerp(1f, 1.16f, Mathf.InverseLerp(30f, 140f, Camera.main.orthographicSize));
            SurveyFlarePalette(kind, out Color smoke, out Color edge, out Color signal);
            float fade = 1f - Mathf.SmoothStep(0f, 1f, (age - 5.1f) / (SurveyFlare.SmokeLife - 5.1f));
            float top = DrawSurveySmoke(foot, size, kind, age, fade, smoke, edge, signal);

            // Plot the flare head, including the first few frames before its smoke has built up.
            if (age < .78f)
            {
                float flight = Mathf.Clamp01(age / .68f);
                float glow = 1f - Mathf.SmoothStep(0f, 1f, (age - .46f) / .32f);
                var head = foot + new Vector2(13f * flight, -12f - (105f * flight) * (2f - flight)) * size;
                var trail = foot + new Vector2(6f * flight, -7f - 60f * flight) * size;
                Color light = signal;
                light.a = glow * .82f;
                for (int i = 0; i < 8; i++)
                {
                    Vector2 spark = Vector2.Lerp(trail, head, i / 8f);
                    Box(new Rect(Mathf.Round(spark.x), Mathf.Round(spark.y), 3f * size, 3f * size), light);
                }
                DrawFlareSpark(head, size, light);
                Color hot = new Color(1f, .96f, .76f, glow);
                Box(new Rect(head.x - 3f * size, head.y - 4f * size, 6f * size, 8f * size), hot);
                top = Mathf.Min(top, head.y - 16f * size);
                if (age < .20f)
                {
                    light.a *= 1f - age / .20f;
                    DrawFlareSpark(foot, size * 1.6f, light);
                }
            }

            if (fade > .20f)
            {
                top = Mathf.Min(top, captionFloor - 26f);
                return DrawSurveyFlareCaption(foot, top, kind, signal, fade, plume.Origin);
            }
            return captionFloor;
        }

        private static void SurveyFlarePalette(SurveyFlare.Kind kind, out Color smoke, out Color edge, out Color signal)
        {
            switch (kind)
            {
                case SurveyFlare.Kind.Black:
                    smoke = new Color32(32, 34, 43, 255);
                    edge = new Color32(155, 161, 170, 255);
                    signal = new Color32(188, 193, 198, 255);
                    break;
                case SurveyFlare.Kind.Yellow:
                    smoke = new Color32(228, 171, 42, 255);
                    edge = new Color32(105, 66, 22, 255);
                    signal = new Color32(255, 224, 106, 255);
                    break;
                case SurveyFlare.Kind.Red:
                    smoke = new Color32(191, 46, 46, 255);
                    edge = new Color32(85, 26, 35, 255);
                    signal = new Color32(255, 123, 105, 255);
                    break;
                default:
                    smoke = new Color32(59, 156, 81, 255);
                    edge = new Color32(21, 71, 49, 255);
                    signal = new Color32(144, 234, 121, 255);
                    break;
            }
        }

        private static float DrawSurveyFlareCaption(Vector2 foot, float top, SurveyFlare.Kind kind, Color signal, float fade, string origin)
        {
            if (flareCaption == null)
            {
                flareCaption = new GUIStyle(small)
                {
                    padding = new RectOffset(),
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 15,
                    wordWrap = false,
                    fontStyle = FontStyle.Bold,
                    normal = { textColor = new Color(.98f, .96f, .87f) }
                };
            }

            string caption = SurveyFlare.Caption(kind);
            if (!string.IsNullOrEmpty(origin)) caption += " · " + origin;
            float labelWidth = Mathf.Min(Width - 16f, flareCaption.CalcSize(new GUIContent(caption)).x + 29f);
            if (labelWidth <= 0) return top - 26f;
            var label = new Rect(Mathf.Clamp(foot.x - labelWidth * .5f, 8f, Width - labelWidth - 8f),
                Mathf.Clamp(top - 30f, 6f, Mathf.Max(6f, Height - 31f)), labelWidth, 24f);
            Box(label, new Color(.09f, .11f, .13f, .94f * fade));
            signal.a = fade;
            Box(new Rect(label.x + 2f, label.y + 2f, 3f, label.height - 4f), signal);
            Color old = GUI.color;
            GUI.color = new Color(old.r, old.g, old.b, old.a * fade);
            GUI.Label(new Rect(label.x + 6f, label.y, label.width - 8f, label.height), caption, flareCaption);
            GUI.color = old;
            // Hand the next caption the space this one occupies.
            return label.y - 2f;
        }

        private static float DrawSurveySmoke(Vector2 foot, float size, SurveyFlare.Kind kind, float age,
            float fade, Color smoke, Color edge, Color signal)
        {
            // Hold each frame briefly, so the outline moves in whole pixels.
            const float framesPerSecond = 24f;
            int frame = Mathf.FloorToInt(age * framesPerSecond);
            int slot = KindSlot(kind);
            // Two textures per colour: the plume is rebuilt only when its animation
            // frame changes, and two plumes of the same colour rarely share one.
            // Keying purely on colour meant that with three red rockets of
            // different ages on screen every draw rebuilt the 56x100 texture and
            // re-uploaded it to the GPU, three times a frame.
            int cell = slot * 2 + (frame & 1);
            if (flareSmoke[cell] == null)
            {
                flareSmoke[cell] = new Texture2D(FlareSmokeWidth, FlareSmokeHeight, TextureFormat.RGBA32, false)
                {
                    name = "aot_survey_flare_plume_" + cell,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                flareSmokeFrame[cell] = -1;
            }
            if (frame != flareSmokeFrame[cell])
            {
                RasterizeSurveySmoke(frame / framesPerSecond, smoke, edge, signal, cell);
                flareSmokeFrame[cell] = frame;
            }
            if (flareSmokeTop[cell] == 0) return foot.y;

            float cellSize = 2.45f * size;
            float baseX = Mathf.Round(foot.x);
            float baseY = Mathf.Round(foot.y);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, fade);
            GUI.DrawTexture(new Rect(baseX - FlareSmokeOrigin * cellSize, baseY - FlareSmokeHeight * cellSize,
                FlareSmokeWidth * cellSize, FlareSmokeHeight * cellSize), flareSmoke[cell]);
            GUI.color = old;
            return baseY - flareSmokeTop[cell] * cellSize;
        }

        private static int KindSlot(SurveyFlare.Kind kind)
        {
            switch (kind)
            {
                case SurveyFlare.Kind.Black: return 0;
                case SurveyFlare.Kind.Yellow: return 1;
                case SurveyFlare.Kind.Red: return 2;
                default: return 3;
            }
        }

        private static void RasterizeSurveySmoke(float age, Color smoke, Color edge, Color signal, int slot)
        {
            const float riseTime = 3.95f, emitTime = 3.05f;
            float bottom = Mathf.Max(0f, (age - emitTime) / riseTime) * FlareSmokeHeight;
            float top = Mathf.Min(1f, age / riseTime) * FlareSmokeHeight;
            Color32 rim = Color.Lerp(smoke, edge, .56f);
            Color32 shadow = Color.Lerp(smoke, Color.black, .22f);
            Color32 lit = Color.Lerp(smoke, signal, .27f);
            Color32 body = smoke;
            Color32[] pixels = flareSmokePixels[slot];
            System.Array.Clear(pixels, 0, pixels.Length);
            flareSmokeTop[slot] = 0;

            // One continuous cross-section per row. The two edges billow
            // independently while the core curves upward through both.
            for (int y = Mathf.FloorToInt(bottom); y < top && y < FlareSmokeHeight; y++)
            {
                float row = y + .5f;
                if (row < bottom || row >= top) continue;
                float t = row / FlareSmokeHeight;
                float cap = Mathf.Sqrt(Mathf.Clamp01((top - row) / Mathf.Lerp(4f, 15f, t)));
                float tail = bottom <= 0f ? 1f : Mathf.Sqrt(Mathf.Clamp01((row - bottom) / 9f));
                float carry = Mathf.Lerp(3.6f, 15f, Mathf.Sqrt(t));
                float radius = Mathf.Max(1.7f, carry * cap * tail);
                float sway = Mathf.Sin(t * 7f - age * 1.2f);
                float centre = FlareSmokeOrigin + 13f * t * t + sway * 5f * t;
                float left = centre - radius * (1f + .16f * Mathf.Sin(t * 25f - age * 2f));
                float right = centre + radius * (1f + .13f * Mathf.Sin(t * 21f - age * 2f + 1.6f));
                int start = Mathf.Max(0, Mathf.FloorToInt(left));
                int end = Mathf.Min(FlareSmokeWidth - 1, Mathf.FloorToInt(right));
                float lightEdge = centre + radius * (.27f + .17f * sway);
                float shadowEdge = left + radius * .54f;
                byte alpha = (byte)Mathf.RoundToInt(Mathf.Lerp(248f, 154f, t * t) *
                    Mathf.Lerp(.53f, 1f, cap * tail));
                int index = y * FlareSmokeWidth;
                for (int x = start; x <= end; x++)
                {
                    Color32 pixel = x == start || x == end ? rim : x + .5f < shadowEdge ? shadow :
                        x + .5f < lightEdge ? lit : body;
                    pixel.a = alpha;
                    pixels[index + x] = pixel;
                }
                flareSmokeTop[slot] = y + 1;
            }
            flareSmoke[slot].SetPixels32(pixels);
            flareSmoke[slot].Apply(false, false);
        }

        private static void DrawFlareSpark(Vector2 centre, float size, Color colour)
        {
            float x = Mathf.Round(centre.x);
            float y = Mathf.Round(centre.y);
            Box(new Rect(x - 6f * size, y - 2f * size, 12f * size, 4f * size), colour);
            Box(new Rect(x - 2f * size, y - 6f * size, 4f * size, 12f * size), colour);
        }

        private static void DrawTitans()
        {
            int shown = 0;
            foreach (TitanState s in Titans.Active)
            {
                if (!Titans.Valid(s) || shown >= 60) continue;
                Vector2 center;
                if (!Project(s.Actor.current_position, out center) || center.x < -100 || center.y < -100 || center.x > Width + 100 || center.y > Height + 100) continue;
                shown++;
                if(s.Colossal)
                {
                    float worldToScreen=Screen.height/(Camera.main.orthographicSize*2)/Scale;
                    if(s.ColossalMeleeAt>Main.SimulationTime)
                    {
                        bool stomp=Colossal.GroundMelee(s.ColossalMeleeKind);
                        Color warning=new Color(1,.35f,.12f,.85f);
                        if(stomp)
                        {
                            Vector2 foot;
                            if(Project(s.ColossalMeleePoint,out foot))Circle(foot,Colossal.StompRadius*worldToScreen,warning,3);
                        }
                        else
                        {
                            float angle=-Mathf.Atan2(s.ColossalMeleeDirection.y,s.ColossalMeleeDirection.x);
                            float radius=Colossal.SweepRadius*worldToScreen;
                            float dot=s.ColossalMeleeKind==6?.55f:.3f;
                            float side=Mathf.Sqrt(1-dot*dot);
                            Arc(center,radius,angle-Mathf.Acos(dot),angle+Mathf.Acos(dot),warning,3);
                            Vector2 left,right;
                            Vector2 d=s.ColossalMeleeDirection;
                            Vector2 edgeLeft=new Vector2(d.x*dot-d.y*side,d.y*dot+d.x*side);
                            Vector2 edgeRight=new Vector2(d.x*dot+d.y*side,d.y*dot-d.x*side);
                            if(Project(s.Actor.current_position+edgeLeft*Colossal.SweepRadius,out left))Line(center,left,2,warning);
                            if(Project(s.Actor.current_position+edgeRight*Colossal.SweepRadius,out right))Line(center,right,2,warning);
                        }
                        GUI.Label(new Rect(center.x-90,center.y-78,320,24),
                            s.ColossalMeleeKind==5?"双拳砸地 · 离开落点 / 升高":s.ColossalMeleeKind==6?"对空拍击 · 横移 / 绕背":stomp?"践踏预警 · 离开落脚圈 / 升高":"横扫预警 · 绕背 / 退出扇形",small);
                    }
                    float impactAge=Main.SimulationTime-s.SwingAt;
                    if(Colossal.GroundMelee(s.LastColossalAttack)&&impactAge>=0&&impactAge<.65f)
                    {
                        Vector2 foot;
                        if(Project(s.ColossalMeleePoint,out foot))Circle(foot,
                            Colossal.StompRadius*worldToScreen*Mathf.Clamp01(impactAge/.65f),new Color(.85f,.72f,.48f,1-impactAge/.65f),3);
                    }
                    bool steam=s.SteamWindupUntil>Main.SimulationTime||s.SteamUntil>Main.SimulationTime;
                    bool kick=s.KickAt>Main.SimulationTime;
                    if(steam)
                    {
                        float radius=Colossal.SteamRadius*Screen.height/(Camera.main.orthographicSize*2)/Scale;
                        Circle(center,radius,new Color(1,.35f,.2f,.7f),2);
                    }
                    if(steam||kick||s.ExposedUntil>Main.SimulationTime)
                        GUI.Label(new Rect(center.x-75,center.y-53,250,24),steam?"高热蒸汽 · 持续耗血，远离":kick?"踢墙蓄力 · 远离落脚点":"动作结束 · 绕背斩颈！",small);
                }
                if (Camera.main.orthographicSize < 35 && !s.Abnormal)
                    GUI.Label(new Rect(center.x - 38, center.y - 28, 190, 24), Titans.LookLabel(s.Actor), small);
                if (s.Abnormal)
                    GUI.Label(new Rect(center.x - 30, center.y - 30, 170, 24),
                        s.ExposedUntil > Main.SimulationTime ? "奇行种 · 失衡，绕后！" : "奇行种", small);
                if(Titans.DefenseActive(s))
                    GUI.Label(new Rect(center.x-65,center.y-54,250,24),Titans.DefenseLabel(s.Defense),small);
                if(Titans.Reacting(s))
                    GUI.Label(new Rect(center.x-75,center.y-79,270,24),Titans.ReactionLabel(s),small);
                if(s.ComboStep>0&&(s.AttackAt>0||s.ColossalMeleeAt>0))
                    GUI.Label(new Rect(center.x-65,center.y-102,250,24),Titans.ComboLabel(s),small);
                if(s.Captive!=null)
                {
                    Vector2 captive;
                    if(Project(s.Captive.current_position+Vector2.up*s.Captive.position_height,out captive))
                        Circle(captive,9,Gold,2);
                    GUI.Label(new Rect(center.x-65,center.y-60,280,24),
                        "抓住人类 · "+Mathf.Max(0,s.EatAt-Main.SimulationTime).ToString("0.0")+"秒 · 斩后颈救援",small);
                }
                if (s.PounceWindupUntil > Main.SimulationTime || s.PounceUntil > Main.SimulationTime)
                {
                    Vector2 landing;
                    if (Project(s.Actor.current_position+s.PounceDirection*s.PounceRemaining,out landing))
                    {
                        Line(center,landing,3,new Color(1,.65f,.1f,.85f));
                        Circle(landing,10,Red,2);
                    }
                    GUI.Label(new Rect(center.x-40,center.y+24,220,24),"飞扑预警 · 横向闪避，落地绕背",small);
                }
                if (s.RushWindupUntil > Main.SimulationTime || s.RushUntil > Main.SimulationTime)
                {
                    Vector2 end;
                    if (Project(s.Actor.current_position + s.RushDirection * 12, out end))
                    {
                        Line(center, end, 3, new Color(1, 0.4f, 0.1f, 0.85f));
                        Circle(end, 7, Red, 2);
                    }
                    GUI.Label(new Rect(center.x - 35, center.y + 20, 190, 24), "突进预警 · 横向避让", small);
                }
                if (s.AttackAt > Main.SimulationTime)
                {
                    float radius = Titans.MoveReach(s) * Screen.height / (Camera.main.orthographicSize * 2) / Scale;
                    float halfAngle=Mathf.Acos(Titans.MoveArc(s));
                    Arc(center, radius, -Mathf.Atan2(s.AttackDirection.y, s.AttackDirection.x) - halfAngle,
                        -Mathf.Atan2(s.AttackDirection.y, s.AttackDirection.x) + halfAngle, new Color(1, 0.2f, 0.12f, 0.7f), 3);
                    GUI.Label(new Rect(center.x - 65, center.y + 15, 250, 22), Titans.MoveLabel(s.Move)+"预警"+(s.ComboStep>0?" · 连招 "+(s.ComboStep+1):""), small);
                }
                if (!Main.Options.ShowNapeMarkers) continue;
                if(Shifters.IsForm(s.Actor))continue;
                Vector2 rear;
                if(Grapple.Scout!=null&&Titans.AtNape(s,Grapple.Scout)&&Project(OdmGeometry.NapePoint(s),out rear))
                {
                    Circle(rear,8,Gold,2);
                    GUI.Label(new Rect(rear.x+10,rear.y-10,110,22),"后颈 · 可斩击",small);
                }
                Box(new Rect(center.x - 18, center.y + 9, 36, 4), new Color(0.08f, 0.08f, 0.08f));
                Box(new Rect(center.x - 18, center.y + 9, 36 * Mathf.Clamp01((float)s.Actor.getHealth() / Mathf.Max(1, s.Actor.getMaxHealth())), 4), Gold);
                if(Titans.PoiseRatio(s)>.05f && !Titans.Reacting(s))
                {
                    Box(new Rect(center.x-18,center.y+16,36,3),new Color(.08f,.08f,.08f));
                    Box(new Rect(center.x-18,center.y+16,36*Titans.PoiseRatio(s),3),new Color(.95f,.5f,.15f));
                }
            }
        }

        private static void DrawCannonControls()
        {
            Actor actor=ControllableUnit.getControllableUnit();
            if(!WallCannons.Available(actor))return;
            bool old=GUI.enabled;GUI.enabled=old&&!Main.Paused&&!Main.Typing;
            Rect r=CannonControlRect();
            if(WallCannons.Owns(actor))
            {
                if(GUI.Button(new Rect(r.x,r.y,225,r.height),"开炮 · "+Controls.Label(Controls.Slash),button))WallCannons.FirePlayer();
                if(GUI.Button(new Rect(r.x+230,r.y,120,r.height),"离开炮位",button))WallCannons.TogglePlayer();
            }
            else if(GUI.Button(r,"接管附近城墙炮",button))WallCannons.TogglePlayer();
            GUI.enabled=old;
            if(Event.current.type!=EventType.Repaint)return;
            Vector2 point,normal,direction,aim;
            if(!WallCannons.Preview(actor,out point,out normal,out direction,out aim))return;
            Vector2 center,cursor,barrel;
            if(!Project(point,out center)||!Project(aim,out cursor)||!Project(point+direction*8,out barrel))return;
            float unit=Screen.height/(Camera.main.orthographicSize*2)/Scale;
            float angle=-Mathf.Atan2(normal.y,normal.x);
            Arc(center,WallCannons.Range*unit,angle-WallCannons.Traverse*Mathf.Deg2Rad,angle+WallCannons.Traverse*Mathf.Deg2Rad,new Color(.85f,.73f,.4f,.3f),1);
            Line(center,barrel,2,Gold);Circle(cursor,7,Gold,2);
            Line(cursor+new Vector2(-12,0),cursor+new Vector2(-4,0),1,Gold);
            Line(cursor+new Vector2(4,0),cursor+new Vector2(12,0),1,Gold);
        }

        private static void DrawPossessionShift()
        {
            Actor actor=ControllableUnit.getControllableUnit();
            if(!Shifters.Eligible(actor))return;
            bool form=Shifters.IsForm(actor),pending=Shifters.Pending(actor);
            float rest=Shifters.Rest(actor);
            string label=form?"脱离巨人体":pending?"正在变身…":rest>0?"恢复 "+Mathf.CeilToInt(rest)+" 秒":"变身 · 进击巨人";
            bool enabled=GUI.enabled;
            GUI.enabled=enabled && !Main.Paused && !Main.Typing && !pending && (form || rest<=0);
            // Always process Layout/input events too, not only Repaint. The
            // same rect is reserved by ContainsMouse before world input runs.
            if(GUI.Button(PossessionShiftRect(),label,button))Shifters.TogglePlayer();
            GUI.enabled=enabled;
        }

        private static void DrawFlightStatus()
        {
            Actor controlled=ControllableUnit.getControllableUnit();
            if(WallCannons.Owns(controlled))
            {
                float cx=Width*.5f-175,cy=Height-170;
                Box(new Rect(cx,cy,350,65),new Color(.035f,.055f,.06f,.94f));
                GUI.Label(new Rect(cx+10,cy+4,330,55),WallCannons.Status(controlled),small);
                return;
            }
            if(Titans.IsTitan(controlled))
            {
                TitanState titan=Titans.Track(controlled);
                float px=Width*0.5f-175,py=Height-170;
                Box(new Rect(px,py,350,65),new Color(0.035f,0.055f,0.06f,0.94f));
                string action=Titans.Reacting(titan)?Titans.ReactionLabel(titan):Titans.DefenseActive(titan)?Titans.DefenseLabel(titan.Defense):titan.PounceWindupUntil>Main.SimulationTime?"飞扑蓄力":titan.PounceUntil>0?"飞扑":titan.RushWindupUntil>Main.SimulationTime?"冲撞蓄力":titan.RushUntil>Main.SimulationTime?"冲锋":titan.AttackAt>Main.SimulationTime?Titans.MoveLabel(titan.Move)+"准备":titan.ExposedUntil>Main.SimulationTime?"恢复中":titan.Running?"奔跑":"巨人操控";
                GUI.Label(new Rect(px+12,py+6,330,24),Shifters.IsForm(controlled)?"进击巨人 · "+Mathf.CeilToInt(Shifters.Remaining(controlled))+"秒 · 生命 "+controlled.getHealth():action+" · 生命 "+controlled.getHealth()+" / "+controlled.getMaxHealth(),text);
                GUI.Label(new Rect(px+12,py+31,330,26),Titans.ComboLabel(titan)!=""?Titans.ComboLabel(titan)+(titan.ComboLeft>0?" · "+Controls.Label(Controls.Slash)+"接招":" · 终结后进入收招"):"WASD · "+Controls.Label(Controls.Slash)+"攻击 · "+Controls.Label(Controls.Release)+"防御/方向闪避 · "+Controls.Label(Controls.Boost)+"奔跑/飞扑",small);
                return;
            }
            if (Grapple.Scout == null) return;
            if(Shifters.Eligible(Grapple.Scout))GUI.Label(new Rect(Width*.5f-175,Height-199,500,25),Shifters.Status(Grapple.Scout),small);
            float x = Width * 0.5f - 175, y = Height - 170;
            Box(new Rect(x, y, 350, 65), new Color(0.035f, 0.055f, 0.06f, 0.94f));
            OdmHook guide=Grapple.Lead;
            string state=guide!=null?Grapple.HookCount+" 索 · "+(guide.Actor==null?"地形挂点":OdmGeometry.HookBand(guide.Level)+"牵引"):
                Grapple.Flying?"脱索滑翔":"地面";
            GUI.Label(new Rect(x+12,y+7,330,22),state+"  |  "+Grapple.Velocity.magnitude.ToString("0")+" 格/秒",text);
            Box(new Rect(x + 12, y + 37, 220, 7), new Color(0.15f, 0.2f, 0.22f));
            Box(new Rect(x + 12, y + 37, 220 * Grapple.Gas / Main.Options.GasCapacity, 7), Grapple.Gas < 20 ? Red : new Color(0.36f, 0.76f, 0.82f));
            GUI.Label(new Rect(x + 243, y + 31, 100, 24), "刃 " + Grapple.Blades + " / 20", small);
            GUI.Label(new Rect(x + 12, y + 46, 325, 20), Controls.Label(Controls.Hook) + " 双索 · A/D绕后 · " + Controls.Label(Controls.Boost) + "喷气 · " + Controls.Label(Controls.Slash) + "斩击", small);
        }

        private static void DrawOdm()
        {
            if (Grapple.Scout == null) return;
            DrawRig(Grapple.Scout, Grapple.Altitude, Grapple.Facing, Grapple.Left, Grapple.Right,
                Grapple.Flying, Grapple.Boosting, Grapple.SlashAtTime, Grapple.SlashDirection);
            if (Main.SimulationTime < Grapple.HitUntil) DrawHit(Grapple.HitPoint, Grapple.LastHitRear);
            if (!Main.PointerBlocked)
            {
                Grapple.HookAim hook;
                Vector2 mouse=World.world.getMousePos(),aim;
                bool valid=Grapple.TryAim(mouse,out hook);
                if(!Project(valid?hook.Display:mouse,out aim))return;
                Color c=valid&&Grapple.InHookRange(hook)?Gold:new Color(.6f,.75f,.8f,.5f);
                Circle(aim,valid?8:5,c,1.5f);
                if(valid&&hook.Titan!=null)
                    GUI.Label(new Rect(aim.x+10,aim.y-9,65,20),OdmGeometry.HookBand(hook.Level)+"挂点",small);
            }
        }

        // Player and autonomous scouts use one rig and the same hook state.
        private static void DrawRig(Actor actor, float altitude, Vector2 facing, OdmHook left, OdmHook right,
            bool flying, bool boosting, float slashAt, Vector2 slashDirection)
        {
            Vector2 feet, body;
            Vector2 modelSize=Motions.ModelSize(actor);
            Vector2 waist=actor.current_position+Vector2.up*(altitude+modelSize.y*(Corps.IsMounted(actor)?1.05f:.4f));
            if (!Project(actor.current_position, out feet) || !Project(waist, out body)) return;
            // World-space attachment points are projected every frame, so the kit
            // and cables share the exact camera transform used by the native actor.
            Vector2 heading = new Vector2(facing.x, -facing.y).normalized;
            
            Vector2 beltLeft,beltRight;
            Project(waist+Vector2.left*modelSize.x*0.12f,out beltLeft);
            Project(waist+Vector2.right*modelSize.x*0.12f,out beltRight);
            bool player=actor==Grapple.Scout;
            DrawCable(left,beltLeft,!player||left==Grapple.Lead);
            DrawCable(right,beltRight,!player||right==Grapple.Lead);
            Circle(feet + Vector2.up * 2, 5, new Color(0, 0, 0, 0.45f), 2);
            if (flying && (left.Attached || right.Attached || boosting))
            {
                for (int i = 1; i <= 7; i++)
                {
                    Vector2 tail = body - heading * (7 + i * (boosting ? 8 : 4));
                    float flicker = Mathf.Sin(Main.SimulationTime * 25 + i * 2) * 2;
                    tail += new Vector2(-heading.y, heading.x) * flicker;
                    Color steam = new Color(0.82f, 0.95f, 1, (1 - i / 8f) * (boosting ? 0.65f : 0.3f));
                    Circle(tail, (boosting ? 5 : 3) + i * 0.35f, steam, 2);
                }
            }
            if (Main.SimulationTime - slashAt < 0.38f)
            {
                float t = Mathf.Clamp01((Main.SimulationTime - slashAt) / 0.38f);
                Vector2 direction = new Vector2(slashDirection.x, -slashDirection.y);
                float start = Mathf.Atan2(direction.y, direction.x) - 1.3f + t * 2;
                Arc(body, 30, start, start + 1.5f, new Color(0.8f, 0.96f, 1, 1 - t), 4);
                Arc(body, 23, start - 0.3f, start + 1.2f, new Color(1, 1, 1, 1 - t), 2);
            }
        }

        private static void DrawHit(Vector2 point, bool rear)
        {
            Vector2 p; if (!Project(point, out p)) return;
            Color color = rear ? Gold : Color.white;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4;
                Vector2 v = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Line(p + v * 6, p + v * 18, 2, color);
            }
        }

        private static void DrawCable(OdmHook hook,Vector2 origin,bool pulling)
        {
            if (!hook.Attached || (hook.Actor != null && (!hook.Actor.exists || hook.Actor.id != hook.Id || !hook.Actor.isAlive()))) return;
            Vector2 end;
            Vector2 attachment=OdmGeometry.VisibleAnchor(hook);
            if (!Project(attachment, out end)) return;
            float t = Mathf.Clamp01((Main.SimulationTime - hook.FiredAt) / 0.12f);
            end = Vector2.Lerp(origin, end, t);
            Vector2 mid=(origin+end)*.5f+Vector2.down*(pulling?0:Mathf.Min(12,Vector2.Distance(origin,end)*.085f));
            Color cord=pulling?new Color(.8f,.89f,.91f):new Color(.63f,.72f,.75f,.6f);
            Line(origin+Vector2.one,mid+Vector2.one,2,new Color(.02f,.04f,.05f,.7f));
            Line(mid+Vector2.one,end+Vector2.one,2,new Color(.02f,.04f,.05f,.7f));
            Line(origin,mid,1.2f,cord);Line(mid,end,1.2f,cord);
            Vector2 v = (end - origin).normalized, normal = new Vector2(-v.y, v.x);
            Line(end - v * 7, end, 3, Gold);
            Line(end, end - v * 3 + normal * 4, 2, Gold);
            Line(end, end - v * 3 - normal * 4, 2, Gold);
        }

        private static void Circle(Vector2 center, float radius, Color color, float width)
        { Arc(center, radius, 0, Mathf.PI * 2, color, width); }
        private static void Arc(Vector2 center, float radius, float from, float to, Color color, float width)
        {
            Vector2 previous = center + new Vector2(Mathf.Cos(from), Mathf.Sin(from)) * radius;
            for (int i = 1; i <= 24; i++)
            {
                float a = Mathf.Lerp(from, to, i / 24f);
                Vector2 next = center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                Line(previous, next, width, color); previous = next;
            }
        }

        private static bool Project(Vector2 position, out Vector2 screen)
        {
            Camera camera = Camera.main;
            if (camera == null) { screen = Vector2.zero; return false; }
            Vector3 p = camera.WorldToScreenPoint(position);
            screen = new Vector2(p.x, Screen.height - p.y) / Scale;
            // WorldBox's orthographic camera sits at z=0, as do the planar actor
            // coordinates. Depth zero is valid here; a perspective-style test hides
            // every rope and nape marker.
            return !float.IsNaN(p.x) && !float.IsNaN(p.y) && !float.IsInfinity(p.x) && !float.IsInfinity(p.y);
        }

        private static void Box(Rect rect, Color color)
        {
            Color old = GUI.color; GUI.color = color; GUI.DrawTexture(rect, pixel); GUI.color = old;
        }

        private static void Line(Vector2 a, Vector2 b, float width, Color color)
        {
            Matrix4x4 old = GUI.matrix;
            GUI.matrix = old * Matrix4x4.TRS(a, Quaternion.Euler(0, 0, Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg), Vector3.one);
            Box(new Rect(0, -width / 2, Vector2.Distance(a, b), width), color);
            GUI.matrix = old;
        }
    }
}
