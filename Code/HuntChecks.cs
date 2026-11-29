using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// ===== 自检：巨人追击与放弃目标的逻辑。 =====

namespace AotWings
{

    internal static class HuntChecks
    {
        private static WorldTile Site()
        {
            for(int x=25;x<MapBox.width-25;x+=5)for(int y=25;y<MapBox.height-25;y+=5)
            {
                bool clear=true;
                for(int dx=-13;dx<=13 && clear;dx++)for(int dy=-13;dy<=13;dy++)
                {WorldTile t=World.world.GetTile(x+dx,y+dy);if(!Titans.Land(t)||t.isOnFire()){clear=false;break;}}
                if(clear)return World.world.GetTile(x,y);
            }
            return null;
        }
        internal static void Poll()
        {
            string test=Path.Combine(Main.Folder,"run-hunt-checks.flag"),preview=Path.Combine(Main.Folder,"preview-hunt.flag");
            bool run=File.Exists(test),show=File.Exists(preview);
            if(!run&&!show)return;
            if(run)File.Delete(test);if(show)File.Delete(preview);
            foreach(Actor a in World.world.units)if(Titans.HumanPrey(a)||Titans.IsTitan(a)&&a.isAlive())
            {Main.LogWarning("AOT_HUNT_CHECKS use an empty test world");return;}
            WorldTile site=Site();
            if(site==null){Main.LogWarning("AOT_HUNT_CHECKS no clear 27x27 site");return;}
            if(run)Run(site);
            if(show)Preview(site);
        }
        private static void Check(bool ok,string label,StringBuilder report)
        {report.AppendLine((ok?"PASS ":"FAIL ")+label);if(!ok)throw new InvalidOperationException(label);}
        private static void Reset(TitanState s,Actor human)
        {
            Titans.SetHuntPrey(s,human);s.NextPreyCheck=Main.SimulationTime+2;
            s.PounceReadyAt=Main.SimulationTime+5;
            s.Facing=Vector2.right;s.AttackAt=s.NextHunt=s.ExposedUntil=s.RushUntil=s.RushWindupUntil=0;
            Titans.CancelPounce(s);s.SwingVictims.Clear();
        }
        private static void Run(WorldTile site)
        {
            var report=new StringBuilder();var created=new List<Actor>();var members=new List<Corps.Member>();
            var terrain=new Dictionary<WorldTile,TopTileType>();float time=Main.SimulationTime;
            bool suppress=Campaign.Suppress;Actor previous=ControllableUnit.getControllableUnit();
            try
            {
                Campaign.Suppress=true;
                var giants=new List<TitanState>();var humans=new List<Actor>();
                Vector2 origin=site.posV3;
                for(int i=0;i<3;i++)
                {
                    Actor t=Titans.Spawn(site);created.Add(t);giants.Add(Titans.Track(t));
                    Actor h=Corps.Recruit(World.world.GetTile(site.x+10,site.y-6+i*6),true);
                    created.Add(h);humans.Add(h);members.Add(Corps.StateOf(h));
                }
                World.world.units.checkContainer();
                foreach(TitanState s in giants)Titans.Hunt(s,0);
                var assigned=new HashSet<Actor>();foreach(TitanState s in giants)assigned.Add(s.Prey);
                Check(assigned.Count==3,"three nearby titans distribute across three available humans",report);
                Actor retained=giants[0].Prey;Main.SimulationTime+=1;
                Titans.Hunt(giants[0],0);
                Check(giants[0].Prey==retained,"target hysteresis prevents oscillation on equal nearby threats",report);
                humans[1].current_position=humans[2].current_position=new Vector2(-1000,-1000);
                foreach(TitanState s in giants){s.NextPreyCheck=0;Titans.Hunt(s,0);}
                Check(giants.TrueForAll(s=>s.Prey==humans[0]),"a lone human remains a valid target for every titan",report);
                Actor soldier=humans[0];Corps.Member m=members[0];TitanState hunter=giants[0];
                foreach(TitanState s in giants)s.Actor.current_position=origin;
                m.Flying=true;m.Altitude=3.2f;m.Velocity=Vector2.up*20;soldier.position_height=3.2f;
                soldier.current_position=origin+Vector2.right*20;Reset(hunter,soldier);
                Vector2 point=Titans.PursuitPoint(hunter,soldier);
                Check(point.y>soldier.current_position.y && Vector2.Distance(point,soldier.current_position)<=6.01f,
                    "pursuit predicts a flying scout's travel direction with bounded lead",report);
                Titans.Hunt(hunter,.1f);
                Check(Vector2.Distance(hunter.Actor.current_position,origin)>.1f && hunter.Prey==soldier,
                    "real titan moves toward a fast airborne scout",report);
                hunter.Actor.current_position=origin;soldier.current_position=origin+Vector2.right*5.2f;
                m.Velocity=Vector2.right*20;Reset(hunter,soldier);
                Titans.Hunt(hunter,.1f);
                Check(hunter.AttackAt>Main.SimulationTime,"orbiting AI scout at 5.2 tiles triggers a real attack windup",report);
                int hp=soldier.getHealth();Main.SimulationTime=hunter.AttackAt+.01f;
                Titans.Hunt(hunter,0);
                Check(soldier.getHealth()<hp || hunter.Captive==soldier,
                    "committed swing damages or grabs a fast airborne AI scout",report);
                if(hunter.Captive==soldier)TitanGrab.Release(hunter);
                soldier.setHealth(soldier.getMaxHealth());Titans.Possess(soldier);Grapple.Tick(0);
                Grapple.Flying=true;Grapple.Altitude=3.2f;Grapple.Velocity=Vector2.right*20;
                Reset(hunter,soldier);Titans.Hunt(hunter,.1f);hp=soldier.getHealth();
                Check(hunter.AttackAt>Main.SimulationTime,"possessed grappling scout triggers the same attack windup",report);
                Main.SimulationTime=hunter.AttackAt+.01f;Titans.Hunt(hunter,0);
                Check(soldier.getHealth()<hp || hunter.Captive==soldier,
                    "possessed flying scout can be damaged or grabbed at speed",report);
                if(hunter.Captive==soldier)
                {
                    TitanGrab.Release(hunter);
                    Grapple.Tick(0);
                    Grapple.Flying=true;Grapple.Altitude=3.2f;Grapple.Velocity=Vector2.right*20;
                }
                soldier.setHealth(soldier.getMaxHealth());Reset(hunter,soldier);Titans.Hunt(hunter,.1f);
                Vector2 locked=hunter.AttackDirection;float active=hunter.AttackAt;
                soldier.current_position=origin-Vector2.right*5;hp=soldier.getHealth();
                Main.SimulationTime=active+.01f;Titans.Hunt(hunter,0);
                Check(soldier.getHealth()==hp && hunter.AttackDirection==locked,
                    "flying behind the telegraphed swing genuinely dodges without rotating its attack",report);
                soldier.current_position=origin+Vector2.right*5.2f;Reset(hunter,soldier);Titans.Hunt(hunter,.1f);
                active=hunter.AttackAt;soldier.current_position=origin+Vector2.right*(Titans.SwipeReach(hunter.Actor)+1);
                Main.SimulationTime=active+.01f;hp=soldier.getHealth();Titans.Hunt(hunter,0);
                Check(soldier.getHealth()==hp,"leaving horizontal reach during windup avoids damage",report);
                soldier.current_position=origin+Vector2.right*5.2f;Grapple.Altitude=12;
                Reset(hunter,soldier);Titans.Hunt(hunter,.1f);
                Check(hunter.AttackAt==0,"titan does not swipe at a scout above its vertical reach",report);
                Grapple.Altitude=3.2f;
                for(int y=-9;y<=9;y++)
                {WorldTile tile=World.world.GetTile(site.x+2,site.y+y);terrain[tile]=tile.top_type;tile.setTopTileType(AssetManager.top_tiles.get("aot_wall_maria"));}
                Reset(hunter,soldier);Titans.Hunt(hunter,0);
                Check(hunter.AttackAt==0,"AI never starts a damaging swipe through an intact wall",report);
                hunter.AttackDirection=Vector2.right;hunter.AttackAt=Main.SimulationTime+.1f;
                Main.SimulationTime+=.2f;hp=soldier.getHealth();Titans.Hunt(hunter,0);
                Check(soldier.getHealth()==hp,"active swipe also rechecks wall obstruction",report);
                humans[1].current_position=origin+Vector2.up*10;soldier.setAlive(false);
                Reset(hunter,soldier);Titans.Hunt(hunter,0);soldier.setAlive(true);
                Check(hunter.Prey==humans[1],"dead prey is immediately replaced even before the next target refresh",report);
                Main.LogInfo("AOT_HUNT_CHECKS PASS\n"+report);
            }
            catch(Exception ex){report.AppendLine("FAIL "+ex);Main.LogError("AOT_HUNT_CHECKS FAIL "+ex);}
            finally
            {
                Grapple.Reset();foreach(var t in terrain)t.Key.setTopTileType(t.Value);
                foreach(Actor a in created){ControllableUnit.remove(a);TitanSteam.RemoveBodyOnce(a);}
                foreach(Corps.Member m in members)Corps.Squad.Remove(m);
                if(previous!=null && previous.exists && previous.isAlive())Titans.Possess(previous);
                Main.SimulationTime=time;Campaign.Suppress=suppress;
                File.WriteAllText(Path.Combine(Main.Folder,"hunt-checks-report.txt"),report.ToString());
            }
        }
        private static void Preview(WorldTile site)
        {
            Vector2 origin=site.posV3;
            for(int i=0;i<3;i++)Titans.Spawn(World.world.GetTile(site.x-8+i*8,site.y),i==2);
            for(int i=0;i<8;i++)Corps.Recruit(World.world.GetTile(site.x-10+i*3,site.y+12),true);
            if(Camera.main!=null)
            {
                Camera.main.GetComponent<MoveCamera>().forceZoom(24);
                Camera.main.transform.position=new Vector3(origin.x,origin.y+6,Camera.main.transform.position.z);
            }
            Hud.Visible=false;CampaignHud.Visible=false;
            Main.LogInfo("AOT_HUNT_PREVIEW three titans and eight scouts; actual combat");
        }
    }
}
