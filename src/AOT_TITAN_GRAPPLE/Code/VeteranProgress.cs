using System;

namespace AotWings
{
    // Progression arithmetic is independent from the live actor, so corrupt saves
    // and extreme awards can be checked without creating or modifying a world.
    internal static class VeteranProgress
    {
        private static readonly int[] Thresholds = { 0, 80, 220, 460, 820, 1320 };
        internal const int MaxExperience = 1320;
        internal static int Normalize(int experience) { return Math.Max(0, Math.Min(MaxExperience, experience)); }
        internal static int Add(int experience, int amount)
        { return (int)Math.Min(MaxExperience, (long)Normalize(experience) + Math.Max(0, amount)); }
        internal static int Level(int experience)
        {
            experience=Normalize(experience);
            for(int i=Thresholds.Length-1;i>0;i--)if(experience>=Thresholds[i])return i;
            return 0;
        }
        internal static int Needed(int experience)
        {
            experience=Normalize(experience);int level=Level(experience);
            return level==5?0:Thresholds[level+1]-experience;
        }
        internal static float Recovery(float remaining, float elapsed, int hospital)
        {
            if(float.IsNaN(remaining)||float.IsInfinity(remaining))remaining=120;
            if(float.IsNaN(elapsed)||float.IsInfinity(elapsed))elapsed=0;
            return Math.Max(0,Math.Min(120,remaining)-Math.Max(0,Math.Min(1,elapsed))*(1+Math.Max(0,Math.Min(3,hospital))*.5f));
        }
    }
}
