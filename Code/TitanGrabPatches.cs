using HarmonyLib;

// ===== 巨人抓人相关的原生补丁。 =====

namespace AotWings
{
    [HarmonyPatch(typeof(Actor),"die")]
    internal static class CaptiveDeathPatch
    {
        private static void Postfix(Actor __instance) { TitanGrab.Removed(__instance); }
    }
    [HarmonyPatch]
    internal static class CaptiveNativePatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            foreach(string method in new[]{"updateMovement","u10_checkSmoothMovement","updateFall","updateVelocity",
                "b2_checkCurrentEnemyTarget","b3_findEnemyTarget","b4_checkTaskVerifier","b5_checkPathMovement",
                "b6_0_updateDecision","b6_updateAI","attackTargetActions"})
                yield return AccessTools.Method(typeof(Actor),method);
        }
        private static bool Prefix(Actor __instance) { return !Main.Ready || !TitanGrab.Owns(__instance); }
    }
    [HarmonyPatch(typeof(Actor),"updatePossessedMovementTowards")]
    internal static class CaptivePossessedPatch
    {
        private static bool Prefix(Actor __instance,ref float __result)
        {if(!Main.Ready||!TitanGrab.Owns(__instance))return true;__result=0;return false;}
    }
    [HarmonyPatch(typeof(Actor),"tryToAttack")]
    internal static class CaptiveAttackPatch
    {
        private static bool Prefix(Actor __instance,ref bool __result)
        {if(!Main.Ready||!TitanGrab.Owns(__instance))return true;__result=false;return false;}
    }
}
