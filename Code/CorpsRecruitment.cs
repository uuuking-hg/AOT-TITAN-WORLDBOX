using System;
using System.Collections.Generic;
using UnityEngine;

// ===== 征兵与兵种分配。统计可用人口、毕业生和训练兵。 =====

namespace AotWings
{
    internal static class CorpsRecruitment
    {
        private const string TrainingStage = "aot_training_corps_stage";
        private const string TrainingLeft = "aot_training_corps_left";
        private const float CensusInterval = 2f;
        private const float TrainingSeconds = 36f;

        private static readonly int[] FoundingOrder = { 1, 0, 2, 1, 1, 0, 1, 2 };
        private static readonly int[] StaffingOrder = { 1, 0, 2 };
        private static readonly int[] Percentages = { 5, 30, 15 };
        private static readonly int[] Limits = { 45, 125, 75 };
        private static readonly int[] Active = new int[3], Targets = new int[3];
        private static readonly List<Actor> Trainees = new List<Actor>();
        private static readonly List<Actor> Graduates = new List<Actor>();
        private static readonly List<Actor> Candidates = new List<Actor>();
        private static int BatchSize => Mathf.Clamp(4 + CampaignBuildings.Level(3), 4, 7);
        private static float nextCensus, lastCensus = -1;

        internal static int Population { get; private set; }
        internal static int LocalCivilians { get; private set; }
        internal static int Workers { get; private set; }
        internal static int Capacity { get; private set; }
        internal static int TrainingCapacity { get; private set; }
        internal static int TrainingCount => Trainees.Count;
        internal static int GraduateCount => Graduates.Count;
        internal static IReadOnlyList<Actor> InTraining => Trainees;
        internal static IReadOnlyList<Actor> InReserve => Graduates;
        internal static int Serving(int role) => Active[role];
        internal static int Target(int role) => Targets[role];
        internal static bool CanEnroll => Candidates.Count > 0 && TrainingCount + GraduateCount < TrainingCapacity;

        private static bool SeedScenarioRoster()
        {
            int vacancies = 0;
            for (int role = 0; role < Targets.Length; role++)
                vacancies += Mathf.Max(0, Targets[role] - Active[role]);
            int foundingSize = Mathf.Min(vacancies, FoundingOrder.Length);
            if (foundingSize == 0 || Candidates.Count < foundingSize) return false;
            int guardRing = 0;
            for (int slot = 0; slot < foundingSize; slot++)
            {
                int role = FoundingOrder[slot];
                if (Active[role] >= Targets[role]) role = VacantRole();
                if (role < 0) break;
                Walls.Wall wall = role == 1 ? Walls.SiegeBoundary(guardRing++ % 3) : null;
                Actor selected = null;
                float best = float.PositiveInfinity;
                foreach (Actor actor in Candidates)
                {
                    if (Corps.EnrolledActor(actor)) continue;
                    Vector2 position = actor.current_position;
                    float score = (position - Campaign.Home).sqrMagnitude;
                    if (wall != null)
                    {
                        Vector2 center = new Vector2(wall.CenterX, wall.CenterY);
                        score = Mathf.Abs(Vector2.Distance(center, position) - wall.Radius);
                        if (!Walls.WithinBoundary(wall, position)) score += wall.Radius;
                    }
                    if (score < best) { selected = actor; best = score; }
                }
                if (selected == null) break;
                EquipGraduate(selected, role);
            }
            Census();
            Main.LogInfo("AOT_CORPS starting roster scout=" + Active[0] +
                " garrison=" + Active[1] + " police=" + Active[2]);
            return true;
        }

        internal static void Clear()
        {
            nextCensus = 0;
            lastCensus = -1;
            Population = LocalCivilians = Workers = Capacity = TrainingCapacity = 0;
            Trainees.Clear();
            Graduates.Clear();
            Candidates.Clear();
            Array.Clear(Active, 0, Active.Length);
            Array.Clear(Targets, 0, Targets.Length);
        }

        private static int Stage(Actor actor)
        {
            Titans.Data(actor).get(TrainingStage, out int stage, 0);
            return stage;
        }

        internal static int SecondsLeft(Actor actor)
        {
            Titans.Data(actor).get(TrainingLeft, out float left, TrainingSeconds);
            return float.IsNaN(left) || float.IsInfinity(left) ? (int)TrainingSeconds : Mathf.CeilToInt(left);
        }

        internal static bool CanAssign(int role)
        {
            return role >= 0 && role < 3 &&
                Active[role] < Targets[role] && GraduateCount > 0 && Corps.Alive < Corps.MaxSquad &&
                FindAssignableGraduate() != null;
        }

