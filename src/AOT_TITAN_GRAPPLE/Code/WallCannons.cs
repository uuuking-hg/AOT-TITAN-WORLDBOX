using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Newtonsoft.Json;
using UnityEngine;

namespace AotWings
{
    // Wall attachments use the same native sprite pool as the deck. Their save
    // payload belongs to the native map, independently of campaign activation.
    internal static class WallCannons
    {
        internal const float Range=52, ReloadTime=6, MountRange=7, Traverse=78;
        // Seconds before an empty emplacement looks for a new crew.
        internal const float CrewRetry=6;
        private const int Limit = 480;
        private const int CurrentLayout = 1;
        private const float EmplacementSpacing = 24f;
        private const string SaveKey="aot_wall_cannons_v1";
        private const string ImpactEffect="aot_cannon_explosion";
        private sealed class SavedGun
        {
            public int X,Y;
            public float NX,NY,Angle,Reload;
            public long Gunner;
        }
        private sealed class SaveData
        {
            public int LayoutVersion;
            public List<SavedGun> Guns=new List<SavedGun>();
        }
        private sealed class Gun
        {
            internal SavedGun Data;
            internal Actor Operator;
            internal float FlashUntil=-100,NextCrew,Refresh,LastEngagement;
            internal long TargetId;
            internal Vector2 Seen,Velocity;
            internal float SeenAt;
            internal Vector2 ManualAim;
            internal bool HasManualAim;
            internal TitanState TargetState;
            internal float NextTarget;
            internal Vector2 Point {get{return new Vector2(Data.X,Data.Y);}}
            internal Vector2 Normal {get{return new Vector2(Data.NX,Data.NY);}}
            internal Vector2 Direction {get{return new Vector2(Mathf.Cos(Data.Angle*Mathf.Deg2Rad),Mathf.Sin(Data.Angle*Mathf.Deg2Rad));}}
        }
        private sealed class Shell
        {
            internal Vector2 Start,End;
            internal float Age,Life;
            internal Actor Source;
            internal long SourceId;
        }
        private static readonly List<Gun> Guns=new List<Gun>();
        private static readonly List<Shell> Shells=new List<Shell>();
        private static readonly Dictionary<long,Gun> Crews=new Dictionary<long,Gun>();
        private static readonly Dictionary<long,float> RestUntil=new Dictionary<long,float>();
        private static readonly FieldInfo StatsField=AccessTools.Field(typeof(MapBox),"map_stats");
        private static readonly MethodInfo Hit=AccessTools.Method(typeof(Actor),"getHit");
        private static readonly MethodInfo AddControl=AccessTools.Method(typeof(ControllableUnit),"addStatus");
        private static readonly Func<QuantumSpriteGroupSystem,QuantumSprite> Next=
            (Func<QuantumSpriteGroupSystem,QuantumSprite>)Delegate.CreateDelegate(typeof(Func<QuantumSpriteGroupSystem,QuantumSprite>),AccessTools.Method(typeof(QuantumSpriteGroupSystem),"getNext"));
        private static readonly Sprite[,] CannonArt=new Sprite[32,4];
        private static Sprite ball,flash,smoke;
        private static MapStats stats;
        private static WorldTile worldTile;
        private static MapBox world;
        private static int layoutVersion;
        private static float blockedFrame=-1;
        internal static bool ConsumesInput {get{return blockedFrame==Time.frameCount || Owns(ControllableUnit.getControllableUnit());}}
        internal static int Count {get{return Guns.Count;}}
        internal static void RegisterImpactEffect()
        {
            // The cannon's existing audio path handles volume and playback limits.
            AssetManager.effects_library.clone(ImpactEffect,"fx_explosion_small").sound_launch=null;
        }
        internal static bool Human(Actor a)
        {return a!=null&&a.exists&&a.isAlive()&&a.hasHealth()&&a.asset.id=="human"&&!Shifters.Pending(a)&&!Shifters.Owns(a)&&!TitanGrab.Owns(a);}
        internal static bool Owns(Actor a)
        {Gun g;return a!=null&&a.exists&&a.isAlive()&&Crews.TryGetValue(a.id,out g)&&g.Operator==a&&g.Data.Gunner==a.id;}
        private static bool Matches()
        {return Main.Playing&&ReferenceEquals(World.world,world)&&ReferenceEquals(World.world.GetTile(0,0),worldTile)&&ReferenceEquals(StatsField.GetValue(World.world),stats);}
        private static void Bind()
        {
            if(Matches())return;
            Clear();
            world=World.world;worldTile=world.GetTile(0,0);stats=(MapStats)StatsField.GetValue(world);
            if(stats==null||worldTile==null)return;
            string json=null;
            if(stats.custom_data!=null)stats.custom_data.get(SaveKey,out json,null);
            if(string.IsNullOrEmpty(json)||json.Length>128*1024)return;
            try
            {
                SaveData saved=JsonConvert.DeserializeObject<SaveData>(json);
                if (saved == null) return;
                layoutVersion = saved.LayoutVersion;
                if(saved.Guns==null)return;
                foreach(SavedGun d in saved.Guns)
                {
                    if(Guns.Count>=Limit)break;
                    if (d == null) continue;
                    WorldTile tile=world.GetTile(d.X,d.Y);
                    if(!Walls.Custom(tile)||!Finite(d.NX)||!Finite(d.NY)||!Finite(d.Angle)||!Finite(d.Reload)||!Space(tile))continue;
                    Vector2 normal=new Vector2(d.NX,d.NY);
                    if(normal.sqrMagnitude<.25f)continue;normal.Normalize();d.NX=normal.x;d.NY=normal.y;
                    d.Angle=ClampAngle(normal,d.Angle);d.Reload=Mathf.Clamp(d.Reload,0,ReloadTime);
                    Guns.Add(new Gun { Data = d, NextCrew = FirstCrewCheck(d.X, d.Y) });
                }
            }
            catch(Exception e){Main.LogWarning("AOT cannon save: "+e.Message);}
        }
        private static bool Finite(float f){return !float.IsNaN(f)&&!float.IsInfinity(f);}
        internal static void Save()
        {
            if(!Matches())return;
            var saved=new SaveData { LayoutVersion = layoutVersion };
            foreach(Gun g in Guns)if(Walls.Custom(world.GetTile(g.Data.X,g.Data.Y)))saved.Guns.Add(g.Data);
            if(stats.custom_data==null)stats.custom_data=new SaveCustomData();
            stats.custom_data.set(SaveKey,JsonConvert.SerializeObject(saved));
        }
        internal static void Clear()
        {
            // Do not move actors from a world which is already being replaced.
            Guns.Clear();Shells.Clear();Crews.Clear();RestUntil.Clear();
            world=null;worldTile=null;stats=null;layoutVersion=0;blockedFrame=-1;
        }
        private static bool Space(WorldTile tile)
        {
            var point = new Vector2(tile.x, tile.y);
            foreach (Gun gun in Guns)
                if ((gun.Point - point).sqrMagnitude < 36) return false;
            return true;
        }
        private static Vector2 Outward(WorldTile tile)
        {
            Walls.Wall nearest=null;float best=float.MaxValue;
            foreach(Walls.Wall w in Walls.Built)
            {
                float d=Mathf.Abs(Vector2.Distance(tile.posV3,new Vector2(w.CenterX,w.CenterY))-(w.Circular?w.Radius:w.Half));
                if(d<best){best=d;nearest=w;}
            }
            if(nearest==null)return Vector2.down;
            Vector2 delta=(Vector2)tile.posV3-new Vector2(nearest.CenterX,nearest.CenterY);
            if(!nearest.Circular)delta=Mathf.Abs(delta.x)>Mathf.Abs(delta.y)?new Vector2(Mathf.Sign(delta.x),0):new Vector2(0,Mathf.Sign(delta.y));
            return delta.sqrMagnitude<.01f?Vector2.down:delta.normalized;
        }
        private static bool Add(WorldTile tile)
        {
            if(!Walls.Custom(tile)||tile.isOnFire()||Guns.Count>=Limit||!Space(tile))return false;
            Vector2 n=Outward(tile);
            Guns.Add(new Gun
            {
                Data = new SavedGun { X = tile.x, Y = tile.y, NX = n.x, NY = n.y, Angle = Mathf.Atan2(n.y, n.x) * Mathf.Rad2Deg },
                NextCrew = FirstCrewCheck(tile.x, tile.y)
            });
            return true;
        }
        internal static bool Place(WorldTile tile,GodPower power)
        {
            if(!Main.Playing)return false;Bind();
            bool added=Add(tile);
            Main.Notify(added?"已安装城墙炮：附近驻屯兵会接手；附身人类后可点击「用炮」。":"请点击完整城墙，炮位之间至少间隔6格；燃烧中的城墙无法安装。");
            return added;
        }
        private static float FirstCrewCheck(int x, int y) =>
            Main.SimulationTime + ((x * 31 + y * 17) % 41) * .05f;

