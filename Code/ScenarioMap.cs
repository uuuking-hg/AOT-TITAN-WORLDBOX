using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using Point = AotWings.ScenarioLayout.Point;

// ===== 三墙世界的地图生成入口与尺寸选择界面。 =====

namespace AotWings
{
    internal static class ScenarioMap
    {
        private static readonly MethodInfo AddBuilding = AccessTools.Method(typeof(BuildingManager),"addBuilding",
            new[] {typeof(BuildingAsset),typeof(WorldTile),typeof(bool),typeof(bool),typeof(BuildPlacingType)});
        private static readonly FieldInfo MapStatsField = AccessTools.Field(typeof(MapBox),"map_stats");
        private static readonly MethodInfo MakeRuins = AccessTools.Method(typeof(Building),"startMakingRuins");
        private static ScenarioLayout requested, pendingLayout;
        private static bool resizing;
        private static WorldTile pendingMap;
        private static MapStats pendingStats;
        private static MapStats selectorWorld;
        internal static bool SelectorOpen
        { get { return selectorWorld!=null && Main.Playing && ReferenceEquals(Stats(),selectorWorld); } }

        private static MapStats Stats() { return (MapStats)MapStatsField.GetValue(World.world); }
        private static WorldTile Tile(int x,int y) { return World.world.GetTile(x,y); }

        internal static void OpenSelector()
        {
            if(!Main.Playing || requested!=null || pendingLayout!=null)return;
            selectorWorld=Stats();
        }

        internal static void CloseSelector() { selectorWorld=null; }

        internal static void Begin(ScenarioLayout layout)
        {
            if(!SelectorOpen || requested!=null || pendingLayout!=null)return;
            CloseSelector();
            requested=layout;
            try { World.world.generateNewMap(); }
            catch
            {
                requested=null;
                resizing=false;
                throw;
            }
        }

        internal static void BeforeClear(ref int width,ref int height)
        {
            if(requested==null)return;
            width=requested.ChunksX;
            height=requested.ChunksY;
            resizing=true;
        }

        internal static void BeforeResize(ref int width,ref int height)
        {
            if(!resizing || requested==null)return;
            width=requested.ChunksX;
            height=requested.ChunksY;
            resizing=false;
        }

        internal static bool PrepareTerrain()
        {
            if(requested==null)return false;
            ScenarioLayout layout=requested;
            requested=null;
            resizing=false;
            if(MapBox.width!=layout.Width || MapBox.height!=layout.Height)
            {
                Main.LogWarning("AOT scenario generation: unexpected native map dimensions");
                return false;
            }

            int rowsPerBatch = Math.Max(1, 64_000 / layout.Width);
            for(int row=0;row<layout.Height;row+=rowsPerBatch)
            {
                int start=row, end=Math.Min(row+rowsPerBatch,layout.Height);
                SmoothLoader.add(()=>PaintTerrain(layout,start,end),"AOT: 绘制群岛",pSkipFrame:false);
            }
            SmoothLoader.add(()=>FinishTerrain(layout),"AOT: 铺设道路",pSkipFrame:true);
            return true;
        }

        private static void PaintTerrain(ScenarioLayout layout,int start,int end)
        {
            for(int y=start;y<end;y++)
                for(int x=0;x<layout.Width;x++)
                {
                    WorldTile tile=Tile(x,y);
                    switch(layout.Terrain(x,y))
                    {
                        case ScenarioLayout.Ground.DeepWater: tile.setTileTypes(TileLibrary.deep_ocean,null,false); break;
                        case ScenarioLayout.Ground.Water: tile.setTileTypes(TileLibrary.close_ocean,null,false); break;
                        case ScenarioLayout.Ground.Shallows: tile.setTileTypes(TileLibrary.shallow_waters,null,false); break;
                        case ScenarioLayout.Ground.Sand: tile.setTileTypes(TileLibrary.sand,null,false); break;
                        case ScenarioLayout.Ground.Mountain: tile.setTileTypes(TileLibrary.mountains,null,false); break;
                        case ScenarioLayout.Ground.Hills: tile.setTileTypes(TileLibrary.hills,null,false); break;
                        case ScenarioLayout.Ground.Highland: tile.setTileTypes(TileLibrary.soil_high,TopTileLibrary.grass_high,false); break;
                        default: tile.setTileTypes(TileLibrary.soil_low,TopTileLibrary.grass_low,false); break;
                    }
                }
        }

        private static void FinishTerrain(ScenarioLayout layout)
        {
            foreach(Point[] road in layout.RoadRoutes)
                for(int i=1;i<road.Length;i++)
                    PaintRoad(layout.Project(road[i-1].X,road[i-1].Y),layout.Project(road[i].X,road[i].Y));
            pendingMap=Tile(0,0);
            pendingStats=Stats();
            pendingLayout=layout;
        }

