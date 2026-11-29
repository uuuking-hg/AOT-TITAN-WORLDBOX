using System;
using System.Collections.Generic;
using HarmonyLib;

// ===== 和平期的居民行为与地区归属判定。 =====

namespace AotWings
{
    internal static class ScenarioPeace
    {
        private static float nextCheck;
        private static int foundingDistricts;
        internal static float DistrictShare { get; private set; } = 1;
        private static readonly AccessTools.FieldRef<City, Kingdom> RealmOf =
            AccessTools.FieldRefAccess<City, Kingdom>("kingdom");
        private static readonly List<City> districts = new List<City>();
        private static readonly HashSet<Kingdom> districtKingdoms = new HashSet<Kingdom>();
        private static readonly List<War> civilWars = new List<War>();

        internal static bool InRealm(City city, Kingdom kingdom) => RealmOf(city) == kingdom;

        internal static void Reset()
        {
            nextCheck = 0;
            foundingDistricts = 0;
            DistrictShare = 1;
            districts.Clear();
            districtKingdoms.Clear();
            civilWars.Clear();
        }

        private static bool Enabled => Campaign.Enabled && Campaign.Save.Scenario;

        private static bool HistoricalDistrict(City city)
        {

            if (city == null) return false;
            switch (city.name)
            {
                case "米特拉斯": case "史托黑斯区": case "艾尔米哈区":
                case "托洛斯特区": case "卡拉尼斯区": case "希干希纳区":
                case "石冠内城": case "西桥市集": case "南原农镇": case "东侧屯区":
                    if (city.getTile() is not WorldTile tile) return false;
                    var outer = Walls.SiegeBoundary(0);
                    return outer != null && Walls.WithinBoundary(outer, tile.posV3, 1);
                default: return false;
            }
        }

        internal static void Register(Kingdom kingdom)
        {
            Reset();
            Campaign.Save.WallsKingdomId = kingdom.id;
            var ids = new List<long>();
            foreach (City city in World.world.cities)
                if (RealmOf(city) == kingdom) ids.Add(city.id);
            Campaign.Save.WallsDistrictIds = ids.ToArray();
        }

        internal static bool Protected(City city)
        {
            if (!Enabled || city == null) return false;
            var save = Campaign.Save;
            return (save.WallsKingdomId > 0 && RealmOf(city)?.id == save.WallsKingdomId) ||
                Array.IndexOf(save.WallsDistrictIds ?? Array.Empty<long>(), city.id) >= 0 || HistoricalDistrict(city);
        }

        internal static bool BothSides(Kingdom first, Kingdom second)
        {
            if (!Enabled || first == null || second == null) return false;
            bool a = false, b = false;
            foreach (City city in World.world.cities)
            {
                if ((RealmOf(city) != first && RealmOf(city) != second) || !Protected(city)) continue;
                a |= RealmOf(city) == first;
                b |= RealmOf(city) == second;
                if (a && b) return true;
            }
            return false;
        }

        internal static void Tick()
        {
            if (!Enabled || Main.SimulationTime < nextCheck) return;
            nextCheck = Main.SimulationTime + 5;
            var save = Campaign.Save;
            districts.Clear();
            districtKingdoms.Clear();
            Kingdom realm = save.WallsKingdomId > 0 ? World.world.kingdoms.get(save.WallsKingdomId) : null;
            if (realm == null || !realm.isAlive())
            {
                realm = null;
                foreach (Kingdom kingdom in World.world.kingdoms)
                    if (kingdom.isAlive() && (kingdom.name == "帕拉迪岛" || kingdom.name == "墙内领"))
                    { realm = kingdom; break; }
            }

            foreach (City city in World.world.cities)
            {
                if (!Protected(city) || RealmOf(city) == null) continue;
                districts.Add(city);
                districtKingdoms.Add(RealmOf(city));
                if (realm == null || (save.WallsKingdomId <= 0 && city.name == "米特拉斯"))
                    realm = RealmOf(city);
            }
            var districtIds = save.WallsDistrictIds ?? Array.Empty<long>();
            foundingDistricts = Math.Max(foundingDistricts, districtIds.Length);
            if (foundingDistricts > 0)
            {
                int held = 0;
                var front = SiegeEvents.Enabled ? Walls.SiegeBoundary(SiegeEvents.FrontRing) : null;
                foreach (City city in districts)
                    if (Array.IndexOf(districtIds, city.id) >= 0 && city.getTile() is WorldTile tile && (!SiegeEvents.Fallen &&
                        (front == null || Walls.WithinBoundary(front, tile.posV3)))) held++;
                DistrictShare = Math.Min(1f, (float)held / foundingDistricts);
            }
            if (realm == null || districts.Count == 0) return;
            save.WallsKingdomId = realm.id;
            districtKingdoms.Add(realm);
            civilWars.Clear();
            foreach (War war in World.world.wars.getActiveWars())
                if (districtKingdoms.Contains(war.main_attacker) && districtKingdoms.Contains(war.main_defender))
                    civilWars.Add(war);
            foreach (War war in civilWars) World.world.wars.endWar(war, WarWinner.Peace);

            var enrolledIds = new List<long>(save.WallsDistrictIds ?? Array.Empty<long>());
            foreach (City city in districts)
            {
                if (!enrolledIds.Contains(city.id) && HistoricalDistrict(city)) enrolledIds.Add(city.id);
                if (RealmOf(city) != realm) city.joinAnotherKingdom(realm);
            }
            save.WallsDistrictIds = enrolledIds.ToArray();
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logCityDestroyed))]
    internal static class ScenarioDistrictLossLogPatch
    {
        private static void Prefix(City pCity)
        {
            if (!Main.Playing || !ScenarioPeace.Protected(pCity)) return;
            Main.LogInfo("AOT_DISTRICT removed id=" + pCity.id + " city=" + pCity.name +
                " population=" + pCity.getPopulationPeople() + " front=" + SiegeEvents.FrontRing +
                " siege=" + SiegeEvents.Engaged);
        }
    }

    [HarmonyPatch(typeof(DiplomacyHelpersRebellion), nameof(DiplomacyHelpersRebellion.startRebellion))]
    internal static class ScenarioRebellionPatch
    {
        private static bool Prefix(Actor pActor) => !ScenarioPeace.Protected(pActor?.city);
    }

    [HarmonyPatch(typeof(City), "useInspire")]
    internal static class ScenarioInspirePatch
    {
        private static bool Prefix(City __instance) => !ScenarioPeace.Protected(__instance);
    }

    [HarmonyPatch(typeof(DiplomacyManager), "startWar")]
    internal static class ScenarioCivilWarPatch
    {
        private static bool Prefix(Kingdom pAttacker, Kingdom pDefender) =>
            !ScenarioPeace.BothSides(pAttacker, pDefender);
    }
}
