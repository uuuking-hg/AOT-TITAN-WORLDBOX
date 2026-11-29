using System;
using HarmonyLib;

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
