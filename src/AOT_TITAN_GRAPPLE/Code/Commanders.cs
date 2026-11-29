using UnityEngine;

namespace AotWings
{
    /// <summary>
    /// Branch commanders.
    ///
    /// Each of the three branches keeps one officer: the highest ranked trooper
    /// who is still fit for duty. The commander is remembered on the actor
    /// itself, so it survives a save and never has to be recomputed from the
    /// squad roster on load.
    ///
    /// Selection is deliberately stable. A commander is only replaced when they
    /// die, are crippled, transfer branch, or leave the roster, and ties are
    /// broken by the lowest actor id so two equally ranked veterans cannot swap
    /// the title back and forth on alternate ticks.
    /// </summary>
    internal static class Commanders
    {
        internal const string CommanderKey = "aot_commander";

        private static readonly string[] Titles = { "调查兵团 · 团长", "驻屯兵团 · 团长", "宪兵团 · 团长" };
        /// <summary>Short form used in the roster where space is tight.</summary>
        private static readonly string[] ShortTitles = { "调查团长", "驻屯团长", "宪兵团长" };

        private static readonly Actor[] holders = new Actor[3];
        private static readonly long[] holderIds = new long[3];
        private static float nextScan;

        internal static void Clear()
        {
            for (int i = 0; i < holders.Length; i++)
            {
                holders[i] = null;
                holderIds[i] = 0;
            }
            nextScan = 0;
        }

        internal static Actor Of(int role)
        {
            return role >= 0 && role < holders.Length ? holders[role] : null;
        }

        internal static string Title(int role)
        {
            return role >= 0 && role < Titles.Length ? Titles[role] : "";
        }

        internal static string Short(int role)
        {
            return role >= 0 && role < ShortTitles.Length ? ShortTitles[role] : "";
        }

        internal static bool IsCommander(Actor actor)
        {
            if (actor == null || !actor.exists) return false;
            return actor.id == holderIds[Role(actor)] && holders[Role(actor)] == actor;
        }

        private static int Role(Actor actor)
        {
            int role = HumanRoles.Of(actor);
            return role >= 0 && role < holders.Length ? role : -1;
        }

        /// <summary>
        /// Re-check the officer of each branch. Cheap enough to run on a timer
        /// rather than every frame; the roster reads the cached holders.
        /// </summary>
        internal static void Tick()
        {
            if (Main.SimulationTime < nextScan) return;
            nextScan = Main.SimulationTime + 3f;
            for (int role = 0; role < holders.Length; role++) Refresh(role);
        }

        private static void Refresh(int role)
        {
            Actor current = holders[role];
            // Keep the sitting commander while they are still valid, so the
            // title does not flicker between two equally ranked veterans.
            if (current != null && current.exists && current.isAlive() &&
                current.id == holderIds[role] && HumanRoles.Of(current) == role &&
                !Veterans.Injured(current))
                return;

            Actor best = null;
            int bestLevel = -1;
            long bestId = long.MaxValue;
            foreach (Corps.Member member in Corps.Squad)
            {
                Actor actor = member.Actor;
                if (actor == null || !actor.exists || !actor.isAlive()) continue;
                if (HumanRoles.Of(actor) != role) continue;
                if (Veterans.Injured(actor)) continue;
                int level = Veterans.Level(actor);
                // Highest rank wins; an older soldier keeps the post on a tie.
                if (level > bestLevel || (level == bestLevel && actor.id < bestId))
                {
                    best = actor;
                    bestLevel = level;
                    bestId = actor.id;
                }
            }

            if (best == current) return;
            if (current != null && current.exists && current.id == holderIds[role])
                Clear(role);                       // stand the old officer down
            holders[role] = best;
            holderIds[role] = best == null ? 0 : best.id;
            if (best != null)
            {
                Titans.Data(best).set(CommanderKey, role + 1);
                if (current != best)
                    Main.Notify(Titles[role] + "由" + best.getName() + "接任 · 老兵 Lv." + Veterans.Level(best));
            }
        }

        private static void Clear(int role)
        {
            Actor current = holders[role];
            if (current != null && current.exists) Titans.Data(current).set(CommanderKey, 0);
            holders[role] = null;
            holderIds[role] = 0;
        }

        /// <summary>Role id + 1 as stored on the actor, or 0 when not an officer.</summary>
        internal static int StoredRole(Actor actor)
        {
            if (actor == null || !actor.exists) return 0;
            int value; Titans.Data(actor).get(CommanderKey, out value, 0);
            return value;
        }
    }
}
