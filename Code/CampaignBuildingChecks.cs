using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using HarmonyLib;
using UnityEngine;

// ===== 自检：营地建筑是否按预期生成与升级。 =====

namespace AotWings
{
    internal static class CampaignBuildingChecks
    {
        private static void Check(bool pass, string label, StringBuilder report)
        {
            report.AppendLine((pass ? "PASS " : "FAIL ") + label);
            if (!pass) throw new InvalidOperationException(label);
        }

        internal static void Poll()
        {
            string flag = Path.Combine(Main.Folder, "run-building-checks.flag");
            if (!File.Exists(flag)) return;
            File.Delete(flag);
            Run();
        }

        private static int MarkedCount(string key)
        {
            int count = 0;
            foreach (Building b in World.world.buildings)
            {
                if (b == null || !b.exists) continue;
                BuildingData d = (BuildingData)b.getData(); string value;
                d.get("aot_camp_key", out value, "");
                if (d.hasFlag("aot_facility") && value == key) count++;
            }
            return count;
        }

        private static void Run()
        {
            var report = new StringBuilder();
            var tracked = new HashSet<long>();
            CampaignSave original = Campaign.Save;
            bool suppressed = Campaign.Suppress;
            string payload = CampaignStorage.Read();
            float simulationTime = Main.SimulationTime;
            bool passed = false;
            var defense = new CampaignSave(); Events.CaptureCampaign(defense);
            var director = original == null ? null : Newtonsoft.Json.JsonConvert.DeserializeObject<CampaignSave>(Newtonsoft.Json.JsonConvert.SerializeObject(original));
            try
            {
                WorldTile home = null;
                for (int x = 20; x < MapBox.width - 40 && home == null; x += 4)
                    for (int y = 20; y < MapBox.height - 30; y += 4)
                    {
                        WorldTile t = World.world.GetTile(x, y);
                        if (t == null || !Titans.Land(t) || t.isOnFire() || Titans.Nearest(t.posV3, 40) != null) continue;
                        bool wide = true;
                        for (int dx = -15; dx <= 15 && wide; dx += 5)
                            for (int dy = -15; dy <= 15; dy += 5)
                            {
                                WorldTile sample = World.world.GetTile(x + dx, y + dy);
                                if (sample == null || !Titans.Land(sample) || sample.isOnFire()) { wide = false; break; }
                            }
                        if (wide) { home = t; break; }
                    }
                if (home == null) throw new InvalidOperationException("no safe land site found");

                Campaign.Suppress = false;
                Campaign.Save = new CampaignSave { HomeX = home.x + .5f, HomeY = home.y + .5f, AutoEnabled = false };
                Events.RestoreCampaign(new CampaignSave { HomeX = home.x + .5f, HomeY = home.y + .5f, DefensePhase = 1, DefenseRemaining = 240 });
                CampaignBuildings.Bind();

                int nativeCount = 0;
                for (int i = 0; i < 3; i++)
                {
                    Building b = CampaignBuildings.Get(i);
                    if (b != null) { tracked.Add(b.id); nativeCount++; }
                }
                Check(nativeCount == 3 && Campaign.Save.NativeBuildingsInitialized, "Bind migrates three native starter facilities", report);
                Building farm = CampaignBuildings.Get(0);
                BuildingAsset farmAsset = farm == null ? null : AssetManager.buildings.get(((BuildingData)farm.getData()).asset_id);
                Check(farm != null && farm.isUsable() && ((BuildingData)farm.getData()).hasFlag("aot_facility") &&
                    farmAsset != null && farmAsset.fundament.width == 3 && farmAsset.fundament.height == 3, "starter farm is a tagged native 3x3 building", report);

                CampaignBuildings.EnsureSurveyHeadquarters();
                Building headquarters = CampaignBuildings.SurveyHeadquarters();
                if (headquarters != null) tracked.Add(headquarters.id);
                BuildingAsset headquartersAsset = headquarters == null ? null :
                    AssetManager.buildings.get(((BuildingData)headquarters.getData()).asset_id);
                Sprite headquartersFrame = headquarters == null ? null : headquarters.calculateMainSprite();
                int headquartersSize = CampaignBuildings.HeadquartersHalf * 2 + 1;
                Check(headquartersAsset != null && headquartersAsset.fundament.width == headquartersSize &&
                    headquartersAsset.fundament.height == headquartersSize && headquartersFrame != null &&
                    headquartersFrame.name == "main_0" && headquartersFrame.rect.width == 192 &&
                    Mathf.Approximately(headquartersFrame.pivot.y, HeadquartersGround.ArtPivotY) &&
                    Mathf.Approximately(headquartersFrame.rect.width * headquarters.current_scale.x, CampaignBuildings.ExpandedHeadquartersArtWidth) &&
                    headquarters.checkSpriteToRender() != null,
                    "survey headquarters supplies a valid custom main frame to the native renderer", report);

                Campaign.Build(3);
                Building academy = CampaignBuildings.Get(3);
                if (academy != null) tracked.Add(academy.id);
                Check(Campaign.Data.QueueKind == 1 && academy != null && academy.isUnderConstruction(), "academy build starts with native construction state", report);
                for (int i = 0; i < 600; i++) Campaign.Tick(.1f);
                Check(Campaign.Data.Facilities[3] == 1 && Campaign.Data.QueueKind == 0 && academy.isUsable() && !academy.isUnderConstruction(), "600 simulation ticks complete the native academy", report);

                AccessTools.Method(typeof(Building), "startDestroyBuilding").Invoke(farm, null);
                CampaignBuildings.RefreshOperational();
                Check(CampaignBuildings.Get(0) == null && CampaignBuildings.Level(0) == 0, "destroyed farm is unavailable and operational level is zero", report);
                float food = Campaign.Data.Food;
                Campaign.Tick(.1f);
                Check(Mathf.Abs(Campaign.Data.Food - food) < .001f, "production tick grants no food from destroyed farm", report);

                Check(Campaign.Data.QueueKind == 0, "construction queue is clear before rebuild", report);
                Campaign.Build(0);
                Building rebuilt = CampaignBuildings.Get(0);
                if (rebuilt != null) tracked.Add(rebuilt.id);
                Check(Campaign.Data.QueueKind == 3 && rebuilt != null && rebuilt.isUnderConstruction(), "paid rebuild creates a native facility", report);
                for (int i = 0; i < 600; i++) Campaign.Tick(.1f);
                Check(Campaign.Data.Facilities[0] == 1 && CampaignBuildings.Level(0) == 1 && !rebuilt.isUnderConstruction(), "rebuild restores the same level without granting an upgrade", report);

                Campaign.Persist();
                World.world.buildings.checkContainer();
                SavedMap native = SaveManager.currentWorldToSavedMap();
                SavedMap restored = Newtonsoft.Json.JsonConvert.DeserializeObject<SavedMap>(native.toJson(), JsonHelper.read_settings);
                int savedMarkers = 0;
                foreach (BuildingData d in restored.buildings) if (d != null && d.hasFlag("aot_facility")) savedMarkers++;
                Check(savedMarkers >= 4, "native SavedMap JSON retains facility markers", report);

                int before = MarkedCount(Campaign.Save.CampKey);
                CampaignBuildings.Reset(); CampaignBuildings.Bind(); CampaignBuildings.Bind();
                int after = MarkedCount(Campaign.Save.CampKey);
                Check(before == after && CampaignBuildings.Get(0) != null && CampaignBuildings.Get(3) != null, "repeat bind restores references without duplicate buildings", report);
                passed = true;
            }
            catch (Exception ex)
            {
                report.AppendLine("FAIL " + ex);
                Main.LogError("AOT_BUILDING_CHECKS FAIL " + ex);
            }
            finally
            {
                if (Campaign.Save != null)
                {
                    if (Campaign.Save.BuildingIds != null) foreach (long id in Campaign.Save.BuildingIds) if (id > 0) tracked.Add(id);
                    if (Campaign.Save.SurveyHeadquartersId > 0) tracked.Add(Campaign.Save.SurveyHeadquartersId);
                }
                foreach (Building b in World.world.buildings)
                    if (b != null && b.exists && tracked.Contains(b.id) && b.isAlive())
                        AccessTools.Method(typeof(Building), "removeBuildingFinal").Invoke(b, null);
                Campaign.Save = original; Campaign.Suppress = suppressed; Main.SimulationTime = simulationTime;
                CampaignBuildings.Reset(); Events.RestoreCampaign(defense);
                if (original != null && director != null)
                {
                    original.AutoEnabled = director.AutoEnabled; original.AutoMission = director.AutoMission;
                    original.AutoStance = director.AutoStance; original.AutoDelay = director.AutoDelay;
                    original.ManualHold = director.ManualHold; original.AutoReason = director.AutoReason;
                }
                if (payload != null) CampaignStorage.Write(payload);
                else
                {
                    var statsField = AccessTools.Field(typeof(MapBox), "map_stats");
                    MapStats stats = (MapStats)statsField.GetValue(World.world);
                    if (stats != null && stats.custom_data != null) stats.custom_data.removeString(CampaignStorage.Key);
                }
                if (passed) report.AppendLine("PASS ALL BUILDING CHECKS");
                File.WriteAllText(Path.Combine(Main.Folder, "building-checks-report.txt"), report.ToString());
                Main.LogInfo("AOT_BUILDING_CHECKS "+(passed?"PASS":"FAIL")+"\n" + report);
            }
        }
    }
}