        internal static int NeededRole()
        {
            if (GraduateCount == 0 || Corps.Alive >= Corps.MaxSquad ||
                FindAssignableGraduate() == null) return -1;
            if (SiegeEvents.Enabled)
            {
                if (Active[1] < Math.Min(3, Targets[1])) return 1;
                if (Active[2] < Math.Min(1, Targets[2])) return 2;
                if (Active[0] < Math.Min(CampaignModel.MinimumSurveyRiders, Targets[0])) return 0;
            }
            return VacantRole();
        }

        private static int VacantRole()
        {
            int choice = -1;
            float lowestShare = 1;
            foreach (int role in StaffingOrder)
            {
                if (Active[role] >= Targets[role]) continue;
                float filled = (float)Active[role] / Targets[role];
                if (filled >= lowestShare) continue;
                lowestShare = filled;
                choice = role;
            }
            return choice;
        }

        internal static int Quota(int population, int role) =>
            (int)Math.Min(Limits[role], (long)Math.Max(0, population) * Percentages[role] / 100);

        internal static bool AtBranchLimit(int role)
        {
            int count = 0;
            foreach (Actor actor in World.world.units)
                if (ServingActor(actor) && HumanRoles.Of(actor) == role && ++count >= Limits[role])
                    return true;
            return false;
        }

        private static bool ServingActor(Actor actor) =>
            Corps.EnrolledActor(actor) && actor.hasHealth() && actor.isAlive() && !Campaign.IsSurvivor(actor);

        private static bool Available(Actor actor)
        {
            return actor != ControllableUnit.getControllableUnit() && !actor.isBaby() &&
                !actor.isKing() && !actor.isCityLeader() && !Shifters.Eligible(actor) &&
                !TitanGrab.Owns(actor) && !Residents.Evacuating(actor) && !SiegeEvacuation.Owns(actor) &&
                Titans.Land(actor.current_tile) && !actor.current_tile.isOnFire();
        }

        private static void Census()
        {
            Population = LocalCivilians = Workers = 0;
            Trainees.Clear();
            Graduates.Clear();
            Candidates.Clear();
            Array.Clear(Active, 0, Active.Length);
            Array.Clear(Targets, 0, Targets.Length);

            Vector2 home = Campaign.Home;
            Walls.Wall perimeter = CorpsOrders.OuterWall(home);
            Walls.Wall territory = SiegeEvents.Enabled ? Walls.SiegeBoundary(SiegeEvents.FrontRing) : perimeter;
            foreach (Actor actor in World.world.units)
            {
                if (ServingActor(actor))
                {
                    Population++;
                    Active[HumanRoles.Of(actor)]++;
                    continue;
                }
                if (!Titans.HumanPrey(actor)) continue;
                float distance = ((Vector2)actor.current_position - home).sqrMagnitude;
                bool local = perimeter == null ? distance <= 60 * 60 :
                    Walls.WithinBoundary(perimeter, actor.current_position);
                if (local || ScenarioPeace.Protected(actor.city)) Population++;
                if (!SiegeEvents.Fallen && !actor.isBaby() && !SiegeEvacuation.Owns(actor) &&
                    (territory != null ? Walls.WithinBoundary(territory, actor.current_position) : distance < 60 * 60))
                    Workers++;
                int stage = Stage(actor);
                if (stage == 1) { Trainees.Add(actor); continue; }
                if (distance < 60 * 60) LocalCivilians++;
                if (stage == 2) { Graduates.Add(actor); continue; }
                if (!local) continue;
                if (!Available(actor) || Campaign.IsSurvivor(actor)) continue;
                Candidates.Add(actor);
            }

            Graduates.Sort((first, second) => ((first.current_position - home).sqrMagnitude)
                .CompareTo((second.current_position - home).sqrMagnitude));
            Candidates.Sort((first, second) => ((first.current_position - home).sqrMagnitude)
                .CompareTo((second.current_position - home).sqrMagnitude));
            TrainingCapacity = Population <= 0 ? 0 : Mathf.Clamp(Population / 5, 1, 24);
            Capacity = 0;
            for (int role = 0; role < Targets.Length; role++)
            {
                Targets[role] = Quota(Population, role);
                Capacity += Targets[role];
            }
        }

