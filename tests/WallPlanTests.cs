using System;
using System.Collections.Generic;
using AotWings;

class WallPlanTests
{
    static int checks;
    static void Check(bool ok, string label) { if (!ok) throw new Exception(label); checks++; }
    static long Key(int x,int y) { return ((long)x << 32) | (uint)y; }
    static void Main(string[] args)
    {
        foreach(int outer in new[]{24,32,40,48,60,64,72,80,96,112,128})
        {
            var plan=WallPlan.Create(130,140,outer);
            var all=new HashSet<long>();
            foreach(var cell in plan) Check(all.Add(Key(cell.X,cell.Y)),"rings overlap or have duplicate tiles");
            for(int ring=0;ring<3;ring++)
            {
                int r=WallPlan.Radius(outer,ring),e=r+WallPlan.District(r),gates=0;
                var wall=new HashSet<long>();var cells=new List<WallPlan.Cell>();
                foreach(var c in plan) if(c.Ring==ring) { wall.Add(Key(c.X-130,c.Y-140)); cells.Add(c); if(c.Gate>0)gates++; }
                Check(gates==4,"four district gates per ring");
                for(int x=-4;x<=4;x++)
                { Check(wall.Contains(Key(x,e)),"north facade has a physical tile");Check(wall.Contains(Key(x,-e)),"south facade has a physical tile"); }
                Check(!wall.Contains(Key(0,0)),"central inhabited area remains free");
                Check(!wall.Contains(Key(r,r)),"layout is circular rather than square");
                var reached=new HashSet<long>();var q=new List<Tuple<int,int>>();
                q.Add(Tuple.Create(-e-1,-e-1));reached.Add(Key(-e-1,-e-1));
                while(q.Count>0)
                {
                    var p=q[q.Count-1];q.RemoveAt(q.Count-1);
                    for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++)
                    {
                        int x=p.Item1+dx,y=p.Item2+dy;long key=Key(x,y);
                        if(Math.Abs(x)>e+1||Math.Abs(y)>e+1||wall.Contains(key)||!reached.Add(key))continue;
                        q.Add(Tuple.Create(x,y));
                    }
                }
                Check(!reached.Contains(Key(0,0)),"closed ring blocks diagonal as well as axial crossings");
                reached.Clear();q.Add(Tuple.Create(cells[0].X-130,cells[0].Y-140));
                while(q.Count>0)
                {
                    var p=q[q.Count-1];q.RemoveAt(q.Count-1);if(!reached.Add(Key(p.Item1,p.Item2)))continue;
                    foreach(var v in new[]{Tuple.Create(1,0),Tuple.Create(-1,0),Tuple.Create(0,1),Tuple.Create(0,-1)})
                    { int x=p.Item1+v.Item1,y=p.Item2+v.Item2;if(wall.Contains(Key(x,y))&&!reached.Contains(Key(x,y)))q.Add(Tuple.Create(x,y)); }
                }
                Check(reached.Count==wall.Count,"all wall segments form one connected perimeter");
                Check(WallPlan.Inside(0,e-1,r)&&!WallPlan.Inside(0,e+1,r),"outward district geometry");
            }
        }
        Console.WriteLine("Wall plan: "+checks+" checks PASS (three rings, twelve gates, eleven scales, no diagonal leaks).");
        if(args.Length > 0)
        {
            var lines=new List<string>();
            foreach(var cell in WallPlan.Create(0,0,48)) lines.Add(cell.X+","+cell.Y+","+cell.Ring+","+cell.Gate);
            System.IO.File.WriteAllLines(args[0],lines.ToArray());
        }
    }
}
