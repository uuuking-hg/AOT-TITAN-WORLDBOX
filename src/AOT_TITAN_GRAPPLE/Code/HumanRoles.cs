using UnityEngine;

namespace AotWings
{
    internal static class HumanRoles
    {
        internal static int Of(Actor actor)
        {
            int role; Titans.Data(actor).get("aot_human_role", out role, -1);
            if (role < 0 || role > 2)
            { role = (int)((actor.id % 3 + 3) % 3); Titans.Data(actor).set("aot_human_role", role); }
            return role;
        }
        internal static string Label(Actor actor)
        { return Levi.Is(actor) ? "调查兵团兵长" : Of(actor) == 0 ? "调查兵" : Of(actor) == 1 ? "驻屯兵" : "宪兵"; }
        internal static string Branch(int role)
        { return role == 0 ? "调查兵团" : role == 1 ? "驻屯兵团" : "宪兵团"; }
        internal static float Damage(Actor actor) { return (Of(actor) == 2 ? 1.25f : Of(actor) == 1 ? 0.85f*Campaign.GarrisonBonus : 1)*Veterans.DamageBonus(actor)*Campaign.DamageBonus*(Levi.Is(actor) ? Levi.DamageMultiplier : 1f); }
        internal static float GasBurn(Actor actor) { return (Of(actor) == 0 ? 0.8f : Of(actor) == 1 ? 1.1f : 1)*Veterans.GasFactor(actor)*Campaign.GasBonus; }
        internal static void Apply(Actor actor, BaseStats stats)
        {
            int role = Of(actor);
            stats["health"] += Veterans.HealthBonus(actor)+(role==1?Campaign.HealthBonus:0);
            // No accumulation: updateStats recalculates the native base each call.
            if (role == 1) stats["health"] += 180;
            if (role == 2) stats["damage"] += 20;
            stats["speed"] += role == 0 ? 5 : role == 2 ? 3 : 0;
            if (Levi.Is(actor))
            {
                stats["speed"] += 24;
                stats["damage"] *= Levi.DamageMultiplier;
            }
        }
    }
}