        internal static bool Enroll(bool automatic)
        {
            if (!CanEnroll) return Report("训练兵团已满，或没有可入伍的成年居民。", automatic);
            if (Titans.Nearest(Campaign.Home, 12) != null)
                return Report("营地受到威胁，暂停招收训练兵。", automatic);
            int enrolled = 0;
            float duration = TrainingSeconds / (1 + .25f * CampaignBuildings.Level(3));
            for (int i = 0; i < Candidates.Count && enrolled < BatchSize &&
                TrainingCount + GraduateCount < TrainingCapacity; i++)
            {
                Actor actor = Candidates[i];
                if (!Titans.HumanPrey(actor) || Titans.IsScout(actor) || Stage(actor) != 0 || !Available(actor) ||
                    Titans.Nearest(actor.current_position, 12) != null) continue;
                var stock = Campaign.Data;
                int stance = Campaign.Save.AutoStance;
                if (automatic && (stock.Food < (stance == 0 ? 48 : stance == 1 ? 36 : 26) + CampaignModel.RecruitFood ||
                    stock.Gas < (stance == 0 ? 24 : stance == 1 ? 18 : 14) + stock.RecruitGas ||
                    stock.Blades < (stance == 0 ? 16 : stance == 1 ? 12 : 10) + stock.RecruitBlades)) break;
                if (!stock.TryRecruit()) break;

                Titans.Data(actor).set(TrainingLeft, duration);
                Titans.Data(actor).set(TrainingStage, 1);
                Trainees.Add(actor);
                enrolled++;
            }
            if (enrolled == 0) return Report("没有足够的训练物资或安全的成年候选人。", automatic);
            Main.Notify(enrolled + " 名居民加入训练兵团。");
            return true;
        }

        private static Actor FindAssignableGraduate()
        {
            foreach (Actor graduate in Graduates)
                if (Titans.HumanPrey(graduate) && !Titans.IsScout(graduate) && Available(graduate) &&
                    Titans.Nearest(graduate.current_position, 12) == null) return graduate;
            return null;
        }

        internal static Actor Assign(int role, bool automatic)
        {
            if (role < 0 || role >= 3 ||
                Active[role] >= Targets[role] || Corps.Alive >= Corps.MaxSquad)
            {
                Report("该兵团当前没有空缺。", automatic);
                return null;
            }
            Actor actor = FindAssignableGraduate();
            if (actor == null)
            {
                Report(GraduateCount == 0 ? "没有毕业的训练兵。" : "后备兵暂时无法调动。", automatic);
                return null;
            }

            EquipGraduate(actor, role);
            Graduates.Remove(actor);
            Main.Notify("一名毕业兵加入" + HumanRoles.Branch(role) + "。");
            Main.LogInfo("AOT_CORPS assigned id=" + actor.id + " role=" + role);
            return actor;
        }

        private static void EquipGraduate(Actor actor, int role)
        {
            float health = actor.getHealthRatio();
            actor.cancelAllBeh();
            actor.stopMovement();
            actor.clearAttackTarget();
            var data = Titans.Data(actor);
            data.set("aot_human_role", role);
            data.set("aot_campaign_member", 1);
            Titans.Equip(actor);
            actor.setHealth(Mathf.Clamp(Mathf.RoundToInt(health * actor.getMaxHealth()), 1, actor.getMaxHealth()));
            Corps.AdoptCampaign(actor);
            Veterans.Award(actor, CampaignBuildings.Level(3) * 2);
            data.set(TrainingStage, 0);
            Active[role]++;
        }

        private static bool Report(string reason, bool automatic)
        {
            if (!automatic) Main.Notify(reason);
            return false;
        }

        internal static void Tick()
        {
            float now = Main.SimulationTime;
            if (now < nextCensus) return;
            nextCensus = now + CensusInterval;
            float elapsed = lastCensus < 0 ? 0 : Mathf.Max(0, now - lastCensus);
            lastCensus = now;
            Census();

            if (Campaign.Save.InitialRosterPending && SeedScenarioRoster())
            {
                Campaign.Save.InitialRosterPending = false;
                Campaign.Persist();
            }

            for (int i = Trainees.Count - 1; i >= 0; i--)
            {
                Actor actor = Trainees[i];
                if (!Available(actor) || Titans.Nearest(actor.current_position, 16) != null) continue;
                var data = Titans.Data(actor);
                data.get(TrainingLeft, out float remaining, TrainingSeconds);
                if (float.IsNaN(remaining) || float.IsInfinity(remaining)) remaining = TrainingSeconds;
                remaining = Mathf.Max(0, remaining - elapsed);
                data.set(TrainingLeft, remaining);
                if (remaining > 0) continue;

                data.set(TrainingStage, 2);
                Graduates.Add(actor);
                Trainees.RemoveAt(i);
                Main.Notify("一名训练兵完成训练，进入后备名单。");
                Main.LogInfo("AOT_CORPS graduated id=" + actor.id);
            }

            if (!CampaignDirector.CanAutoStaff || SiegeEvents.Fighting || SiegeEvents.Fallen) return;
            bool assigned = false;
            for (int i = 0; i < BatchSize; i++)
            {
                int role = NeededRole();
                if (role < 0 || Assign(role, true) == null) break;
                assigned = true;
            }
            if (assigned) Campaign.Persist();
        }
    }
}
