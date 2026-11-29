using System;
using System.Collections.Generic;
using UnityEngine;
using NCMS.Utils;
using HarmonyLib;
using System.Reflection;

namespace AotWings
{
    // Native entities and sprites. Only campaign economy/queues are mod-owned.
    internal static class CampaignBuildings
    {
        private static readonly string[] Originals={"windmill_human_0","market_human","mine","library_human","temple_human","watch_tower_human","house_human_1","barracks_human"};
        private static readonly Vector2[] Offsets={new Vector2(-10,-7),new Vector2(0,-9),new Vector2(10,-7),new Vector2(-7,5),new Vector2(7,5)};
        private static readonly Building[] Cached=new Building[13];
        private static CampaignSave bound;
        private const int HeadquartersAsset = 7, HeadquartersSlot = 14;
        // A fundament of (half,half,half,half) covers 2*half+1 tiles per axis.
        // Five gives the 11x11 survey corps headquarters: a step up from the
        // native 7x5 barracks without eating half the camp.
        internal const int HeadquartersHalf = 5;
        private const float LegacyHeadquartersArtWidth = 14f;
        // Art is scaled on its own axis, not by the reserved tiles: the sprite
        // draws the tower plus its yard as one picture. Trimmed from the old
        // 24.3 so it still reads as sitting inside an 11x11 plot.
        internal const float ExpandedHeadquartersArtWidth = 20.5f;
        private const string LegacyHeadquartersId = "aot_camp_native_7";
        private const string ExpandedHeadquartersId = "aot_camp_native_7_expanded";
        private const string HeadquartersArtPath = "aot/campaign/survey_headquarters";
        private static Sprite headquartersSource, headquartersFrame;
        internal static BuildingAsset LegacyHeadquarters { get; private set; }
        internal static BuildingAsset ExpandedHeadquarters { get; private set; }
        internal static bool HasHeadquartersInstances =>
            LegacyHeadquarters?.buildings.Count > 0 || ExpandedHeadquarters?.buildings.Count > 0;
        private static Building stable, headquarters;
        private static float nextHeadquartersCheck;
        private static readonly MethodInfo CanPlace=AccessTools.Method(typeof(BuildingManager),"canBuildFrom");
        private static readonly MethodInfo AddNative=AccessTools.Method(typeof(BuildingManager),"addBuilding",new[]{typeof(BuildingAsset),typeof(WorldTile),typeof(bool),typeof(bool),typeof(BuildPlacingType)});
        private static readonly MethodInfo UpdateBuild=AccessTools.Method(typeof(Building),"updateBuild");
        private static readonly MethodInfo InitAnimation=AccessTools.Method(typeof(Building),"initAnimationData");
        private static readonly MethodInfo UpgradeNative = AccessTools.Method(typeof(Building), "upgradeBuilding");
        private static readonly MethodInfo RemoveNative = AccessTools.Method(typeof(Building), "removeBuildingFinal");
        private static void BeginConstruction(Building b){b.setUnderConstruction();InitAnimation.Invoke(b,null);}
        private static BuildingAsset AssetOf(Building b){return b==null?null:AssetManager.buildings.get(((BuildingData)b.getData()).asset_id);}
        private static string Id(int i){return "aot_camp_native_"+i;}
        internal static void Register()
        {
            for(int i=0;i<Originals.Length;i++)
                RegisterNative(i, Id(i));
            RegisterNative(HeadquartersAsset, ExpandedHeadquartersId);
        }

        internal static bool IsHeadquartersAsset(string id) => id == LegacyHeadquartersId || id == ExpandedHeadquartersId;

        internal static float HeadquartersArtWidth(string id) => id == ExpandedHeadquartersId ? ExpandedHeadquartersArtWidth : LegacyHeadquartersArtWidth;

