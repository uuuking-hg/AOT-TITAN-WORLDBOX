using System;

namespace AotWings
{
    // Engine-independent decisions shared by target selection and flight checks.
    internal static class CorpsDoctrine
    {
        internal static bool CriticalHealth(float health)
        { return health <= .15f; }

        internal static bool Ready(float health, float gas, int blades, bool refitting)
        { return !refitting && !CriticalHealth(health) && gas >= 40 && blades >= 4; }

        internal static bool Retreat(float health, float gas, int blades, bool finishingStrike = false)
        { return CriticalHealth(health) || blades <= 0 || (!finishingStrike && gas <= 18); }

        internal static int AttackLanes(int veteranLevels, int assigned, bool opening)
        { return Math.Min(5, Math.Max(2, 2 + veteranLevels / 3)) + (assigned >= 3 ? 1 : 0) + (opening ? 1 : 0); }

        internal static bool Break(Corps.Member m, int alive, int wounded)
        { return m != null && alive > 0 && alive <= 2 && wounded >= alive * .6f; }

        /// <summary>
        /// Whether the squad as a whole should pull back.
        ///
        /// Break() only fires when the squad is down to its last two troopers,
        /// so a fifteen-strong column could be ground down to three and keep
        /// charging. This looks at the loss rate instead, which is what the
        /// "casualties too heavy" warning was always meant to mean.
        /// </summary>
        internal static bool HeavyLosses(int started, int alive, int wounded)
        {
            if (started < 4 || alive <= 0) return false;
            if (alive * 3 <= started) return true;              // two thirds gone
            return wounded >= alive && alive * 2 <= started;    // half gone and everyone hurt
        }

        internal struct Threat
        {
            internal int Role, Assigned;
            internal bool Field, Mission, Cargo, Civilian, AtWall, Abnormal, Boss, Exposed, Heat, Immediate;
            internal float Distance, HomeDistance, DefenseRadius, DutyDistance;
        }

        internal static float Score(Threat t)
        {
            if (t.Distance > 36 || t.Heat) return float.PositiveInfinity;
            if (!t.Immediate)
            {
                if (t.Mission && t.Cargo && t.Field) return float.PositiveInfinity;
                if (!t.Field && t.HomeDistance > t.DefenseRadius + (t.Role == 1 ? 14 : 0) && !(t.Role == 1 && t.AtWall))
                    return float.PositiveInfinity;
                if (t.Field && t.Mission && t.DutyDistance > 32 && t.HomeDistance > t.DefenseRadius + 10)
                    return float.PositiveInfinity;
            }
            int preferred = t.Boss ? 4 : t.Abnormal ? 3 : 2;
            // Spreading the squad matters more than shaving distance. At twelve
            // points per already-assigned trooper it took three of them on one
            // titan to match a thirty-six tile difference, so a whole column
            // piled onto whichever titan happened to be closest while the rest
            // walked on untouched.
            float score = t.Distance + t.Assigned * 20 + Math.Max(0, t.Assigned - preferred + 1) * 8 -
                (t.Exposed ? 7 : 0);
            if (t.Immediate) score -= 32;
            if (t.Role == 1 && t.AtWall) score -= 16;
            if (t.Civilian) score -= t.Role == 2 ? 24 : 12;
            if (t.Role == 0 && t.Mission) score += Math.Min(t.DutyDistance, 60) * .3f;
            return score;
        }
    }
}
