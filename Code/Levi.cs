using UnityEngine;

// ===== 利威尔·阿克曼的特殊处理：外观、速度、斩击节奏。 =====

namespace AotWings
{
    internal static class Levi
    {
        internal const string Trait = "aot_levi_ackerman";
        internal const string Name = "利威尔·阿克曼";
        internal const float DamageMultiplier = 2.75f;

        internal static bool Is(Actor actor)
        {
            return actor != null && actor.exists && actor.isAlive() && actor.hasTrait(Trait);
        }

        internal static float Agility(Actor actor) => Is(actor) ? 1.45f : 1f;
        internal static float Acceleration(Actor actor) => Is(actor) ? 1.8f : 1f;
        internal static float Timing(Actor actor) => Is(actor) ? .55f : 1f;

        private static Actor Find()
        {
            foreach (Actor actor in World.world.units)
                if (Is(actor)) return actor;
            return null;
        }

        private static bool Safe(WorldTile tile)
        {
            return Titans.Land(tile) && !tile.isOnFire() && tile.building == null && !Walls.Custom(tile);
        }

        private static Actor Recruit(WorldTile tile)
        {
            if (!Safe(tile)) return null;
            Actor actor = Corps.Recruit(tile, false);
            if (actor == null) return null;

            Titans.Data(actor).set("aot_human_role", 0);
            actor.addTrait(Trait);
            actor.setName(Name, false);
            Titans.Equip(actor);
            actor.setHealth(actor.getMaxHealth());
            Main.LogInfo("AOT_LEVI recruited id=" + actor.id);
            return actor;
        }

        internal static bool Seed(Vector2 home)
        {
            if (Find() != null) return true;
            Building headquarters = CampaignBuildings.SurveyHeadquarters();
            Vector2 rally = headquarters == null ? home : (Vector2)headquarters.current_position + Vector2.down * 8;
            WorldTile tile = Events.SafeNear(rally, 12);
            if (!Safe(tile)) tile = Events.SafeNear(home, 16);
            return Recruit(tile) != null;
        }

        internal static bool Place(WorldTile tile)
        {
            if (!Safe(tile))
            {
                Main.Notify("请选择安全空地放置利威尔。");
                return false;
            }
            Actor actor = Find();
            if (actor != null)
            {
                if (Campaign.MissionActive || TitanGrab.Owns(actor) ||
                    Grapple.OwnsMovement(actor) || Corps.StateOf(actor)?.Flying == true)
                {
                    Main.Notify("利威尔正在执行任务、飞行或被擒，等他回到地面待命后再调动。");
                    return false;
                }
                Corps.SuspendForShift(actor);
                Ramparts.Leave(actor, false);
                if (WallCannons.Owns(actor)) WallCannons.Leave(actor, false);
                actor.cancelAllBeh();
                actor.stopMovement();
                actor.clearAttackTarget();
                Titans.CombatActorMoved(actor.current_position, tile.posV3);
                actor.current_position = tile.posV3;
                actor.position_height = 0;
                ActorMotion.Sync(actor);
                Corps.Member member = Corps.StateOf(actor);
                if (member != null) member.PatrolOrigin = member.SafeLanding = actor.current_position;
                Main.Notify("利威尔已调往指定地点。");
                return true;
            }
            if (Recruit(tile) == null)
            {
                Main.Notify("兵团名额已满，暂时无法部署利威尔。");
                return false;
            }
            if (Campaign.Enabled)
            {
                Campaign.Save.InitialLeviPending = false;
                Campaign.Persist();
            }
            Main.Notify("利威尔·阿克曼已加入调查兵团。");
            return true;
        }
    }
}
