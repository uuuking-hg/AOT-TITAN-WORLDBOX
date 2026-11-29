using System;
using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static class Veterans
    {
        private static float elapsed;
        private static readonly string[] Ranks = { "新兵", "列兵", "熟练兵", "老兵", "精锐", "兵长" };
        // Every soldier of the corps carries experience, not just the survey
        // branch. Garrison and Military Police troopers were permanently level
        // zero, which meant the commander system's "pick the most veteran" gave
        // them nothing to pick and their promotions did not exist at all.
        private static bool Eligible(Actor actor)
        { return actor != null && Titans.IsScout(actor); }
        internal static int Experience(Actor actor)
        {
            if(!Eligible(actor))return 0;
            int xp;Titans.Data(actor).get("aot_veteran_xp",out xp,0);
            return VeteranProgress.Normalize(xp);
        }
        internal static int Level(Actor actor) { return VeteranProgress.Level(Experience(actor)); }
        internal static int NeededForNext(Actor actor) { return VeteranProgress.Needed(Experience(actor)); }
        internal static bool Injured(Actor actor)
        {
            if(!Eligible(actor))return false;
            int injury;Titans.Data(actor).get("aot_injury",out injury,0);
            return injury>0;
        }
        internal static float RecoveryRemaining(Actor actor)
        {
            if(!Injured(actor))return 0;
            float remaining;Titans.Data(actor).get("aot_recovery_seconds",out remaining,120f);
            return float.IsNaN(remaining)||float.IsInfinity(remaining)?120:Mathf.Clamp(remaining,0,120);
        }
        internal static string Status(Actor actor)
        {
            if(!Eligible(actor))return "未选择士兵";
            int level=Level(actor);
            return Ranks[level]+" Lv."+level+" · "+(level==5?"经验已满":"下级还需"+NeededForNext(actor)+"经验")+
                (Injured(actor)?" · 伤员，仍需疗养 "+Mathf.CeilToInt(RecoveryRemaining(actor)):" · 可作战");
        }
        /// <summary>
        /// Compact form for the roster, where the order status already fills
        /// most of the line. Rank and readiness only.
        /// </summary>
        internal static string Brief(Actor actor)
        {
            if (!Eligible(actor)) return "未选择";
            int level = Level(actor);
            return Ranks[level] + " Lv." + level + (Injured(actor) ? " · 伤员" : "");
        }
        internal static float DamageBonus(Actor actor) { return 1+Level(actor)*.05f; }
        internal static float HealthBonus(Actor actor) { return Level(actor)*25; }
        internal static float GasFactor(Actor actor) { return 1-Level(actor)*.03f; }
        internal static void Award(Actor actor,int amount)
        {
            if(!Eligible(actor)||amount<=0)return;
            int xp=Experience(actor),before=VeteranProgress.Level(xp),next=VeteranProgress.Add(xp,amount);
            int level=VeteranProgress.Level(next);
            Titans.Data(actor).set("aot_veteran_xp",next);
            Titans.Data(actor).set("aot_veteran_level",level);
            if(level!=before)
            {
                // Keep the same fraction of health rather than the same raw value.
                // A promotion raises the maximum, so carrying the old absolute
                // number over made a wounded trooper drop from 50% to 40% simply
                // for levelling up.
                float ratio = actor.getMaxHealth() > 0 ? (float)actor.getHealth() / actor.getMaxHealth() : 1f;
                Titans.Refresh(actor);
                int max = actor.getMaxHealth();
                actor.setHealth(Mathf.Clamp(Mathf.RoundToInt(ratio * max), 1, max));
                Main.Notify(HumanRoles.Label(actor)+"晋升为"+Ranks[level]+"！");
            }
        }
        internal static void TeamAward(int amount)
        {
            if(amount<=0)return;
            var seen=new HashSet<long>();
            Actor controlled=ControllableUnit.getControllableUnit();
            if(Eligible(controlled)){seen.Add(controlled.id);Award(controlled,amount);}
            foreach(Corps.Member m in Corps.Squad)
                if(m.Actor!=null && m.Id==m.Actor.id && Eligible(m.Actor) && seen.Add(m.Id))Award(m.Actor,amount);
        }
        internal static int Wounded
        {
            get
            {
                int n=0;var seen=new HashSet<long>();Actor player=ControllableUnit.getControllableUnit();
                if(Eligible(player)){seen.Add(player.id);if(Injured(player))n++;}
                foreach(Corps.Member m in Corps.Squad)
                    if(m.Actor!=null && m.Actor.id==m.Id && seen.Add(m.Id) && Injured(m.Actor))n++;
                return n;
            }
        }
        internal static void Tick(float dt,Vector2 camp,bool enabled,int hospitalLevel)
        {
            if(!enabled || dt<=0 || float.IsNaN(dt) || float.IsInfinity(dt))return;
            elapsed+=Mathf.Min(dt,.1f);if(elapsed<1)return;
            float seconds=Mathf.Min(elapsed,1);elapsed=0;
            var seen=new HashSet<long>();Actor player=ControllableUnit.getControllableUnit();
            if(Eligible(player)){seen.Add(player.id);Process(player,camp,seconds,hospitalLevel);}
            int count=0;
            foreach(Corps.Member m in Corps.Squad)
            {
                if(count++>=Corps.MaxSquad)break;
                if(m.Actor!=null && m.Id==m.Actor.id && Eligible(m.Actor) && seen.Add(m.Id))Process(m.Actor,camp,seconds,hospitalLevel);
            }
        }
        private static void Process(Actor actor,Vector2 camp,float seconds,int hospitalLevel)
        {
            if(!Eligible(actor))return;
            // Only survivors are marked. The system never intercepts a fatal hit
            // or creates a replacement actor, preserving ordinary native deaths.
            bool playerControlled = ControllableUnit.getControllableUnit() == actor;
            float health = actor.getHealthRatio();
            if (!Injured(actor) && (playerControlled ? health <= .30f : CorpsDoctrine.CriticalHealth(health)))
            {
                Titans.Data(actor).set("aot_injury",1);Titans.Data(actor).set("aot_recovery_seconds",120f);
            }
            if(!Injured(actor) || actor.position_height>.2f || TitanGrab.Owns(actor) ||
                Titans.Nearest(actor.current_position,14)!=null)return;
            WorldTile tile=actor.current_tile;
            if(!Titans.Land(tile)||tile.isOnFire()||Walls.Custom(tile))return;
            Vector2 position = actor.current_position;
            bool inCamp = Vector2.Distance(position,camp)<=8 && Titans.Nearest(camp,14)==null;
            bool inField = !inCamp && Corps.OutsideWalls(position) && Corps.IsMember(actor) &&
                !playerControlled && !CorpsOrders.HeatEscape(position, out _);
            // Anywhere inside the walls counts as a place to recover, just
            // slowly. Requiring either the camp ring or open field meant a
            // wounded trooper standing anywhere else in the city kept the injury
            // flag forever: full health, but permanently unable to ride, be
            // drafted or take a posting, with no hint as to why.
            bool sheltered = !inCamp && !inField && !Corps.OutsideWalls(position);
            if(!inCamp && !inField && !sheltered)return;
            float pace = inField ? seconds * .5f : inCamp ? seconds : seconds * .25f;
            float remaining=VeteranProgress.Recovery(RecoveryRemaining(actor),pace,inField?0:hospitalLevel);
            Titans.Data(actor).set("aot_recovery_seconds",remaining);
            actor.restoreHealth(inField?4:8+Mathf.Clamp(hospitalLevel,0,3)*4);
            if(remaining<=0)
            {
                Titans.Data(actor).set("aot_injury",0);
                Main.Notify(HumanRoles.Label(actor)+"已完成疗养，可以归队。");
            }
        }
        internal static void Clear() { elapsed=0; }
    }
}
