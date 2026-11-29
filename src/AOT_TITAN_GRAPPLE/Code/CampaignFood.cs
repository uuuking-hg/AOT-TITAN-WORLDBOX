using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    internal static class CampaignFood
    {
        internal static int SeedTown(City city, int population, Building hall = null)
        {
            Building storage = hall;
            if (storage == null)
                foreach (Building building in city.buildings)
                {
                    if (!IsStorage(building)) continue;
                    storage = building;
                    break;
                }
            if (!IsStorage(storage) || population <= 0) return 0;
            const string bread = "bread";
            int reserve = Mathf.Clamp(population * 4, 12, 64);
            int previous = storage.getResourcesAmount(bread);
            return previous < reserve ? storage.addResources(bread, reserve - previous) - previous : 0;
        }

        private static bool IsStorage(Building building)
        {
            return building != null && building.exists && building.isUsable() &&
                building.getData() is BuildingData data && AssetManager.buildings.get(data.asset_id)?.storage == true;
        }

        internal static void ProvisionOldScenario()
        {
            CampaignSave save = Campaign.Save;
            if (!save.Scenario || save.TownProvisionsInitialized) return;
            var line = SiegeEvents.Enabled ? Walls.SiegeBoundary(SiegeEvents.FrontRing) : null;
            if (!SiegeEvents.Fallen)
                foreach (City city in World.world.cities)
                    if (ScenarioPeace.Protected(city) && !city.isNeutral() && city.getTile() is WorldTile center &&
                        (line == null || Walls.WithinBoundary(line, center.posV3)))
                        SeedTown(city, city.getPopulationPeople());
            save.TownProvisionsInitialized = true;
            Campaign.Persist();
        }

        internal static void FeedBeforeDecay(Actor actor)
        {
            if (!Main.Playing || !Campaign.Enabled || Titans.PracticeActive ||
                actor.asset?.id != "human" || actor.subspecies == null ||
                (actor.getNutritionRatio() > .30f && actor.getNutrition() > actor.subspecies.getMetabolicRate()) ||
                !Titans.HumanPrey(actor) || TitanGrab.Owns(actor)) return;

            City home = actor.city;
            if (!Corps.EnrolledActor(actor) && !SiegeEvacuation.Owns(actor) && !Residents.Evacuating(actor) &&
                !ScenarioPeace.Protected(home) &&
                (!Residents.Is(actor) || (actor.current_position - Campaign.Home).sqrMagnitude > 35 * 35)) return;

            City local = actor.current_tile?.zone?.city;
            if (local != null && (local == home || ScenarioPeace.Protected(local)) &&
                TakeLocalMeal(actor, local)) return;

            // A full ration costs one unit of stored campaign food for every recipient.
            if (Campaign.Data.Spend(1, 0, 0, 0, 0, 0))
                actor.addNutritionFromEating(pSetMaxNutrition: true, pSetJustAte: true);
        }

        private static bool TakeLocalMeal(Actor actor, City city)
        {
            foreach (Building building in city.buildings)
            {
                if (!IsStorage(building)) continue;
                ResourceAsset meal = building.getRandomSuitableFood(actor.subspecies);
                if (meal == null || building.getResourcesAmount(meal.id) <= 0) continue;
                building.takeResource(meal.id, 1);
                // Use the native food amount and record the meal through the game.
                actor.consumeFoodResource(meal);
                return actor.getNutrition() > actor.subspecies.getMetabolicRate();
            }
            return false;
        }
    }

    // WorldBox runs its hunger job in BatchActors' post phase on the simulation thread.
    [HarmonyPatch(typeof(Actor), nameof(Actor.updateNutritionDecay))]
    internal static class CampaignHungerPatch
    {
        private static void Prefix(Actor __instance) => CampaignFood.FeedBeforeDecay(__instance);
    }

}