        internal static void EquipWalls()
        {
            Bind();
            if (stats == null || Walls.Built.Count == 0 || layoutVersion >= CurrentLayout) return;
            foreach (Walls.Wall wall in Walls.Built)
            {
                if (SiegeEvents.Enabled && wall.Ring < SiegeEvents.FrontRing) continue;
                float perimeter = wall.Circular ? 2 * Mathf.PI * wall.Radius : 8 * wall.Half;
                int count = Mathf.Clamp(Mathf.RoundToInt(perimeter / EmplacementSpacing), 8, 160);
                for (int slot = 0; slot < count; slot++)
                {
                    Vector2 aim = EmplacementPoint(wall, slot, count);
                    int centerX = Mathf.FloorToInt(aim.x), centerY = Mathf.FloorToInt(aim.y);
                    WorldTile best = null;
                    float bestDistance = 36f;
                    for (int dx = -6; dx <= 6; dx++)
                    for (int dy = -6; dy <= 6; dy++)
                    {
                        WorldTile tile = world.GetTile(centerX + dx, centerY + dy);
                        if (!Walls.Custom(tile) || Walls.RingOf(tile) != wall.Ring || tile.isOnFire() ||
                            Walls.GateType(tile) || Walls.CoveredByGate(tile) || ScenarioGates.InGateArea(tile, wall.Ring, 2)) continue;
                        float distance = ((Vector2)tile.posV3 - aim).sqrMagnitude;
                        if (distance >= bestDistance) continue;
                        best = tile;
                        bestDistance = distance;
                    }
                    if (best != null) Add(best);
                }
            }
            layoutVersion = CurrentLayout;
        }

