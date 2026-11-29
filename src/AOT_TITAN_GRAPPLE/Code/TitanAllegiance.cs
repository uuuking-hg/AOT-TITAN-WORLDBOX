using HarmonyLib;

namespace AotWings
{
    internal static partial class Titans
    {
        // Form and allegiance are separate: a human shifter uses giant
        // movement/rendering, while corps target selection sees an ally.
        internal static bool IsTitan(Actor a)
        { return a != null && a.exists && a.asset != null && (a.asset.id == Assets.TitanId || Shifters.IsForm(a)); }
        internal static bool Hostile(Actor a)
        { return IsTitan(a) && !Shifters.IsForm(a); }
        internal static bool HumanPrey(Actor a)
        { return a != null && a.exists && a.isAlive() && a.hasHealth() && a.asset != null && a.asset.id == "human"; }
        internal static bool ProtectedOnWall(Actor actor) => HumanPrey(actor) &&
            (Ramparts.Owns(actor) || WallCannons.Owns(actor));

        internal static bool CombatPrey(TitanState state, Actor target)
        { return NaturalPrey(state,target)||target!=null&&target==CoordinatePower.For(state)&&!ProtectedOnWall(target)&&!TitanGrab.Owns(target); }
        /// <summary>
        /// Whether a titan will go after this actor on the ground.
        ///
        /// A horse is only prey with a rider on it. An empty saddled horse wandering
        /// the fields is not something a titan hunts, and treating it as prey meant
        /// the herd was chased all over the map and horses were killed while simply
        /// standing in their paddock.
        /// </summary>
        internal static bool GroundPrey(Actor target)
        {
            if (HumanPrey(target) && !ProtectedOnWall(target)) return true;
            return Horses.Target(target) && Horses.HasRider(target);
        }

        private static readonly AccessTools.FieldRef<Actor, float> NativeSpeed =
            AccessTools.FieldRefAccess<Actor, float>("_current_combined_movement_speed");

        private static float WanderSpeedMultiplier => Events.TitanSpeedMultiplier * Main.Options.TitanMoveRate;
        private static float RunSpeed(TitanState s) { return Agile(s) ? 8.5f : 5.8f; }

        internal static float HorizontalPreySpeed(Actor prey)
        {
            if (IsAirbornePrey(prey)) return PreyVelocity(prey).magnitude;
            return prey.is_moving ? NativeSpeed(prey) * Horses.Speed(prey) : 0;
        }

        internal static float ReachPenalty(TitanState s, Actor prey)
        {
            float penalty = EvadesSwipe(prey, s.Actor) ? 55 : 0;
            if (HorizontalPreySpeed(prey) > RunSpeed(s) * WanderSpeedMultiplier * 1.3f)
                penalty += 25;
            return penalty;
        }

        private static bool NaturalPrey(TitanState state, Actor target)
        { return target != state.Actor && !TitanGrab.Owns(target) && (Shifters.IsForm(state.Actor) ? Hostile(target) && target.isAlive() && target.hasHealth() : GroundPrey(target)); }
        private static bool AttackPrey(TitanState state,Actor target)
        {
            return state.CoordinateVictim==null?NaturalPrey(state,target):
                CoordinatePower.IsAttackTarget(state,target)&&CoordinatePower.Live(target)&&!ProtectedOnWall(target)&&!TitanGrab.Owns(target);
        }
    }
}
