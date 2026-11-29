using System;

namespace AotWings
{
    internal sealed class ScenarioLayout
    {
        private const int BaseSize = 384, BaseCenterX = 180, BaseCenterY = 212;
        internal const int MaxWallRadius = 576;
        internal const int InitialOpenGates = 6;
        internal const int GateHalfWidth = 4;
        internal static readonly string[] SouthDistricts = { "希干希纳区", "托洛斯特区", "艾尔米哈区" };
        internal static readonly ScenarioLayout[] Sizes =
        {
            new ScenarioLayout(3,12,9),
            new ScenarioLayout(5,15,12),
            new ScenarioLayout(40,40,36,baseWallRadius:80,roundIsland:true)
        };

        private static readonly ScenarioLayout[] SavedSizes =
        {
            new ScenarioLayout(8,18,16),
            new ScenarioLayout(20,30,24),
            new ScenarioLayout(30,36,30,baseWallRadius:85),
            new ScenarioLayout(40,40,36),
            new ScenarioLayout(40,48,30,baseWallRadius:85)
        };
        private static readonly ScenarioLayout Original = new ScenarioLayout(1,6,6);
        internal readonly int Multiplier, ChunksX, ChunksY, Width, Height, CenterX, CenterY, OuterRadius;
        internal readonly double Scale;
        internal readonly bool RoundIsland;
        private readonly double offsetX, offsetY;

        private ScenarioLayout(int multiplier,int chunksX,int chunksY,int baseWallRadius=96,bool roundIsland=false)
        {
            Multiplier=multiplier;
            ChunksX=chunksX;
            ChunksY=chunksY;
            Width=64*chunksX;
            Height=64*chunksY;
            RoundIsland=roundIsland;
            // Retain the 30x city scale while allocating more space around it.
            Scale=roundIsland ? 5d : (double)Height/BaseSize;
            offsetX=(Width-BaseSize*Scale)*.5;
            offsetY=(Height-BaseSize*Scale)*.5;
            Point center=Project(BaseCenterX,BaseCenterY);
            CenterX=center.X;
            CenterY=center.Y;
            OuterRadius=(int)Math.Round(baseWallRadius*Scale);
        }

        internal static ScenarioLayout ForWorld(int width,int height,bool roundIsland=false)
        {
            foreach(ScenarioLayout size in Sizes)
                if(size.Width==width&&size.Height==height&&size.RoundIsland==roundIsland)return size;
            foreach(ScenarioLayout size in SavedSizes)
                if(size.Width==width&&size.Height==height)return size;
            return Original;
        }

        internal Point Project(int x,int y)
        { return new Point((int)Math.Round(offsetX+x*Scale),(int)Math.Round(offsetY+y*Scale)); }

        internal enum Ground { DeepWater, Water, Shallows, Sand, Meadow, Highland, Hills, Mountain }

        internal struct Point
        {
            internal readonly int X, Y;
            internal Point(int x, int y) { X = x; Y = y; }
        }

        internal static readonly Point[] Regions =
        {
            new Point(157,73), new Point(116,82), new Point(80,104), new Point(219,57),
            new Point(267,97), new Point(305,139), new Point(311,237), new Point(258,325)
        };

        internal static readonly Point[][] Roads =
        {
            new[] { new Point(180,235), new Point(180,91), new Point(157,73), new Point(116,82), new Point(80,104) },
            new[] { new Point(180,91), new Point(211,86), new Point(219,57) },
            new[] { new Point(211,86), new Point(240,87), new Point(267,97), new Point(286,111),
                new Point(305,139), new Point(317,171), new Point(311,237), new Point(310,283), new Point(258,325) },
            new[] { new Point(116,82), new Point(118,99), new Point(139,110) },
            new[] { new Point(180,124), new Point(180,142), new Point(156,145), new Point(133,152) },
            new[] { new Point(180,142), new Point(215,145), new Point(231,154) },
            new[] { new Point(180,167), new Point(152,167), new Point(142,178) },
            new[] { new Point(180,190), new Point(192,193), new Point(200,204) },
            new[] { new Point(180,228), new Point(159,228) }
        };

