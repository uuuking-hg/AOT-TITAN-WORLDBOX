namespace AotWings
{
    internal static class ScoutCombat
    {
        internal static int BladeCount(Actor actor)
        {
            int blades;
            if (Grapple.TryGetBlades(actor, out blades)) return blades;
            Corps.Member member = Corps.StateOf(actor);
            // A released player's member cache is refreshed on the next squad
            // tick; until then the player's saved supplies are authoritative.
            if (member != null && !member.PlayerOwned && ControllableUnit.getControllableUnit() != actor)
                return member.Blades;
            Titans.Data(actor).get("aot_blades", out blades, 20);
            return blades;
        }

        internal static bool BlockNativeAttack(Actor actor)
        {
            if (Residents.Evacuating(actor)) return true;
            if (Shifters.Owns(actor)) return true;
            if (!Titans.IsScout(actor)) return false;
            // Autonomous combat belongs to the doctrine and ODM system;
            // native melee must not create a second attack or chase loop.
            return (Main.Playing && Corps.StateOf(actor) != null && ControllableUnit.getControllableUnit() != actor) || BladeCount(actor) <= 0;
        }
    }
}
