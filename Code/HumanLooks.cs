namespace AotWings
{
// ===== 人类外观分配。按单位 ID 稳定地分到一张脸，并存档。 =====
    internal static class HumanLooks
    {
        internal const int Count=12;
        private const string Key="aot_human_appearance";
        private const string GeometryKey="aot_face_geometry_v2";
        internal static int Of(Actor actor)
        {
            int look;Titans.Data(actor).get(Key,out look,-1);

            unchecked
            {
                uint seed=(uint)(actor.id^(actor.id>>32));
                seed^=seed>>16;seed*=0x7feb352du;seed^=seed>>15;
                seed*=0x846ca68bu;seed^=seed>>16;
                if(look>=0&&look<Count)
                {
                    bool upgraded;Titans.Data(actor).get(GeometryKey,out upgraded,false);

                    if(!upgraded)
                    {
                        if(look<6&&((seed>>8)&1)!=0)look+=6;
                        Titans.Data(actor).set(Key,look);
                        Titans.Data(actor).set(GeometryKey,true);
                    }
                    return look;
                }
                look=(int)(seed%Count);
            }
            Titans.Data(actor).set(Key,look);Titans.Data(actor).set(GeometryKey,true);return look;
        }
        internal static string Folder(Actor actor)
        {
            if (Levi.Is(actor)) return "scout_levi";
            return "scout_detail_"+(Shifters.Eligible(actor)?3:HumanRoles.Of(actor))+"_"+Of(actor);
        }
        internal static string CaptiveAction(Actor actor)
        {if (Levi.Is(actor)) return "eat_levi";return "eat_detail_"+(Shifters.Eligible(actor)?3:HumanRoles.Of(actor))+"_"+Of(actor);}
    }
}
