using HarmonyLib;

namespace AotWings
{
    [HarmonyPatch(typeof(ControllableUnit), "setControllableCreature", typeof(Actor))]
    internal static class HorsePossessionPatch
    {
        private static bool Prefix(Actor pActor)
        {
            return !Main.Playing || !Horses.IsHorse(pActor);
        }
    }

    [HarmonyPatch(typeof(Actor), "findCurrentTile")]
    internal static class OdmAirTilePatch
    {
        private static void Prefix(Actor __instance, ref bool pCheckNeighbours)
        {
            // Native neighbour correction redirects ground humans out of lava.
            // ODM owns the airborne coordinate; preserve the tile underneath it.
            if (OdmTerrain.OwnsFlight(__instance)) pCheckNeighbours = false;
        }
    }

    [HarmonyPatch(typeof(Actor), "checkVelocityAgainstBlock")]
    internal static class TitanSweepCollisionPatch
    {
        private static bool Prefix(Actor __instance, UnityEngine.Vector2 pNewPos, ref UnityEngine.Vector2 __result)
        {
            if (!Titans.OwnsMovement(__instance)) return true;
            __result = Titans.ClipMovement(__instance, __instance.current_position, pNewPos);
            return false;
        }
    }

    [HarmonyPatch]
    internal static class TitanNativeActionsPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ControllableUnit), "isActionPressedJump");
            yield return AccessTools.Method(typeof(ControllableUnit), "isActionPressedDash");
            yield return AccessTools.Method(typeof(ControllableUnit), "isActionPressedBackstep");
        }
        private static bool Prefix(ref bool __result)
        {
            if (!Main.Ready || !(WallCannons.Owns(ControllableUnit.getControllableUnit()) || Titans.IsTitan(ControllableUnit.getControllableUnit()))) return true;
            __result = false; return false;
        }
    }

    [HarmonyPatch(typeof(WallHelper), "getSprite")]
    internal static class MariaWallTexturePatch
    {
        private static bool Prefix(WorldTile pTile, ref UnityEngine.Sprite __result)
        {
            if (!Main.Ready) return true;
            UnityEngine.Sprite custom = Walls.DeckSprite(pTile);
            if (custom == null) return true;
            __result = custom; return false;
        }
    }

    [HarmonyPatch(typeof(QuantumSpriteLibrary), "drawWalls")]
    internal static class MariaWallRenderPatch
    {
        private static void Postfix(QuantumSpriteAsset pAsset)
        { if (Main.Ready) { Walls.Draw(pAsset); WallCannons.Draw(pAsset); } }
    }

    [HarmonyPatch(typeof(Actor), "updateStats")]
    internal static class TitanHeatStatsPatch
    {
        private static readonly System.Reflection.FieldInfo Stats = AccessTools.Field(typeof(Actor), "stats");
        private static void Postfix(Actor __instance)
        {
            if (Main.Ready && TitanHeat.Protected(__instance))
                TitanHeat.ApplyStats(__instance, (BaseStats)Stats.GetValue(__instance));
        }
    }

    [HarmonyPatch(typeof(Actor), "addStatusEffect", new System.Type[] { typeof(StatusAsset), typeof(float), typeof(bool) })]
    internal static class TitanHeatStatusPatch
    {
        private static bool Prefix(Actor __instance, StatusAsset pStatusAsset, ref bool __result)
        {
            if (!Main.Ready || pStatusAsset == null || !TitanHeat.BlocksStatus(__instance, pStatusAsset.id)) return true;
            TitanHeat.ClearBurning(__instance);
            __result = false;
            return false;
        }
    }
    // G is also the game's possession toggle. Letting it run releases the scout,
    // calls ControllableUnit.clear(), and applies native stun/confusion.
    [HarmonyPatch]
    internal static class ScoutHotkeyPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(HotkeyAsset), "isJustPressed");
            yield return AccessTools.Method(typeof(HotkeyAsset), "isHolding");
        }
        private static bool Prefix(HotkeyAsset __instance, ref bool __result)
        {
            if (!Main.Ready || !(WallCannons.Owns(ControllableUnit.getControllableUnit()) || Titans.IsScout(ControllableUnit.getControllableUnit()) || Titans.IsTitan(ControllableUnit.getControllableUnit()))) return true;
            // The native possession toggle applies stun when clearing control.
            // Keep one explicit exit button; all unrelated native shortcuts still work.
            if (Titans.IsTitan(ControllableUnit.getControllableUnit()) && (__instance.id == "left" || __instance.id == "right" || __instance.id == "up" || __instance.id == "down")) return true;
            if (__instance.id != "control_unit" && !((WallCannons.Owns(ControllableUnit.getControllableUnit()) || Grapple.Flying || Titans.IsTitan(ControllableUnit.getControllableUnit())) && (__instance.id == "action_dash" || __instance.id == "action_jump" || __instance.id == "action_backstep" ||
                __instance.id == "left" || __instance.id == "right" || __instance.id == "up" || __instance.id == "down"))) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Actor), "updatePossessedMovementTowards")]
    internal static class GrapplePossessedMovementPatch
    {
        private static bool Prefix(Actor __instance, float pElapsed, UnityEngine.Vector2 pMovementPoint,
            ref float ____current_combined_movement_speed, ref float __result)
        {
            if (Shifters.Owns(__instance) || Grapple.OwnsMovement(__instance) || Corps.OwnsMovement(__instance) ||
                Ramparts.Owns(__instance) || Titans.OwnsMovement(__instance))
            {
                __result = 0;
                return false;
            }
            if (!Main.Playing || !Corps.IsMounted(__instance)) return true;
            __instance.precalcMovementSpeed(true);
            __result = Horses.MovePossessed(__instance, pMovementPoint, ____current_combined_movement_speed, pElapsed);
            return false;
        }
    }

    [HarmonyPatch]
    internal static class MountedPossessionActionsPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ControllableUnit), "isActionPressedJump");
            yield return AccessTools.Method(typeof(ControllableUnit), "isActionPressedDash");
            yield return AccessTools.Method(typeof(ControllableUnit), "isActionPressedBackstep");
        }

        private static void Postfix(ref bool __result)
        {
            if (__result && Corps.IsMounted(ControllableUnit.getControllableUnit())) __result = false;
        }
    }

    [HarmonyPatch(typeof(Actor), "pokeFromAvatarUI")]
    internal static class ScoutAvatarPatch
    {
        private static bool Prefix(Actor __instance)
        {
            return !Main.Ready || !(WallCannons.Owns(__instance) || Titans.IsScout(__instance) || Titans.IsTitan(__instance)) || !ControllableUnit.isControllingUnit(__instance);
        }
    }

    [HarmonyPatch]
    internal static class ScoutRightClickPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ControllableUnit), "isAttackPressedRight");
            yield return AccessTools.Method(typeof(ControllableUnit), "isAttackJustPressedRight");
        }
        private static bool Prefix(ref bool __result)
        {
            if (!Main.Ready || !(WallCannons.Owns(ControllableUnit.getControllableUnit()) || Titans.IsScout(ControllableUnit.getControllableUnit()) || Titans.IsTitan(ControllableUnit.getControllableUnit()))) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class ScoutLeftClickPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(ControllableUnit), "isAttackPressedLeft");
            yield return AccessTools.Method(typeof(ControllableUnit), "isAttackJustPressedLeft");
        }
        private static bool Prefix(ref bool __result)
        {
            if (!Main.Ready || !(WallCannons.Owns(ControllableUnit.getControllableUnit()) || Titans.IsScout(ControllableUnit.getControllableUnit()) || Titans.IsTitan(ControllableUnit.getControllableUnit()))) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch]
    internal static class OdmAltitudePatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Actor), "updateFall");
            yield return AccessTools.Method(typeof(Actor), "updateVelocity");
        }
        private static bool Prefix(Actor __instance) { return !Grapple.OwnsMovement(__instance) && !Corps.OwnsMovement(__instance) && !Ramparts.Owns(__instance) && !Titans.OwnsMovement(__instance); }
    }

    [HarmonyPatch(typeof(ActorManager), "precalculateRenderDataNormal")]
    internal static class ActionAnimationPatch
    {
        private static void Postfix(ActorManager __instance)
        {
            if (!Main.Ready) return;
            // This stage runs on the main thread after parallel native sprite
            // preparation. Avoid loading Unity assets or mutating states on workers.
            for (int i = 0; i < __instance.visible_units.count; i++)
            {
                Actor a = __instance.visible_units.array[i];
                if(Motions.HidesCaptive(a) || Horses.HidesBody(a))
                {
                    // The same live captive is depicted inside the giant's
                    // fist, behind its fingers. No second floating body/shadow.
                    __instance.render_data.has_normal_render[i]=false;
                    __instance.render_data.has_item[i]=false;
                    __instance.render_data.shadows[i]=false;
                    continue;
                }
                UnityEngine.Sprite sprite = Motions.SpriteFor(a);
                if (sprite == null) continue;
                var data = __instance.render_data;
                data.main_sprites[i] = data.main_sprite_colored[i] = sprite;
                data.has_item[i] = false;
                // Direction sprites already face the desired way. Native Y=180
                // would flip them a second time.
                data.rotations[i] = UnityEngine.Vector3.zero;
                if(TitanSteam.HidesNative(a))data.colors[i]=UnityEngine.Color.clear;
                bool mounted = Motions.IsMountedPose(sprite);
                bool horse = Horses.IsHorse(a) || mounted;
                if (mounted)
                {
                    // The mounted sprite already bobs through its gait. Remove the human's
                    // native hop from the render position while keeping hit reactions.
                    data.positions[i] -= new UnityEngine.Vector3(a.move_jump_offset.x, a.move_jump_offset.y, 0f);
                }
                if (horse || Titans.IsScout(a))
                {
                    float scale = horse ? Horses.RenderScale : UnityEngine.Mathf.Max(.10f, data.scales[i].x);
                    data.scales[i] = new UnityEngine.Vector3(scale, scale, scale);
                    if (!horse) data.rotations[i] = new UnityEngine.Vector3(0, 0, Motions.HumanRoll(a));
                }
            }
        }
    }

    [HarmonyPatch(typeof(PossessionUI), "Update")]
    internal static class OdmNativeHelpPatch
    {
        private static bool hidden;
        private static readonly System.Reflection.FieldInfo Inner = AccessTools.Field(typeof(PossessionUI), "_inner");
        private static void Postfix(PossessionUI __instance)
        {
            var inner = (UnityEngine.GameObject)Inner.GetValue(__instance);
            bool scout = Main.Ready && (Titans.IsScout(ControllableUnit.getControllableUnit()) || Titans.IsTitan(ControllableUnit.getControllableUnit()));
            if (scout) { inner.SetActive(false); hidden = true; }
            else if (hidden) { inner.SetActive(ControllableUnit.isControllingUnit()); hidden = false; }
        }
    }

    [HarmonyPatch(typeof(PlayerControl), "isOverUI")]
    internal static class HudInputPatch
    {
        private static void Postfix(ref bool __result)
        {
            if (Main.Playing && Hud.ContainsMouse()) __result = true;
        }
    }

    internal static class TitanAnimalCombat
    {
        internal static bool Blocks(Actor source, Actor target)
        {
            if (!Main.Ready || source == null || !source.exists || source.asset == null) return false;
            if (Horses.IsHorse(target)) return !Titans.Hostile(source);
            return Titans.IsTitan(target) && !Titans.IsTitan(source) &&
                (source.asset.default_animal || source.isAnimal());
        }
    }

    // The native filter serves both enemy searches and retaliation, including
    // calls that deliberately skip faction checks.
    [HarmonyPatch(typeof(BaseSimObject), "canAttackTarget")]
    internal static class TitanAnimalTargetPatch
    {
        private static bool Prefix(BaseSimObject __instance, BaseSimObject pTarget, ref bool __result)
        {
            if (!TitanAnimalCombat.Blocks(__instance as Actor, pTarget as Actor)) return true;
            __result = false;
            return false;
        }
    }

    [HarmonyPatch(typeof(Actor), "checkCurrentEnemyTarget")]
    internal static class TitanAnimalCurrentTargetPatch
    {
        private static void Prefix(Actor __instance, BaseSimObject ___attack_target)
        {
            if (TitanAnimalCombat.Blocks(__instance, ___attack_target as Actor)) __instance.clearAttackTarget();
        }
    }

    [HarmonyPatch(typeof(Actor), "getHit")]
    internal static class TitanDamagePatch
    {
        private static bool Prefix(Actor __instance, ref float pDamage, AttackType pAttackType, BaseSimObject pAttacker, ref bool pSkipIfShake, ref bool pCheckDamageReduction,out int __state)
        {
            __state=Main.Ready&&(Titans.IsTitan(__instance)||Horses.IsHorse(__instance))?__instance.getHealth():-1;
            if (!Main.Ready) return true;
            if (Titans.ProtectedOnWall(__instance) && Titans.Hostile(pAttacker as Actor)) return false;
            if (TitanAnimalCombat.Blocks(pAttacker as Actor, __instance)) return false;
            if (TitanHeat.BlocksDamage(__instance, pAttackType))
            { TitanHeat.ClearBurning(__instance); return false; }
            if((pAttackType==AttackType.Weapon || pAttackType==AttackType.Other) && Shifters.FriendlyHit(__instance,pAttacker as Actor))return false;
            if (Horses.IsHorse(__instance) && Titans.IsTitan(pAttacker as Actor)) pSkipIfShake = false;
            if (!Titans.IsTitan(__instance)) return true;
            if(Titans.Downed(Titans.Track(__instance)) &&
                (pAttackType==AttackType.Weapon||pAttackType==AttackType.Other||pAttackType==AttackType.Explosion))
                pSkipIfShake=false;
            bool nape;
            pDamage = Titans.ModifyDamage(__instance, pAttacker as Actor, pDamage, pAttackType, out nape);
            if (nape) { pSkipIfShake = false; pCheckDamageReduction = false; }
            if(Shifters.IsForm(__instance) && (pAttackType==AttackType.Weapon || pAttackType==AttackType.Other))
            {
                pSkipIfShake=false;pCheckDamageReduction=false;
                if(Shifters.BreakOnHit(__instance,pDamage,pAttackType))return false;
            }
            return true;
        }
        private static void Postfix(Actor __instance,AttackType pAttackType,BaseSimObject pAttacker,int __state)
        {
            if (__state < 0 || !Main.Ready) return;
            if (Horses.IsHorse(__instance))
            {
                Horses.Hit(__instance, __state - __instance.getHealth());
                return;
            }
            if (!Titans.IsTitan(__instance) || !__instance.isAlive() || !__instance.hasHealth()) return;
            int loss=__state-__instance.getHealth();
            if(loss>0)Titans.NoteDownHit(Titans.Track(__instance),loss);
            if(pAttackType!=AttackType.Weapon&&pAttackType!=AttackType.Other)return;
            if(loss>0)Titans.ImpactReaction(Titans.Track(__instance),pAttacker as Actor,loss);
        }
    }

    [HarmonyPatch(typeof(Actor), "die")]
    internal static class CorpsCasualtyPatch
    {
        private static void Prefix(Actor __instance, AttackType pType)
        {
            if (!Main.Ready || !Main.Playing || !__instance.isAlive() ||
                Corps.StateOf(__instance) == null || !Corps.EnrolledActor(__instance)) return;

            string reason;
            switch (pType)
            {
                case AttackType.Weapon:
                    TitanState captor = TitanGrab.CaptorOf(__instance);
                    reason = captor != null && captor.SwallowAt == Main.SimulationTime ? "被巨人吞食" : "战斗阵亡";
                    break;
                case AttackType.Starvation: reason = "因缺粮死亡"; break;
                case AttackType.Age: reason = "自然老死"; break;
                case AttackType.Drowning: reason = "溺亡"; break;
                case AttackType.Divine: reason = "遭神力移除"; break;
                case AttackType.Metamorphosis: reason = "发生蜕变，离开兵团"; break;
                default: reason = "死亡 (" + pType + ")"; break;
            }
            Main.NotifyCasualty(HumanRoles.Branch(HumanRoles.Of(__instance)) + " · " + __instance.getName() + " · " + reason);
            Fallen.Record(__instance, reason);
            Main.LogInfo("AOT_CORPS casualty id=" + __instance.id + " cause=" + pType +
                " captured=" + TitanGrab.Owns(__instance) + " at=" + __instance.current_position);
        }
    }

    [HarmonyPatch(typeof(Actor), "updateMovement")]
    internal static class GrappleMovementPatch
    {
        private static bool Prefix(Actor __instance) { return !Horses.OwnsMovement(__instance) && !Shifters.Owns(__instance) && !Grapple.OwnsMovement(__instance) && !Corps.OwnsMovement(__instance) && !Corps.OwnsGroundEscape(__instance) && !Corps.OwnsWallMarch(__instance) && !Ramparts.Owns(__instance) && !Titans.OwnsMovement(__instance); }
    }

    [HarmonyPatch(typeof(Actor), "u10_checkSmoothMovement")]
    internal static class GrappleSmoothMovementPatch
    {
        private static bool Prefix(Actor __instance, ref float pElapsed, float ____current_combined_movement_speed)
        {
            if (Horses.OwnsMovement(__instance) || Shifters.Owns(__instance) || Grapple.OwnsMovement(__instance) ||
                Corps.OwnsMovement(__instance) || Corps.OwnsGroundEscape(__instance) || Corps.OwnsWallMarch(__instance) ||
                Ramparts.Owns(__instance) || Titans.OwnsMovement(__instance)) return false;

            if (Main.Playing)
                pElapsed = Horses.MovementTime(__instance, ____current_combined_movement_speed, pElapsed);
            return true;
        }
    }

    // Native weapon actions must respect exhausted ODM blades as well as the
    // inherited human's mod-controlled giant punches. Custom paid slashes
    // still resolve through getHit, including a reserved final blade.
    [HarmonyPatch(typeof(Actor), "attackTargetActions")]
    internal static class ShifterNativeAttackPatch
    {
        private static bool Prefix(Actor __instance, BaseSimObject pTarget)
        {
            return !Main.Ready || (!ScoutCombat.BlockNativeAttack(__instance) &&
                !TitanAnimalCombat.Blocks(__instance, pTarget as Actor));
        }
    }

    [HarmonyPatch(typeof(Actor), "tryToAttack")]
    internal static class ShifterNativeWeaponPatch
    {
        private static bool Prefix(Actor __instance, BaseSimObject pTarget, ref bool __result)
        {
            if (!Main.Ready || (!ScoutCombat.BlockNativeAttack(__instance) &&
                !TitanAnimalCombat.Blocks(__instance, pTarget as Actor))) return true;
            __result=false;return false;
        }
    }

    [HarmonyPatch]
    internal static class CorpsGroundOrdersPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Actor), "b2_checkCurrentEnemyTarget");
            yield return AccessTools.Method(typeof(Actor), "b3_findEnemyTarget");
            yield return AccessTools.Method(typeof(Actor), "b4_checkTaskVerifier");
            yield return AccessTools.Method(typeof(Actor), "b6_0_updateDecision");
            yield return AccessTools.Method(typeof(Actor), "b6_updateAI");
        }

        private static bool Prefix(Actor __instance)
        {
            return !Main.Ready || (!Corps.OwnsDuty(__instance) && !Horses.OwnsParking(__instance));
        }
    }

    [HarmonyPatch]
    internal static class ShifterNativeAiPatch
    {
        private static System.Collections.Generic.IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            yield return AccessTools.Method(typeof(Actor),"b2_checkCurrentEnemyTarget");
            yield return AccessTools.Method(typeof(Actor),"b3_findEnemyTarget");
            yield return AccessTools.Method(typeof(Actor),"b4_checkTaskVerifier");
            yield return AccessTools.Method(typeof(Actor),"b5_checkPathMovement");
            yield return AccessTools.Method(typeof(Actor),"b6_0_updateDecision");
            yield return AccessTools.Method(typeof(Actor),"b6_updateAI");
        }
        private static bool Prefix(Actor __instance) { return !Main.Ready || !Shifters.Owns(__instance); }
    }
}
