using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    /// <summary>
    /// The corps roll of the dead.
    ///
    /// A casualty notice scrolls past in the corner and is forgotten. This keeps
    /// the record: who died, what killed them, and when, so the player can look
    /// back over a campaign and see what it cost. Entries persist with the save.
    /// </summary>
    internal static class Fallen
    {
        internal sealed class Entry
        {
            public string Name = "";
            public string Role = "";
            public string Rank = "";
            public string Cause = "";
            public float Time;
            /// <summary>Day number inside the campaign, 1-based.</summary>
            public int Day = 1;
        }

        private const int MaxEntries = 240;
        // Stored on the campaign save so the roll survives reloading the world.
        private static readonly List<Entry> Scratch = new List<Entry>(MaxEntries);

        private static List<Entry> Entries
        {
            get
            {
                CampaignSave save = Campaign.Save;
                if (save == null) return Scratch;
                if (save.Fallen == null) save.Fallen = new List<Entry>(MaxEntries);
                return save.Fallen;
            }
        }

        internal static int Count { get { return Entries.Count; } }

        internal static void Reset()
        {
            Entries.Clear();
        }

        /// <summary>
        /// Record one death. Called from the casualty patch, which already knows
        /// the cause string and has the actor's name.
        /// </summary>
        internal static void Record(Actor actor, string cause)
        {
            if (actor == null) return;
            var entry = new Entry
            {
                Name = actor.getName() ?? "无名",
                Role = HumanRoles.Branch(HumanRoles.Of(actor)),
                Rank = Veterans.Brief(actor),
                Cause = cause ?? "阵亡",
                Time = Main.SimulationTime
            };
            entry.Day = 1 + Mathf.FloorToInt(Main.SimulationTime / CampaignDaySeconds);
            Entries.Add(entry);
            // Keep the most recent; an ancient campaign should not grow without
            // bound inside the save file.
            if (Entries.Count > MaxEntries) Entries.RemoveRange(0, Entries.Count - MaxEntries);
        }

        /// <summary>Length of one campaign day, matching the rest of the mod's clock.</summary>
        private const float CampaignDaySeconds = 120f;

        internal static string Elapsed(float seconds)
        {
            int day = 1 + Mathf.FloorToInt(seconds / CampaignDaySeconds);
            int within = Mathf.FloorToInt(seconds - (day - 1) * CampaignDaySeconds);
            int minute = within / 60, second = within % 60;
            return "第 " + day + " 日 " + minute.ToString("00") + ":" + second.ToString("00");
        }

        internal static List<Entry> All
        {
            get { return Entries; }
        }

        /// <summary>Short summary for the roster header.</summary>
        internal static string Summary()
        {
            if (Entries.Count == 0) return "尚无阵亡记录";
            return "阵亡 " + Entries.Count;
        }
    }
}
