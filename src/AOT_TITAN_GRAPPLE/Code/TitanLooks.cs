using UnityEngine;

namespace AotWings
{
    internal static partial class Titans
    {
        internal const int LookCount = 6;
        internal const float SmallestHeightFactor = .78f;
        private static readonly float[] HeightFactors = { SmallestHeightFactor, 0.90f, 1.02f, 1.14f, 1.26f, 1.38f };
        private static readonly string[] HairNames = { "短发", "乱发", "长直发", "秃顶", "偏分", "蓬发" };

        internal static int LookOf(Actor actor)
        {
            int look; Data(actor).get("aot_titan_look", out look, -1);
            if (look < 0 || look >= LookCount)
            {
                look = (int)((actor.id % LookCount + LookCount) % LookCount);
                Data(actor).set("aot_titan_look", look);
            }
            return look;
        }

        internal static float HeightOf(Actor actor)
        {
            // Kind is saved in native actor data. Never clamp the boss back
            // into the ordinary random-height range on load/stat refresh.
            if (Colossal.Is(actor)) return Colossal.Height;
            if (Shifters.IsForm(actor)) return Shifters.Height;
            float height; Data(actor).get("aot_titan_height", out height, 0f);
            if (height < 0.65f || height > 1.6f || float.IsNaN(height))
            {
                height = HeightFactors[LookOf(actor)];
                Data(actor).set("aot_titan_height", height);
            }
            return height;
        }

        internal static string LookLabel(Actor actor)
        {
            if (Colossal.Is(actor)) return "超大型巨人 · 高热攻城";
            if (Shifters.IsForm(actor)) return "进击的巨人 · 人类盟友";
            if (Armored.Is(actor)) return "铠之巨人";
            return HairNames[LookOf(actor)] + " · " + HeightOf(actor).ToString("0.00") + "倍身高";
        }
        internal static int HealthForHeight(float height)
        { return Mathf.RoundToInt(Main.Options.TitanHealth * Mathf.Pow(height / 0.78f, 1.5f)); }
    }
}