        private static void RegisterNative(int i, string id)
        {
            BuildingAsset original = AssetManager.buildings.get(Originals[i]);
            if (original == null) throw new InvalidOperationException("Missing native building " + Originals[i]);
            BuildingAsset a = AssetManager.buildings.clone(id, Originals[i]);
            a.sprite_path = string.IsNullOrEmpty(original.sprite_path) ? original.main_path + original.id : original.sprite_path;
            if (i == HeadquartersAsset)
            {
                // Older worlds load the original footprint before migration checks nearby tiles.
                // A fundament of (n,n,n,n) is 2n+1 tiles on each axis, so five is
                // the 11x11 headquarters.
                int half = id == ExpandedHeadquartersId ? HeadquartersHalf : 3;
                a.fundament = new BuildingFundament(half, half, half, half);
                a.buildings = new HashSet<Building>();
                if (id == ExpandedHeadquartersId) ExpandedHeadquarters = a;
                else LegacyHeadquarters = a;
            }
            a.city_building=false;a.can_be_abandoned=false;a.can_be_demolished=false;
            a.can_be_upgraded=false;a.upgrade_to=id == LegacyHeadquartersId ? ExpandedHeadquartersId : "";a.upgraded_from="";
            a.ignored_by_cities=true;a.kingdom="nature";a.civ_kingdom="";
            a.has_kingdom_color=false;a.tower=false;a.book_slots=0;
            a.atlas_asset=original.atlas_asset;
            a.step_action=null;a.has_step_action=false;
            a.check_for_close_building=false;
            // Load the native animation container as a fallback for custom art.
            a.checkSpritesAreLoaded();
            if (i == HeadquartersAsset) UseHeadquartersArt(a);
            Localization.addLocalization(id,i==HeadquartersAsset?"调查兵团总部":i==6?"马厩":i<5?CampaignModel.FacilityName(i):"调查兵团前哨");
        }

        [HarmonyPatch(typeof(BuildingAsset), nameof(BuildingAsset.loadBuildingSprites))]
        private static class HeadquartersSpriteReload
        {
            private static void Postfix(BuildingAsset __instance)
            {
                // Game startup preloads every building again after mod registration.
                if (IsHeadquartersAsset(__instance.id)) UseHeadquartersArt(__instance);
            }
        }

