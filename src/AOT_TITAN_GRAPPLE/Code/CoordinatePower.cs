using UnityEngine;

namespace AotWings
{
    internal static class CoordinatePower
    {
        private static Actor target;
        private static long targetId;

        internal static bool Live(Actor a)
        { return a!=null&&a.exists&&a.asset!=null&&a.isAlive()&&a.hasHealth(); }

        internal static Actor Target
        { get { return Live(target)&&target.id==targetId?target:null; } }

        internal static Actor For(TitanState s)
        {
            if(target==null||s.PlayerControlled||s.Armored||s.Colossal||s.Actor==target||
                Shifters.IsForm(s.Actor)||Shifters.Pending(s.Actor))return null;
            Actor victim = Target;
            return Titans.ProtectedOnWall(victim) ? null : victim;
        }

        internal static bool Set(Actor a)
        {
            if(!Live(a))return false;
            // Refuse targets the power cannot act on instead of accepting them
            // and then silently ignoring the order. A trooper standing on a wall
            // is protected from titans by design, so marking one produced a
            // success message, a gold marker, and absolutely no reaction from any
            // titan until that soldier died.
            if (Titans.ProtectedOnWall(a))
            {
                Main.Notify("坐标之力：墙上守军受墙体保护，巨人无法追击，请选择墙外地面的目标。");
                return false;
            }
            if (Shifters.IsForm(a) || Shifters.Pending(a))
            {
                Main.Notify("坐标之力：无法以巨人之躯作为追击目标。");
                return false;
            }
            target=a;targetId=a.id;
            Main.Notify("坐标之力：已标记追击目标。");
            Main.LogInfo("AOT_COORDINATE target="+targetId);
            return true;
        }

        internal static void Clear()
        { target=null;targetId=0; }

        internal static void Dismiss()
        {
            bool active=Target!=null;
            Clear();
            Main.Notify(active?"坐标指令已解除。":"当前没有坐标指令。");
        }

        internal static void Tick()
        {
            if(target==null||Target!=null)return;
            Clear();
            Main.Notify("坐标目标已消失，巨人恢复自由行动。");
        }

        // Keep the recipient of a committed swing/pounce stable even if the
        // player changes the global order between windup and contact.
        internal static void CommitAttack(TitanState s)
        {
            Actor a=For(s);
            s.CoordinateVictim=a!=null&&s.Prey==a&&s.PreyId==a.id?a:null;
            s.CoordinateVictimId=s.CoordinateVictim==null?0:a.id;
        }

        internal static bool IsAttackTarget(TitanState s,Actor a)
        { return a!=null&&s.CoordinateVictim==a&&s.CoordinateVictimId==a.id; }
    }
}
