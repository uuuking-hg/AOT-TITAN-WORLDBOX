using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

// ===== 地图上家族图标的补丁。只做兼容，不改玩法。 =====

namespace AotWings
{

    [HarmonyPatch(typeof(QuantumSpriteLibrary), "drawFamilySpeciesIcons")]
    internal static class FamilyMapIcons
    {
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            var setSprite = AccessTools.Method(typeof(GroupSpriteObject), nameof(GroupSpriteObject.setSprite));
            var drawIfPresent = AccessTools.Method(typeof(FamilyMapIcons), nameof(DrawIfPresent));
            foreach (CodeInstruction instruction in instructions)
            {
                if (instruction.Calls(setSprite))
                {
                    instruction.opcode = OpCodes.Call;
                    instruction.operand = drawIfPresent;
                }
                yield return instruction;
            }
        }

        private static void DrawIfPresent(GroupSpriteObject marker, Sprite icon)
        {
            if (icon != null && marker != null) marker.setSprite(icon);
        }
    }
}
