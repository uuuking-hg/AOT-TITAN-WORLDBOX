using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    internal static class Ramparts
    {
        private const float PatrolRetry = 1.5f;
        private const float PatrolStallLimit = 6f;
        private sealed class Post
        {
            internal Actor Actor;
            internal long Id;
            internal Vector2 Position;
            internal readonly List<WorldTile> Route = new List<WorldTile>();
            internal int PatrolDirection, NextStep;
            internal bool SectorRoute;
            internal float SectorAngle, SectorHalfWidth;
            internal float RescanAt;
            internal float StalledSince = -1;
            // Until this time the post keeps a sector chosen after a stall
            // instead of snapping back to the assigned one.
            internal float RepickedUntil;
        }
        private static readonly Dictionary<long, Post> Posts = new Dictionary<long, Post>();
        private static readonly List<long> ExpiredPosts = new List<long>();
        private static float nextDiscovery;
        internal static int Count { get { return Posts.Count; } }
        internal static WorldTile TileAt(Vector2 p) { return World.world.GetTile(Mathf.FloorToInt(p.x), Mathf.FloorToInt(p.y)); }
        internal static bool Owns(Actor a)
        { Post p; return a != null && a.exists && a.isAlive() && Posts.TryGetValue(a.id, out p) && p.Actor == a; }
        internal static bool Station(Actor actor, WorldTile tile)
        {
            if (!Titans.IsScout(actor) || !Walls.Custom(tile) || tile.isOnFire()) return false;
            if (TitanGrab.Owns(actor)) return false;
            if (Grapple.OwnsMovement(actor) || Corps.OwnsMovement(actor)) return false;
            Corps.Dismount(actor);
            Posts[actor.id] = new Post
            {
                Actor = actor, Id = actor.id, Position = tile.posV3,
                PatrolDirection = (actor.id & 1) == 0 ? 1 : -1
            };
            Titans.Data(actor).set("aot_wall_post", 1);
            actor.current_position = tile.posV3; actor.position_height = Walls.DeckElevation;
            actor.stopMovement(); actor.clearAttackTarget(); Sync(actor);
            Main.LogInfo("AOT_WALL_POST soldier=" + actor.id + " ring=" + Walls.RingOf(tile) +
                " tile=" + tile.x + "," + tile.y);
            return true;
        }
        internal static void Leave(Actor actor, bool land, WorldTile landing = null)
        {
            if (actor == null || !Posts.Remove(actor.id)) return;
            Titans.Data(actor).set("aot_wall_post", 0); actor.position_height = 0;
            if (land)
            {
                WorldTile safe = landing ?? Events.SafeNear(actor.current_position, 12);
                if (safe != null) actor.current_position = safe.posV3;
            }
            Sync(actor);
        }
        internal static void Clear()
        {
            foreach (Post p in Posts.Values)
                if (p.Actor.exists && p.Actor.id == p.Id) p.Actor.position_height = 0;
            Posts.Clear(); LeaveAfter.Clear(); nextDiscovery = 0;
        }
        internal static void Sync(Actor a)
        { ActorMotion.Sync(a); }
        internal static bool Walk(Actor actor, Vector2 delta)
        {
            Post post; if (!Posts.TryGetValue(actor.id, out post)) return false;
            int steps = Mathf.Max(1, Mathf.CeilToInt(delta.magnitude / 0.2f));
            bool moved = false;
            for (int i=0;i<steps;i++)
            {
                Vector2 next = post.Position + delta / steps;
                if (!WallPatrolRoute.Walkable(TileAt(next), Walls.RingOf(TileAt(post.Position)))) break;
                post.Position = next; moved = true;
            }
            actor.current_position = post.Position; actor.position_height = Walls.DeckElevation; Sync(actor);
            return moved;
        }
        internal static void Patrol(Actor actor, float dt)
        {
            if (dt <= 0 || !Posts.TryGetValue(actor.id, out Post post) || post.Actor != actor) return;
            WorldTile current = TileAt(post.Position);
            int ring = Walls.RingOf(current);
            if (!WallPatrolRoute.Walkable(current, ring))
            {
                Leave(actor, true);
                return;
            }
            Corps.Member member = Corps.StateOf(actor);
            bool assigned = CorpsOrders.PatrolSector(member, out float angle, out float halfWidth);
            Vector2 center = CorpsOrders.PatrolWallCenter(actor, current);
            Vector2 radial = (Vector2)current.posV3 - center;
            // A sector re-picked after a stall is honoured for a while, even
            // though it no longer matches the angle PatrolSector handed out.
            // Without this the fresh route was thrown away on the very next
            // tick and the trooper went straight back to the corner that had
            // already stalled him.
            bool repicked = post.RepickedUntil > Main.SimulationTime;
            if (post.SectorRoute != assigned || (assigned && !repicked && SectorMoved(post, radial, angle, halfWidth)))
            {
                post.SectorRoute = assigned;
                post.SectorAngle = angle;
                post.SectorHalfWidth = halfWidth;
                post.Route.Clear();
                post.NextStep = 0;
                post.RescanAt = 0;
                post.StalledSince = -1;
            }
            // Follow the same boundaries used to plan the current route.
            angle = post.SectorAngle;
            halfWidth = post.SectorHalfWidth;

            if (post.NextStep < post.Route.Count &&
                !WallPatrolRoute.Walkable(post.Route[post.NextStep], ring))
            {
                post.Route.Clear();
                post.NextStep = 0;
            }

            if (post.NextStep >= post.Route.Count)
            {
                if (Main.SimulationTime < post.RescanAt) return;
                post.NextStep = 0;
                float delta = assigned ? WallPatrolRoute.AngleTo(radial, angle) : 0;
                bool deploying = assigned && !WallPatrolRoute.InSector(radial, delta, halfWidth);
                int direction = deploying ? (delta > 0 ? 1 : -1) : post.PatrolDirection;
                float? limit = assigned ? (float?)(deploying ? angle : angle + direction * halfWidth) : null;
                if (!WallPatrolRoute.Plan(current, center, direction, post.Route, limit, requireProgress: deploying))
                {
                    if (deploying)
                    {
                        WorldTile landing = CorpsOrders.MovePastPatrolGap(member, current);
                        if (landing != null) Leave(actor, true, landing);
                        else RetryPatrol(post, member, current);
                        return;
                    }
                    post.PatrolDirection = -direction;
                    limit = assigned ? (float?)(angle - direction * halfWidth) : null;
                    if (!WallPatrolRoute.Plan(current, center, post.PatrolDirection, post.Route, limit))
                    {
                        RetryPatrol(post, member, current);
                        return;
                    }
                }
            }

            Vector2 goal = post.Route[post.NextStep].posV3;
            if ((post.Position - goal).sqrMagnitude < .0001f)
            {
                post.NextStep++;
                // Walked the whole route: ask for a fresh one next tick rather
                // than clamping the index, which would park the trooper on the
                // last waypoint forever.
                if (post.NextStep >= post.Route.Count)
                {
                    post.Route.Clear(); post.NextStep = 0; post.RescanAt = 0;
                    // A completed patrol is real work even without contact.
                    // Without it a trooper that never meets a titan could serve
                    // the whole campaign and stay a recruit.
                    Veterans.Award(actor, 5);
                }
                return;
            }
            Vector2 destination = Vector2.MoveTowards(post.Position, goal, 3.2f * dt);
            if (!Walk(actor, destination - post.Position))
            {
                post.Route.Clear();
                post.NextStep = 0;
                RetryPatrol(post, member, current);
                return;
            }
            post.StalledSince = -1;
            if ((post.Position - goal).sqrMagnitude < .0001f)
            {
                post.NextStep++;
                if (post.Route.Count > 0 && post.NextStep >= post.Route.Count)
                { post.Route.Clear(); post.NextStep = 0; post.RescanAt = 0; }
            }
        }

        private static bool SectorMoved(Post post, Vector2 radial, float angle, float halfWidth)
        {
            if (post.SectorAngle == angle && post.SectorHalfWidth == halfWidth) return false;
            var oldHeading = new Vector2(Mathf.Cos(post.SectorAngle), Mathf.Sin(post.SectorAngle));
            float change = Mathf.Abs(WallPatrolRoute.AngleTo(oldHeading, angle)) +
                Mathf.Abs(halfWidth - post.SectorHalfWidth);
            return change * Mathf.Max(1, radial.magnitude) >= 1f;
        }

        private static void RetryPatrol(Post post, Corps.Member member, WorldTile current)
        {
            float now = Main.SimulationTime;
            if (post.StalledSince < 0) post.StalledSince = now;
            else if (now - post.StalledSince >= PatrolStallLimit)
            {
                post.StalledSince = now;
                // First try to keep the man on the wall. Relocating used to be
                // the first resort, and it does not walk the trooper: it rewrites
                // his position, so a blocked patrol made him vanish from the
                // parapet and reappear down in the city. A fresh sector on the
                // same wall is the cheap fix; leaving the wall is the last one.
                if (RepickSector(post, member)) { post.RescanAt = now + PatrolRetry; return; }
                WorldTile landing = CorpsOrders.RelocateStalledPatrol(member, current);
                if (landing != null) { Leave(post.Actor, true, landing); return; }
            }
            post.RescanAt = now + PatrolRetry;
        }

        /// <summary>
        /// Give a stalled wall trooper a different stretch of the same wall.
        ///
        /// The failure that stalls a patrol is usually one awkward corner, so
        /// shifting the sector by a few steps of arc finds walkable ground
        /// without ever taking the man off duty.
        /// </summary>
        private static bool RepickSector(Post post, Corps.Member member)
        {
            if (member == null || post.Actor == null) return false;
            Walls.Wall wall = CorpsOrders.WallOf(member);
            if (wall == null) return false;
            Vector2 center = new Vector2(wall.CenterX + .5f, wall.CenterY + .5f);
            WorldTile from = post.Actor.current_tile;
            if (from == null) from = WallTile(post.Actor.current_position);
            if (from == null || !Walls.Custom(from)) return false;
            for (int step = 1; step <= 5; step++)
            {
                float shift = step * .20f * post.PatrolDirection;
                float angle = post.SectorAngle + shift;
                var route = new List<WorldTile>();
                if (!WallPatrolRoute.Plan(from, center, post.PatrolDirection, route,
                    angle + post.SectorHalfWidth * post.PatrolDirection)) continue;
                if (route.Count == 0) continue;
                post.SectorAngle = angle;
                post.NextStep = 0;
                post.Route.Clear();
                post.Route.AddRange(route);
                post.StalledSince = -1;
                post.RepickedUntil = Main.SimulationTime + 30f;
                return true;
            }
            return false;
        }

        private static WorldTile WallTile(Vector2 position) =>
            World.world.GetTile(Mathf.FloorToInt(position.x), Mathf.FloorToInt(position.y));

        internal static void Tick(float dt)
        {
            if (Main.SimulationTime >= nextDiscovery)
            {
                nextDiscovery = Main.SimulationTime + 1;
                foreach (Actor a in World.world.units)
                {
                    if (!Titans.IsScout(a) || Owns(a)) continue;
                    int saved; Titans.Data(a).get("aot_wall_post", out saved, 0);
                    if (saved == 1) Station(a, TileAt(a.current_position));
                }
            }
            ExpiredPosts.Clear(); LeaveAfter.Clear();
            foreach (Post p in Posts.Values)
            {
                Actor a=p.Actor;
                if (!a.exists || a.id != p.Id || !a.isAlive()) { ExpiredPosts.Add(p.Id); continue; }
                if (!Walls.Custom(TileAt(p.Position))) { LeaveAfter.Add(a); continue; }
                a.stopMovement(); a.clearAttackTarget(); a.current_position=p.Position; a.position_height=Walls.DeckElevation;
                if (ControllableUnit.isControllingUnit(a) && !Main.PointerBlocked)
                {
                    Vector2 move=new Vector2((Controls.Held(KeyCode.D)?1:0)-(Controls.Held(KeyCode.A)?1:0),
                        (Controls.Held(KeyCode.W)?1:0)-(Controls.Held(KeyCode.S)?1:0));
                    if(move.sqrMagnitude>0&&dt>0)
                    {
                        p.Route.Clear(); p.NextStep = 0;
                        Walk(a,move.normalized*5*dt); continue;
                    }
                }
                Sync(a);
            }
            foreach(long id in ExpiredPosts) Posts.Remove(id);
            foreach(Actor a in LeaveAfter) Leave(a,true);
            LeaveAfter.Clear();
        }
        private static readonly List<Actor> LeaveAfter = new List<Actor>();
        internal static int Deploy(int count)
        {
            if (Campaign.Enabled)
            {
                int ordered = 0;
                foreach (Corps.Member member in Corps.Squad)
                {
                    if (!CorpsOrders.Autonomous(member, ControllableUnit.getControllableUnit()) ||
                        HumanRoles.Of(member.Actor) != 1) continue;
                    member.NextOrderCheck = member.NextPostCheck = 0;
                    ordered++;
                }
                Main.Notify(ordered == 0 ? "还没有驻屯兵报到。" : "已命令驻屯兵前往各自的城墙。");
                return ordered;
            }

            if (Walls.Built.Count==0) return 0;
            Walls.Wall outer=Walls.Built[0]; foreach(var w in Walls.Built) if(w.Half>outer.Half)outer=w;
            var tiles=new List<WorldTile>();
            foreach(TopTileType type in AssetManager.top_tiles.list)
                if(type.id.StartsWith("aot_wall_"))
                    foreach(WorldTile tile in type.getCurrentTiles())
                        if(Vector2.Distance(tile.posV3,new Vector2(outer.CenterX,outer.CenterY))>outer.Radius-3)tiles.Add(tile);
            tiles.Sort((a,b)=>a.x==b.x?a.y.CompareTo(b.y):a.x.CompareTo(b.x));
            int placed=0;
            for(int i=0;i<count && tiles.Count>0 && Corps.Alive<Corps.MaxSquad;i++)
            {
                WorldTile tile=WallCannons.DeploymentTile(i)??tiles[(i*tiles.Count/count+tiles.Count/8)%tiles.Count];
                bool occupied=false;foreach(Post p in Posts.Values)if(Vector2.Distance(p.Position,tile.posV3)<2)occupied=true;
                if(occupied)continue;
                WorldTile spawn=Events.SafeNear(tile.posV3,8);if(spawn==null)continue;
                Actor a=Corps.Recruit(spawn,true);if(a==null)continue;
                Titans.Data(a).set("aot_human_role",1);Titans.Refresh(a);a.setHealth(a.getMaxHealth());a.setName("驻屯兵",false);
                if(Station(a,tile))placed++;
            }
            Main.Notify("墙顶驻军："+placed+"名；附身后 WASD 沿墙走，J 起飞，面板可下墙");
            return placed;
        }
        internal static void TogglePlayer()
        {
            Actor a=ControllableUnit.getControllableUnit();if(!Titans.IsScout(a))return;
            if(WallCannons.Owns(a)){WallCannons.Leave(a,true);return;}
            if(Owns(a)){Leave(a,true);return;}
            if(Grapple.Flying)return;
            WorldTile best=null;float distance=8*8;
            for(int x=-8;x<=8;x++)for(int y=-8;y<=8;y++)
            {
                WorldTile t=World.world.GetTile(Mathf.FloorToInt(a.current_position.x)+x,Mathf.FloorToInt(a.current_position.y)+y);
                if(!Walls.Custom(t))continue;float d=((Vector2)t.posV3-a.current_position).sqrMagnitude;
                if(d<distance){best=t;distance=d;}
            }
            if(best!=null)Station(a,best);else Main.Notify("靠近城墙 8 格内可登墙；也可附身墙顶驻军");
        }
    }
}