        private static void PaintRoad(Point from,Point to)
        {
            int span=Mathf.Max(Mathf.Abs(to.X-from.X),Mathf.Abs(to.Y-from.Y));
            for(int i=0;i<=span;i++)
            {
                float t=(float)i/span;
                int x=Mathf.RoundToInt(Mathf.Lerp(from.X,to.X,t)), y=Mathf.RoundToInt(Mathf.Lerp(from.Y,to.Y,t));
                for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)
                    Tile(x+dx,y+dy).setTileTypes(TileLibrary.soil_low,TopTileLibrary.road,false);
            }
        }

        internal static void PopulateIfReady()
        {
            if (pendingMap==null) return;
            ScenarioLayout layout=pendingLayout;
            bool matchingWorld=ReferenceEquals(pendingMap,Tile(0,0)) && ReferenceEquals(pendingStats,Stats());
            pendingMap=null;
            pendingStats=null;
            pendingLayout=null;
            if (!matchingWorld) return;

            if (!Walls.BuildCitadel(layout.CenterX,layout.CenterY,layout.OuterRadius,scenario:true))
                throw new InvalidOperationException("AOT scenario could not place its three wall rings");

            Point capital=layout.Project(167,228);
            Actor founder=Residents.Spawn(Tile(capital.X,capital.Y));
            if (founder==null) throw new InvalidOperationException("AOT scenario has an invalid capital");
            Kingdom kingdom=World.world.kingdoms.makeNewCivKingdom(founder,pLog:false);
            kingdom.setName("帕拉迪岛");
            Town(founder, founder, "米特拉斯", capital, 12, "library_human", 3);
            Town(founder, null, "史托黑斯区", layout.DistrictTown(2, true), 12, "market_human", 3);
            Town(founder, null, ScenarioLayout.SouthDistricts[2], layout.DistrictTown(2, false), 9, "windmill_human_0", 2);
            Town(founder, null, ScenarioLayout.SouthDistricts[1], layout.DistrictTown(1, false), 10, "barracks_human", 3);
            Town(founder, null, "卡拉尼斯区", layout.DistrictTown(1, true), 9, "watch_tower_human", 2);
            Town(founder, null, ScenarioLayout.SouthDistricts[0], layout.DistrictTown(0, false), 10, "barracks_human", 3);

            void Forest(int x,int y,int radius,int count)
            {
                Point point=layout.Project(x,y);
                Plant(point.X,point.Y,(int)Math.Round(radius*layout.Scale),(int)Math.Ceiling(count*layout.Scale*layout.Scale));
            }
            void Landmark(string id,int x,int y)
            {
                Point point=layout.Project(x,y);
                Place(id,point.X,point.Y);
            }

            if (layout.RoundIsland)
            {
                Forest(130,104,16,48);
                Forest(86,192,11,20);
                Forest(67,142,12,23);
                Forest(95,288,19,52);
                Forest(118,321,15,30);
                Forest(195,360,16,34);
                Forest(280,286,15,31);
                Forest(334,223,12,22);
                Forest(264,142,13,27);
                Forest(230,98,14,28);

                Point[] sites = layout.SurveySites;
                Point mill = layout.Project(sites[1].X, sites[1].Y);
                PlaceNear("windmill_human_0", mill.X, mill.Y + 7, null);
                Point village = layout.Project(sites[2].X, sites[2].Y);
                Ruins(new Point(village.X - 6, village.Y + 10));
                Point granary = layout.Project(sites[3].X, sites[3].Y);
                PlaceNear("windmill_human_0", granary.X, granary.Y - 9, null);
                PlaceNear("house_human_0", granary.X + 10, granary.Y - 11, null);
                Point pass = layout.Project(sites[4].X, sites[4].Y);
                PlaceNear("watch_tower_human", pass.X, pass.Y + 8, null);
                Point mine = layout.Project(sites[5].X, sites[5].Y);
                PlaceNear("mineral_stone", mine.X - 8, mine.Y, null);
                Point district = layout.Project(sites[6].X, sites[6].Y);
                Ruins(new Point(district.X - 10, district.Y + 3));
                Ruins(new Point(district.X + 5, district.Y + 10));
                Point fort = layout.Project(sites[7].X, sites[7].Y);
                PlaceNear("watch_tower_human", fort.X, fort.Y + 9, null);
                Ruins(new Point(fort.X - 8, fort.Y + 5));
            }
            else
            {
                Forest(156,72,22,85);
                Forest(73,125,20,65);
                Forest(249,89,12,22);
                Forest(309,203,14,34);
                Forest(109,265,20,39);
                Forest(225,243,12,19);
                Forest(208,260,17,46);
                Forest(251,222,18,58);
                Forest(130,214,16,38);
                Forest(166,160,15,33);
                Forest(199,135,15,30);
                Forest(282,173,18,48);
                Forest(282,287,16,35);
                Landmark("fruit_bush",161,214);
                Landmark("fruit_bush",156,226);
                Landmark("fruit_bush",143,181);
                Landmark("fruit_bush",223,154);
                Landmark("mineral_stone",238,160);
                Landmark("windmill_human_0",119,77);
                Landmark("watch_tower_human",267,100);
                Landmark("watch_tower_human",307,241);
                Landmark("watch_tower_human",261,328);
                Ruins(layout.Project(82,108));
                Ruins(layout.Project(301,133));
                Ruins(layout.Project(252,321));
            }

            Point campPoint=layout.Project(191,199);
            WorldTile camp=Tile(campPoint.X,campPoint.Y);
            Campaign.StartScenario(camp,layout);
            ScenarioPeace.Register(kingdom);
            Campaign.Persist();
            if (!Walls.SetScenarioGates(ScenarioLayout.InitialOpenGates,false))
                Main.LogWarning("AOT scenario could not open the inner gates");
            Stats().name="三墙防线";
            WallCannons.EquipWalls();
            CampaignHud.Visible=false;
            FocusCamp(campPoint);
            Main.Notify("三墙防线已就绪。调查兵团会自行出征，南门可用底栏「城门」控制。");
            Main.LogInfo("AOT_SCENARIO ready "+layout.Width+"x"+layout.Height+" walls="+Walls.Built.Count+" cities="+World.world.cities.Count+" troops="+Corps.Alive);
        }

