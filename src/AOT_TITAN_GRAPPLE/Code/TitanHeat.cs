namespace AotWings
{
    // Form-scoped protection: never add a permanent fire-proof human trait.
    internal static class TitanHeat
    {
        internal static bool Protected(Actor actor)
        {
            return actor != null && actor.exists && actor.isAlive() &&
                (Colossal.Is(actor) || Shifters.IsForm(actor) || Shifters.Pending(actor));
        }

        internal static bool BlocksDamage(Actor actor, AttackType type)
        { return type == AttackType.Fire && Protected(actor); }

        internal static bool BlocksStatus(Actor actor, string id)
        { return id == "burning" && Protected(actor); }

        internal static void ClearBurning(Actor actor)
        {
            Status burning;
            if (actor != null && actor.exists && actor.getStatusesDict().TryGetValue("burning", out burning) && !burning.is_finished)
                actor.finishStatusEffect("burning");
        }

        internal static void ApplyStats(Actor actor, BaseStats stats)
        {
            if (!Protected(actor)) return;
            // Native terrain/path checks read this tag; direct Fire hits and
            // burning status applications also need guards of their own.
            stats.addTag("immunity_fire");
            ClearBurning(actor);
        }
    }
}
