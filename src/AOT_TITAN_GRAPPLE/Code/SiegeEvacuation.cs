using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    internal static class SiegeEvacuation
    {
        private sealed class Journey
        {
            internal Actor Actor;
            internal Vector2 Home, Refuge;
            internal int Ring, HomeRing;
            internal float NextMove;
            internal WorldTile Waypoint;
            internal Vector2 LastOrderAt;
            internal float StartedAt;
        }

        // A resident whose journey cannot resolve (refuge unreachable, home
        // permanently watched by a titan) is released after this long so it can
        // return to ordinary city life instead of being held forever.
        private const float EvacuationLifetime = 420f;

        private static readonly Dictionary<long, Journey> Journeys = new Dictionary<long, Journey>();
        private static readonly List<long> Finished = new List<long>();
        private static readonly HashSet<City> Vacated = new HashSet<City>();
        private static float nextScan;
        internal static int Count => Journeys.Count;
        internal static bool StillCrossing { get; private set; }
        internal static int GateTraffic { get; private set; }

        internal static void Reset()
        {
            Journeys.Clear();
            Finished.Clear();
            Vacated.Clear();
            nextScan = 0;
            StillCrossing = false;
            GateTraffic = 0;
        }

        private static bool Civilian(Actor actor) => Titans.HumanPrey(actor) && !Titans.IsScout(actor);

        internal static bool Owns(Actor actor) =>
            actor != null && Journeys.TryGetValue(actor.id, out var journey) && journey.Actor == actor &&
            actor != ControllableUnit.getControllableUnit() && !TitanGrab.Owns(actor);

        internal static void Refresh() => nextScan = 0;

        private static void Store(Journey journey)
        {
            var data = Titans.Data(journey.Actor);
            data.set("aot_evac_line", journey.Ring + 1);
            data.set("aot_evac_x", journey.Home.x);
            data.set("aot_evac_y", journey.Home.y);
        }

        private static void Discover()
        {
            // Nothing moves until the wall is actually breached. A titan pressing on
            // the far side of intact masonry is not a crisis yet: the warning window
            // and even the first minutes of the assault are the garrison's business.
            // Civilians only run when something has come through the wall, which is
            // what makes the breach feel like a breach.
            bool alarm = SiegeEvents.InsideWalls;
            int ring = SiegeEvents.FrontRing;
            Walls.Wall front = alarm ? Walls.SiegeBoundary(ring) : null;
            Walls.Wall next = alarm && ring < 2 ? Walls.SiegeBoundary(ring + 1) : null;
            foreach (Actor actor in World.world.units)
            {
                if (!Civilian(actor)) continue;
                var data = Titans.Data(actor);
                if (!Journeys.ContainsKey(actor.id))
                {
                    data.get("aot_evac_line", out int saved, 0);
                    if (saved >= 1 && saved <= 3)
                    {
                        data.get("aot_evac_x", out float x, actor.current_position.x);
                        data.get("aot_evac_y", out float y, actor.current_position.y);
                        if (float.IsNaN(x) || x < 0 || x >= MapBox.width ||
                            float.IsNaN(y) || y < 0 || y >= MapBox.height)
                        {
                            x = actor.current_position.x;
                            y = actor.current_position.y;
                        }
                        Add(actor, saved - 1, new Vector2(x, y));
                    }
                }
                if (!alarm || front == null || actor == ControllableUnit.getControllableUnit() ||
                    TitanGrab.Owns(actor) || Campaign.IsSurvivor(actor)) continue;
                Vector2 here = actor.current_position;
                if (!Walls.WithinBoundary(front, here) || (next != null && Walls.WithinBoundary(next, here, -5))) continue;
                if (next == null && (here - Campaign.Home).sqrMagnitude <= 14 * 14) continue;
                if (Journeys.TryGetValue(actor.id, out var existing) && existing.Ring >= ring) continue;
                Add(actor, ring, here);
            }
        }

        private static void Add(Actor actor, int ring, Vector2 origin)
        {
            Vector2 refuge = Refuge(ring, actor.id);
            int homeRing = ring;
            if (actor.city?.getTile() is WorldTile town)
            {
                homeRing = Sector(town.posV3);
                if (homeRing >= 0 && Sector(origin) != homeRing)
                    origin = town.posV3;
            }
            var journey = new Journey
            {
                Actor = actor, Home = origin, Refuge = refuge, Ring = ring, HomeRing = homeRing
            };
            Journeys[actor.id] = journey;
            Store(journey);
            if (actor != ControllableUnit.getControllableUnit() && !TitanGrab.Owns(actor))
            {
                actor.cancelAllBeh();
                actor.stopMovement();
                actor.stopSleeping();
            }
        }

        private static int Sector(Vector2 point)
        {
            for (int ring = 2; ring >= 0; ring--)
            {
                var wall = Walls.SiegeBoundary(ring);
                if (wall != null && Walls.WithinBoundary(wall, point)) return ring;
            }
            return -1;
        }

        internal static Vector2 Refuge(int ring, long id = 0)
        {
            var save = Campaign.Save;
            Vector2 point = Campaign.Home;
            if (save == null) return point;
            if (ring < 2)
            {
                int next = ring + 1;
                var inner = Walls.SiegeBoundary(next);
                if (inner != null)
                {
                    float spread = id % 13 - 6;
                    point = ScenarioGates.Gate(save, next) + new Vector2(spread, Mathf.Min(17, inner.Radius * .65f));
                    var tile = Events.SafeNear(point, 6);
                    if (tile != null && Walls.WithinBoundary(inner, tile.posV3, -3)) return tile.posV3;
                }
            }
            point += new Vector2(id % 9 - 4, id % 11 - 5);
            var safe = Events.SafeNear(point, 8);
            return safe == null ? Campaign.Home : (Vector2)safe.posV3;
        }

        internal static void Tick()
        {
            if (!SiegeEvents.Enabled) return;
            float now = Main.SimulationTime;
            if (now >= nextScan)
            {
                nextScan = now + 2;
                if (SiegeEvents.Engaged || Journeys.Count > 0 || needsLoad)
                {
                    Discover();
                    needsLoad = false;
                }
            }
            GateTraffic = 0;
            StillCrossing = false;
            Finished.Clear();
            Vacated.Clear();
            foreach (var pair in Journeys)
            {
                Journey journey = pair.Value;
                Actor actor = journey.Actor;
                if (!Civilian(actor) || actor.id != pair.Key) { Finished.Add(pair.Key); continue; }
                if (!Owns(actor)) continue;
                Vector2 here = actor.current_position;
                bool routeLost = SiegeEvents.FrontRing > journey.Ring;
                bool homeLost = journey.HomeRing >= 0 && SiegeEvents.FrontRing > journey.HomeRing;
                // The order back home goes out once nothing is inside the walls any
                // more. Waiting for the whole siege to be declared over kept people
                // in the inner ring standing about after the last titan was dead.
                bool returning = !homeLost && !SiegeEvents.InsideWalls;
                if (returning && Titans.Nearest(journey.Home, 12) != null) returning = false;
                Vector2 destination = returning ? journey.Home : journey.Refuge;
                if (!returning && SiegeEvents.FrontRing > journey.Ring + 1)
                    destination = Refuge(SiegeEvents.FrontRing - 1, actor.id);
                bool reached = (here - destination).sqrMagnitude < (returning ? 5 * 5 : 7 * 7) &&
                    !ScenarioGates.Separates(here, destination);
                if (!reached && !returning && !routeLost) StillCrossing = true;
                // A journey that never resolves holds the resident out of the
                // city AI for good: Owns() keeps returning true, so it neither
                // works nor is ever unreleased. Give it a hard lifetime and let
                // the resident go once it has had long enough to walk home.
                if (journey.StartedAt <= 0) journey.StartedAt = now;
                if (now - journey.StartedAt > EvacuationLifetime)
                {
                    Titans.Data(actor).set("aot_evac_line", 0);
                    actor.stopMovement();
                    Finished.Add(actor.id);
                    continue;
                }
                if (reached && (returning || homeLost))
                {
                    if (!returning)
                    {
                        // Wait at the refuge through the next battle instead of joining a town it will evacuate.
                        if (SiegeEvents.Engaged) continue;
                        City oldCity = actor.city;
                        City host = FindHost(actor, here);
                        if (oldCity != null && host == null && !SiegeEvents.Fallen) continue;
                        Residents.Resettle(actor, here, host);
                        if (oldCity != null && actor.city != oldCity) Vacated.Add(oldCity);
                    }
                    Titans.Data(actor).set("aot_evac_line", 0);
                    actor.stopMovement();
                    Finished.Add(actor.id);
                    continue;
                }
                if (reached) continue;
                GateTraffic |= ScenarioGates.NearbyTraffic(here, destination);
                if (now < journey.NextMove) continue;
                journey.NextMove = now + 2 + (actor.id % 7) * .13f;
                WorldTile tileTarget = Events.SafeNear(destination, 6);
                if (tileTarget == null) continue;
                WorldTile waypoint = ScenarioGates.Waypoint(here, tileTarget);
                Vector2 offset = (Vector2)waypoint.posV3 - here;
                // Long routes use native paths in shorter legs on large maps.
                if (offset.sqrMagnitude > 32 * 32)
                {
                    WorldTile leg = Events.SafeNear(here + offset.normalized * 29, 5);
                    if (leg != null && Titans.ClearStrike(here, leg.posV3)) waypoint = leg;
                }
                bool hasPath = actor.is_moving || actor.current_path_index < actor.current_path.Count;
                if (hasPath && journey.Waypoint == waypoint &&
                    (here - journey.LastOrderAt).sqrMagnitude > .25f)
                {
                    journey.LastOrderAt = here;
                    continue;
                }
                journey.Waypoint = waypoint;
                journey.LastOrderAt = here;
                actor.clearAttackTarget();
                actor.goTo(waypoint);
            }
            foreach (long id in Finished) Journeys.Remove(id);
            foreach (City city in Vacated)
            {
                bool stillOccupied = false;
                foreach (Actor unit in city.getUnits())
                    if (unit.city == city && unit.isAlive() && !unit.asset.is_boat)
                    { stillOccupied = true; break; }
                if (!stillOccupied)
                    Main.Notify(city.name + (SiegeEvents.Fallen
                        ? "已撤空，幸存居民撤到最后的避难点。"
                        : "已撤空，最后一批幸存居民已迁入内地。"));
            }
        }

        private static City FindHost(Actor actor, Vector2 point)
        {
            if (actor.city == null || SiegeEvents.Fallen) return null;
            City host = null;
            float nearest = float.MaxValue;
            foreach (City city in World.world.cities)
            {
                if (city == actor.city || city.isNeutral() || !city.hasUnits() ||
                    !ScenarioPeace.InRealm(city, actor.kingdom) || city.getTile() is not WorldTile town ||
                    Sector(town.posV3) < SiegeEvents.FrontRing) continue;
                float distance = ((Vector2)town.posV3 - point).sqrMagnitude;
                if (distance >= nearest) continue;
                host = city;
                nearest = distance;
            }
            return host;
        }

        private static bool needsLoad = true;
        internal static void Restore() { Reset(); needsLoad = true; }
    }
    [HarmonyPatch(typeof(Actor), "getMovementDelta")]
    internal static class EvacuationWalkingPatch
    {
        private static void Postfix(Actor __instance, float pElapsed, float pWalkedDistance, ref float __result)
        {
            if (!Main.Playing || !SiegeEvacuation.Owns(__instance)) return;
            // Native movement uses a single budget through all path nodes in this tick.
            // Keep refugees on foot even when a path is short or simulation speed jumps.
            float budget = Mathf.Max(0, Mathf.Min(pElapsed, .15f) * 18f - pWalkedDistance);
            __result = Mathf.Min(__result, budget);
        }
    }
}
