using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    internal static class ShiftFire
    {
        internal const int Radius = 3;
        private static readonly System.Reflection.MethodInfo StartFire =
            AccessTools.Method(typeof(WorldTile), "startFire", new System.Type[] { typeof(bool) });

        // One ignition burst after the form and its heat immunity are active.
        // Native fire then spreads, burns buildings and expires normally.
        internal static void Ignite(Actor actor)
        {
            if (actor == null || !actor.isAlive() || !Shifters.IsForm(actor)) return;
            IgniteArea(actor, Radius);
        }

        internal static void IgniteSteam(Actor actor)
        {
            if (actor == null || !actor.isAlive() || !Colossal.Is(actor)) return;
            IgniteArea(actor, (int)Colossal.SteamRadius);
        }

        private static void IgniteArea(Actor actor, int radius)
        {
            if (actor.current_tile == null) return;
            WorldTile center = actor.current_tile;
            for (int dx = -radius; dx <= radius; dx++)
                for (int dy = -radius; dy <= radius; dy++)
                {
                    if (dx * dx + dy * dy > radius * radius) continue;
                    WorldTile tile = World.world.GetTile(center.x + dx, center.y + dy);
                    if (!Titans.Land(tile) || !tile.Type.can_be_set_on_fire || tile.isOnFire() ||
                        !Titans.ClearStrike(actor.current_position, new Vector2(tile.x, tile.y))) continue;
                    StartFire.Invoke(tile, new object[] { true });
                }
        }
    }
}
