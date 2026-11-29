using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static class TitanWilderness
    {
        internal const int InitialDelay = 25;
        internal const int ClearedDelay = 360;
        private const int AmbientBudget = 3;
        private const int FrontierSectors = 8;
        internal static float RallyRadius(Walls.Wall front) => SiegeProgress.EscortRadius(front.Radius);
        private const int OuterWallBuffer = 48;
        private const int LostWallBuffer = 30;
        private const int SpawnSpacing = 36;
        internal static int ExpeditionThreats
        {
            get
            {
                if (!SiegeEvents.Enabled) return Titans.ActiveCount;
                int count = 0;
                foreach (TitanState titan in Titans.Active)
                    if (Titans.Valid(titan) && Titans.Hostile(titan.Actor) && !titan.FrontWanderer && titan.WildernessRegion < 0) count++;
                return count;
            }
        }
        private const int UnclearedDelay = 75;
        private const int LocalRadius = 24;
        private const int PeopleBuffer = 22;
        private const int CampBuffer = 44;
        private const int MissionBuffer = 36;
        private const int OutpostBuffer = 32;

        internal static void Tick(float dt)
        {
            if (dt <= 0 || Titans.PracticeActive || (!SiegeEvents.Enabled && (Events.Enabled && (Events.Phase == DefensePhase.Assault ||
                Events.PhaseRemaining <= Campaign.Data.WarningLead)))) return;

            CampaignSave save = Campaign.Save;
            dt *= Main.Options.TitanSpawnRate;
            for (int i = 0; i < save.WildernessCooldowns.Length; i++)
                save.WildernessCooldowns[i] = Mathf.Max(0, save.WildernessCooldowns[i] - dt);
            save.WildernessDelay = Mathf.Max(0, save.WildernessDelay - dt);
            if (save.WildernessDelay > 0) return;

            save.WildernessDelay = 8;
            if (SiegeEvents.Enabled)
            {
                RefillTerritory();
                return;
            }
            int hostileCount = 0, occupiedRegions = 0;
            foreach (TitanState titan in Titans.Active)
            {
                if (!Titans.Valid(titan) || !Titans.Hostile(titan.Actor)) continue;
                int source = titan.WildernessRegion;
                if (source < 0) continue;
                hostileCount++;
                // A wanderer only supplies its region while it is still out
                // there. Once it has been rallied to a siege or has wandered off
                // toward the walls it is no longer that region's garrison, and
                // holding the cooldown for it left the frontier permanently
                // empty after a few assaults: the titan never came back and
                // nothing replaced it.
                float origin = (titan.Actor.current_position - RegionPosition(source)).sqrMagnitude;
                if (origin > 90f * 90f) continue;
                occupiedRegions |= 1 << source;
                // A living wanderer still supplies this region. Start its
                // replacement delay when the region loses that wanderer.
                save.WildernessCooldowns[source] = RefillDelay(source);
            }
            if (hostileCount >= AmbientBudget) return;
            int protectedRegions = ProtectedRegions();
            Vector2 home = Campaign.Home;
            Walls.Wall outer = CorpsOrders.OuterWall(home);

            List<Vector2> people = null;
            for (int offset = 0; offset < CampaignModel.RegionCount; offset++)
            {
                int region = (save.WildernessCursor + offset) % CampaignModel.RegionCount;
                if (!save.Available[region] || save.WildernessCooldowns[region] > 0 ||
                    ((occupiedRegions | protectedRegions) & (1 << region)) != 0 ||
                    region == Campaign.Data.MissionRegion) continue;

                WorldTile tile = FindSpawn(region, home, outer, protectedRegions, ref people);
                if (tile == null) continue;
                Actor actor = Titans.Spawn(tile, region >= 3 && Random.value < .18f, quiet: true);
                if (actor == null) return;
                var data = Titans.Data(actor);
                data.set("aot_wilderness_region", region + 1);
                data.set("aot_wilderness_x", tile.x);
                data.set("aot_wilderness_y", tile.y);
                TitanState titan = Titans.Track(actor);
                titan.WildernessRegion = region;
                titan.WildernessOrigin = tile.posV3;
                save.WildernessCursor = (region + 1) % CampaignModel.RegionCount;
                save.WildernessCooldowns[region] = RefillDelay(region);
                if (!SiegeEvents.Enabled) save.WildernessDelay = Random.Range(22f, 32f);
                return;
            }
        }

        private static bool EligibleForRaid(TitanState titan, Walls.Wall front, WorldTile spawn, WorldTile target)
        {
            if (!Titans.Valid(titan) || !Titans.Hostile(titan.Actor) || titan.Armored || titan.Colossal ||
                titan.Actor == ControllableUnit.getControllableUnit() || Campaign.IsMissionEnemy(titan.Actor)) return false;
            Vector2 position = titan.Actor.current_position;
            WorldTile tile = TileAt(position);
            if (!Titans.Land(tile) || Walls.WithinBoundary(front, position)) return false;
            var center = new Vector2(front.CenterX + .5f, front.CenterY + .5f);
            Vector2 impact = target.posV3;
            if (!SiegeProgress.EscortInRange(front.Radius, (position - impact).sqrMagnitude,
                Vector2.Dot(position - center, impact - center))) return false;
            // The march uses TitanNavigation and can go around obstacles.
            return spawn == null || tile.region == null || spawn.region == null ||
                tile.region.island == null || spawn.region.island == null || tile.isSameIsland(spawn);
        }

        internal static long[] Rally(Walls.Wall front, WorldTile spawn, WorldTile target, int count, long[] enlisted)
        {
            if (target == null || enlisted.Length >= count) return enlisted;
            var nearby = new List<TitanState>();
            foreach (TitanState titan in Titans.Active)
                if (System.Array.IndexOf(enlisted, titan.Id) < 0 && EligibleForRaid(titan, front, spawn, target))
                    nearby.Add(titan);
            Vector2 point = target.posV3;
            nearby.Sort((first, second) => ((first.Actor.current_position - point).sqrMagnitude)
                .CompareTo((second.Actor.current_position - point).sqrMagnitude));
            int added = Mathf.Min(count - enlisted.Length, nearby.Count);
            if (added == 0) return enlisted;
            var selected = new long[enlisted.Length + added];
            System.Array.Copy(enlisted, selected, enlisted.Length);
            for (int i = 0; i < added; i++) selected[enlisted.Length + i] = nearby[i].Id;
            return selected;
        }

        private static int MapBudget(Walls.Wall boundary, bool outside) =>
            outside ? Mathf.Clamp(16 + Campaign.Save.WallRadius / 22, 16, 48) :
                Mathf.Clamp(5 + (Campaign.Save.WallRadius - (boundary?.Radius ?? 0)) / 20, 6, 24);

        private static int SectorOf(Vector2 offset)
        {
            float step = 2 * Mathf.PI / FrontierSectors;
            return Mathf.RoundToInt((Mathf.Atan2(offset.y, offset.x) + Mathf.PI / 2) / step) & (FrontierSectors - 1);
        }

        private static int AmbientPopulation(Walls.Wall boundary, bool outside, Vector2 center, int sector,
            out int sectorCount)
        {
            int count = 0;
            sectorCount = 0;
            foreach (TitanState titan in Titans.Active)
            {
                if ((!titan.FrontWanderer && titan.WildernessRegion < 0) || !Titans.Valid(titan) ||
                    !Titans.Hostile(titan.Actor)) continue;
                Vector2 origin = titan.WildernessOrigin;
                bool beyondOriginal = boundary == null || !Walls.WithinBoundary(boundary, origin);
                if (beyondOriginal != outside) continue;
                count++;
                if (SectorOf(origin - center) == sector) sectorCount++;
            }
            return count;
        }

        private static int ProtectedRegions()
        {
            int bits = 0;
            for (int i = 0; i < CampaignModel.RegionCount; i++)
                if (CampaignBuildings.Get(5 + i) != null) bits |= 1 << i;
            return bits;
        }

        private static bool Spawnable(WorldTile tile, Walls.Wall intactFront, int margin)
        {
            return Titans.Land(tile) && !tile.isOnFire() && tile.building == null && !Walls.Custom(tile) &&
                (intactFront == null || !Walls.WithinBoundary(intactFront, tile.posV3, margin));
        }

        private static bool SpawnWanderer(WorldTile tile)
        {
            Actor actor = Titans.Spawn(tile, Random.value < .18f, quiet: true);
            if (actor == null) return false;
            var data = Titans.Data(actor);
            data.set("aot_front_wanderer", 1);
            data.set("aot_wilderness_x", tile.x);
            data.set("aot_wilderness_y", tile.y);
            TitanState titan = Titans.Track(actor);
            titan.FrontWanderer = true;
            titan.WildernessOrigin = tile.posV3;
            return true;
        }

        private static void RefillTerritory()
        {
            var save = Campaign.Save;
            Walls.Wall front = SiegeEvents.Fallen ? null : Walls.SiegeBoundary(SiegeEvents.FrontRing);
            if (front == null && !SiegeEvents.Fallen) return;
            Walls.Wall original = Walls.SiegeBoundary(0);
            bool hasLostTerritory = SiegeEvents.FrontRing > 0 && original != null;
            int slices = hasLostTerritory ? FrontierSectors * 2 : FrontierSectors;
            int slice = save.WildernessSector & (slices - 1);
            save.WildernessSector = (slice + 1) % slices;
            int sector = ((hasLostTerritory ? slice / 2 : slice) * 3 + 2) % FrontierSectors;
            bool lostDistrict = hasLostTerritory && (slice & 1) != 0;
            var center = new Vector2(save.WallX + .5f, save.WallY + .5f);
            int budget = MapBudget(front, !lostDistrict);
            int sectorBudget = (budget + FrontierSectors - 1) / FrontierSectors;
            if (AmbientPopulation(original, !lostDistrict, center, sector, out int sectorCount) >= budget ||
                sectorCount >= sectorBudget) return;
            int protectedRegions = ProtectedRegions();
            float halfAngle = Mathf.PI / FrontierSectors;
            for (int sample = 0; sample < 40; sample++)
            {
                float angle = (sector * 2 - 4) * halfAngle + Random.Range(-halfAngle, halfAngle);
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                float xLimit = direction.x < 0 ? center.x : MapBox.width - center.x;
                float yLimit = direction.y < 0 ? center.y : MapBox.height - center.y;
                float max = Mathf.Min(xLimit / Mathf.Max(.001f, Mathf.Abs(direction.x)),
                    yLimit / Mathf.Max(.001f, Mathf.Abs(direction.y))) - 2;
                if (lostDistrict) max = Mathf.Min(max, original.Half * 1.42f);
                // Seed a nearby patrol on each side before filling the distant frontier.
                if (sectorCount == 0 && !lostDistrict && original != null && sample < 24)
                    max = Mathf.Min(max, original.Half + 96);
                if (max < 8) continue;
                float min = lostDistrict ? front?.Radius ?? 0 : original?.Radius ?? 0;
                if (max <= min) continue;
                float radius = Mathf.Sqrt(Random.Range(min * min, max * max));
                WorldTile tile = TileAt(center + direction * radius);
                if (!Spawnable(tile, front, lostDistrict ? LostWallBuffer : OuterWallBuffer)) continue;
                Vector2 point = tile.posV3;
                if (SectorOf(point - center) != sector || (original != null &&
                    (lostDistrict ? !Walls.WithinBoundary(original, point, -10) :
                        Walls.WithinBoundary(original, point, OuterWallBuffer)))) continue;
                if ((point - Campaign.Home).sqrMagnitude < CampBuffer * CampBuffer ||
                    (Campaign.MissionActive && (point - Campaign.Goal).sqrMagnitude < MissionBuffer * MissionBuffer) ||
                    (SiegeEvents.Engaged && front != null &&
                     (point - SiegeEvents.Target).sqrMagnitude < RallyRadius(front) * RallyRadius(front)) ||
                    Titans.Nearest(point, SpawnSpacing) != null) continue;
                bool protectedSite = false;
                for (int i = 0; i < CampaignModel.RegionCount; i++)
                    if (((protectedRegions & (1 << i)) != 0 &&
                        (point - RegionPosition(i)).sqrMagnitude < OutpostBuffer * OutpostBuffer) ||
                        (save.WildernessCooldowns[i] > UnclearedDelay && save.Available[i] &&
                        (point - RegionPosition(i)).sqrMagnitude < LocalRadius * LocalRadius))
                    { protectedSite = true; break; }
                if (protectedSite) continue;
                bool bystander = false;
                foreach (Actor actor in World.world.units)
                    if ((actor.current_position - point).sqrMagnitude < PeopleBuffer * PeopleBuffer && Titans.GroundPrey(actor))
                    { bystander = true; break; }
                if (!bystander && SpawnWanderer(tile)) return;
            }
        }

        private static int RefillDelay(int region) =>
            Campaign.Data.Regions[region] >= 2 ? ClearedDelay : UnclearedDelay;

        private static Vector2 RegionPosition(int region) =>
            new Vector2(Campaign.Save.RegionX[region], Campaign.Save.RegionY[region]);

        private static WorldTile FindSpawn(int region, Vector2 home, Walls.Wall outer, int protectedRegions,
            ref List<Vector2> people)
        {
            Vector2 center = RegionPosition(region);
            WorldTile goal = TileAt(center);
            if (!Titans.Land(goal) || Titans.Nearest(center, LocalRadius) != null) return null;

            float startAngle = Random.Range(0f, 2 * Mathf.PI);
            for (int n = 0; n < 16; n++)
            {
                float angle = startAngle + n * Mathf.PI / 4;
                float radius = n < 8 ? 20 : 12;
                Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                WorldTile tile = TileAt(center + offset);
                if (!SafeTile(tile, goal, home, outer, protectedRegions)) continue;

                if (people == null)
                {
                    people = new List<Vector2>();
                    foreach (Actor actor in World.world.units)
                        if (Titans.GroundPrey(actor)) people.Add(actor.current_position);
                }

                Vector2 point = tile.posV3;
                bool closeToPeople = false;
                foreach (Vector2 position in people)
                    if ((position - point).sqrMagnitude < PeopleBuffer * PeopleBuffer)
                    { closeToPeople = true; break; }
                if (!closeToPeople) return tile;
            }
            return null;
        }

        private static WorldTile TileAt(Vector2 point) =>
            World.world.GetTile(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));

        private static bool SafeTile(WorldTile tile, WorldTile goal, Vector2 home, Walls.Wall outer, int protectedRegions)
        {
            if (!Titans.Land(tile) || tile.isOnFire() || tile.building != null || Walls.Custom(tile) ||
                (tile.zone != null && tile.zone.city != null)) return false;
            if (tile.region != null && goal.region != null && tile.region.island != null && goal.region.island != null &&
                !tile.isSameIsland(goal)) return false;

            Vector2 point = tile.posV3;
            if ((point - home).sqrMagnitude < CampBuffer * CampBuffer ||
                (outer != null && Walls.WithinBoundary(outer, point, OuterWallBuffer)) ||
                (Campaign.MissionActive && (point - Campaign.Goal).sqrMagnitude < MissionBuffer * MissionBuffer) ||
                Titans.Nearest(point, SpawnSpacing) != null) return false;

            for (int i = 0; i < CampaignModel.RegionCount; i++)
                if ((protectedRegions & (1 << i)) != 0 &&
                    (point - RegionPosition(i)).sqrMagnitude < OutpostBuffer * OutpostBuffer) return false;
            return true;
        }

        internal static void AddMissionTargets(Vector2 goal, int wanted, List<long> ids)
        {
            Actor player = ControllableUnit.getControllableUnit();
            for (int i = 0; i < wanted; i++)
            {
                TitanState nearest = null;
                float best = LocalRadius * LocalRadius;
                foreach (TitanState titan in Titans.Active)
                {
                    if ((!titan.FrontWanderer && titan.WildernessRegion < 0) || !Titans.Valid(titan) ||
                        !Titans.Hostile(titan.Actor) || titan.Actor == player || ids.Contains(titan.Id)) continue;
                    float distance = (titan.Actor.current_position - goal).sqrMagnitude;
                    if (distance >= best) continue;
                    best = distance;
                    nearest = titan;
                }
                if (nearest == null) return;
                ids.Add(nearest.Id);
            }
        }

        internal static string RegionStatus(int region)
        {
            if (!Campaign.Save.Available[region]) return "这个方向没有安全的陆地目标";
            if (CampaignBuildings.Get(5 + region) != null) return "据点巡逻中 · 本区停止自然刷新";
            if (Campaign.Data.Regions[region] >= 2) return "已清剿 · 巨人缓慢回流";
            return "未清剿 · 留意游荡巨人";
        }
    }
}
