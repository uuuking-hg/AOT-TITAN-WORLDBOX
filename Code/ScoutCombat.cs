namespace AotWings
{
// ===== 调查兵的战斗：刀刃计数、接敌、斩击窗口。 =====
    internal static class ScoutCombat
    {
        internal static int BladeCount(Actor actor)
        {
            int blades;
            if (Grapple.TryGetBlades(actor, out blades)) return blades;
            Corps.Member member = Corps.StateOf(actor);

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

            return (Main.Playing && Corps.StateOf(actor) != null && ControllableUnit.getControllableUnit() != actor) || BladeCount(actor) <= 0;
        }
    }
}
