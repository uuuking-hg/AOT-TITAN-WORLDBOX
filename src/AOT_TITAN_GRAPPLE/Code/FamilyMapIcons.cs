using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    // MapBox resets its hunger timer after drawing these icons. A missing sprite
    // can abort the entire frame before the reset and run hunger on every tick.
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
