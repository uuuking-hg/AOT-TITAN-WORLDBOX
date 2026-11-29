using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    internal static partial class Titans
    {
        internal static readonly List<TitanState> Active = new List<TitanState>();
        private static readonly List<TitanState> Ticking = new List<TitanState>();
        private static readonly Dictionary<long, TitanState> Index = new Dictionary<long, TitanState>();
        private static readonly FieldInfo DataField = AccessTools.Field(typeof(Actor), "data");
        private static readonly MethodInfo HitMethod = AccessTools.Method(typeof(Actor), "getHit");
        private static readonly MethodInfo UpdateStatsMethod = AccessTools.Method(typeof(Actor), "updateStats");
        private static float nextDiscovery;
        private static MapBox lastWorld;
        private static object lastTiles;

        internal static bool HasStatus(Actor a, string id) { return (bool)AccessTools.Method(typeof(Actor), "hasStatus").Invoke(a, new object[] { id }); }
        internal static ActorData Data(Actor a) { return (ActorData)DataField.GetValue(a); }
        internal static bool IsScout(Actor a) { return a != null && a.exists && a.isAlive() && !IsTitan(a) && a.hasTrait(Assets.ScoutTrait); }
        internal static bool OwnsMovement(Actor a) { return Main.Playing && IsTitan(a) && a.isAlive(); }
        internal static bool Valid(TitanState s) { return IsTitan(s.Actor) && s.Actor.isAlive() && s.Actor.id == s.Id; }
        internal static void Clear()
        {
            CoordinatePower.Clear();
            TitanGrab.Clear();
            Sounds.Clear();
            Veterans.Clear();
            Shifters.Clear();
            Active.Clear(); Index.Clear(); nextDiscovery = 0;
            practiceScout = practiceTitan = null; practiceScoutId = practiceTitanId = 0;
            practiceRunning = false; practiceRetryAt = 0;
            Motions.Clear();
            TitanSteam.Clear();
            WallImpact.Clear();
            TitanNavigation.Clear();
            Ramparts.Clear();
            Walls.Clear(); Corps.Clear(); Events.Clear();
        }

        internal static TitanState Track(Actor a)
        {
            TitanState s;
            if (Index.TryGetValue(a.id, out s) && s.Actor == a) return s;
            s = new TitanState { Actor = a, Id = a.id };
            int kind; Data(a).get("aot_titan_kind", out kind, 0);
            s.Abnormal = kind == 1; s.Armored = kind == 2; s.Colossal = kind == 3;
            Data(a).get("aot_wilderness_region", out int wildernessRegion, 0);
            Data(a).get("aot_front_wanderer", out int frontWanderer, 0);
            s.FrontWanderer = frontWanderer == 1;
            if (wildernessRegion > 0 && wildernessRegion <= CampaignModel.RegionCount)
                s.WildernessRegion = wildernessRegion - 1;
            if (s.FrontWanderer || s.WildernessRegion >= 0)
            {
                Data(a).get("aot_wilderness_x", out int originX, -1);
                Data(a).get("aot_wilderness_y", out int originY, -1);
                WorldTile origin = World.world.GetTile(originX, originY);
                s.WildernessOrigin = origin == null ? a.current_position : (Vector2)origin.posV3;
            }
            s.SteamReadyAt = Main.SimulationTime + 4;
            s.PounceReadyAt = Main.SimulationTime + 2;
            s.KickReadyAt = Main.SimulationTime + 2;
            s.RushReadyAt = Main.SimulationTime + 3;
            float x, y;
            Data(a).get("aot_facing_x", out x, 0f);
            Data(a).get("aot_facing_y", out y, -1f);
            if (new Vector2(x, y).sqrMagnitude > 0.01f) s.Facing = new Vector2(x, y).normalized;
            Active.Add(s); Index[a.id] = s;
            return s;
        }

        internal static void Forget(Actor a)
        {
            TitanGrab.Removed(a);
            Index.Remove(a.id);
            Active.RemoveAll(s=>s.Actor==a && s.Id==a.id);
        }

        internal static void Discover()
        {
            object tiles = World.world.GetTile(0, 0);
            if (lastWorld != World.world || !ReferenceEquals(lastTiles, tiles))
            {
                Clear(); Grapple.Reset(); lastWorld = World.world; lastTiles = tiles;
            }
            if (Time.unscaledTime < nextDiscovery) return;
            nextDiscovery = Time.unscaledTime + 1;
            Motions.BeginDiscovery();
            foreach (Actor a in World.world.units)
            {
                if (a == null || !a.exists || !a.isAlive()) continue;
                if (IsTitan(a)) Track(a);
                else if (a.hasTrait(Assets.ScoutTrait)) Motions.TrackScout(a);
            }
        }

        internal static Actor Spawn(WorldTile tile, bool abnormal = false, bool quiet = false)
        {
            if (!Land(tile)) { Main.Notify("请选择陆地生成巨人"); return null; }
            Actor a = World.world.units.spawnNewUnit(Assets.TitanId, tile, pSpawnHeight: 0, pAdultAge: true);
            a.setName(abnormal ? "奇行种" : "无垢巨人", false);
            Data(a).set("aot_titan_kind", abnormal ? 1 : 0);
            Refresh(a); a.setHealth(a.getMaxHealth()); a.setActorScale(Main.Options.TitanScale * 0.1f * HeightOf(a));
            Track(a);
            if (!quiet) Main.Notify(abnormal ? "奇行种出现：避开冲锋路线，趁失衡绕后斩颈" : "无垢巨人已出现 · 红点指示后颈方向");
            Main.LogInfo("AOT_SPAWN titan id=" + a.id);
            return a;
        }

        internal static Actor SpawnScout(WorldTile tile, bool possess)
        {
            if (!Land(tile)) { Main.Notify("请选择陆地生成调查兵"); return null; }
            Actor a = World.world.units.spawnNewUnit("human", tile, pSpawnHeight: 0, pAdultAge: true);
            PrepareRecruit(a);
            Equip(a); a.setName(HumanRoles.Label(a), false); a.setHealth(a.getMaxHealth());
            if (possess) Possess(a);
            if (!possess) Main.Notify("调查兵已生成；鼠标指向士兵按 F9 附身");
            Main.LogInfo("AOT_SPAWN scout id=" + a.id);
            return a;
        }

        // Additive practice encounter: never replaces terrain or clears existing units.
        private static Actor practiceScout, practiceTitan;
        private static long practiceScoutId, practiceTitanId;
        private static bool practiceRunning;
        private static float practiceRetryAt;
        internal static bool PracticeActive { get { return practiceRunning; } }
        internal static void Practice()
        {
            practiceRunning = true; practiceRetryAt = 0;
            if (IsScout(practiceScout) && practiceScout.id == practiceScoutId && IsTitan(practiceTitan) && practiceTitan.id == practiceTitanId && practiceTitan.isAlive() && practiceTitan.hasHealth())
            { Possess(practiceScout); Main.Notify("已返回练习调查兵。瞄准巨人按 " + Controls.Label(Controls.Hook) + " 起飞，再按 " + Controls.Label(Controls.Slash) + " 斩击"); return; }
            // Retry the same encounter after a scout death instead of stacking
            // another hostile titan on top of the next recruit.
            if (IsTitan(practiceTitan) && practiceTitan.id == practiceTitanId && practiceTitan.isAlive() && practiceTitan.hasHealth())
            {
                WorldTile retry = World.world.GetTile(Mathf.RoundToInt(practiceTitan.current_position.x) - 12, Mathf.RoundToInt(practiceTitan.current_position.y));
                if (Land(retry) && !retry.isOnFire())
                {
                    practiceScout = SpawnScout(retry, true); practiceScoutId = practiceScout.id;
                    TitanState state = Track(practiceTitan); state.AttackAt = 0; state.LastHit = -100;
                    Main.Notify("训练已重试：" + Controls.Label(Controls.Hook) + " 起飞，A/D 绕行，" + Controls.Label(Controls.Slash) + " 斩击"); return;
                }
            }
            WorldTile spot = null;
            for (int x = 16; x < MapBox.width - 16 && spot == null; x += 5)
                for (int y = 16; y < MapBox.height - 16; y += 5)
                {
                    bool safe = true;
                    for (int dx = -12; dx <= 12 && safe; dx += 3)
                        for (int dy = -12; dy <= 12; dy += 3)
                        {
                            WorldTile t = World.world.GetTile(x + dx, y + dy);
                            if (!Land(t) || t.isOnFire()) { safe = false; break; }
                        }
                    if (safe)
                        foreach (TitanState active in Active)
                            if (Valid(active) && (active.Actor.current_position - new Vector2(x, y)).sqrMagnitude < 55 * 55) { safe = false; break; }
                    if (safe) { spot = World.world.GetTile(x, y); break; }
                }
            if (spot == null) { Main.Notify("没有足够的安全陆地，请先在空旷陆地生成士兵和巨人"); return; }
            practiceTitan = Spawn(World.world.GetTile(spot.x + 5, spot.y));
            practiceScout = SpawnScout(World.world.GetTile(spot.x - 5, spot.y), true);
            practiceTitanId = practiceTitan == null ? 0 : practiceTitan.id;
            practiceScoutId = practiceScout == null ? 0 : practiceScout.id;
            Main.Notify("训练已就绪：瞄准巨人按 " + Controls.Label(Controls.Hook) + "，A/D 绕到后颈，" + Controls.Label(Controls.Slash) + " 斩击");
        }

        internal static bool Land(WorldTile tile) { return tile != null && tile.data != null && tile.Type != null && !tile.is_liquid && !tile.Type.block && !tile.Type.lava; }
        internal static void Refresh(Actor a) { a.setStatsDirty(); UpdateStatsMethod.Invoke(a, null); }

        internal static void RefreshDifficulty(bool healthChanged)
        {
            foreach (Actor actor in World.world.units)
            {
                if (!IsTitan(actor) || !actor.isAlive() || !actor.hasHealth() || actor.getHealth() <= 0) continue;
                float healthRatio = actor.getHealth() / (float)Mathf.Max(1, actor.getMaxHealth());
                Refresh(actor);
                if (healthChanged)
                    actor.setHealth(Mathf.Max(1, Mathf.RoundToInt(healthRatio * actor.getMaxHealth())));
            }
        }
        internal static void Equip(Actor a)
        {
            if (!a.hasTrait(Assets.ScoutTrait)) { a.addTrait(Assets.ScoutTrait); Refresh(a); }
            Motions.TrackScout(a);
        }

        internal static void PrepareRecruit(Actor actor)
        {
            // Newly generated soldiers use blades, never random bombs or fire.
            // Equipping an existing citizen leaves the user's traits intact.
            foreach (string trait in new[] { "pyromaniac", "bomberman", "madness", "peaceful",
                "death_nuke", "death_bomb", "burning_feet", "fire_blood", "acid_blood" })
                if (actor.hasTrait(trait)) actor.removeTrait(trait);
        }

        internal static void Possess(Actor actor)
        {
            if(Colossal.Is(actor))
            { Main.Notify("超大型巨人会自主踢墙和释放蒸汽；可用底栏超巨按钮放置，观察兵团迎战。");return; }
            if(Armored.Is(actor))
            { Main.Notify("铠之巨人是一次性自动攻城单位，会自行蓄力破墙后消失；可附身普通巨人");return; }
            Grapple.Reset();
            Actor previous = ControllableUnit.getControllableUnit();
            if (previous != null && previous != actor) ReleasePossession();
            if (!Campaign.Enabled && !IsTitan(actor) && !Residents.Is(actor)) Equip(actor);
            actor.finishStatusEffect("stunned");
            actor.finishStatusEffect("confused");
            actor.stopSleeping();
            ControllableUnit.setControllableCreature(actor);
            Camera camera = Camera.main;
            MoveCamera moveCamera = camera.GetComponent<MoveCamera>();
            if (moveCamera != null) moveCamera.forceZoom(30);
            else camera.orthographicSize = 30;
            Vector3 p = camera.transform.position;
            camera.transform.position = new Vector3(actor.current_position.x, actor.current_position.y, p.z);
            if (IsTitan(actor))
            {
                Track(actor).PlayerControlled = false;
                Main.Notify("已附身巨人：WASD移动，鼠标瞄准，"+Controls.Label(Controls.Slash)+"按种类攻击，"+Controls.Label(Controls.Release)+"防御，"+Controls.Label(Controls.Boost)+"奔跑/飞扑");
                return;
            }
            if (Residents.Is(actor))
            { Main.Notify("已附身普通居民：沿用原版移动与操作，没有立体机动装备。底栏“退出”可交回自主生活。"); return; }
            Main.Notify("已附身调查兵：" + Controls.Label(Controls.Hook) + " 双索切换，" + Controls.Label(Controls.Slash) + " 斩击，" + Controls.Label(Controls.Release) + " 松索减速");
        }

        // ControllableUnit.clear() applies makeStunned(1f) and makeConfused(6f) to
        // every released unit. For the player's own scout that reads as "clicking
        // the button knocks my soldier out", so release plainly and clear the
        // possession status ourselves.
        internal static void ReleasePossession()
        {
            practiceRunning = false;
            Actor scout = ControllableUnit.getControllableUnit();
            Grapple.Reset();
            ControllableUnit.clear();
            if (scout != null && scout.exists && scout.isAlive())
            {
                scout.finishStatusEffect("stunned");
                scout.finishStatusEffect("confused");
                scout.finishStatusEffect("possessed");
            }
            Main.Notify("已退出附身");
        }

        internal static void PossessNearMouse()
        {
            Actor best = null;
            float distance = 8 * 8;
            Vector2 mouse = World.world.getMousePos();
            foreach (Actor a in World.world.units)
            {
                if (a == null || !a.exists || !a.isAlive() || (!IsTitan(a) && a.asset.id != "human") || !a.canBePossessed()) continue;
                float d = (a.current_position - mouse).sqrMagnitude;
                if (d < distance) { distance = d; best = a; }
            }
            if (best == null) { Main.Notify("鼠标附近没有可附身的人类或巨人（8 格内）"); return; }
            Possess(best);

        }

        internal static void Tick(float dt)
        {
            CoordinatePower.Tick();
            if (practiceRunning)
            {
                if (!IsTitan(practiceTitan) || !practiceTitan.isAlive())
                {
                    practiceRunning = false;
                    Main.Notify("训练完成！保卫战即将自动开始，返回绿色营地可补给。");
                }
                else if (!IsScout(practiceScout))
                {
                    if (practiceRetryAt == 0) { practiceRetryAt = Main.SimulationTime + 5; Main.Notify("训练阵亡，5秒后自动重试；不会增加巨人。"); }
                    if (Main.SimulationTime >= practiceRetryAt) Practice();
                }
            }
            // A lethal punch can eject a shifter and remove their state during
            // this tick. Iterate a snapshot so the remaining titans still run.
            if (Active.Count == 0) return;
            Ticking.AddRange(Active);
            inTitanTick = true; queriedHumans = false;
            try { TickActive(dt); }
            finally
            {
                inTitanTick = false;
                ResetCombatCells();
                foreach(TitanState s in Ticking)s.NearbyActors.Clear();
                Ticking.Clear();
            }
        }

        private static void TickActive(float dt)
        {
            for (int i = Ticking.Count - 1; i >= 0; i--)
            {
                TitanState s = Ticking[i];
                TitanState tracked;
                if (!Index.TryGetValue(s.Id, out tracked) || tracked != s) { Active.Remove(s); continue; }
                if (!Valid(s)) { TitanGrab.Release(s); Index.Remove(s.Id); Active.Remove(s); continue; }
                Actor a = s.Actor;
                if (TitanHeat.Protected(a)) TitanHeat.ClearBurning(a);
                bool controlled = ControllableUnit.isControllingUnit(a);
                if (controlled != s.PlayerControlled)
                {
                    TitanGrab.Release(s);
                    s.PlayerControlled = controlled;
                    ResetFlow(s);s.FocusUntil=s.AttackBufferedUntil=0;
                    CancelFootwork(s);
                    s.AttackAt = s.RushWindupUntil = s.RushUntil = s.ExposedUntil = s.NextHunt = 0;
                    s.Defense=TitanDefense.None;
                    if(s.ComboStep>0||s.ColossalComboAt>0)s.ColossalMeleeAt=0;
                    ClearCombo(s);s.ComboStep=0;s.SwingAnimation=null;
                    CancelPounce(s); s.SwingSamples.Clear(); s.SwingVictims.Clear();
                    s.ControlRefresh = 0;
                    s.WanderUntil = s.WanderAfter = 0;
                }
                GroundTitan(a);
                bool waiting = a == practiceTitan && a.id == practiceTitanId && IsScout(practiceScout) && practiceScout.id == practiceScoutId && !Grapple.Flying && Main.SimulationTime - s.LastHit > 10;
                waiting=waiting&&CoordinatePower.For(s)==null;
                s.Moving = false;
                if (waiting) { ResetFlow(s);s.AttackBufferedUntil=0; a.stopMovement(); a.clearAttackTarget(); s.AttackAt = 0;s.Running=false;ClearCombo(s);s.ComboStep=0; }
                if (Shifters.Pending(a)) continue;
                if(controlled&&(s.AttackAt>0||s.ColossalMeleeAt>0||s.ColossalComboAt>0)&&
                    !Main.PointerBlocked&&Controls.Down(Controls.Slash))s.ComboQueued=true;
                bool reacting=!waiting&&TickReaction(s,dt);
                bool defending=reacting||!waiting&&TickDefense(s);
                if(defending){a.stopMovement();a.clearAttackTarget();}
                else if (Shifters.IsForm(a) && !controlled) { a.stopMovement(); a.clearAttackTarget(); Hunt(s,dt); }
                else if (s.Colossal) Colossal.Tick(s,dt);
                else if (s.Armored) Armored.Tick(s,dt);
                else if (controlled) PlayerTick(s, dt);
                if (!defending && !waiting && !controlled && !s.Armored && !s.Colossal && !Shifters.IsForm(a))
                {
                    a.stopMovement(); a.clearAttackTarget();
                    Hunt(s, dt);
                }
                if(!Valid(s))continue;
                if (s.Moving && s.PounceUntil <= 0 && Main.SimulationTime >= s.NextFootstep)
                {
                    Sounds.Play(s.Colossal || s.Armored ? Cue.HeavyStep : Cue.Step, a.current_position);
                    s.NextFootstep=Main.SimulationTime+(s.Colossal?1.5f:s.RushUntil>Main.SimulationTime?.32f:s.Running?.43f:.8f);
                }
                ActorMotion.Sync(a);
                ActorMotion.Flip(a, s.Facing.x > 0);
                if (!s.SavedFacing.Equals(s.Facing))
                {
                    ActorData data = Data(a);
                    data.set("aot_facing_x", s.Facing.x);
                    data.set("aot_facing_y", s.Facing.y);
                    s.SavedFacing = s.Facing;
                }
                if (s.SteamUntil <= Main.SimulationTime && s.SteamRegenUntil <= Main.SimulationTime && Main.SimulationTime - s.LastHit >= Main.Options.RegenerationDelay && a.getHealth() < a.getMaxHealth())
                {
                    s.RegenFraction += Main.Options.RegenerationPerSecond * dt;
                    int amount = (int)s.RegenFraction;
                    if (amount > 0) { a.restoreHealth(amount); s.RegenFraction -= amount; }
                }
            }
        }

        internal static bool AtNape(TitanState s, Actor attacker)
        {
            return AtRear(s,attacker)&&OdmGeometry.AtNapeHeight(s,attacker)&&
                ClearStrike(attacker.current_position,s.Actor.current_position);
        }

        internal static bool AtRear(TitanState s, Actor attacker)
        {
            if (attacker == null) return false;
            Vector2 offset = attacker.current_position - s.Actor.current_position;
            return CombatMath.IsRear(offset.x, offset.y, s.Facing.x, s.Facing.y, Main.Options.NapeRange, Main.Options.NapeHalfAngle);
        }

        internal static float ModifyDamage(Actor target, Actor attacker, float amount, AttackType type, out bool nape)
        {
            nape = false;
            if (amount <= 0 || !target.isAlive()) return amount;
            TitanState s = Track(target);
            s.LastHit = Main.SimulationTime; s.RegenFraction = 0;
            // Divine powers, erasers, aging and environmental hazards retain native behavior.
            if (type != AttackType.Weapon && type != AttackType.Other) {s.HurtAt=Main.SimulationTime;return amount;}
            bool atNape=IsScout(attacker)&&AtNape(s,attacker);
            float defense=DefenseDamage(s,attacker,atNape);
            if(defense>=1)s.HurtAt=Main.SimulationTime;
            if (Shifters.IsForm(target)) return amount * .65f * defense;
            // A shifter's fists physically damage other giant bodies. They do
            // not use the human sword/nape damage reduction path.
            if (Shifters.IsForm(attacker)) return amount * defense;
            TitanState source=StateOf(attacker);
            if(source!=null&&CoordinatePower.IsAttackTarget(source,target))return amount * .65f * defense;
            if (atNape)
            {
                TitanGrab.Release(s);
                nape = true;
                float speed = Grapple.SpeedFor(attacker);
                Main.Notify("后颈命中！" + (speed >= 15 ? "高速斩击" : "背面斩击"));
                return amount * Main.Options.ScoutNapeMultiplier * (s.Armored?0.6f:s.Colossal && s.ExposedUntil>Main.SimulationTime?1.5f:1) * (1 + Mathf.Clamp(speed / 25, 0, 1.5f)) * defense;
            }
            return Mathf.Max(1, amount * Main.Options.BodyDamageMultiplier * (s.Armored?0.25f:s.Colossal?0.5f:1) * defense);
        }

        internal static void Strike(Actor scout, TitanState target, float speed)
        {
            float damage = (90 + Mathf.Min(speed, 60) * 10) * HumanRoles.Damage(scout);
            Vector2 contact = target.Actor.current_position;
            int health = target.Actor.getHealth();
            bool rear = AtNape(target, scout);
            HitMethod.Invoke(target.Actor, new object[] { damage, true, AttackType.Weapon, scout, false, true, true });
            if (!target.Actor.hasHealth() || target.Actor.getHealth() < health)
                Sounds.Play(rear ? Cue.Nape : Cue.Hit, contact);
            Veterans.Award(scout,target.Actor.hasHealth()?4:34);
        }

        // Garrison fire support: reuse the native damage path so armour, shakes and
        // death handling stay consistent with every other attack source.
        internal static void HurtTitan(Actor titan, Actor attacker, float damage)
        {
            if (!Hostile(titan) || !titan.isAlive() || damage <= 0) return;
            HitMethod.Invoke(titan, new object[] { damage, false, AttackType.Weapon, attacker, false, false, false });
        }

        internal static Actor Nearest(Vector2 from, float radius)
        {
            Actor best = null;
            float bestDistance = radius * radius;
            foreach (TitanState s in Active)
            {
                if (!Valid(s) || !Hostile(s.Actor)) continue;
                float d = (s.Actor.current_position - from).sqrMagnitude;
                if (d < bestDistance) { bestDistance = d; best = s.Actor; }
            }
            return best;
        }

        internal static TitanState StateOf(Actor a)
        {
            TitanState s;
            return a != null && Index.TryGetValue(a.id, out s) && s.Actor == a ? s : null;
        }

        internal static int ActiveCount
        {
            get
            {
                int alive = 0;
                foreach (TitanState s in Active) if (Valid(s) && Hostile(s.Actor)) alive++;
                return alive;
            }
        }

        internal static Vector2 AnyPosition()
        {
            foreach (TitanState s in Active) if (Valid(s) && Hostile(s.Actor)) return s.Actor.current_position;
            return World.world.getMousePos();
        }
    }
}
