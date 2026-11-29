using UnityEngine;

namespace AotWings
{
    internal static class OdmGeometry
    {
        internal const float NapeLevel=.76f;
        internal const float MinFlight=.35f;
        internal const float LowLevel=.19f, MidLevel=.46f;

        internal static float HookLevel(float ratio)
        { return ratio<.34f?LowLevel:ratio<.61f?MidLevel:NapeLevel; }

        internal static string HookBand(float level)
        { return level<.34f?"低位":level<.61f?"中位":"高位"; }

        internal static float BodyHeight(TitanState s)
        {
            float height=Mathf.Max(.7f,Motions.ModelSize(s.Actor).y);
            if(!Titans.Downed(s))return height;
            float now=Main.SimulationTime;
            float fall=s.Colossal?.65f:.5f;
            float lowered=Mathf.Min(Mathf.Clamp01((now-s.ReactionStartedAt)/fall),
                Mathf.Clamp01((s.ReactionUntil-now)/.85f));
            return Mathf.Max(.42f,height*Mathf.Lerp(1,s.Colossal?.62f:.42f,Mathf.SmoothStep(0,1,lowered)));
        }

        internal static float AnchorHeight(TitanState s,float level)
        { return s.Actor.position_height+BodyHeight(s)*level; }

        /// <summary>
        /// Altitude from which a titan can no longer reach the scout.
        ///
        /// Mirrors the reach test the swing resolution uses, so the hover
        /// surcharge in the flight cost charges for exactly the altitude that
        /// actually buys immunity.
        /// </summary>
        internal static float SwipeSafeHeight(Actor titan)
        {
            if (titan == null) return 8f;
            return 5.5f + Titans.HeightOf(titan) * 2f;
        }

        internal static float BladeHeight(Actor a,float altitude)
        { return altitude+(a==null ? .2f : Mathf.Clamp(Motions.ModelSize(a).y*.5f,.2f,.45f)); }

        internal static float FlightHeight(Actor a,float anchorHeight)
        { return Mathf.Max(MinFlight,anchorHeight-BladeHeight(a,0)); }

        internal static float NapeAltitude(TitanState s,Actor a)
        { return FlightHeight(a,AnchorHeight(s,NapeLevel)); }

        internal static bool AtNapeHeight(TitanState s,Actor a)
        {
            if(a.position_height<.15f&&!Titans.Downed(s))return false;
            float height=BodyHeight(s);
            float blade=BladeHeight(a,a.position_height);
            float low=s.Actor.position_height+height*.60f;
            float high=Mathf.Max(s.Actor.position_height+height*.98f,
                BladeHeight(a,MinFlight))+.12f;
            return blade>=low&&blade<=high;
        }

        internal static bool InBodyHeight(TitanState s,Actor a)
        {
            float blade=BladeHeight(a,a.position_height);
            return blade>=s.Actor.position_height-.4f&&blade<=AnchorHeight(s,1)+.45f;
        }

        internal static Vector2 NapePoint(TitanState s)
        {
            float offset=Mathf.Abs(Motions.ModelSize(s.Actor).x)*.17f;
            return s.Actor.current_position+Vector2.up*AnchorHeight(s,NapeLevel)-s.Facing*offset;
        }

        internal static Vector2 BodyAnchor(TitanState s,float lateral)
        { return s.Actor.current_position+Vector2.right*(Mathf.Max(.45f,Motions.ModelSize(s.Actor).x)*lateral); }

        internal static Vector2 VisibleAnchor(OdmHook hook)
        {
            TitanState s=Titans.StateOf(hook.Actor);
            return s==null?hook.Point:
                BodyAnchor(s,hook.Lateral)+Vector2.up*AnchorHeight(s,hook.Level);
        }

        internal static void UpdateAnchor(OdmHook hook,TitanState s)
        {
            hook.Point=BodyAnchor(s,hook.Lateral);
            hook.Height=AnchorHeight(s,hook.Level);
        }
    }
}
