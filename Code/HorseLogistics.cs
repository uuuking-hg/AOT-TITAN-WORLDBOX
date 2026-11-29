using UnityEngine;

// ===== 马匹后勤：建马厩、把马送到远征队、返程收马。 =====

namespace AotWings
{
    internal static class HorseLogistics
    {
        private const int FoodPerHorse = 2;
        private const int StableWood = 12;
        private static float nextStableCheck;
        private static CampaignSave bound;
        private static Building stable;
        internal static WorldTile StableTile
        {
            get
            {
                return Campaign.Enabled && bound == Campaign.Save && stable != null && stable.exists &&
                    stable.id == bound.StableId && stable.isUsable() ? stable.current_tile : null;
            }
        }

        internal static string Summary
        {
            get
            {
                string stableStatus = StableTile != null ? "马厩育成 " + Mathf.FloorToInt(Campaign.Save.StableProgress * 100) + "%" :
                    Campaign.Enabled && Campaign.Save.StableId > 0 ? "马厩受损" : "等待建造马厩";
                return "马匹 " + Horses.Count + "/" + MaximumHorses + " · 可征用 " + Horses.Available + " · 在役 " + Horses.Riding + " · 待回收 " + Horses.Waiting + " · " + stableStatus;
            }
        }

        internal static int MaximumHorses
        {
            get
            {
                int scouts = Mathf.Max(0, CorpsRecruitment.Serving(0));

                return scouts + Mathf.CeilToInt(scouts * .05f);
            }
        }

        internal static void TickStable(float dt)
        {
            CampaignSave save = Campaign.Save;
            if (bound != save) { bound = save; stable = null; nextStableCheck = 0; }
            if (Main.SimulationTime >= nextStableCheck)
            {
                nextStableCheck = Main.SimulationTime + 5;
                stable = CampaignBuildings.Stable();

                if (stable == null && Horses.NearCount(Campaign.Home, 260) < CampaignModel.MinimumSurveyRiders &&
                    (Horses.Count == 0 || CorpsRecruitment.Serving(0) >= CampaignModel.MinimumSurveyRiders) &&
                    (SurveyExpedition.Assembling || !Campaign.MissionActive))
                    BuildStable(false);
            }
            WorldTile stableTile = StableTile;
            if (stableTile == null || !Horses.Safe(stableTile) || Events.Phase == DefensePhase.Assault) return;
            int population = CorpsRecruitment.Workers;
            if (population == 0 || Campaign.Data.Food < FoodPerHorse || SiegeEvents.Fallen ||
                Titans.Nearest(stable.current_position, 14) != null) return;
            int scouts = Mathf.Max(0, CorpsRecruitment.Serving(0));
            int maximum = MaximumHorses;
            if (maximum <= 0) return;
            int demand = SiegeEvents.Enabled || SurveyExpedition.Assembling ?
                Mathf.Min(maximum, Mathf.Max(scouts, Campaign.Save.SurveyRoster.Length)) : scouts;
            int local = Horses.NearCount(stable.current_position, 55);
            if (local >= demand || Horses.Count >= maximum) return;
            int farms = CampaignBuildings.Level(0);
            float rate = Mathf.Clamp(1f + population * .035f + farms * .20f, 1, 3);
            float seconds = local < demand ? 30 : 65;
            save.StableProgress += dt * rate / seconds;
            if (save.StableProgress < 1) return;
            save.StableProgress = 1;
            WorldTile paddock = Horses.FreeStand(Paddock(stableTile));
            if (!Horses.Safe(paddock) || paddock.building != null ||
                ScenarioGates.Separates(stable.current_position, paddock.posV3) || Horses.Spawn(paddock) == null) return;
            Campaign.Data.Food -= FoodPerHorse;
            save.StableProgress = 0;
            if (local == 0) Main.Notify("马厩已有备用马匹。");
        }

        internal static WorldTile Paddock(WorldTile stableTile)
        {

            for (int radius = 0; radius <= 5; radius++)
            for (int x = -radius; x <= radius; x++)
            for (int y = -radius; y <= radius; y++)
            {
                if (Mathf.Abs(x) != radius && Mathf.Abs(y) != radius) continue;
                WorldTile tile = World.world.GetTile(stableTile.x + x, stableTile.y - 5 + y);
                if (Horses.Safe(tile) && tile.building == null &&
                    !ScenarioGates.Separates(stableTile.posV3, tile.posV3)) return tile;
            }
            return null;
        }

        internal static bool BuildStable(bool manual)
        {

            if (!Campaign.Enabled || CampaignBuildings.Stable() != null || SiegeEvents.Engaged ||
                SiegeEvents.Fallen || Events.Phase == DefensePhase.Assault ||
                Titans.Nearest(Campaign.Home, 22) != null) return false;
            if (Campaign.Data.Food < 6 || Campaign.Data.Materials < StableWood) return false;
            Building building = CampaignBuildings.BuildStable();
            if (building == null) return false;
            Campaign.Data.Spend(6, StableWood, 0, 0, 0, 0);
            Campaign.Save.StableProgress = 0;
            stable = building;
            Main.Notify("马厩已建成。居民会用库存粮食育成新的马匹。");
            Campaign.Persist();
            return true;
        }

