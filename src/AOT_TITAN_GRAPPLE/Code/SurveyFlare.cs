using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    /// <summary>
    /// The survey column's flare vocabulary.
    ///
    /// Follows the source material: red means titans sighted, black means an
    /// abnormal, green means the way is clear, yellow recalls and marks a route
    /// change. A flare used to be a single global colour, so a second sighting
    /// simply overwrote the first and the map could only ever show one fact at a
    /// time. Several signals now burn side by side, which is what a scouting
    /// screen actually looks like: one column, several contacts, several markers.
    /// </summary>
    internal static class SurveyFlare
    {
        internal enum Kind { None, Black, Yellow, Red, Green }

        /// <summary>How long one puff stays visible before the rocket burns out.</summary>
        internal const float Life = 4.5f;

        /// <summary>How long the drawn plume survives, matching the HUD.</summary>
        internal const float SmokeLife = 7f;

        /// <summary>Minimum spacing between two launches of the same colour.</summary>
        private const float Interval = 16f;

        /// <summary>A launch within this distance of an existing plume of the same
        /// colour is that plume speaking again, not a new sighting.</summary>
        private const float SameSighting = 22f;

        /// <summary>Hard cap on simultaneous plumes. Unbounded signals would fill
        /// the whole overlay during a dense contact.</summary>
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
        // The column's memory of what it has already announced, so the same
        // contact is not re-signalled every planning tick.
        private static readonly Dictionary<Kind, float> LastLaunch = new Dictionary<Kind, float>();

        internal static void Reset()
        {
            Plumes.Clear();
            LastLaunch.Clear();
            Announced.Clear();
        }

        /// <summary>
        /// All plumes worth drawing this frame, oldest first.
        ///
        /// Returns a snapshot, not the live list: the HUD walks it while the
        /// simulation may still raise a flare in the same frame, and handing out
        /// the internal list let that add throw a collection-modified error in
        /// the middle of the draw.
        /// </summary>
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

        /// <summary>The most recent plume of any colour, or null.</summary>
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

        /// <summary>Any red plume still in the air: the column has met something
        /// it should not fight, and the formation should stay wide.</summary>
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

        /// <summary>True while a black plume (abnormal sighted) is still up.</summary>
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

        /// <summary>
        /// Raise a colour. Returns true when a new flare actually launched.
        ///
        /// <paramref name="subjectId"/> identifies what is being signalled, when
        /// there is such a thing. A titan is signalled once: re-firing every
        /// planning tick while it walked around made the same monster produce a
        /// trail of identical rockets. Pass 0 for signals about the column itself
        /// (a route marker or all-clear), which are throttled by position instead.
        /// </summary>
        internal static bool Raise(Kind next, Vector2 where, string who, long subjectId = 0)
        {
            if (next == Kind.None) return false;
            Prune();
            float now = Main.SimulationTime;

            // One rocket per subject, ever. The set holds only live subjects, so a
            // titan that leaves and comes back is signalled again.
            if (subjectId != 0)
            {
                if (Announced.Contains(subjectId)) return false;
                Announced.Add(subjectId);
            }

            float last;
            bool recent = LastLaunch.TryGetValue(next, out last) && now - last < Interval;
            // Green is a route marker, not a warning: it should be able to speak
            // as often as the column changes its mind, which is every few seconds.
            if (recent && next != Kind.Green)
            {
                Plume existing = NearestOf(next, where, SameSighting);
                if (existing != null)
                {
                    // Same contact as the smoke still up: confirm it, do not stack
                    // a second rocket on the same spot.
                    existing.RaisedAt = now;
                    return false;
                }
                // A different patch of ground inside the spacing window is a real
                // new sighting. Refusing it made the multi-plume system pointless
                // for anything but the first contact of each colour every sixteen
                // seconds, so a second herd a hundred tiles away was never marked.
                Launch(next, where, who);
                return true;
            }

            Launch(next, where, who);
            return true;
        }

        // Titans already signalled. Cleared when the column resets, so a new
        // expedition can report the same herd again.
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

        /// <summary>Mark the column's old warnings resolved: the way ahead is
        /// clear. Placed at the tile the warning came from so the map reads
        /// "that contact, over there, is over".</summary>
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
                // Drop the oldest; the newest reading is the useful one.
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

        /// <summary>Colour a signal is drawn in. Palette is the campaign
        /// panel's existing ink and warning tones, not a new language.</summary>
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

        /// <summary>
        /// Choose the colour a sighting deserves.
        ///
        /// Follows the source material rather than an internal severity ladder:
        /// an abnormal gets the black rocket, everything else that is a titan
        /// gets the red one. Yellow is not a sighting colour at all here - it is
        /// used for the recall and route-change orders, which are decisions
        /// rather than observations.
        /// </summary>
        internal static Kind Classify(TitanState titan, int sameArea)
        {
            if (titan == null || !Titans.Valid(titan)) return Kind.None;
            if (titan.Abnormal) return Kind.Black;
            return Kind.Red;
        }
    }
}