        private static Vector2 EmplacementPoint(Walls.Wall wall, int slot, int count)
        {
            float fraction = (slot + .5f) / count;
            var center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            if (!wall.Circular)
            {
                // Trace the sides at equal intervals instead of using equal angles.
                float edge = fraction * 4;
                float offset = (edge % 1) * 2 - 1;
                Vector2 point = (int)edge switch
                {
                    0 => new Vector2(offset, -1),
                    1 => new Vector2(1, offset),
                    2 => new Vector2(-offset, 1),
                    _ => new Vector2(-1, -offset)
                };
                return center + point * wall.Half;
            }
            float angle = fraction * 2 * Mathf.PI;
            var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            // The four districts project out beyond the radius. Find the
            // outer boundary so their sides receive emplacements as well.
            float inside = wall.Radius - 1, outside = wall.Half + 2;
            while (outside - inside > .5f)
            {
                float middle = (inside + outside) * .5f;
                if (Walls.WithinBoundary(wall, center + direction * middle)) inside = middle;
                else outside = middle;
            }
            return center + direction * inside;
        }
        internal static WorldTile DeploymentTile(int index)
        {
            if(!Main.Playing)return null;Bind();if(layoutVersion < CurrentLayout && Walls.Built.Count > 0)EquipWalls();
            int slot=0;
            foreach(Gun g in Guns)if(g.Operator==null&&g.Data.Gunner==0&&Walls.Custom(world.GetTile(g.Data.X,g.Data.Y)))
            {if(slot++==index)return world.GetTile(g.Data.X,g.Data.Y);}
            return null;
        }
        private static Gun Nearest(Actor a)
        {
            if(!Human(a))return null;
            Gun best=null;float distance=MountRange*MountRange;
            foreach(Gun g in Guns)
            {
                // A player may relieve an AI gunner, but never another player.
                if(g.Operator!=null&&ControllableUnit.isControllingUnit(g.Operator)&&g.Operator!=a)continue;
                float d=(a.current_position-g.Point).sqrMagnitude;
                if(d<=distance&&Walls.Custom(world.GetTile(g.Data.X,g.Data.Y))){best=g;distance=d;}
            }
            return best;
        }
        internal static bool Available(Actor a){return Matches()&&(Owns(a)||Nearest(a)!=null);}
        internal static void TogglePlayer()
        {
            if(!Main.Playing||Main.Paused||Main.Typing)return;
            Bind();Actor a=ControllableUnit.getControllableUnit();
            if(Owns(a)){Leave(a,true);return;}
            if(!Human(a)){Main.Notify("请先附身人类，再到城墙炮7格以内接管。");return;}
            if(Grapple.OwnsMovement(a)||Corps.OwnsMovement(a)){Main.Notify("请先落地或降落城墙，再操作火炮。");return;}
            Gun g=Nearest(a);
            if(g==null){Main.Notify("附近7格内没有城墙炮，请靠近炮位。");return;}
            if(g.Operator!=null)Leave(g.Operator,true);
            Mount(g,a);Main.Notify("已接管城墙炮：鼠标瞄准，"+Controls.Label(Controls.Slash)+"开火，"+Controls.Label(Controls.Release)+"离炮。");
        }
        private static void Mount(Gun g,Actor a)
        {
            if(!Human(a)||Owns(a))return;
            if(a==Grapple.Scout)Grapple.Reset();
            Corps.SuspendForShift(a);Ramparts.Leave(a,false);
            g.Operator=a;g.Data.Gunner=a.id;Crews[a.id]=g;g.Refresh=0;
            g.HasManualAim=false;g.TargetState=null;g.NextTarget=0;g.TargetId=0;g.Velocity=Vector2.zero;
            g.LastEngagement = Main.SimulationTime;
            Anchor(g);
            if (ControllableUnit.isControllingUnit(a)) blockedFrame=Time.frameCount;
        }
        internal static void Leave(Actor a,bool land)
        {
            Gun g;if(a==null||!Crews.TryGetValue(a.id,out g)||g.Operator!=a)return;
            Crews.Remove(a.id);g.Operator=null;g.Data.Gunner=0;g.NextCrew=Main.SimulationTime+CrewRetry;
            RestUntil[a.id]=Main.SimulationTime+20;
            if (ControllableUnit.isControllingUnit(a)) blockedFrame=Time.frameCount;
            if(!a.exists||!a.isAlive()||TitanGrab.Owns(a)||Shifters.Owns(a)||Shifters.Pending(a))return;
            a.position_height=0;
            if(land&&Walls.Custom(world.GetTile(g.Data.X,g.Data.Y))&&Titans.IsScout(a)&&Ramparts.Station(a,world.GetTile(g.Data.X,g.Data.Y)))return;
            WorldTile safe=Events.SafeNear(a.current_position,12);
            if(safe!=null){a.current_position=safe.posV3;Ramparts.Sync(a);}
        }
        private static void Anchor(Gun g)
        {
            Actor a=g.Operator;a.stopMovement();a.clearAttackTarget();a.stopSleeping();
            a.current_position=g.Point-g.Normal*.18f;a.position_height=Walls.DeckElevation;
            if(Mathf.Abs(g.Direction.x)>.15f)ActorMotion.Flip(a,g.Direction.x>0);
            Ramparts.Sync(a);
        }
        private static float ClampAngle(Vector2 normal,float angle)
        {
            float center=Mathf.Atan2(normal.y,normal.x)*Mathf.Rad2Deg;
            return center+Mathf.Clamp(Mathf.DeltaAngle(center,angle),-Traverse,Traverse);
        }
        private static bool InArc(Gun g,Vector2 point)
        {
            Vector2 delta=point-g.Point;float distance=delta.magnitude;
            return distance>=3&&distance<=Range&&Vector2.Dot(delta.normalized,g.Normal)>=Mathf.Cos(Traverse*Mathf.Deg2Rad);
        }
        private static bool ClearShot(Gun g,Vector2 point)
        {
            Vector2 delta=point-g.Point;int steps=Mathf.CeilToInt(delta.magnitude*2);
            bool leftDeck=false;
            for(int i=1;i<=steps;i++)
            {
                float t=(float)i/steps;WorldTile tile=Ramparts.TileAt(g.Point+delta*t);
                if(tile==null)return false;
                if(Walls.Custom(tile))
                {if(leftDeck)return false;}
                else
                {leftDeck=true;if(tile.Type.mountains||Walls.IsWallTile(tile)||(tile.top_type!=null&&tile.top_type.mountains))return false;}
            }
            return leftDeck;
        }
        internal static string Status(Actor a)
        {
            Gun g;if(!Owns(a)||!Crews.TryGetValue(a.id,out g))return "";
            Vector2 aim=Main.PointerBlocked&&g.HasManualAim?g.ManualAim:World.world.getMousePos();
            WorldTile support=world.GetTile(g.Data.X,g.Data.Y);
            string state=support!=null&&support.isOnFire()?"炮位失火，暂停射击":g.Data.Reload>0?"装填 "+g.Data.Reload.ToString("0.0")+"秒":!InArc(g,aim)?"射界外 / 距离3–52格":!ClearShot(g,aim)?"城墙或山体遮挡":"可以开火";
            return "城墙炮 · "+state+"  |  "+Controls.Label(Controls.Slash)+"开火 / "+Controls.Label(Controls.Release)+"离炮";
        }
        internal static bool Preview(Actor a,out Vector2 point,out Vector2 normal,out Vector2 direction,out Vector2 aim)
        {
            point=normal=direction=aim=Vector2.zero;Gun g;
            if(!Owns(a)||!Crews.TryGetValue(a.id,out g))return false;
            point=g.Point;normal=g.Normal;direction=g.Direction;aim=Main.PointerBlocked&&g.HasManualAim?g.ManualAim:world.getMousePos();return true;
        }
        internal static void FirePlayer()
        {
            if(!Main.Playing||Main.Paused||Main.Typing)return;
            Actor a=ControllableUnit.getControllableUnit();Gun g;
            if(Owns(a)&&Crews.TryGetValue(a.id,out g)&&g.HasManualAim)Shoot(g,g.ManualAim);
        }
        private static bool Shoot(Gun g,Vector2 aim)
        {
            WorldTile support=world.GetTile(g.Data.X,g.Data.Y);
            if(!Walls.Custom(support)||support.isOnFire())return false;
            if(g.Data.Reload>0||g.Operator==null||!Human(g.Operator)||!InArc(g,aim)||!ClearShot(g,aim)||Shells.Count>=Limit)return false;
            float desired=Mathf.Atan2(aim.y-g.Point.y,aim.x-g.Point.x)*Mathf.Rad2Deg;
            // Manual fire waits for the real barrel, rather than spawning a
            // projectile at the cursor while the cannon points elsewhere.
            if(Mathf.Abs(Mathf.DeltaAngle(g.Data.Angle,desired))>7)return false;
            g.Data.Reload=ReloadTime;g.FlashUntil=Main.SimulationTime+.18f;
            Vector2 muzzle=g.Point+MuzzleOffset(g);
            Shells.Add(new Shell{Start=muzzle,End=aim,Life=Mathf.Clamp(Vector2.Distance(muzzle,aim)/48,.2f,1.1f),Source=g.Operator,SourceId=g.Operator.id});
            Sounds.Play(Cue.Cannon,g.Point);return true;
        }
        private static void Impact(Shell shell)
        {
            WorldTile tile=Ramparts.TileAt(shell.End);
            if(tile!=null)EffectsLibrary.spawnAtTileRandomScale(ImpactEffect,tile,.1f,.15f);
            Sounds.Play(Cue.CannonImpact,shell.End);
            Actor source=shell.Source!=null&&shell.Source.exists&&shell.Source.id==shell.SourceId?shell.Source:null;
            int hits=0;float now=Main.SimulationTime;
            foreach(TitanState s in Titans.Active)
            {
                if(!Titans.Valid(s)||!s.Actor.hasHealth()||!Titans.Hostile(s.Actor))continue;
                float distance=Vector2.Distance(s.Actor.current_position,shell.End);
                if(distance>2.8f)continue;
                float damage=520*Mathf.Lerp(1,.55f,distance/2.8f)*(s.Armored?.25f:s.Colossal?.3f:1);
                // An actual shell hit uses native explosion damage, so a scout
                // gunner's position cannot accidentally multiply it as a nape cut.
                int before=s.Actor.getHealth();
                Hit.Invoke(s.Actor,new object[]{damage,true,AttackType.Explosion,source,false,false,false});
                s.LastHit=s.HurtAt=now;s.RegenFraction=0;
                Titans.ImpactReaction(s,source,before-s.Actor.getHealth(),true);
                if(!s.Actor.hasHealth()){s.Actor.checkDeath();if(source!=null&&Titans.IsScout(source))Veterans.Award(source,20);}
                if(++hits>=3)break;
            }
        }
        private static void Assign(Gun g)
        {
            // Empty emplacements draw a crew only when they have a clear target.
            g.Data.Gunner = 0;
            WorldTile support = world.GetTile(g.Data.X, g.Data.Y);
            if (SiegeEvents.Withdrawing || support.isOnFire() ||
                SiegeEvents.Enabled && Walls.RingOf(support) < SiegeEvents.FrontRing) return;

            Actor best=null;float distance=MountRange*MountRange;
            foreach(Corps.Member member in Corps.Squad)
            {
                Actor a = member.Actor;
                if (!Human(a) || !CorpsOrders.ActiveMember(member) || !CorpsOrders.Ready(member) ||
                    Owns(a) || ControllableUnit.isControllingUnit(a) || member.Flying ||
                    HumanRoles.Of(a) != 1 || !CorpsOrders.SameWall(member, support) ||
                    !OnDefensePost(member, g.Point)) continue;
                if (RestUntil.TryGetValue(a.id, out float rest) && Main.SimulationTime < rest) continue;
                if (!Ramparts.Owns(a) && Walls.FirstSegment(a.current_position, support.posV3) is WorldTile wall &&
                    Walls.RingOf(wall) != Walls.RingOf(support)) continue;
                float d = (a.current_position - g.Point).sqrMagnitude;
                if (d > distance) continue;
                if(d<=distance){best=a;distance=d;}
            }
            if (best != null && Target(g) != null) Mount(g, best);
        }
        private static bool OnDefensePost(Corps.Member member, Vector2 post)
        {
            if (member == null) return true;
            if (SiegeEvents.GuardRetreatRing(member) >= 0) return false;
            return !SiegeEvents.GuardAlert(member, out Vector2 alert, out bool intrusion) ||
                !intrusion && (alert - post).sqrMagnitude <= 28 * 28;
        }
        private static TitanState Target(Gun g)
        {
            TitanState best=null;float score=float.MaxValue;
            foreach(TitanState s in Titans.Active)
            {
                if(!Titans.Valid(s)||!s.Actor.hasHealth()||!Titans.Hostile(s.Actor)||!InArc(g,s.Actor.current_position))continue;
                int incoming=0;foreach(Shell p in Shells)if(Vector2.Distance(p.End,s.Actor.current_position)<3.5f)incoming++;
                float value=Vector2.Distance(g.Point,s.Actor.current_position)+incoming*24-(s.Armored?8:s.Colossal?5:0);
                if(value<score&&ClearShot(g,s.Actor.current_position)){best=s;score=value;}
            }
            return best;
        }
        internal static void Tick(float dt)
        {
            Bind();if(stats==null)return;
            if(layoutVersion < CurrentLayout && Walls.Built.Count > 0)EquipWalls();
            Actor player=ControllableUnit.getControllableUnit();
            for(int i=Guns.Count-1;i>=0;i--)
            {
                Gun g=Guns[i];WorldTile tile=world.GetTile(g.Data.X,g.Data.Y);
                if(!Walls.Custom(tile))
                {if(g.Operator!=null)Leave(g.Operator,true);Guns.RemoveAt(i);continue;}
                if(g.Operator!=null&&(!Human(g.Operator)||g.Operator.id!=g.Data.Gunner))
                {
                    Actor a=g.Operator;if(a.id==g.Data.Gunner)Leave(a,false);
                    else {Crews.Remove(g.Data.Gunner);g.Operator=null;g.Data.Gunner=0;}
                }
                if(g.Operator==null&&Main.SimulationTime>=g.NextCrew)
                {
                    // Match the crew cooldown to the rest a gunner is given when
                    // it leaves. At a two second retry against a twenty second
                    // rest the same men were dragged straight back and bounced
                    // between mounts, each bounce teleporting them onto the gun.
                    g.NextCrew = Main.SimulationTime + CrewRetry;
                    Assign(g);
                }
                g.Data.Reload = Mathf.Max(0, g.Data.Reload - dt);
                if (g.Operator == null) continue;
                if (g.Operator != player && (tile.isOnFire() || SiegeEvents.Withdrawing ||
                    !OnDefensePost(Corps.StateOf(g.Operator), g.Point) ||
                    SiegeEvents.Enabled && Walls.RingOf(tile) < SiegeEvents.FrontRing))
                { Leave(g.Operator, !tile.isOnFire() && !SiegeEvents.Withdrawing); continue; }
                // During reload the gunner has nothing to do. Standing nailed to
                // the breech looked like the AI had frozen, and it also kept a
                // trained trooper out of the fight. Step off and let the next
                // hand take the gun once it is ready.
                if (g.Operator != player && g.Data.Reload > 1.5f && Target(g) == null)
                { Leave(g.Operator, true); continue; }
                Anchor(g);
                if(tile.isOnFire())continue;
                Vector2 aim;bool fire=false;
                if(g.Operator==player)
                {
                    blockedFrame=Time.frameCount;
                    if(Main.SimulationTime>=g.Refresh){g.Refresh=Main.SimulationTime+1;AddControl.Invoke(null,new object[]{player});}
                    if(Controls.Down(Controls.Release)){Leave(player,true);continue;}
                    if(Main.PointerBlocked)continue;
                    aim=world.getMousePos();g.ManualAim=aim;g.HasManualAim=true;fire=Controls.Held(Controls.Slash);
                }
                else
                {
                    if(Main.SimulationTime>=g.NextTarget||(g.TargetState!=null&&!Titans.Valid(g.TargetState)))
                    {g.NextTarget=Main.SimulationTime+.35f;g.TargetState=Target(g);}
                    TitanState target = g.TargetState;
                    if (target == null || !Titans.Valid(target))
                    {
                        if (Main.SimulationTime - g.LastEngagement >= 7) Leave(g.Operator, true);
                        continue;
                    }
                    g.LastEngagement = Main.SimulationTime;
                    Vector2 position=target.Actor.current_position;float sample=Main.SimulationTime-g.SeenAt;
                    if(g.TargetId==target.Id&&sample>.0001f&&sample<.3f)
                        g.Velocity=Vector2.Lerp(g.Velocity,Vector2.ClampMagnitude((position-g.Seen)/sample,16),.4f);
                    else g.Velocity=Vector2.zero;
                    g.TargetId=target.Id;g.Seen=position;g.SeenAt=Main.SimulationTime;
                    aim=position+Vector2.ClampMagnitude(g.Velocity*(Vector2.Distance(g.Point,position)/48),12);fire=true;
                }
                float desired=ClampAngle(g.Normal,Mathf.Atan2(aim.y-g.Point.y,aim.x-g.Point.x)*Mathf.Rad2Deg);
                g.Data.Angle=Mathf.MoveTowardsAngle(g.Data.Angle,desired,100*dt);
                if(fire)Shoot(g,aim);
            }
            for(int i=Shells.Count-1;i>=0;i--)
            {Shell s=Shells[i];s.Age+=dt;if(s.Age>=s.Life){Shells.RemoveAt(i);Impact(s);}}
        }
        private static Vector2 MuzzleOffset(Gun g)
        {return new Vector2(g.Direction.x*(11.3f/12),g.Direction.y*(11.3f*.63f/12));}
        private static Sprite Load(string name,float ppu,bool anchored=false)
        {
            Sprite original=SpriteTextureLoader.getSprite("aot/cannons/"+name);if(original==null)return null;
            original.texture.filterMode=FilterMode.Point;
            return Sprite.Create(original.texture,original.rect,anchored?new Vector2(.5f,17f/48):new Vector2(.5f,.5f),ppu);
        }
        private static void EnsureArt()
        {
            if(ball!=null)return;
            for(int i=0;i<32;i++)for(int pose=0;pose<4;pose++)
                CannonArt[i,pose]=Load("cannon_v2_"+i+"_"+pose,12,true);
            ball=Load("shell",8);flash=Load("flash",8);smoke=Load("smoke",8);
        }
        private static void Submit(QuantumSpriteAsset pool,Sprite sprite,Vector2 p,float scale,int order,Color color)
        {
            if(sprite==null)return;
            QuantumSprite item=Next(pool.group_system);item.setSprite(sprite);
            Vector3 point=new Vector3(p.x,p.y,0);item.setPosOnly(ref point);item.setScale(scale,scale);
            item.setSharedMat(LibraryMaterials.instance.mat_world_object);
            SpriteRenderer r=item.GetComponent<SpriteRenderer>();r.spriteSortPoint=SpriteSortPoint.Pivot;
            r.sortingOrder=order;r.sortingLayerName="Objects";r.color=color;
        }
        internal static void Draw(QuantumSpriteAsset pool)
        {
            if(!Matches()||pool==null)return;EnsureArt();
            foreach(Gun g in Guns)
            {
                WorldTile tile=world.GetTile(g.Data.X,g.Data.Y);
                if(!Walls.Custom(tile)||tile.zone==null||!tile.zone.visible)continue;
                int frame=((Mathf.RoundToInt(g.Data.Angle/11.25f)%32)+32)%32;
                Vector2 point=g.Point+Vector2.up*(Walls.DeckElevation+.2f);
                float age=Main.SimulationTime-(g.FlashUntil-.18f);
                float recoil=age>=0&&age<.42f?(age<.06f?age/.06f:1-(age-.06f)/.36f):0;
                int pose=Mathf.Clamp(Mathf.RoundToInt(recoil*3),0,3);
                // Each pose includes the depth-tested gun and near wheel.
                // Only its barrel recoils; the platform stays in the same pixels.
                Submit(pool,CannonArt[frame,pose],point,1,1,Color.white);
                Vector2 muzzle=point+MuzzleOffset(g)+Vector2.up*.81225f;
                if(age>=0&&age<.16f)
                    Submit(pool,flash,muzzle,.7f+age*3,4,new Color(1,1,1,1-age/.16f));
                if(age>=.06f&&age<1.1f)
                {
                    float fade=(1-age/1.1f)*.65f;
                    Submit(pool,smoke,muzzle+g.Direction*age*.65f+Vector2.up*age*.8f,.4f+age*.7f,4,new Color(1,1,1,fade));
                    if(age>.17f)Submit(pool,smoke,muzzle+g.Direction*age*.3f+Vector2.up*age*1.1f,.25f+age*.5f,4,new Color(1,1,1,fade*.6f));
                }
            }
            foreach(Shell s in Shells)
            {
                float t=Mathf.Clamp01(s.Age/s.Life);Vector2 p=Vector2.Lerp(s.Start,s.End,t);
                WorldTile tile=Ramparts.TileAt(p);if(tile==null||tile.zone==null||!tile.zone.visible)continue;
                Submit(pool,ball,p,.7f,2,new Color(.15f,.14f,.12f,.45f));
                Submit(pool,ball,p+Vector2.up*((Walls.DeckElevation+1.01225f)*(1-t)+Mathf.Sin(t*Mathf.PI)*3),1,5,Color.white);
            }
        }
    }

