using System;
using System.Reflection;
using HarmonyLib;

namespace AotWings
{
    // The payload lives inside the native SavedMap.mapStats.custom_data, so each
    // save slot, autosave and older save carries its own campaign snapshot.
    internal static class CampaignStorage
    {
        internal const string Key = "aot_campaign_v1";
        internal const int MaxCharacters = 1024 * 1024;
        internal static Action BeforeSave;
        internal static bool InvalidPayload;
        private static readonly FieldInfo StatsField = AccessTools.Field(typeof(MapBox), "map_stats");
        private static MapBox boundWorld;
        private static MapStats boundStats;
        private static WorldTile boundTile;

        internal static bool Bind()
        {
            if (!Main.Playing) return false;
            MapBox world = World.world;
            MapStats stats = (MapStats)StatsField.GetValue(world);
            WorldTile tile = world.GetTile(0, 0);
            if (stats == null || tile == null) return false;
            if (ReferenceEquals(world, boundWorld) && ReferenceEquals(stats, boundStats) &&
                ReferenceEquals(tile, boundTile)) return false;
            // Discard the previous binding before exposing the new world. Never
            // flush the previous runtime state into an incoming world's data.
            Reset();
            boundWorld = world;
            boundStats = stats;
            boundTile = tile;
            return true;
        }

        private static bool Matches()
        {
            if (!Main.Playing || boundWorld == null || boundStats == null || boundTile == null ||
                !ReferenceEquals(World.world, boundWorld)) return false;
            return ReferenceEquals(StatsField.GetValue(World.world), boundStats) &&
                ReferenceEquals(World.world.GetTile(0, 0), boundTile);
        }

        internal static string Read()
        {
            if (!Matches() || boundStats.custom_data == null) return null;
            string json;
            boundStats.custom_data.get(Key, out json, null);
            if (json != null && json.Length > MaxCharacters)
            {
                InvalidPayload=true;
                Main.LogWarning("AOT campaign payload exceeds the size limit; the original payload was preserved.");
                return null;
            }
            return json;
        }

        internal static bool Write(string json)
        {
            if (json == null || json.Length > MaxCharacters || !Matches()) return false;
            if (boundStats.custom_data == null) boundStats.custom_data = new SaveCustomData();
            boundStats.custom_data.set(Key, json);
            return true;
        }

        internal static void Reset()
        {
            InvalidPayload=false;
            boundWorld = null;
            boundStats = null;
            boundTile = null;
        }

        internal static void OnBeforeSave()
        {
            // An auto-save during a world transition must not copy old campaign
            // progress across. Failure here must never cancel the native save.
            try
            {
                if (!Matches()) return;
                BeforeSave?.Invoke();
            }
            catch (Exception ex) { Main.LogWarning("AOT campaign snapshot failed: " + ex.Message); }
        }
    }

    [HarmonyPatch(typeof(SaveManager), "currentWorldToSavedMap")]
    internal static class CampaignNativeSavePatch
    {
        private static void Prefix() { CampaignStorage.OnBeforeSave(); }
    }
}
