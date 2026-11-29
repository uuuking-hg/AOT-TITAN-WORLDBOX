using System;

namespace AotWings
{
    // Kept independent of Unity so the geometry can be verified without launching the game.
    internal static class CombatMath
    {
        internal static bool IsRear(float dx, float dy, float fx, float fy, float range, float halfAngle)
        {
            double distance2 = dx * dx + dy * dy;
            double facing2 = fx * fx + fy * fy;
            if (distance2 < 0.01 || distance2 > range * range || facing2 < 0.01) return false;
            double cosine = (dx * fx + dy * fy) / Math.Sqrt(distance2 * facing2);
            return cosine <= -Math.Cos(halfAngle * Math.PI / 180);
        }
    }
}