        internal static Actor RiderNear(Vector2 point, float radius)
        {
            Actor best = null;
            float distance = radius * radius;
            foreach (Corps.Member member in Corps.Squad)
            {
                if (!Horses.Mounted(member) || !CorpsOrders.FieldMember(member.Actor) || Campaign.IsSurvivor(member.Actor)) continue;
                float candidate = (member.Actor.current_position - point).sqrMagnitude;
                if (candidate >= distance) continue;
                distance = candidate;
                best = member.Actor;
            }
            return best;
        }

        internal static void ResetTrip()
        {
            Campaign.Save.CargoHorseId = 0;
            Campaign.Save.HorseCargo = 0;
            Campaign.Save.HorseLureResolved = false;
            Campaign.Save.HorseLureTravel = 0;
        }

        internal static void BeginReturn(Actor carrier)
        {
            Corps.Member rider = Corps.StateOf(carrier);
            if (!Horses.Mounted(rider)) return;
            Campaign.Save.CargoHorseId = rider.Horse.Id;
            Campaign.Save.HorseCargo = rider.Horse.Capacity;
        }

        internal static int LoadOn(Horses.Horse horse)
        {
            return Campaign.MissionActive && Campaign.Save.CargoHorseId == horse.Id ? Campaign.Save.HorseCargo : 0;
        }

        internal static void TickReturn(Actor carrier, float dt)
        {
            CampaignSave save = Campaign.Save;
            Corps.Member rider = Corps.StateOf(carrier);
            if (!Horses.Mounted(rider)) return;

            if (save.CargoHorseId == 0 && (carrier.current_position - Campaign.Goal).sqrMagnitude < 18 * 18)
                BeginReturn(carrier);
            if (save.HorseLureResolved || !carrier.is_moving) return;
            Vector2 position = carrier.current_position;
            if (Walls.Contains(position, 4) || (position - Campaign.Home).sqrMagnitude < 27 * 27) return;
            save.HorseLureTravel += dt;
            if (save.HorseLureTravel < 6) return;
            save.HorseLureResolved = true;

            float chance = .16f + Mathf.Min(4, Horses.Riding) * .065f + rider.Horse.Fear * .002f;
            if (SurveyExpedition.Active) chance *= .5f;
            chance -= Veterans.Level(carrier) * .025f;
            if (Random.value > chance) return;
            TitanState state = null;
            float best = 52 * 52;
            foreach (TitanState candidate in Titans.Active)
            {
                if (!Titans.Valid(candidate) || !Titans.Hostile(candidate.Actor) || candidate.Armored ||
                    candidate.Colossal || candidate.PlayerControlled || candidate.Captive != null ||
                    CoordinatePower.For(candidate) != null) continue;
                float distance = (candidate.Actor.current_position - position).sqrMagnitude;
                if (distance >= best || ScenarioGates.Separates(position, candidate.Actor.current_position)) continue;
                state = candidate;
                best = distance;
            }
            if (state == null) return;
            Titans.SetHuntPrey(state, carrier);
            state.FocusUntil = Main.SimulationTime + 16;
            Main.Notify("马蹄声引来了巨人。守军可能在骑兵回城后关闭城门。");
        }

        internal static void Deliver()
        {
            CampaignSave save = Campaign.Save;
            if (save.HorseCargo == 0) return;

            bool home = false;
            Actor pack = World.world.units.get(save.CargoHorseId);
            if (Horses.Target(pack) && (pack.current_position - Campaign.Home).sqrMagnitude <= 11 * 11) home = true;
            if (!home)
            {
                Actor carrier = Campaign.Find(save.CarrierId);
                if (carrier != null)
                {
                    Corps.Member member = Corps.StateOf(carrier);
                    Actor mount = member != null && member.Horse != null ? member.Horse.Actor : null;
                    home = mount != null && (mount.current_position - Campaign.Home).sqrMagnitude <= 11 * 11;
                }
            }
            if (!home)
            {
                Campaign.Data.LastResult += " 马背上的额外物资未运回营地。";
                return;
            }
            Campaign.Data.Materials = Mathf.Min(CampaignModel.StockLimit, Campaign.Data.Materials + save.HorseCargo);
            Campaign.Data.Gas = Mathf.Min(CampaignModel.StockLimit, Campaign.Data.Gas + save.HorseCargo / 4);
            Campaign.Data.LastResult += " 马匹额外运回" + save.HorseCargo + "材料和" + save.HorseCargo / 4 + "燃气。";
        }
    }
}
