using System.Collections.Generic;
using UnityEngine;

// ===== 信号弹。四色语义、多颗并存、发射位置必须落在具体士兵身上。 =====

namespace AotWings
{

    internal static class SurveyFlare
    {
        internal enum Kind { None, Black, Yellow, Red, Green }

        internal const float Life = 4.5f;

        internal const float SmokeLife = 7f;

        private const float Interval = 16f;

        private const float SameSighting = 22f;

        private const int MaxPlumes = 12;

        internal sealed class Plume
        {
            internal Kind Colour;
            internal Vector2 Point;
            internal string Origin;
            internal float LaunchedAt, RaisedAt;
            internal float Age => Main.SimulationTime - LaunchedAt;
            internal float DrawnAge => Main.SimulationTime - LaunchedAt;
            internal bool Live => Age < Life;
            internal bool Drawn => DrawnAge < SmokeLife;
        }

        private static readonly List<Plume> Plumes = new List<Plume>(MaxPlumes);

        private static readonly Dictionary<Kind, float> LastLaunch = new Dictionary<Kind, float>();

        internal static void Reset()
        {
            Plumes.Clear();
            LastLaunch.Clear();
            Announced.Clear();
        }

        internal static List<Plume> Active
        {
            get
            {
                Prune();
                Snapshot.Clear();
                Snapshot.AddRange(Plumes);
                return Snapshot;
            }
        }

        private static readonly List<Plume> Snapshot = new List<Plume>(MaxPlumes);

        internal static Plume Newest
        {
            get
            {
                Prune();
                return Plumes.Count == 0 ? null : Plumes[Plumes.Count - 1];
            }
        }

        internal static Kind Current => Newest?.Colour ?? Kind.None;
        internal static Vector2 Point => Newest?.Point ?? Vector2.zero;
        internal static string Origin => Newest?.Origin ?? "";

        internal static bool Alarm
        {
            get
            {
                Prune();
                for (int i = 0; i < Plumes.Count; i++)
                    if (Plumes[i].Colour == Kind.Red && Plumes[i].Drawn) return true;
                return false;
            }
        }

        internal static bool AbnormalSighted
        {
            get
            {
                Prune();
                for (int i = 0; i < Plumes.Count; i++)
                    if (Plumes[i].Colour == Kind.Black && Plumes[i].Drawn) return true;
                return false;
            }
        }

        private static void Prune()
        {
            for (int i = Plumes.Count - 1; i >= 0; i--)
                if (!Plumes[i].Drawn) Plumes.RemoveAt(i);
        }

        internal static bool Raise(Kind next, Vector2 where, string who, long subjectId = 0)
        {
            if (next == Kind.None) return false;
            Prune();
            float now = Main.SimulationTime;

            if (subjectId != 0)
            {
                if (Announced.Contains(subjectId)) return false;
                Announced.Add(subjectId);
            }

            float last;
            bool recent = LastLaunch.TryGetValue(next, out last) && now - last < Interval;

            if (recent && next != Kind.Green)
            {
                Plume existing = NearestOf(next, where, SameSighting);
                if (existing != null)
                {

                    existing.RaisedAt = now;
                    return false;
                }

                Launch(next, where, who);
                return true;
            }

            Launch(next, where, who);
            return true;
        }

        private static readonly HashSet<long> Announced = new HashSet<long>();

        private static Plume NearestOf(Kind colour, Vector2 where, float radius)
        {
            float best = radius * radius;
            Plume found = null;
            for (int i = 0; i < Plumes.Count; i++)
            {
                Plume plume = Plumes[i];
                if (plume.Colour != colour || !plume.Drawn) continue;
                float gap = (plume.Point - where).sqrMagnitude;
                if (gap >= best) continue;
                best = gap;
                found = plume;
            }
            return found;
        }

        internal static void Clear(string who)
        {
            Prune();
            for (int i = 0; i < Plumes.Count; i++)
            {
                Plume plume = Plumes[i];
                if (plume.Colour == Kind.Green || !plume.Drawn) continue;
                if (plume.Point == Vector2.zero) continue;
                Launch(Kind.Green, plume.Point, who);
                return;
            }
        }

        private static void Launch(Kind colour, Vector2 where, string who)
        {
            if (Plumes.Count >= MaxPlumes)
            {

                int oldest = 0;
                for (int i = 1; i < Plumes.Count; i++)
                    if (Plumes[i].LaunchedAt < Plumes[oldest].LaunchedAt) oldest = i;
                Plumes.RemoveAt(oldest);
            }
            float now = Main.SimulationTime;
            Plumes.Add(new Plume
            {
                Colour = colour,
                Point = where,
                Origin = who,
                LaunchedAt = now,
                RaisedAt = now
            });
            LastLaunch[colour] = now;
            Sounds.Play(Cue.Flare, where);
        }

        internal static Color Tint(Kind value)
        {
            switch (value)
            {
                case Kind.Black: return new Color32(48, 43, 32, 235);
                case Kind.Yellow: return new Color32(198, 164, 74, 235);
                case Kind.Red: return new Color32(117, 48, 42, 235);
                case Kind.Green: return new Color32(74, 122, 78, 235);
                default: return new Color32(0, 0, 0, 0);
            }
        }

        internal static string Caption(Kind value)
        {
            switch (value)
            {
                case Kind.Black: return "黑弹 · 发现奇行种";
                case Kind.Yellow: return "黄弹 · 收拢队伍";
                case Kind.Red: return "红弹 · 发现巨人";
                case Kind.Green: return "绿弹 · 此路可行";
                default: return "";
            }
        }

        internal static Kind Classify(TitanState titan, int sameArea)
        {
            if (titan == null || !Titans.Valid(titan)) return Kind.None;
            if (titan.Abnormal) return Kind.Black;
            return Kind.Red;
        }
    }
}
