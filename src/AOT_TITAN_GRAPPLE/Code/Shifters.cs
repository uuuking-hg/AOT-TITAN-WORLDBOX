using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    // Forms live on the original human Actor. No hidden human, replacement unit,
    // kingdom transfer or duplicate identity is needed to round-trip a native save.
    internal static class Shifters
    {
        internal const string Trait = "aot_attack_inheritor";
        internal const float Height = 1.32f, Duration = 90, Cooldown = 120, Windup = 1.2f;
        private static readonly List<Actor> Known = new List<Actor>();
        private static readonly System.Reflection.FieldInfo TargetScale = AccessTools.Field(typeof(Actor), "target_scale");
        private static float nextDiscovery;

        internal static bool Human(Actor a)
        { return a != null && a.exists && a.asset != null && a.asset.id == "human"; }
        internal static bool Eligible(Actor a)
        { return Human(a) && a.isAlive() && a.hasTrait(Trait); }
        internal static bool IsForm(Actor a)
        {
            if (!Human(a)) return false;
            int value; Titans.Data(a).get("aot_attack_form", out value, 0);
            return value == 1;
        }
        internal static float Value(Actor a, string key, float max)
        {
            float value; Titans.Data(a).get(key, out value, 0f);
            return float.IsNaN(value) || float.IsInfinity(value) ? max : Mathf.Clamp(value, 0, max);
        }
        internal static float Remaining(Actor a) { return Value(a, "aot_shift_seconds", Duration); }
        internal static float Rest(Actor a) { return Value(a, "aot_shift_rest", Cooldown); }
        internal static bool Pending(Actor a) { return Eligible(a) && Value(a, "aot_shift_windup", Windup) > 0; }
        internal static bool Owns(Actor a) { return Main.Playing && (IsForm(a) || Pending(a)); }
        internal static int FormHealth { get { return Titans.HealthForHeight(Height) * 2; } }
        internal static void Remember(Actor a) { if (!Known.Contains(a)) Known.Add(a); }

        internal static Actor Spawn(WorldTile tile)
        {
            Actor a = Corps.Recruit(tile, true);
            if (a == null) { Main.Notify("继承者需要安全陆地和空余兵团名额。"); return null; }
            a.addTrait(Trait); a.setName("进击之力继承者", false);
            Titans.Refresh(a); a.setHealth(a.getMaxHealth()); Remember(a);
            Main.Notify("已放置特殊继承者：附身后点击底部状态条旁的“变身”；未附身时会在近敌时自主变身。");
            return a;
        }

        internal static void TogglePlayer()
        {
            if (!Main.Playing || Main.Paused || Main.Typing) return;
            Actor actor = ControllableUnit.getControllableUnit();
            if (!Eligible(actor)) { Main.Notify("先附身拥有“进击之力继承者”特质的特殊人类，普通士兵无法变身。"); return; }
            if (IsForm(actor)) { Return(actor, false); return; }
            Begin(actor, true);
        }

        internal static bool Begin(Actor a, bool notify)
        {
            if (!Eligible(a) || IsForm(a) || Pending(a)) return false;
            Remember(a);
            if (Rest(a) > 0)
            { if (notify) Main.Notify("继承者正在恢复，剩余 " + Mathf.CeilToInt(Rest(a)) + " 秒。"); return false; }
            if (Veterans.Injured(a) || a.getHealthRatio() < .3f)
            { if (notify) Main.Notify("体力不足：治疗伤势，生命至少恢复到 30% 后才能变身。"); return false; }
            // ODM and wall-top stations must relinquish ownership first. The
            // giant always forms on actual safe ground and cannot skip masonry.
            WorldTile ground = Events.SafeNear(a.current_position, 4);
            if (ground == null) { if (notify) Main.Notify("附近没有可供变身的安全落脚地。"); return false; }
            if (Grapple.Scout == a) Grapple.Reset();
            if (WallCannons.Owns(a)) WallCannons.Leave(a, false);
            Corps.SuspendForShift(a); Ramparts.Leave(a, false);
            a.current_position = ground.posV3; a.position_height = 0;
            a.stopMovement(); a.clearAttackTarget(); Ramparts.Sync(a);
            Titans.Data(a).set("aot_shift_windup", Windup);
            TitanHeat.ClearBurning(a);
            Titans.Refresh(a);
            if (notify) Main.Notify("继承者准备变身……");
            return true;
        }

        private static void Activate(Actor a)
        {
            Titans.Data(a).set("aot_shift_windup", 0f);
            // Report why the transformation did not happen. The wind-up rune
            // plays for over a second and then simply nothing occurred, with no
            // message and no cooldown, so the player was left guessing whether
            // the power was broken or they had mis-clicked.
            if (!Eligible(a) || IsForm(a))
            {
                if (!IsForm(a) && a == ControllableUnit.getControllableUnit())
                    Main.Notify("变身中断：当前状态无法变身。");
                Titans.Refresh(a); return;
            }
            if (!Titans.Land(a.current_tile) || a.current_tile.isOnFire() || a.getHealthRatio() < .3f || Veterans.Injured(a))
            {
                if (a == ControllableUnit.getControllableUnit())
                {
                    string why = a.current_tile == null || !Titans.Land(a.current_tile) ? "脚下没有可站立的地面" :
                        a.current_tile.isOnFire() ? "落脚点正在燃烧" :
                        a.getHealthRatio() < .3f ? "生命值低于三成" : "正在疗养中";
                    Main.Notify("变身中断：" + why + "。");
                }
                Titans.Refresh(a); return;
            }
            // Store human health/scale immediately before form stats overwrite
            // them. Name, traits, items, age, experience and kingdom never change.
            Titans.Data(a).set("aot_shift_human_hp", a.getHealth());
            Titans.Data(a).set("aot_shift_human_scale", Mathf.Abs(a.current_scale.x));
            Titans.Data(a).set("aot_shift_seconds", Duration);
            Titans.Data(a).set("aot_attack_form", 1);
            a.stopMovement(); a.clearAttackTarget(); Titans.GroundTitan(a);
            Titans.Refresh(a); a.setHealth(a.getMaxHealth());
            Titans.Forget(a); TitanState s = Titans.Track(a);
            s.NextHunt = Main.SimulationTime + .7f;
            ShiftEffects.Burst(a);
            ShiftFire.Ignite(a);
            TitanSteam.CombatBurst(a.current_position, 7, 10);
            Sounds.Play(Cue.Transform, a.current_position);
            Main.Notify("进击的巨人！保护人类、拳击敌方巨人；点击底部“脱离巨人体”可主动退出。");
            Main.LogInfo("AOT_SHIFT begin id=" + a.id);
        }

        internal static void Return(Actor a, bool broken)
        {
            if (!IsForm(a) || !a.isAlive()) return;
            Vector2 position = a.current_position;
            // Steam captures the giant pose before the form flag is cleared,
            // but never registers the living human as a corpse for removal.
            TitanSteam.Shed(a);
            TitanHeat.ClearBurning(a);
            int hp; Titans.Data(a).get("aot_shift_human_hp", out hp, 1);
            float scale; Titans.Data(a).get("aot_shift_human_scale", out scale, .1f);
            if (float.IsNaN(scale) || float.IsInfinity(scale) || scale <= 0) scale = .1f;
            Titans.Data(a).set("aot_attack_form", 0);
            Titans.Data(a).set("aot_shift_seconds", 0f);
            Titans.Data(a).set("aot_shift_windup", 0f);
            Titans.Data(a).set("aot_shift_rest", Cooldown);
            Titans.Forget(a); Titans.Refresh(a);
            // Exiting never heals the human above their pre-transformation HP.
            a.setHealth(Mathf.Clamp(broken ? hp / 2 : hp, 1, a.getMaxHealth()));
            TargetScale.SetValue(a, scale); a.setActorScale(scale);
            a.position_height = 0; a.stopMovement(); a.clearAttackTarget();
            WorldTile safe = Events.SafeNear(position, 4);
            if (safe != null)
            {
                Titans.CombatActorMoved(a.current_position, safe.posV3);
                a.current_position = safe.posV3;
            }
            if(Titans.IsScout(a))Motions.TrackScout(a);
            a.finishStatusEffect("stunned"); a.finishStatusEffect("confused");
            Corps.SuspendForShift(a); Ramparts.Sync(a);
            Sounds.Play(Cue.Steam, position);
            Main.Notify(broken ? "巨人体被击溃，继承者负伤脱离；人类本体仍会受到攻击！" : "继承者从后颈脱离，恢复人类形态；需要休息 120 秒。");
            Main.LogInfo("AOT_SHIFT return id=" + a.id + " broken=" + broken);
        }

        // Only combat damage can break the expendable shell. Erasers, divine
        // powers, age and other native death paths retain ordinary consequences.
        internal static bool BreakOnHit(Actor a, float damage, AttackType type)
        {
            if (!IsForm(a) || !a.isAlive() || (type != AttackType.Weapon && type != AttackType.Other) || damage < a.getHealth()) return false;
            Return(a, true); return true;
        }

        internal static bool FriendlyHit(Actor target, Actor source)
        { return source != null && ((IsForm(source) && Human(target)) || (IsForm(target) && Human(source))); }

        internal static string Status(Actor a)
        {
            if (!Eligible(a)) return "";
            if (IsForm(a)) return "进击的巨人 · 剩余 " + Mathf.CeilToInt(Remaining(a)) + " 秒 · 底部按钮可脱离";
            if (Pending(a)) return "进击之力 · 变身准备中";
            return Rest(a) > 0 ? "进击之力 · 恢复 " + Mathf.CeilToInt(Rest(a)) + " 秒" : "进击之力 · 已就绪，点击状态条右侧变身";
        }

        internal static void Tick(float dt)
        {
            if (Main.SimulationTime >= nextDiscovery)
            {
                nextDiscovery = Main.SimulationTime + 1;
                foreach (Actor a in World.world.units) if (Eligible(a) || IsForm(a)) Remember(a);
            }
            for (int i = Known.Count - 1; i >= 0; i--)
            {
                Actor a = Known[i];
                if (!Human(a) || !a.isAlive()) { Known.RemoveAt(i); continue; }
                if (TitanHeat.Protected(a)) TitanHeat.ClearBurning(a);
                if (IsForm(a))
                {
                    float remaining = Mathf.Max(0, Remaining(a) - dt);
                    Titans.Data(a).set("aot_shift_seconds", remaining);
                    if (remaining <= 0 || !Eligible(a)) Return(a, false);
                    continue;
                }
                if (!Eligible(a)) { Titans.Data(a).set("aot_shift_windup", 0f); Titans.Refresh(a); Known.RemoveAt(i); continue; }
                float rest = Mathf.Max(0, Rest(a) - dt);
                Titans.Data(a).set("aot_shift_rest", rest);
                float pending = Value(a, "aot_shift_windup", Windup);
                if (pending > 0)
                {
                    a.stopMovement(); a.clearAttackTarget();
                    pending = Mathf.Max(0, pending - dt);
                    Titans.Data(a).set("aot_shift_windup", pending);
                    if (pending <= 0) Activate(a);
                }
                else if (rest <= 0 && ControllableUnit.getControllableUnit() != a && Titans.Nearest(a.current_position, 22) != null)
                    Begin(a, false);
            }
            ShiftEffects.Tick();
        }
        internal static void Draw()
        {
            foreach(Actor a in Known)
                if(Pending(a))ShiftEffects.Charge(a,1-Value(a,"aot_shift_windup",Windup)/Windup);
            ShiftEffects.Draw();
        }
        internal static void Clear() { Known.Clear(); ShiftEffects.Clear(); nextDiscovery = 0; }
    }
}
