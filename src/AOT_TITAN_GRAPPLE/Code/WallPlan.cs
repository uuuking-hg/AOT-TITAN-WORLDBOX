using System;
using System.Collections.Generic;

namespace AotWings
{
    // Integer geometry shared by building, saved-layout recovery and offline tests.
    internal static class WallPlan
    {
        internal struct Cell
        {
            internal int X, Y, Ring, Gate;
            internal Cell(int x, int y, int ring, int gate) { X = x; Y = y; Ring = ring; Gate = gate; }
        }
        internal static int Radius(int outer, int ring)
        { return ring == 0 ? outer : ring == 1 ? (int)Math.Round(outer * 0.65) : Math.Max(8, (int)Math.Round(outer * 0.30)); }
        internal static int District(int radius) { return Math.Max(5, radius / 5); }
        internal static bool Inside(int x, int y, int radius)
        {
            if (x * x + y * y <= radius * radius) return true;
            int d = District(radius);
            if (x*x + (Math.Abs(y)-radius)*(Math.Abs(y)-radius) <= d*d ||
                y*y + (Math.Abs(x)-radius)*(Math.Abs(x)-radius) <= d*d) return true;
            // Flat nine-cell gate fronts sit on outward districts, not a circle seam.
            return Math.Abs(x) <= 4 && Math.Abs(y) >= radius && Math.Abs(y) <= radius+d ||
                Math.Abs(y) <= 2 && Math.Abs(x) >= radius && Math.Abs(x) <= radius+d;
        }
        internal static List<Cell> Create(int cx, int cy, int outer)
        {
            var result = new List<Cell>();
            for (int ring = 0; ring < 3; ring++)
            {
                int r = Radius(outer, ring), extent = r + District(r);
                for (int x = -extent; x <= extent; x++)
                    for (int y = -extent; y <= extent; y++)
                    {
                        if (!Inside(x,y,r)) continue;
                        bool boundary = false;
                        int thickness = outer >= 64 ? 3 : outer >= 40 ? 2 : 1;
                        for (int dx = -thickness; dx <= thickness && !boundary; dx++)
                            for (int dy = -thickness; dy <= thickness; dy++)
                                if (!Inside(x+dx,y+dy,r)) { boundary = true; break; }
                        if (!boundary) continue;
                        int gate = x == 0 && Math.Abs(y) == extent ? 1 : y == 0 && x == -extent ? 2 : y == 0 && x == extent ? 3 : 0;
                        result.Add(new Cell(cx+x,cy+y,ring,gate));
                    }
            }
            return result;
        }
    }
}
