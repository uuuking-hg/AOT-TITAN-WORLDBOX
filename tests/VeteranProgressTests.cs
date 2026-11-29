using System;
using AotWings;

internal static class VeteranProgressTests
{
    private static int checks;
    private static void Check(bool value,string label)
    { checks++;if(!value)throw new Exception(label); }
    public static void Main()
    {
        int[] thresholds={0,80,220,460,820,1320};
        for(int i=0;i<thresholds.Length;i++)
        {
            Check(VeteranProgress.Level(thresholds[i])==i,"exact promotion boundary");
            if(i>0)Check(VeteranProgress.Level(thresholds[i]-1)==i-1,"one XP before promotion");
        }
        Check(VeteranProgress.Add(int.MaxValue,int.MaxValue)==1320,"overflow-safe award");
        Check(VeteranProgress.Add(-400,-30)==0,"negative values cannot mint or remove XP");
        int previous=0;
        for(int xp=-100;xp<=1600;xp++)
        {
            int level=VeteranProgress.Level(xp);
            Check(level>=previous && level<=5,"monotonic bounded level");previous=level;
            Check(VeteranProgress.Add(xp,0)==VeteranProgress.Normalize(xp),"zero award identity");
            Check(VeteranProgress.Needed(xp)>=0,"remaining XP nonnegative");
            Check(VeteranProgress.Add(xp,30)>=VeteranProgress.Normalize(xp),"positive awards never demote");
            Check(1+level*.05f<=1.251f && 1-level*.03f>=.849f,"growth cannot erase combat gap");
        }
        Check(VeteranProgress.Needed(79)==1 && VeteranProgress.Needed(1320)==0,"next promotion display");
        for(int h=0;h<=3;h++)
        {
            float remaining=120;int seconds=0;
            while(remaining>0 && seconds<121){remaining=VeteranProgress.Recovery(remaining,1,h);seconds++;}
            Check(seconds==(int)Math.Ceiling(120/(1+h*.5)),"hospital recovery duration");
            Check(VeteranProgress.Recovery(60,0,h)==60,"paused recovery does not advance");
        }
        Check(VeteranProgress.Recovery(float.NaN,1,0)==119,"corrupt recovery normalized");
        Check(VeteranProgress.Recovery(120,float.PositiveInfinity,3)==120,"infinite time does not fast-forward");
        Check(VeteranProgress.Recovery(120,1000,0)==119,"oversized time is bounded");
        Console.WriteLine("PASS "+checks+" veteran progression/recovery checks");
    }
}
