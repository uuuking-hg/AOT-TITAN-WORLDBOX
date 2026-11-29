using HarmonyLib;

// ===== 巨人的生命、再生与后颈弱点。 =====

namespace AotWings
{

    [HarmonyPatch(typeof(Actor), "updateStats")]
    internal static class TitanHealthFloorPatch
    {
        private static readonly System.Reflection.FieldInfo Stats = AccessTools.Field(typeof(Actor), "stats");
        private static readonly System.Reflection.FieldInfo TargetScale = AccessTools.Field(typeof(Actor), "target_scale");
        private static void Prefix(Actor __instance, out int __state)
        {

            __state = Main.Ready && Titans.IsTitan(__instance) ? __instance.getHealth() : -1;
        }
        private static void Postfix(Actor __instance, int __state)
        {
            if (Main.Ready && Titans.IsTitan(__instance))
            {
                BaseStats stats = (BaseStats)Stats.GetValue(__instance);
                stats["health"] = Shifters.IsForm(__instance)?Shifters.FormHealth:Titans.HealthForHeight(Titans.HeightOf(__instance)) * (Colossal.Is(__instance)?1.4f:Armored.Is(__instance)?2.3f:1);
                stats["damage"] = Main.Options.TitanDamage;
                if(Shifters.IsForm(__instance))stats["armor"]=0;
                float scale = Main.Options.TitanScale * 0.1f * Titans.HeightOf(__instance);
                stats["scale"] = scale;
                TargetScale.SetValue(__instance, scale);
                __instance.setActorScale(scale);

                if (__state > __instance.getHealth()) __instance.setHealth(__state);
            }
            else if (Main.Ready && Titans.IsScout(__instance))
                HumanRoles.Apply(__instance, (BaseStats)Stats.GetValue(__instance));
        }
    }

}
