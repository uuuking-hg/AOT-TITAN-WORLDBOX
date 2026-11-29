using System;
using AotWings;

internal static class CombatGeometryTests
{
    private static int count;
    private static void Check(bool ok, string label)
    {
        if (!ok) throw new Exception("FAIL " + label);
        count++;
    }
    private static void Main()
    {
        Check(CombatMath.IsRear(0, -4, 0, 1, 7, 55), "directly behind");
        Check(!CombatMath.IsRear(0, 4, 0, 1, 7, 55), "front rejected");
        Check(!CombatMath.IsRear(4, 0, 0, 1, 7, 55), "side rejected");
        Check(!CombatMath.IsRear(0, -7.1f, 0, 1, 7, 55), "outside reach");
        Check(CombatMath.IsRear(0, -7, 0, 1, 7, 55), "reach boundary included");
        Check(!CombatMath.IsRear(0, 0, 0, 1, 7, 55), "overlap is not a rear attack");
        Check(!CombatMath.IsRear(0, -4, 0, 0, 7, 55), "invalid facing rejected");
        for (int rotation = 0; rotation < 360; rotation++)
        {
            double radians = rotation * Math.PI / 180;
            float fx = (float)Math.Cos(radians), fy = (float)Math.Sin(radians);
            Check(CombatMath.IsRear(-fx * 4, -fy * 4, fx, fy, 7, 55), "rear at " + rotation);
            Check(!CombatMath.IsRear(fx * 4, fy * 4, fx, fy, 7, 55), "front at " + rotation);
            Check(!CombatMath.IsRear(-fy * 4, fx * 4, fx, fy, 7, 55), "side at " + rotation);
            foreach (int angle in new[] { 54, 56 })
            {
                double ar = radians + Math.PI + angle * Math.PI / 180;
                bool inside = CombatMath.IsRear((float)Math.Cos(ar) * 4, (float)Math.Sin(ar) * 4, fx, fy, 7, 55);
                Check(inside == (angle < 55), "sector threshold at " + rotation + "/" + angle);
            }
        }
        Console.WriteLine("PASS " + count + " combat geometry checks (360 facings, range and sector boundaries)");
    }
}