        internal static void RenameLegacyTowns()
        {
            foreach (City city in World.world.cities)
            {
                switch (city.name)
                {
                    case "石冠内城": city.setName("米特拉斯", false); break;
                    case "西桥市集": city.setName("艾尔米哈区", false); break;
                    case "南原农镇": city.setName("托洛斯特区", false); break;
                    case "东侧屯区": city.setName("卡拉尼斯区", false); break;
                }
            }
            foreach (Kingdom kingdom in World.world.kingdoms)
                if (kingdom.name == "墙内领") kingdom.setName("帕拉迪岛");
        }

        private static void FocusCamp(Point camp)
        {
            Camera camera=Camera.main;
            if(camera==null)return;
            MoveCamera move=camera.GetComponent<MoveCamera>();

            if(move!=null)move.forceZoom(Mathf.Max(58f,86f/camera.aspect));
            camera.transform.position=new Vector3(camp.X,camp.Y,camera.transform.position.z);
        }

        private static void Town(Actor commonFounder,Actor founder,string name,Point site,int people,string landmark,int houses)
        {
            int x=site.X,y=site.Y;
            founder=founder??Residents.Spawn(Tile(x,y),subspecies:commonFounder.subspecies);
            if (founder==null) throw new InvalidOperationException("AOT scenario has an invalid town center: "+name);
            founder.joinKingdom(commonFounder.kingdom);
            City city=World.world.cities.buildFirstCivilizationCity(founder);
            city.setName(name,false);
            if(founder==commonFounder)
            {
                founder.createDefaultCultureAndLanguageAndClan("墙内文化");
                founder.kingdom.setUnitMetas(founder);
            }
            else founder.setMetasFromCity(commonFounder.city);
            city.setUnitMetas(founder);

            int built=0;
            Building hall = PlaceNear("hall_human_0", x, y + 3, city);
            if (hall != null) built++;
            Building feature = PlaceNear(landmark, x + 6, y + 2, city);
            if (feature != null) built++;
            Building mill = landmark == "windmill_human_0" ? feature : null;
            if (mill == null)
            {
                mill = PlaceNear("windmill_human_0", x - 6, y + 2, city);
                if (mill != null) built++;
            }
            for(int i=0;i<houses;i++)
                if (PlaceNear("house_human_0",x+(i%3-1)*5,y-6-(i/3)*5,city)!=null)built++;
            int residents=1;
            for(int i=1;i<people;i++)
            {
                WorldTile residentTile=Events.SafeNear(new Vector2(x+(i%5)-2,y+(i/5)-1),3);
                Actor citizen=Residents.Spawn(residentTile,subspecies:commonFounder.subspecies);
                if(citizen==null)continue;
                citizen.joinCity(city);
                citizen.setMetasFromCity(city);
                residents++;
            }
            int provisions = CampaignFood.SeedTown(city, residents, hall ?? mill);
            int crops = PlantTownFields(city, mill);
            Main.LogInfo("AOT_SCENARIO town " + name + " residents=" + residents +
                " buildings=" + built + " bread=" + provisions + " crops=" + crops);
        }

