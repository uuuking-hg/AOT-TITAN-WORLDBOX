using System;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace AotWings
{
    internal sealed class OdmHook
    {
        internal bool Attached;
        internal Vector2 Point;
        internal float Length, FiredAt, Height, Level, Lateral;
        internal bool AutoReel;
        internal Actor Actor;
        internal long Id;
        internal WorldTile Tile;
        internal Building Building;
    }

    internal static class Grapple
    {
        private const float MinRope=4.6f;
        internal static Actor Scout;
        internal static readonly OdmHook Left = new OdmHook(), Right = new OdmHook();
        internal static Vector2 Velocity, Facing = Vector2.right;
        internal static float Gas, Altitude, HitUntil;
        internal static Vector2 SlashDirection, HitPoint;
        internal static int Blades = 20;
        internal static int Kills;
        internal static bool Flying, Boosting, LastHitRear;
        internal static bool Attached { get { return Left.Attached || Right.Attached; } }
        private static OdmHook lead;
        internal static OdmHook Lead { get { return lead!=null&&lead.Attached?lead:Left.Attached?Left:Right.Attached?Right:null; } }
        internal static Vector2 Anchor { get { return Lead==null?Vector2.zero:Lead.Point; } }
        internal static float RopeLength { get { return Lead==null?0:Lead.Length; } }
        internal static float Cooldown { get { return Mathf.Max(0, cooldown - Main.SimulationTime); } }
        internal static int HookCount { get { return (Left.Attached ? 1 : 0) + (Right.Attached ? 1 : 0); } }
        private static long scoutId;
        private static float cooldown, nextPossessionRefresh, orbitSign = 1, verticalSpeed;
        internal static float LaunchAt = -100, LandAt = -100, SlashAtTime = -100;
        internal static int SlashCombo;
        private static bool strikePending;
        private static TitanState strikeTarget;
        private static float strikeEnd;
        private static Vector2 lastFlightPosition, safeLanding;
        private static readonly MethodInfo AddPossession = AccessTools.Method(typeof(ControllableUnit), "addStatus");

        internal static bool OwnsMovement(Actor a)
        {
            // Keep native gravity/movement suppressed while mod simulation is
            // frozen by a menu or focus loss. Resuming must retain the same pose.
            return Main.Playing && Flying && a == Scout && a.id == scoutId && Titans.IsScout(a) && ControllableUnit.getControllableUnit() == a;
        }
        internal static float SpeedFor(Actor a) { return a == Scout && Flying ? Velocity.magnitude : 0; }
        internal static bool TryGetBlades(Actor actor, out int blades)
        {
            blades = Blades;
            return actor != null && actor.exists && actor == Scout && actor.id == scoutId &&
                ControllableUnit.getControllableUnit() == actor;
        }
        internal static void Suspend() { Boosting = false; }
        internal static void Reset()
        {
            // A windup interrupted by death, control transfer or a world reset
            // never reached its active frame, so return the reserved blade.
            if (strikePending && Scout != null && Scout.exists && Scout.id == scoutId) Blades = Mathf.Min(20, Blades + 1);
            SaveSupplies();
            if (Scout != null && Scout.exists && Scout.id == scoutId) Scout.position_height = 0;
            Left.Attached = Right.Attached = false;lead=null;
            Flying = Boosting = false; strikePending = false;strikeTarget=null;
            verticalSpeed=0;
            Velocity = Vector2.zero; Altitude = 0; Scout = null; scoutId = 0;
            nextPossessionRefresh = 0; HitUntil = 0;
            LaunchAt = LandAt = SlashAtTime = -100; cooldown = 0;
        }
        internal static void Release()
        {
            if (Attached && Scout != null) Sounds.Play(Cue.Release, Scout.current_position);
            Left.Attached = Right.Attached = false;lead=null;
        }

        internal static void Tick(float dt)
        {
            Actor controlled = ControllableUnit.getControllableUnit();
            if (WallCannons.ConsumesInput) { if(Scout!=null)Reset(); return; }
            if (TitanGrab.Owns(controlled)) { if(Scout!=null)Reset(); return; }
            if (!Titans.IsScout(controlled) || Shifters.Pending(controlled)) { if(Scout!=null)Reset(); return; }
            if (controlled != Scout || controlled.id != scoutId)
            {
                Reset(); Scout = controlled; scoutId = controlled.id;
                float gas; int blades;
                Titans.Data(Scout).get("aot_gas", out gas, Main.Options.GasCapacity);
                Titans.Data(Scout).get("aot_blades", out blades, 20);
                Titans.Data(Scout).get("aot_kills", out Kills, 0);
                Gas = Mathf.Clamp(gas, 0, Main.Options.GasCapacity); Blades = Mathf.Clamp(blades, 0, 20);
                lastFlightPosition = safeLanding = Scout.current_position;
            }
            if (Main.SimulationTime >= nextPossessionRefresh)
            {
                nextPossessionRefresh = Main.SimulationTime + 1;
                AddPossession.Invoke(null, new object[] { Scout });
                Scout.stopSleeping();
            }
            if (Flying && (Scout.current_position - lastFlightPosition).sqrMagnitude > 225) { Release(); Land(dt); }
            Validate(Left); Validate(Right);
            bool blocked=Main.PointerBlocked;
            if (!blocked)
            {
                Vector2 mouse = World.world.getMousePos();
                WorldTile tile = World.world.GetTile(Mathf.FloorToInt(mouse.x), Mathf.FloorToInt(mouse.y));
                if (Controls.Down(Controls.Hook))
                {
                    if (Attached) Release(); else FireAt(mouse, tile);
                }
                if (Controls.Down(Controls.Left))
                { if (Left.Attached) Left.Attached = false; else FireHook(Left, mouse, tile, -1); }
                if (Controls.Down(Controls.Right))
                { if (Right.Attached) Right.Attached = false; else FireHook(Right, mouse, tile, 1); }
                if (Controls.Down(Controls.Slash) && Main.SimulationTime >= cooldown)
                {
                    HookAim aim;
                    bool found=TryAim(mouse,out aim);
                    SlashAt(found?aim.Point:mouse,found?aim.Titan:null);
                }
                if (Controls.Down(Controls.Supply)) Refill();
            }
            // Release remains available as an emergency brake over HUD controls.
            if (Controls.Down(Controls.Release)) { Release(); Velocity *= 0.4f; }
            if (!Flying)
            {
                Altitude=Ramparts.Owns(Scout)?Walls.DeckElevation:0;
                Scout.position_height=Altitude;
                TryStrike(Main.SimulationTime);
                lastFlightPosition=safeLanding=Scout.current_position;
                SaveSupplies();return;
            }
            if(dt<=0){TryStrike(Main.SimulationTime);return;}
            Boosting = !blocked && Gas > 0 && Controls.Held(Controls.Boost);
            float side = blocked ? 0 : (Controls.Held(KeyCode.D) ? 1 : 0) - (Controls.Held(KeyCode.A) ? 1 : 0);
            float reel = blocked ? 0 : (Controls.Held(KeyCode.S) ? 1 : 0) - (Controls.Held(KeyCode.W) ? 1 : 0);
            float gasBurn=HumanRoles.GasBurn(Scout);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.012f));
            for (int i=0;i<steps&&Flying;i++)
            {
                Step(dt/steps,side,reel,gasBurn);
                Scout.position_height=Altitude;
                TryStrike(i==steps-1?Main.SimulationTime:Main.SimulationTime-dt+dt*(i+1)/steps);
            }
            Scout.position_height = Altitude;
            ActorMotion.Sync(Scout);
            if (Velocity.sqrMagnitude > 4) Facing = Vector2.Lerp(Facing, Velocity.normalized, Mathf.Clamp01(dt * 12)).normalized;
            if (Mathf.Abs(Facing.x) > 0.1f) ActorMotion.Flip(Scout,Facing.x>0);
            lastFlightPosition = Scout.current_position;
            SaveSupplies();
        }

        internal struct HookAim
        {
            internal TitanState Titan;
            internal Vector2 Point;
            internal float Height,Level,Lateral;
            internal WorldTile Tile;
            internal Vector2 Display { get { return Titan==null?Point:Point+Vector2.up*Height; } }
        }

        internal static bool TryAim(Vector2 mouse,out HookAim aim,WorldTile tile=null)
        {
            aim=new HookAim{Point=mouse};
            float score=float.MaxValue;
            foreach (TitanState s in Titans.Active)
            {
                if (!Titans.Valid(s) || !Titans.Hostile(s.Actor)) continue;
                Vector2 feet=s.Actor.current_position+Vector2.up*s.Actor.position_height;
                float dx=mouse.x-feet.x,dy=mouse.y-feet.y;
                if(Mathf.Abs(dx)>12f||dy<-.5f)continue;
                float width=Mathf.Max(.45f,Motions.ModelSize(s.Actor).x);
                float height=OdmGeometry.BodyHeight(s);
                if(dy>height+.5f)continue;
                float ratio=Mathf.Clamp01(dy/height);
                float level=OdmGeometry.HookLevel(ratio);
                float half=ratio>.86f?.24f:ratio<.31f?.25f:.34f;
                if(Mathf.Abs(dx)>width*half+.4f)continue;
                float x=Mathf.Clamp(dx/width,-half,half);
                Vector2 point=s.Actor.current_position+Vector2.right*(width*x);
                float h=s.Actor.position_height+height*level;
                float candidate=dx*dx+Mathf.Pow(Mathf.Max(0,Mathf.Abs(ratio-.5f)-.44f)*height,2);
                if(candidate>=score)continue;
                score=candidate;
                aim=new HookAim{Titan=s,Point=point,Height=h,Level=level,Lateral=x};
            }
            if(aim.Titan!=null)return true;
            if(tile==null)tile=World.world.GetTile(Mathf.FloorToInt(mouse.x),Mathf.FloorToInt(mouse.y));
            if(tile==null||tile.Type==null)return false;
            bool wall=Walls.Custom(tile);
            if(!wall&&tile.building==null&&!tile.Type.block&&!tile.Type.mountains)return false;
            aim.Tile=tile;aim.Point=tile.posV3;
            aim.Height=3.5f+OdmGeometry.BladeHeight(Scout,0);
            return true;
        }

        internal static bool InHookRange(HookAim aim)
        {
            if(Scout==null)return false;
            float vertical=aim.Titan==null?0:aim.Height-OdmGeometry.BladeHeight(Scout,Scout.position_height);
            float distance=(aim.Point-Scout.current_position).sqrMagnitude+vertical*vertical;
            return distance>=4&&distance<=Main.Options.HookRange*Main.Options.HookRange;
        }
        private static void SaveSupplies()
        {
            if (Scout == null || !Scout.exists || Scout.id != scoutId) return;
            ActorData data = Titans.Data(Scout);
            data.set("aot_gas", Gas); data.set("aot_blades", Blades);
        }
        private static void Validate(OdmHook hook)
        {
            if (!hook.Attached) return;
            if (hook.Actor != null)
            {
                TitanState s=Titans.StateOf(hook.Actor);
                if (s==null||!Titans.Valid(s)||!Titans.Hostile(hook.Actor)||hook.Actor.id!=hook.Id) { hook.Attached=false; return; }
                OdmGeometry.UpdateAnchor(hook,s);
            }
            else if (hook.Tile == null || World.world.GetTile(hook.Tile.x, hook.Tile.y) != hook.Tile ||
                (hook.Building != null ? !hook.Building.exists || !hook.Building.isAlive() || hook.Tile.building != hook.Building : !hook.Tile.Type.block && !hook.Tile.Type.mountains))
            { hook.Attached = false; return; }
            float vertical=hook.Actor==null?0:hook.Height-OdmGeometry.BladeHeight(Scout,Altitude);
            float limit=Main.Options.HookRange*1.5f;
            if((hook.Point-Scout.current_position).sqrMagnitude+vertical*vertical>limit*limit)hook.Attached=false;
        }
        internal static void FireAt(Vector2 mouse, WorldTile tile)
        {
            HookAim aim;
            if(!TryAim(mouse,out aim,tile)){Main.Notify("瞄准巨人、建筑或山地；普通地面不能挂索");return;}
            if(!FireHook(Left,aim,-1))return;
            FireHook(Right,aim,1);
            if (Left.Attached&&Right.Attached) Main.Notify("双索已锁定");
        }
        private static void FireHook(OdmHook hook, Vector2 mouse, WorldTile tile, int side)
        {
            HookAim aim;
            if(!TryAim(mouse,out aim,tile)){Main.Notify("瞄准巨人、建筑或山地；普通地面不能挂索");return;}
            FireHook(hook,aim,side);
        }

        private static bool FireHook(OdmHook hook,HookAim aim,int side)
        {
            if (Scout == null || Gas < 1) { Main.Notify("燃气不足，安全落地后按 " + Controls.Label(Controls.Supply) + " 补给"); return false; }
            if(!InHookRange(aim)){Main.Notify("锚点应在 2–" + Main.Options.HookRange + " 格内");return false;}
            TitanState chosen=aim.Titan;
            Vector2 point=aim.Point;
            float distance = Vector2.Distance(point, Scout.current_position);
            hook.Actor = chosen == null ? null : chosen.Actor; hook.Id = hook.Actor == null ? 0 : hook.Actor.id;
            hook.Tile=aim.Tile;hook.Building=hook.Tile==null?null:hook.Tile.building;
            hook.Point=point;hook.Height=aim.Height;hook.Level=aim.Level;hook.Lateral=aim.Lateral;
            hook.AutoReel=true;
            hook.Length=Mathf.Clamp(distance,MinRope,Main.Options.HookRange);
            hook.FiredAt = Main.SimulationTime; hook.Attached = true; Gas -= 1;
            lead=hook;
            Sounds.Play(Cue.Hook, Scout.current_position);
            if (!Flying)
            {
                float startHeight=Scout.position_height;
                Corps.Dismount(Scout);
                Ramparts.Leave(Scout, false);
                LaunchAt = Main.SimulationTime;
                Vector2 inward = (point - Scout.current_position).normalized;
                if(inward.sqrMagnitude<.001f)inward=Facing;
                orbitSign=side<0?1:-1;
                Velocity=inward*10+new Vector2(inward.y,-inward.x)*orbitSign*3;
                Altitude=Mathf.Max(startHeight,OdmGeometry.MinFlight);
                verticalSpeed=1.8f;
                Scout.position_height=Altitude;Scout.stopMovement();
            }
            Flying=true;lastFlightPosition=Scout.current_position;
            Main.LogInfo("AOT_HOOK " + (side < 0 ? "left" : "right") + " scout=" + Scout.id + " anchor=" + point+" height="+hook.Height.ToString("0.00"));
            return true;
        }

        private static void PrepareGuide(OdmHook guide,Vector2 position)
        {
            if(guide==lead)return;
            // A slack reserve line takes up from the current position.
            guide.Length=Mathf.Clamp(Vector2.Distance(position,guide.Point),MinRope,Main.Options.HookRange);
            lead=guide;
        }

        private static void Step(float dt,float side,float reel,float gasBurn)
        {
            Vector2 position = Scout.current_position;
            float agility = Levi.Agility(Scout);
            float response = Levi.Acceleration(Scout);
            OdmHook guide=Lead;
            if (guide!=null)
            {
                PrepareGuide(guide,position);
                Vector2 radial=position-guide.Point;
                float distance=radial.magnitude;
                Vector2 outward=distance>.01f?radial/distance:-Facing;
                if(outward.sqrMagnitude<.01f)outward=Vector2.down;
                Vector2 tangent=new Vector2(-outward.y,outward.x);
                if(reel!=0)guide.AutoReel=false;
                if(side!=0)orbitSign=side;
                float reelSpeed=reel*14*agility;
                if(guide.AutoReel)
                {
                    float floor=guide.Actor==null?MinRope:Mathf.Max(MinRope,Main.Options.NapeRange*.76f);
                    reelSpeed=guide.Length>floor?-Mathf.Min(10*agility,(guide.Length-floor)/dt):0;
                }
                guide.Length=Mathf.Clamp(guide.Length+reelSpeed*dt,MinRope,Main.Options.HookRange);
                // Apply tension as acceleration; never project the actor to a
                // new circle when changing anchors or shortening a line.
                float radialSpeed = Vector2.Dot(Velocity, outward);
                float stretch=distance-guide.Length;
                float targetRadialSpeed=Mathf.Clamp(-stretch*3.6f+Mathf.Min(0,reelSpeed)*.48f,-24,11);
                if(reel>0)targetRadialSpeed=Mathf.Max(targetRadialSpeed,Mathf.Min(9,(guide.Length-distance)*5));
                float tangentialSpeed = Vector2.Dot(Velocity, tangent);
                float swing=Mathf.Clamp01((guide.Length+9-distance)/9);
                float orbitSpeed=(Boosting?Mathf.Lerp(18,27,Mathf.InverseLerp(6,14,guide.Length)):
                    side!=0?16:13)*swing*orbitSign*agility;
                float curve=tangentialSpeed*tangentialSpeed/Mathf.Max(MinRope,distance);
                float radialForce=Mathf.Clamp((targetRadialSpeed-radialSpeed)*5-curve*swing,-85,68);
                float tangentForce=Mathf.Clamp((orbitSpeed-tangentialSpeed)*4*response,-46*response,46*response);
                Velocity+=Vector2.ClampMagnitude(outward*(radialForce*agility)+tangent*tangentForce,90*response)*dt;
                float lift=OdmGeometry.FlightHeight(Scout,guide.Height);
                WorldTile ahead=Ramparts.TileAt(position+Velocity*.22f);
                if(NeedsClearance(ahead))lift=Mathf.Max(lift,OdmTerrain.FireClearance+.12f);
                Altitude=Mathf.SmoothDamp(Altitude,lift,ref verticalSpeed,.27f,8,dt);
                Gas = Mathf.Max(0, Gas - (Main.Options.GasPerSecond + (Boosting ? Main.Options.BoostGasPerSecond : 0)) * gasBurn * dt);
                if (Gas <= 0) { Release(); Main.Notify("燃气耗尽，正在滑翔降落；远离巨人后补给"); }
            }
            else
            {
                Vector2 steering = new Vector2(side,-reel);
                Velocity += steering.normalized * (Boosting ? 45 : 16) * response * dt;
                Velocity *= Mathf.Exp(-(Boosting ? 0.25f : 1.1f) * dt);
                if (Boosting) Gas = Mathf.Max(0, Gas - Main.Options.BoostGasPerSecond * gasBurn * dt);
                verticalSpeed=Mathf.MoveTowards(verticalSpeed,-3.2f,9*dt);
                Altitude=Mathf.Max(0,Altitude+verticalSpeed*dt);
                if (Altitude <= 0.05f) { Land(dt); return; }
            }
            Velocity = Vector2.ClampMagnitude(Velocity, Main.Options.MaxSpeed * agility);
            Vector2 next = position + Velocity * dt;
            next.x = Mathf.Clamp(next.x, 0.1f, MapBox.width - 1.1f); next.y = Mathf.Clamp(next.y, 0.1f, MapBox.height - 1.1f);
            WorldTile destination = World.world.GetTile(Mathf.RoundToInt(next.x), Mathf.RoundToInt(next.y));
            // A low anchor can skim flat land, but a taut line still carries the
            // scout over ground hazards instead of forcing a mid-swing landing.
            if(Attached&&NeedsClearance(destination)&&Altitude<OdmTerrain.FireClearance)
            { Altitude=OdmTerrain.FireClearance;verticalSpeed=Mathf.Max(0,verticalSpeed); }
            if (!OdmTerrain.CanTraverse(destination, Flying, Altitude)) { Release(); Velocity = Vector2.zero; Land(dt); return; }
            if (Altitude < 1 && !Titans.Land(destination)) { Land(dt); return; }
            Scout.current_position = next;
            if (Titans.Land(destination) && !destination.isOnFire()) safeLanding = next;
        }
        private static bool NeedsClearance(WorldTile tile)
        { return tile!=null&&(!Titans.Land(tile)||tile.isOnFire()); }

        private static void Land(float dt)
        {
            WorldTile tile = World.world.GetTile(Mathf.RoundToInt(Scout.current_position.x), Mathf.RoundToInt(Scout.current_position.y));
            WorldTile deck = Ramparts.TileAt(Scout.current_position);
            if (Walls.Custom(deck))
            {
                LandAt=Main.SimulationTime; Flying=Boosting=false; Velocity=Vector2.zero;verticalSpeed=0;
                Left.Attached=Right.Attached=false;lead=null;Ramparts.Station(Scout,deck); Altitude=Walls.DeckElevation;
                return;
            }
            // Short safe correction only when descending onto a shoreline/solid tile.
            if (!Titans.Land(tile) || tile.isOnFire())
            {
                WorldTile nearest = null;
                for (int r = 1; r <= 8 && nearest == null; r++)
                    for (int x = -r; x <= r && nearest == null; x++)
                        for (int y = -r; y <= r; y++)
                        {
                            WorldTile test = World.world.GetTile(Mathf.RoundToInt(Scout.current_position.x) + x, Mathf.RoundToInt(Scout.current_position.y) + y);
                            if (Titans.Land(test) && !test.isOnFire()) { nearest = test; break; }
                        }
                if (nearest != null) Scout.current_position = new Vector2(nearest.x, nearest.y);
                else
                {
                    // Over open water keep a short glide to the last shore instead
                    // of teleporting across an entire lake.
                    Vector2 delta = safeLanding - Scout.current_position;
                    if (delta.sqrMagnitude > 0.0625f)
                    {
                        Scout.current_position += Vector2.ClampMagnitude(delta, 8 * dt);
                        Altitude=.5f;verticalSpeed=0;Velocity=delta.normalized*8;return;
                    }
                    Main.Notify("附近已无安全陆地：已结束滑翔，可重新挂钩或退出附身");
                }
            }
            LandAt = Main.SimulationTime;
            Flying = Boosting = false; Altitude = 0; Scout.position_height = 0; Velocity = Vector2.zero;
            verticalSpeed=0;Left.Attached=Right.Attached=false;lead=null;
        }
        internal static void SlashAt(Vector2 mouse,TitanState aimed=null)
        {
            if(Scout==null)return;
            if (Blades <= 0) { Main.Notify("刀刃耗尽，安全落地后按 " + Controls.Label(Controls.Supply) + " 补给"); return; }
            if (strikePending || Main.SimulationTime < cooldown) return;
            cooldown = Main.SimulationTime + 0.46f * Levi.Timing(Scout); Blades--;
            SlashCombo = SlashCombo == 1 ? 2 : 1;
            SlashAtTime = Main.SimulationTime;
            SlashDirection = (mouse - Scout.current_position).normalized;
            if(SlashDirection.sqrMagnitude<.01f)SlashDirection=Facing;
            strikeTarget=aimed??Titans.StateOf(Lead==null?null:Lead.Actor);
            strikeEnd=SlashAtTime+(Flying?.24f:.10f)*Levi.Timing(Scout);
            strikePending = true;
            Sounds.Play(Cue.Slash, Scout.current_position);
        }
        private static void TryStrike(float now)
        {
            if (!strikePending || Scout == null || !Scout.isAlive() ||
                now < SlashAtTime + .10f * Levi.Timing(Scout)) return;
            bool end=now>=strikeEnd;
            TitanState best=FindSlashTarget(!end);
            if(best==null&&!end)return;
            strikePending=false;strikeTarget=null;
            if(best==null){Main.Notify("斩击落空");return;}
            ResolveSlash(best);
        }

        private static TitanState FindSlashTarget(bool napeOnly)
        {
            if(strikeTarget!=null)return CanSlash(strikeTarget,napeOnly)?strikeTarget:null;
            TitanState best=null;float score=float.MaxValue;
            foreach (TitanState s in Titans.Active)
            {
                if(!CanSlash(s,napeOnly))continue;
                float candidate=(s.Actor.current_position-Scout.current_position).sqrMagnitude;
                if(candidate<score){score=candidate;best=s;}
            }
            return best;
        }

        private static bool CanSlash(TitanState s,bool napeOnly)
        {
            if(!Titans.Valid(s)||!Titans.Hostile(s.Actor)||!s.Actor.hasHealth())return false;
            Vector2 delta=s.Actor.current_position-Scout.current_position;
            float range=Main.Options.NapeRange;
            if(delta.sqrMagnitude>range*range||
                s!=strikeTarget&&delta.sqrMagnitude>=1&&Vector2.Dot(SlashDirection,delta.normalized)<.15f)return false;
            return napeOnly?Titans.AtNape(s,Scout):OdmGeometry.InBodyHeight(s,Scout)&&
                Titans.ClearStrike(Scout.current_position,s.Actor.current_position);
        }

        private static void ResolveSlash(TitanState best)
        {
            Vector2 aim=best.Actor.current_position-Scout.current_position;
            if(aim.sqrMagnitude>.01f)SlashDirection=aim.normalized;
            LastHitRear=Titans.AtNape(best,Scout);HitPoint=LastHitRear?OdmGeometry.NapePoint(best):Motions.BodyPoint(best.Actor);
            HitUntil = Main.SimulationTime + 0.4f;
            int before = best.Actor.getHealth();
            Titans.Strike(Scout, best, Velocity.magnitude);
            Main.LogInfo("AOT_SLASH scout=" + Scout.id + " titan=" + best.Id + " rear=" + LastHitRear + " speed=" + Velocity.magnitude + " damage=" + (before - best.Actor.getHealth()));
            if (!best.Actor.hasHealth())
            {
                Kills++; Titans.Data(Scout).set("aot_kills", Kills);
                if (LastHitRear) { Gas = Mathf.Min(Main.Options.GasCapacity, Gas + 8); Blades = Mathf.Min(20, Blades + 1); }
                Main.Notify((LastHitRear?"讨伐成功！后颈斩击":"讨伐成功！")+" · 累计 " + Kills + " 体");
            }
        }
        internal static void Refill()
        {
            if (Events.Enabled && !Titans.PracticeActive)
            {
                if (!Events.Resupply(true)) Main.Notify("请回绿色营地安全落地补给；营地14格内须无巨人且有剩余补给。");
                return;
            }
            if (Scout == null || Flying || !Titans.Land(Scout.current_tile)) { Main.Notify("请先松索落地再补给"); return; }
            foreach (TitanState s in Titans.Active)
                if (Titans.Valid(s) && Titans.Hostile(s.Actor) && Vector2.Distance(s.Actor.current_position, Scout.current_position) < 15)
                { Main.Notify("巨人太近：离开 15 格后按 " + Controls.Label(Controls.Supply) + " 补给"); return; }
            Gas = Main.Options.GasCapacity; Blades = 20; SaveSupplies(); Main.Notify("燃气和替换刀刃已补满");
        }
    }
}