        private static readonly Point[] IslandRegions =
        {
            new Point(135,98), new Point(93,76), new Point(70,132), new Point(207,49),
            new Point(296,103), new Point(334,181), new Point(319,279), new Point(228,370)
        };

        private static readonly Point[][] IslandRoads =
        {
            new[] { new Point(180,235), new Point(180,100), new Point(159,99), IslandRegions[0],
                new Point(115,84), IslandRegions[1], new Point(94,95), new Point(91,120), IslandRegions[2] },
            new[] { new Point(180,100), new Point(191,79), IslandRegions[3], new Point(234,60),
                new Point(261,79), new Point(280,95), IslandRegions[4] },
            new[] { IslandRegions[4], new Point(313,118), new Point(331,142), new Point(340,164),
                IslandRegions[5], new Point(345,211), new Point(340,247), IslandRegions[6],
                new Point(300,303), new Point(279,328), new Point(253,350), IslandRegions[7] },
            new[] { new Point(180,124), new Point(156,145), new Point(133,152) },
            new[] { new Point(180,142), new Point(215,145), new Point(231,154) },
            new[] { new Point(180,167), new Point(152,167), new Point(142,178) },
            new[] { new Point(180,190), new Point(192,193), new Point(200,204) },
            new[] { new Point(180,228), new Point(159,228) }
        };

        internal Point[] SurveySites => RoundIsland ? IslandRegions : Regions;
        internal Point[][] RoadRoutes => RoundIsland ? IslandRoads : Roads;

        private static Ground IslandTerrain(double x,double y)
        {
            double dx=x-190d, dy=y-191d;
            double angle=Math.Atan2(dy,dx);
            // Long waves shape the headlands and bays; smaller ripples break up the beach.
            // Most of the extra land goes east and west, where there is more ocean space.
            double eastWest=Math.Cos(angle);
            double shore=210d + 14d*eastWest*eastWest
                + 14d*Math.Sin(3d*angle+.55d) + 10d*Math.Cos(5d*angle-.7d)
                + 6d*Math.Sin(9d*angle+.6d) + 2.2d*Math.Sin(21d*angle) + 1.1d*Math.Sin(43d*angle);
            double inland=shore-Math.Sqrt(dx*dx+dy*dy);
            if(inland<-13d)return Ground.DeepWater;
            if(inland<-4d)return Ground.Water;
            if(inland<0d)return Ground.Shallows;
            if(inland<2.8d)return Ground.Sand;

            // A western lake drains into the south and leaves dry ground around the old mill.
            double westLake=Ellipse(x + 3d*Math.Sin(y*.18d),y,52,209,24,40);
            double northLake=Ellipse(x,y + 3d*Math.Sin(x*.22d),160,338,26,17);
            double lake=Math.Min(westLake,northLake);
            if(lake<.72d)return Ground.Water;
            if(lake<1d)return Ground.Shallows;

            double outletX=55d+.20d*(176d-y)+6d*Math.Sin((y-178d)*.06d);
            if(y<185d && Math.Abs(x-outletX)<1.9d)
                return Ground.Shallows;

            // Broken ridges leave a pass on the southeast road and a valley below the old mine.
            double ridge=Math.Min(
                Ellipse(x-7d*Math.Sin(y*.05d),y,288,166,16,33),
                Ellipse(x+5d*Math.Sin(y*.07d),y,293,222,20,31));
            ridge=Math.Min(ridge,Ellipse(x,y+8d*Math.Sin(x*.05d),225,316,45,13));
            ridge=Math.Min(ridge,Ellipse(x,y+5d*Math.Sin(x*.12d),87,269,32,15));
            double relief=Math.Sin(x*.43d+y*.19d)*Math.Cos(y*.48d) + .5d*Math.Sin(x*1.17d-y*.86d);
            if(ridge<.64d+relief*.14d)return Ground.Mountain;
            if(ridge<1.68d+relief*.22d)return Ground.Hills;

            double highland=Math.Sin(x*.091d+y*.041d)+Math.Cos(y*.106d-x*.026d)+relief*.27d;
            return highland>.55d ? Ground.Highland : Ground.Meadow;
        }

        private static double Ellipse(double x,double y,int centerX,int centerY,int radiusX,int radiusY)
        {
            double dx=(x-centerX)/radiusX, dy=(y-centerY)/radiusY;
            return dx*dx+dy*dy;
        }