    [HarmonyPatch(typeof(SaveManager),"currentWorldToSavedMap")]
    internal static class CannonSavePatch
    {
        private static void Prefix()
        {try{WallCannons.Save();}catch(Exception e){Main.LogWarning("AOT cannon snapshot: "+e.Message);}}
    }
    [HarmonyPatch]
    internal static class CannonOperatorNativePatch
    {
        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach(string name in new[]{"updateMovement","u10_checkSmoothMovement","updateFall","updateVelocity",
                "b2_checkCurrentEnemyTarget","b3_findEnemyTarget","b4_checkTaskVerifier","b5_checkPathMovement","b6_0_updateDecision","b6_updateAI","attackTargetActions"})
                yield return AccessTools.Method(typeof(Actor),name);
        }
        private static bool Prefix(Actor __instance){return !Main.Ready||!WallCannons.Owns(__instance);}
    }
    [HarmonyPatch(typeof(Actor),"updatePossessedMovementTowards")]
    internal static class CannonPossessedPatch
    {
        private static bool Prefix(Actor __instance,ref float __result)
        {if(!Main.Ready||!WallCannons.Owns(__instance))return true;__result=0;return false;}
    }
    [HarmonyPatch(typeof(Actor),"tryToAttack")]
    internal static class CannonAttackPatch
    {
        private static bool Prefix(Actor __instance,ref bool __result)
        {if(!Main.Ready||!WallCannons.Owns(__instance))return true;__result=false;return false;}
    }
}
