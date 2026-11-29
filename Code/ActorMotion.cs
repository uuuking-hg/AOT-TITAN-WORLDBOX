using System;
using HarmonyLib;

// ===== 把单位坐标写回 Unity 变换。所有手工移动（行军、飞行、下马）都必须经过这里同步，否则画面和外挂逻辑会错位。 =====

namespace AotWings
{
    internal static class ActorMotion
    {
        private static readonly Action<Actor, bool> FindTile = Bind("findCurrentTile");
        internal static readonly Action<Actor, bool> Flip = Bind("setFlip");

        private static Action<Actor, bool> Bind(string method)
        {
            return (Action<Actor, bool>)Delegate.CreateDelegate(typeof(Action<Actor, bool>),
                AccessTools.Method(typeof(Actor), method, new[] { typeof(bool) }));
        }

        internal static void PlaceOnTile(Actor actor,WorldTile tile)
        {
            actor.current_position=tile.posV3;
            Sync(actor);
        }

        internal static void Sync(Actor actor)
        {
            FindTile(actor, false);
            actor.updatePos();
        }
    }
}
