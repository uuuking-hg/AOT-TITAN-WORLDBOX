using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    // Native humans keep their own appearance, city membership, needs and saves.
    // Only marked residents receive the small camp/evacuation behaviour below.
    internal static class Residents
    {
        internal const string Trait = "aot_resident";
        internal const int Limit = 128;
        private sealed class Resident
        {
            internal Actor Actor;
            internal Vector2 Home;
            internal bool Camp;
            internal float NextThink, NextMove, FrightUntil;
        }
        private static readonly Dictionary<long, Resident> Known = new Dictionary<long, Resident>();
        private static readonly List<long> Removed = new List<long>();
        private static float nextScan, nextSeed;

        internal static bool Is(Actor a)
        { return Titans.HumanPrey(a) && !Titans.IsScout(a) && !Shifters.Eligible(a) && a.hasTrait(Trait); }
        internal static bool Evacuating(Actor a)
        {
            Resident r;
            return Main.Playing && Is(a) && Known.TryGetValue(a.id, out r) && r.Actor == a &&
                r.FrightUntil > Main.SimulationTime && !TitanGrab.Owns(a) &&
                ControllableUnit.getControllableUnit() != a;
        }
        internal static int Sheltering
        {
            get { int n=SiegeEvacuation.Count; foreach(Resident r in Known.Values) if(Evacuating(r.Actor)&&!SiegeEvacuation.Owns(r.Actor))n++; return n; }
        }
        internal static void Clear() { Known.Clear(); Removed.Clear(); nextScan=nextSeed=0; }

        internal static void Resettle(Actor actor, Vector2 home, City host)
        {
            if (host != null && actor.city != host)
            {
                actor.joinCity(host);
                actor.setMetasFromCity(host);
            }
            else if (SiegeEvents.Fallen && actor.city != null)
                actor.joinCity(null);
            Titans.Data(actor).set("aot_resident_home_x",home.x);
            Titans.Data(actor).set("aot_resident_home_y",home.y);
            Titans.Data(actor).set("aot_resident_camp",0);
            if(Known.TryGetValue(actor.id,out var known))
            {
                known.Home=home;
                known.Camp=false;
                known.FrightUntil=0;
            }
        }

        internal static Actor Spawn(WorldTile tile, bool camp = false, Subspecies subspecies = null)
        {
            if (!Safe(tile) || Known.Count >= Limit) return null;
            Actor a = World.world.units.spawnNewUnit("human", tile, pSpawnHeight:0, pSubspecies:subspecies, pAdultAge:true);
            if (a == null) return null;
            a.addTrait(Trait);
            Vector2 home = new Vector2(tile.x,tile.y);
            Titans.Data(a).set("aot_resident_home_x",home.x);
            Titans.Data(a).set("aot_resident_home_y",home.y);
            Titans.Data(a).set("aot_resident_camp",camp?1:0);
            Titans.Refresh(a); a.setHealth(a.getMaxHealth());
            Remember(a);
            return a;
        }
        private static void Remember(Actor a)
        {
            Resident old;
            if(Known.TryGetValue(a.id,out old) && old.Actor==a)return;
            float x,y; int camp;
            Titans.Data(a).get("aot_resident_home_x",out x,a.current_position.x);
            Titans.Data(a).get("aot_resident_home_y",out y,a.current_position.y);
            Titans.Data(a).get("aot_resident_camp",out camp,0);
            if(float.IsNaN(x)||float.IsInfinity(x)||x<0||x>=MapBox.width)x=a.current_position.x;
            if(float.IsNaN(y)||float.IsInfinity(y)||y<0||y>=MapBox.height)y=a.current_position.y;
            Known[a.id]=new Resident { Actor=a,Home=new Vector2(x,y),Camp=camp==1,
                NextThink=Main.SimulationTime+UnityEngine.Random.value,
                NextMove=Main.SimulationTime+3+UnityEngine.Random.value*6 };
        }
        internal static void Tick(float dt)
        {
            float now=Main.SimulationTime;
            if(now>=nextScan)
            {
                nextScan=now+2;
                Removed.Clear();
                foreach(var pair in Known)if(!Is(pair.Value.Actor))Removed.Add(pair.Key);
                foreach(long id in Removed)Known.Remove(id);
                foreach (Actor actor in World.world.units)
                    if (Is(actor)) Remember(actor);
            }
            if(!Titans.PracticeActive && now>=nextSeed)
            { nextSeed=now+5; SeedCamp(); }
            foreach(Resident r in Known.Values)
            {
                Actor a=r.Actor;
                if(!Is(a)||now<r.NextThink)continue;
                r.NextThink=now+.75f+UnityEngine.Random.value*.35f;
                if(ControllableUnit.getControllableUnit()==a || TitanGrab.Owns(a))continue;
                if (SiegeEvacuation.Owns(a)) continue;
                if(r.Camp && Campaign.Enabled)r.Home=Campaign.Home;
                Actor danger=Threat(a.current_position,25);
                bool fire=a.current_tile!=null && a.current_tile.isOnFire();
                bool afraid=danger!=null||fire;
                if(afraid)
                {
                    if(r.FrightUntil<=now){a.cancelAllBeh();r.NextMove=0;}
                    r.FrightUntil=now+8;
                }
                if(r.FrightUntil>now)
                {
                    a.clearAttackTarget();
                    if(now<r.NextMove)continue;
                    r.NextMove=now+2.5f;
                    WorldTile refuge=Destination(r,danger,true);
                    if(refuge!=null)a.goTo(refuge);
                    // No refuge means every sampled tile was rejected. Standing
                    // still while a titan walks up is the worst possible answer,
                    // and the fright timer never lapses inside the danger ring,
                    // so the resident would have stayed frozen for good. Run
                    // directly away from the threat instead.
                    else
                    {
                        Vector2 spot = a.current_position;
                        Vector2 fear = danger == null ? spot : (Vector2)danger.current_position;
                        Vector2 away = spot - fear;
                        if(away.sqrMagnitude<.01f)away=Vector2.up;
                        WorldTile escape=Events.SafeNear(spot+away.normalized*14,6);
                        if(escape!=null&&Titans.Land(escape)&&!escape.isOnFire())a.goTo(escape);
                    }
                }
                else if(r.FrightUntil>0)
                {
                    r.FrightUntil=0; a.stopMovement();
                    r.NextMove=now+2+UnityEngine.Random.value*4;
                    // Releasing our AI gate lets native city work resume.
                }
                else if (Campaign.IsSurvivor(a))
                {
                    if (Campaign.Save.Cargo && now >= r.NextMove)
                    {
                        WorldTile destination = Events.SafeNear(Campaign.Home, 5);
                        if (destination != null)
                        {
                            WorldTile waypoint = ScenarioGates.Waypoint(a.current_position, destination);
                            a.goTo(waypoint);
                        }
                        r.NextMove = now + 3;
                    }
                }
                else if(now>=r.NextMove)
                {
                    r.NextMove=now+8+UnityEngine.Random.value*7;
                    // Citizens with a native city keep their normal jobs.
                    if(a.city!=null || a.is_moving)continue;
                    WorldTile destination=Destination(r,null,false);
                    if(destination!=null)a.goTo(destination);
                }
            }
        }
        private static bool Safe(WorldTile tile)
        { return Titans.Land(tile) && !Walls.IsWallTile(tile) && !tile.isOnFire() && tile.building==null; }
        private static Actor Threat(Vector2 point,float radius)
        {
            Actor result=null;float closest=radius*radius;
            foreach(TitanState t in Titans.Active)
            {
                if(!Titans.Valid(t)||!Titans.Hostile(t.Actor))continue;
                float d=(t.Actor.current_position-point).sqrMagnitude;
                if(d>=closest||!Titans.ClearStrike(point,t.Actor.current_position))continue;
                closest=d;result=t.Actor;
            }
            return result;
        }
        private static Walls.Wall InnerWall(Vector2 home)
        {
            Walls.Wall best=null;
            foreach(Walls.Wall w in Walls.Built)
                if(Inside(w,home,2) && (best==null||w.Half<best.Half))best=w;
            return best;
        }
        private static bool Inside(Walls.Wall w,Vector2 p,int margin)
        {
            int x=Mathf.RoundToInt(p.x-w.CenterX),y=Mathf.RoundToInt(p.y-w.CenterY);
            return w.Circular?WallPlan.Inside(x,y,w.Radius-margin):
                Mathf.Abs(x)<w.Half-margin && Mathf.Abs(y)<w.Half-margin;
        }
        private static WorldTile Destination(Resident r,Actor danger,bool fleeing)
        {
            Vector2 position=r.Actor.current_position;
            Vector2 away=danger==null?(r.Home-position).normalized:(position-danger.current_position).normalized;
            Vector2 center=fleeing?position+away*10:r.Home;
            Walls.Wall wall=InnerWall(r.Home);
            WorldTile best=null;float bestScore=float.MinValue;
            for(int i=0;i<32;i++)
            {
                Vector2 p=i==0?r.Home:center+UnityEngine.Random.insideUnitCircle*(fleeing?14:12);
                if(wall!=null && !Inside(wall,p,3))continue;
                WorldTile tile=World.world.GetTile(Mathf.RoundToInt(p.x),Mathf.RoundToInt(p.y));
                if(!Safe(tile))continue;
                p=new Vector2(tile.x,tile.y);
                // A clear ground corridor avoids selecting a point across an
                // intact wall. goTo still performs native terrain pathfinding.
                if(!Titans.ClearStrike(position,p))continue;
                float score=-Vector2.Distance(p,r.Home)*.25f;
                if(fleeing)
                {
                    score+=Vector2.Dot(p-position,away);
                    foreach(TitanState t in Titans.Active)
                        if(Titans.Valid(t)&&Titans.Hostile(t.Actor))
                            score-=Mathf.Max(0,24-Vector2.Distance(p,t.Actor.current_position))*3;
                }
                else score+=UnityEngine.Random.value*8;
                if(score>bestScore){best=tile;bestScore=score;}
            }
            return best;
        }
        private static void SeedCamp()
        {
            if(!Campaign.Enabled||Campaign.Save.ResidentsInitialized)return;
            Vector2 home=Campaign.Home;
            if(Threat(home,30)!=null)return;
            int nearby=0;
            foreach(Actor a in World.world.units)
                // Count only the camp's own residents. Passers-by and native
                // townsfolk are not what the camp is being seeded for, and
                // counting them meant a busy corner of the map marked the camp
                // as already populated - the promised settlers never appeared.
                if(a!=null&&a.isAlive()&&a.hasTrait(Trait)&&
                    (a.current_position-home).sqrMagnitude<900)nearby++;
            if(nearby>=12){Campaign.Save.ResidentsInitialized=true;Campaign.Persist();return;}
            Walls.Wall wall=InnerWall(home);
            var sites=new List<WorldTile>();
            for(int attempt=0;attempt<120 && sites.Count<12-nearby;attempt++)
            {
                Vector2 p=home+UnityEngine.Random.insideUnitCircle*14;
                WorldTile tile=World.world.GetTile(Mathf.RoundToInt(p.x),Mathf.RoundToInt(p.y));
                if(!Safe(tile)||sites.Contains(tile)||(wall!=null&&!Inside(wall,p,3)))continue;
                if(!Titans.ClearStrike(home,new Vector2(tile.x,tile.y)) || Threat(p,20)!=null)continue;
                sites.Add(tile);
            }
            if(sites.Count==0)return;
            int created=0;
            foreach(WorldTile tile in sites)if(Spawn(tile,true)!=null)created++;
            if(created==0)return;
            Campaign.Save.ResidentsInitialized=true;Campaign.Persist();
            Main.Notify("营地迎来 "+created+" 名普通居民：平时参与生产，遇险沿地面避难。底栏“居民”可继续放置。");
            Main.LogInfo("AOT_RESIDENTS initial population added="+created);
        }
    }

    [HarmonyPatch(typeof(Actor), "die")]
    internal static class ResidentDeathLogPatch
    {
        private static void Prefix(Actor __instance, AttackType pType, bool pCountDeath)
        {
            Actor actor = __instance;
            if (!Main.Playing || !Campaign.Enabled || !pCountDeath || !actor.isAlive() ||
                actor.asset?.id != "human" || Titans.IsScout(actor) ||
                (!actor.hasTrait(Residents.Trait) && !ScenarioPeace.Protected(actor.city) &&
                    !SiegeEvacuation.Owns(actor))) return;
            Main.LogInfo("AOT_RESIDENT death id=" + actor.id + " cause=" + pType +
                " city=" + (actor.city?.name ?? "-") + " tile=" + actor.current_position);
        }
    }

    // Keep native path movement active while evacuation temporarily owns
    // enemy selection and task decisions. Unmarked world humans are unaffected.
    [HarmonyPatch]
    internal static class ResidentEvacuationPatch
    {
        private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
        {
            foreach(string name in new[]{"b2_checkCurrentEnemyTarget","b3_findEnemyTarget",
                "b4_checkTaskVerifier","b6_0_updateDecision","b6_updateAI"})
                yield return AccessTools.Method(typeof(Actor),name);
        }
        private static bool Prefix(Actor __instance)
        { return !Main.Ready || (!Residents.Evacuating(__instance) && !SiegeEvacuation.Owns(__instance)); }
    }
}