        private static void UseHeadquartersArt(BuildingAsset asset)
        {
            // Keep the native animation container as a fallback if the content loader
            // cannot resolve the named main frame. A building with no frames can
            // interrupt the render pass for the entire map.
            Sprite[] frames = SpriteTextureLoader.getSpriteList(HeadquartersArtPath, true);
            if (frames == null || frames.Length != 1 || frames[0] == null ||
                frames[0].name != "main_0" ||
                asset.building_sprites?.animation_data.Count is not > 0)
            {
                Main.LogInfo("AOT_BUILDING headquarters art unavailable, using native barracks");
                return;
            }

            Sprite source = frames[0];
            if (headquartersSource != source || headquartersFrame == null)
            {
                headquartersSource = source;
                var pivot = new Vector2(.5f, HeadquartersGround.ArtPivotY / source.rect.height);
                headquartersFrame = Sprite.Create(source.texture, source.rect, pivot, source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
                headquartersFrame.name = source.name;
            }
            Sprite frame = headquartersFrame;
            frames = new[] { frame };
            var nativeSprites = asset.building_sprites;
            var sprites = new BuildingSprites
            {
                construction = nativeSprites.construction,
                map_icon = nativeSprites.map_icon
            };
            foreach (BuildingAnimationData native in nativeSprites.animation_data)
            {
                sprites.animation_data.Add(new BuildingAnimationData
                {
                    main = frames,
                    main_disabled = frames,
                    special = frames,
                    ruins = native?.ruins is { Length: > 0 } ruins ? ruins : frames
                });
            }

            // The sprite projects the tower and yard into one image. Size it
            // independently of the ground tiles reserved by the building.
            float displayWidth = HeadquartersArtWidth(asset.id);
            float scale = displayWidth / frame.rect.width;
            if (asset.shadow) DynamicSpriteCreator.createBuildingShadow(asset, frame, false);
            asset.scale_base = new Vector3(scale, scale, 1);
            asset.building_sprites = sprites;
            Main.LogInfo($"AOT_BUILDING headquarters art loaded frame={frame.name} pixels={frame.rect.width} displayWidth={displayWidth} footprint={asset.fundament.width}x{asset.fundament.height}");
        }
        internal static void Reset()
        {
            bound = null; stable = headquarters = null; nextHeadquartersCheck = 0;
            Array.Clear(Cached, 0, Cached.Length);
        }
        internal static void Bind()
        {
            if(!Campaign.Enabled)return;
            CampaignSave s=Campaign.Save;
            if(ReferenceEquals(bound,s))return;
            Reset();bound=s;
            if(string.IsNullOrEmpty(s.CampKey))s.CampKey=Guid.NewGuid().ToString("N");
            if(s.BuildingIds==null||s.BuildingIds.Length!=13)s.BuildingIds=new long[13];
            // Migration runs once. Missing or destroyed saved entities never
            // regenerate merely because the player loads a world.
            if(!s.NativeBuildingsInitialized)
            {
                s.NativeBuildingsInitialized=true;
                for(int i=0;i<5;i++)if(Campaign.Data.Facilities[i]>0)
                    Create(i,FindSite(i,Campaign.Home+Offsets[i],18),false);
                for(int r=0;r<8;r++)if(Campaign.Data.Regions[r]>=3)EstablishOutpost(r);
                if(Campaign.Data.QueueKind==1&&Campaign.Data.QueueIndex>=0)
                {
                    int i=Campaign.Data.QueueIndex;
                    Building b=Get(i)??Create(i,FindSite(i,Campaign.Home+Offsets[i],18),true);
                    if(b!=null)BeginConstruction(b);
                }
            }
            RefreshOperational();
        }
        internal static Building Get(int slot)
        {
            if(!Campaign.Enabled||slot<0||slot>=13)return null;
            CampaignSave s=Campaign.Save;
            if(s.BuildingIds==null||s.BuildingIds.Length!=13)return null;
            long id=s.BuildingIds[slot];if(id<=0)return null;
            Building b=Cached[slot];
            if(Matches(b,id,slot))return b;
            Cached[slot]=null;
            // Tile occupancy sees same-frame spawns before the native manager
            // commits its pending container. Saved buildings use the manager.
            Building candidate=World.world.buildings.get(id);
            if(Matches(candidate,id,slot)){Cached[slot]=candidate;return candidate;}
            return null;
        }
        internal static Building Stable()
        {
            if (!Campaign.Enabled || Campaign.Save.StableId <= 0) return null;
            long id = Campaign.Save.StableId;
            if (Matches(stable, id, 13)) return stable;
            stable = World.world.buildings.get(id);
            return Matches(stable, id, 13) ? stable : null;
        }

        internal static Building BuildStable()
        {
            Bind();
            if (Stable() != null) return stable;
            Vector2 desired = Campaign.Home + new Vector2(12, 7);
            for (int radius = 0; radius <= 17; radius++)
            for (int x = -radius; x <= radius; x++)
            for (int y = -radius; y <= radius; y++)
            {
                if (Mathf.Abs(x) != radius && Mathf.Abs(y) != radius) continue;
                WorldTile tile = World.world.GetTile(Mathf.RoundToInt(desired.x) + x, Mathf.RoundToInt(desired.y) + y);
                BuildingAsset asset = AssetManager.buildings.get(Id(6));
                if (!SafeFootprint(tile, asset, true)) continue;
                if (Walls.Contains(Campaign.Home, 0) && !Walls.Contains(tile.posV3, -4)) continue;
                Building building = (Building)AddNative.Invoke(World.world.buildings, new object[] { asset, tile, true, false, BuildPlacingType.New });
                if (building == null) continue;
                BuildingData data = (BuildingData)building.getData();
                data.addFlag("aot_facility");
                data.set("aot_camp_key", Campaign.Save.CampKey);
                data.set("aot_camp_slot", 13);
                Campaign.Save.StableId = building.id;
                return stable = building;
            }
            return null;
        }

        private static bool Matches(Building b,long id,int slot)
        {
            if (b == null || !b.exists || b.id != id || !b.isUsable()) return false;
            BuildingData d=(BuildingData)b.getData();string key;int kind;
            if (slot == HeadquartersSlot ? !IsHeadquartersAsset(d.asset_id) : d.asset_id != Id(slot < 5 ? slot : slot == 13 ? 6 : 5)) return false;
            d.get("aot_camp_key",out key,"");d.get("aot_camp_slot",out kind,-1);
            return key==Campaign.Save.CampKey&&kind==slot&&d.hasFlag("aot_facility");
        }
        internal static Building SurveyHeadquarters()
        {
            if (!Campaign.Enabled || Campaign.Save.SurveyHeadquartersId <= 0) return null;
            long id = Campaign.Save.SurveyHeadquartersId;
            if (!Matches(headquarters, id, HeadquartersSlot))
                headquarters = World.world.buildings.get(id);
            return Matches(headquarters, id, HeadquartersSlot) ? headquarters : null;
        }

        internal static void EnsureSurveyHeadquarters()
        {
            float now = Main.SimulationTime;
            if (now < nextHeadquartersCheck) return;
            nextHeadquartersCheck = now + 10;
            Building existing = SurveyHeadquarters();
            BuildingAsset previousAsset = AssetOf(existing);
            if (previousAsset?.id == ExpandedHeadquartersId || Events.Phase == DefensePhase.Assault ||
                Titans.Nearest(Campaign.Home, 20) != null) return;

            BuildingAsset asset = AssetManager.buildings.get(ExpandedHeadquartersId);
            if (existing != null && ExpandHeadquarters(existing, previousAsset, asset)) return;

            Vector2 preferred = Campaign.Home + new Vector2(-9, 10);
            Vector2 desired = existing == null ? preferred : (Vector2)existing.current_position;
            WorldTile site = FindSite(asset, desired, 18, camp: true);
            if (site == null) site = FindSite(asset, Campaign.Home, 25, camp: true);
            if (site == null) { nextHeadquartersCheck = now + 30; return; }

            Building building = (Building)AddNative.Invoke(World.world.buildings,
                new object[] { asset, site, true, false, BuildPlacingType.New });
            if (building == null) return;
            BuildingData data = (BuildingData)building.getData();
            data.addFlag("aot_facility");
            data.set("aot_camp_key", Campaign.Save.CampKey);
            data.set("aot_camp_slot", HeadquartersSlot);
            Campaign.Save.SurveyHeadquartersId = building.id;
            headquarters = building;
            if (existing != null)
            {
                RemoveNative.Invoke(existing, null);
                Main.Notify("调查兵团总部已迁至营地内的新址，扩建至 11×11 格。");
            }
            else Main.Notify("调查兵团总部已建成。无任务的调查兵会在附近训练。");
        }

        private static bool ExpandHeadquarters(Building building, BuildingAsset oldAsset, BuildingAsset expandedAsset)
        {
            if (!SafeFootprint(building.current_tile, expandedAsset, camp: true, existing: building)) return false;

            // Use the native upgrade to preserve the building's ID, tags and position.
            oldAsset.can_be_upgraded = true;
            try
            {
                if (!(bool)UpgradeNative.Invoke(building, null)) return false;
            }
            finally { oldAsset.can_be_upgraded = false; }

            if (!ReferenceEquals(oldAsset.buildings, expandedAsset.buildings)) oldAsset.buildings.Remove(building);
            building.current_scale = expandedAsset.scale_base;
            Main.Notify("调查兵团总部已在原址扩建至 11×11 格。");
            return true;
        }

        internal static bool IsDamaged(int i)
        {return Campaign.Enabled&&i>=0&&i<5&&Campaign.Data.Facilities[i]>0&&Get(i)==null;}
        internal static int Level(int i)
        {
            Building b=Get(i);
            if(Campaign.Enabled&&(Campaign.Data.QueueKind==1||Campaign.Data.QueueKind==3)&&Campaign.Data.QueueIndex==i)return 0;
            return b!=null&&!b.isUnderConstruction()?Campaign.Data.Facilities[i]:0;
        }
        internal static string Status(int i)
        {
            if(!Campaign.Enabled)return "";
            if(IsDamaged(i)){int l=Campaign.Data.Facilities[i];return "已毁损 · 重建 粮"+(10+l*5)+" 材"+(25+l*20)+" / "+(35+l*20)+"秒";}
            Building b=Get(i);
            return b==null?"未建设":b.isUnderConstruction()||((Campaign.Data.QueueKind==1||Campaign.Data.QueueKind==3)&&Campaign.Data.QueueIndex==i)?"原生建筑 · 施工中":"原生建筑 · 运作中";
        }
        private static bool SafeFootprint(WorldTile center,BuildingAsset asset,bool camp,Building existing=null)
        {
            if(center==null)return false;
            BuildingFundament f=asset.fundament;
            Walls.Wall inner = null;
            if (camp)
            {
                foreach (Walls.Wall w in Walls.Built)
                {
                    if (SiegeEvents.Enabled && w.Ring < SiegeEvents.FrontRing) continue;
                    bool homeInside = w.Circular ? WallPlan.Inside(Mathf.RoundToInt(Campaign.Home.x - w.CenterX), Mathf.RoundToInt(Campaign.Home.y - w.CenterY), w.Radius - 3) :
                        Mathf.Abs(Campaign.Home.x - w.CenterX) < w.Half - 3 && Mathf.Abs(Campaign.Home.y - w.CenterY) < w.Half - 3;
                    if (homeInside && (inner == null || w.Half < inner.Half)) inner = w;
                }
            }
            for(int x=center.x-f.left-1;x<=center.x+f.right+1;x++)
            for(int y=center.y-f.bottom-1;y<=center.y+f.top+1;y++)
            {
                WorldTile t=World.world.GetTile(x,y);
                if(!Titans.Land(t)||t.isOnFire()||Walls.IsWallTile(t))return false;
                // Leave one tile between buildings. Flora can be cleared by
                // the native placing system; houses and ruins stay untouched.
                if(t.building!=null && t.building!=existing && AssetOf(t.building)?.flora!=true)return false;
                if(camp)
                {
                    if(Vector2.Distance(t.posV3,Campaign.Home)>27)return false;
                    if(inner!=null&&(inner.Circular?!WallPlan.Inside(x-inner.CenterX,y-inner.CenterY,inner.Radius-4):
                        Mathf.Abs(x-inner.CenterX)>inner.Half-4||Mathf.Abs(y-inner.CenterY)>inner.Half-4))return false;
                }
            }
            return (bool)CanPlace.Invoke(World.world.buildings,new object[]{center,asset,null,BuildPlacingType.New,false});
        }
        internal static WorldTile FindSite(int slot,Vector2 desired,int radius)
        {
            return FindSite(AssetManager.buildings.get(Id(slot<5?slot:5)), desired, radius, slot<5);
        }
        private static WorldTile FindSite(BuildingAsset asset, Vector2 desired, int radius, bool camp)
        {
            int cx=Mathf.RoundToInt(desired.x),cy=Mathf.RoundToInt(desired.y);
            for(int r=0;r<=radius;r++)for(int x=-r;x<=r;x++)for(int y=-r;y<=r;y++)
            {
                if(r>0&&Mathf.Abs(x)!=r&&Mathf.Abs(y)!=r)continue;
                WorldTile t=World.world.GetTile(cx+x,cy+y);
                if(SafeFootprint(t,asset,camp))return t;
            }
            return null;
        }
        private static Building Create(int slot,WorldTile tile,bool construction)
        {
            if(tile==null)return null;
            BuildingAsset a=AssetManager.buildings.get(Id(slot<5?slot:5));
            if(!SafeFootprint(tile,a,slot<5))return null;
            Building b=(Building)AddNative.Invoke(World.world.buildings,new object[]{a,tile,true,false,BuildPlacingType.New});
            if(b==null)return null;
            BuildingData d=(BuildingData)b.getData();
            d.addFlag("aot_facility");d.set("aot_camp_key",Campaign.Save.CampKey);d.set("aot_camp_slot",slot);
            Campaign.Save.BuildingIds[slot]=b.id;Cached[slot]=b;
            if(construction)BeginConstruction(b);
            Main.LogInfo("AOT_BUILDING created slot="+slot+" id="+b.id+" native="+Originals[slot<5?slot:5]+" at="+tile.x+","+tile.y);
            return b;
        }
        internal static bool Build(int i)
        {
            Bind();if(i<0||i>=5)return false;
            CampaignModel d=Campaign.Data;
            bool damaged=IsDamaged(i);Building b=Get(i);WorldTile tile=null;
            if(b==null)
            {
                tile=FindSite(i,Campaign.Home+Offsets[i],18);
                if(tile==null){d.LastResult="营地没有可用建筑空地，请留出城墙内部的陆地空间。";return false;}
            }
            string before=Newtonsoft.Json.JsonConvert.SerializeObject(d);
            if(!(damaged?d.TryRebuild(i):d.TryBuild(i)))return false;
            if(b==null)b=Create(i,tile,true);
            if(b==null){Campaign.Save.Progress=Newtonsoft.Json.JsonConvert.DeserializeObject<CampaignModel>(before);Campaign.Data.LastResult="建筑放置失败，资源已退回。";RefreshOperational();return false;}
            BeginConstruction(b);RefreshOperational();return true;
        }
        internal static void BeforeTick()
        {
            Bind();CampaignModel d=Campaign.Data;
            if(d.QueueKind==2&&Level(3)<=0)
            {
                d.QueueKind=0;d.QueueIndex=-1;d.QueueSeconds=d.QueueTotal=0;
                d.LastResult="学院被毁，研究中止且已投入资源损失；重建学院后可重新研究。";
                Campaign.Status=d.LastResult;Main.Notify(d.LastResult);
            }
            if((d.QueueKind==1||d.QueueKind==3)&&Get(d.QueueIndex)==null)
            {
                d.QueueKind=0;d.QueueIndex=-1;d.QueueSeconds=d.QueueTotal=0;
                d.LastResult="施工建筑被摧毁，工程已中止；需要重新建设。";
                Campaign.Status=d.LastResult;Main.Notify(d.LastResult);
            }
            RefreshOperational();
        }
        internal static void Completed(int kind,int index)
        {
            if(kind!=1&&kind!=3)return;
            Building b=Get(index);
            if(b!=null)UpdateBuild.Invoke(b,new object[]{AssetOf(b).construction_progress_needed+1});
            RefreshOperational();
        }
        internal static void RefreshOperational()
        {
            if(!Campaign.Enabled)return;
            int[] levels=Campaign.Data.OperationalFacilities;
            if(levels==null||levels.Length!=5)levels=new int[5];
            for(int i=0;i<5;i++)levels[i]=Level(i);
            Campaign.Data.OperationalFacilities=levels;
            int outposts=0;for(int r=0;r<8;r++)if(Campaign.Data.Regions[r]>=3&&Get(5+r)!=null)outposts++;
            Campaign.Data.OperationalOutposts=outposts;
        }
        internal static bool EstablishOutpost(int region)
        {
            if(Get(5+region)!=null)return true;
            Vector2 p=new Vector2(Campaign.Save.RegionX[region],Campaign.Save.RegionY[region]);
            return Create(5+region,FindSite(5+region,p,10),false)!=null;
        }
        internal static void Relocate()
        {
            // A retreat abandons the old physical facilities. Ownership markers
            // change, so loading/rebinding cannot reclaim them from another camp.
            Campaign.Save.CampKey=Guid.NewGuid().ToString("N");
            Campaign.Save.BuildingIds=new long[13];Campaign.Save.NativeBuildingsInitialized=true;
            Campaign.Save.StableId = Campaign.Save.SurveyHeadquartersId = 0;
            Campaign.Save.StableProgress = 0;
            Campaign.Save.HorseRally = false;
            Campaign.Data.QueueKind=0;Campaign.Data.QueueIndex=-1;Campaign.Data.QueueSeconds=Campaign.Data.QueueTotal=0;
            Reset();Bind();
            for(int i=0;i<3;i++)
            {
                Campaign.Data.Facilities[i]=1;
                Create(i,FindSite(i,Campaign.Home+Offsets[i],18),false);
            }
            RefreshOperational();
        }
    }
}
