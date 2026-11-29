using System.Collections.Generic;
using UnityEngine;

// ===== 阵亡名册。记录姓名、兵种、军衔、死因和时间。 =====

namespace AotWings
{

    internal static class Fallen
    {
        internal sealed class Entry
        {
            public string Name = "";
            public string Role = "";
            public string Rank = "";
            public string Cause = "";
            public float Time;

            public int Day = 1;
        }

        private const int MaxEntries = 240;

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

            if (Entries.Count > MaxEntries) Entries.RemoveRange(0, Entries.Count - MaxEntries);
        }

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

        internal static string Summary()
        {
            if (Entries.Count == 0) return "尚无阵亡记录";
            return "阵亡 " + Entries.Count;
        }
    }
}