        internal static int GateY(int centerY,int outerRadius,int ring)
        {
            int radius = WallPlan.Radius(outerRadius,ring);
            return centerY - radius - WallPlan.District(radius);
        }

        internal static bool GateCell(WallPlan.Cell cell, int centerX, int centerY, int outerRadius, int halfWidth = GateHalfWidth)
        {
            return Math.Abs(cell.X - centerX) <= halfWidth &&
                cell.Y <= GateY(centerY, outerRadius, cell.Ring) + 6;
        }

        internal static bool GateArea(int x, int y, int centerX, int centerY, int outerRadius,
            int ring, int halfWidth, int padding)
        {
            int gateY = GateY(centerY, outerRadius, ring);
            return Math.Abs(x - centerX) <= halfWidth + padding &&
                y >= gateY - padding - 1 && y <= gateY + 6 + padding;
        }

        internal Point DistrictTown(int ring, bool east)
        {
            int extent = WallPlan.Radius(OuterRadius, ring);
            int inset = WallPlan.District(extent) + 9;
            return east ? new Point(CenterX + extent - 6, CenterY + 7) :
                new Point(CenterX + 7, GateY(CenterY, OuterRadius, ring) + inset);
        }

        internal static float Noise(int x,int y)
        {
            unchecked
            {
                uint n = (uint)(x * 374761393 + y * 668265263);
                n = (n ^ (n >> 13)) * 1274126177u;
                return (n ^ (n >> 16)) % 10000 / 10000f;
            }
        }

        private static bool Oval(double x,double y,int cx,int cy,int rx,int ry)
        {
            double dx = (double)(x-cx)/rx, dy = (double)(y-cy)/ry;
            return dx*dx + dy*dy < 1;
        }

        internal Ground Terrain(int x,int y)
        {
            // Keep masonry circular and expand the coast to fill the rectangular map.
            if (WallPlan.Inside(x-CenterX,y-CenterY,OuterRadius+3) ||
                Math.Abs(x-CenterX)<13 && Math.Abs(y-GateY(CenterY,OuterRadius,0))<25)
                return Ground.Meadow;

            if (RoundIsland)
            {
                // The district tabs can make the outer wall locally wider than the circular ring.
                if (WallPlan.Inside(x-CenterX,y-CenterY,OuterRadius) ||
                    WallPlan.Inside(x-CenterX,y-CenterY,OuterRadius+12))
                    return Ground.Meadow;
                return IslandTerrain((x-offsetX)/Scale,(y-offsetY)/Scale);
            }

            double coastX=(double)x*BaseSize/Width, localY=y/Scale;
            double localX=(x-offsetX)/Scale;
            double dx=(coastX-187)/172d, dy=(localY-193)/173d;
            double coast=dx*dx+dy*dy+.045*Math.Sin(coastX*.069)+.052*Math.Sin(localY*.044);
            if (coast > 1.15) return Ground.DeepWater;
            if (coast > 1.045) return Ground.Water;
            if (coast > .985) return Ground.Shallows;
            if (coast > .947) return Ground.Sand;

            // Ridges are interrupted at the eastern road and northern pass.
            if (Oval(localX,localY,278,124,14,27) && Math.Abs(localY-108)>7 ||
                Oval(localX,localY,294,267,13,24) && Math.Abs(localY-263)>7 ||
                Oval(localX,localY,222,327,26,11) && Math.Abs(localX-240)>4)
                return Noise(x,y)<.72f?Ground.Mountain:Ground.Hills;
            if (Oval(localX,localY,278,124,21,35) || Oval(localX,localY,294,267,21,30) || Oval(localX,localY,219,329,33,15))
                return Ground.Hills;

            double riverX = 328 + 5*Math.Sin(localY*.048);
            if (localY<277 && Math.Abs(localX-riverX)<2.5 && Math.Abs(localY-155)>3 && Math.Abs(localY-227)>3)
                return Ground.Shallows;

            double rise = Math.Sin(x*.076) + Math.Cos(y*.083) + Math.Sin((x+y)*.052);
            return rise>.8?Ground.Highland:Ground.Meadow;
        }
    }
}