        private static int PlantTownFields(City city, Building mill)
        {
            if (mill == null || mill.current_tile == null) return 0;
            WorldTile center = mill.current_tile;
            int crops = 0;
            for (int radius = 3; radius <= 8 && crops < 18; radius++)
                for (int dx = -radius; dx <= radius && crops < 18; dx++)
                    for (int dy = -radius; dy <= radius && crops < 18; dy++)
                    {
                        if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != radius || dx * dx + dy * dy > 81)
                            continue;
                        WorldTile field = World.world.GetTile(center.x + dx, center.y + dy);
                        if (!Titans.Land(field) || field.zone.city != city || field.building != null ||
                            field.top_type == TopTileLibrary.road || Walls.IsWallTile(field) ||
                            !field.Type.can_be_farm) continue;
                        field.setTopTileType(TopTileLibrary.field);
                        if (Place("wheat", field.x, field.y, city) != null) crops++;
                    }
            return crops;
        }

        private static Building PlaceNear(string id,int x,int y,City city)
        {
            for(int distance=0;distance<=6;distance++)
                for(int dx=-distance;dx<=distance;dx++)
                    for(int dy=-distance;dy<=distance;dy++)
                    {
                        if(Math.Max(Math.Abs(dx),Math.Abs(dy))!=distance)continue;
                        Building building=Place(id,x+dx,y+dy,city);
                        if(building!=null)return building;
                    }
            return null;
        }

        private static Building Place(string id,int x,int y,City city=null)
        {
            BuildingAsset asset=AssetManager.buildings.get(id);
            WorldTile tile=Tile(x,y);
            if(asset==null || !Titans.Land(tile))return null;
            BuildingFundament footprint=asset.fundament;
            for(int dx=-footprint.left;dx<footprint.width-footprint.left;dx++)
                for(int dy=-footprint.bottom;dy<footprint.height-footprint.bottom;dy++)
                {
                    WorldTile site=Tile(x+dx,y+dy);
                    if(!Titans.Land(site)||site.building!=null||site.top_type==TopTileLibrary.road||
                        city!=null&&site.zone.city!=city)return null;
                }
            return (Building)AddBuilding.Invoke(World.world.buildings,new object[]{asset,tile,true,false,BuildPlacingType.New});
        }

        private static void Ruins(Point point)
        {
            int x=point.X,y=point.Y;
            foreach (Point site in new[] {new Point(x,y),new Point(x+4,y+2),new Point(x-3,y+4)})
            {
                Building building = Place("house_human_0",site.X,site.Y);
                if (building != null) MakeRuins.Invoke(building,null);
            }
        }

        private static void Plant(int x,int y,int radius,int limit)
        {
            int planted=0;
            for(int dx=-radius;dx<=radius&&planted<limit;dx+=2)
                for(int dy=-radius;dy<=radius&&planted<limit;dy+=2)
                {
                    if(dx*dx+dy*dy>radius*radius || ScenarioLayout.Noise(x+dx,y+dy)>.38f)continue;
                    if(Place("tree_green_"+(1+(int)(ScenarioLayout.Noise(x-dy,y+dx)*3)),x+dx,y+dy)!=null)planted++;
                }
        }
    }

    [HarmonyPatch(typeof(MapGenerator),nameof(MapGenerator.prepare))]
    internal static class ScenarioGeneratorPatch
    {
        private static bool Prefix() { return !ScenarioMap.PrepareTerrain(); }
    }

    [HarmonyPatch(typeof(MapBox),nameof(MapBox.addClearWorld))]
    internal static class ScenarioClearPatch
    {
        private static void Prefix(ref int pNextWidth,ref int pNextHeight)
        { ScenarioMap.BeforeClear(ref pNextWidth,ref pNextHeight); }
    }

    [HarmonyPatch(typeof(MapBox),nameof(MapBox.setMapSize))]
    internal static class ScenarioResizePatch
    {
        private static void Prefix(ref int pWidth,ref int pHeight)
        { ScenarioMap.BeforeResize(ref pWidth,ref pHeight); }
    }

    [HarmonyPatch(typeof(Actor),nameof(Actor.canBuildNewCity))]
    internal static class ScenarioArmySettlementPatch
    {
        private static bool Prefix(Actor __instance,ref bool __result)
        {
            if(!Campaign.Enabled||!Campaign.Save.Scenario||!Titans.IsScout(__instance))return true;
            __result=false;
            return false;
        }
    }
}
