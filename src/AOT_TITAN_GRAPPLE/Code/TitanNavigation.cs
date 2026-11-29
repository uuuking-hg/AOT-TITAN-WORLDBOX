using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    // Bounded ground navigation: normal titans must use real gaps in masonry.
    // The controller still owns collision and movement; this only picks a heading.
    internal static class TitanNavigation
    {
        // A siege wave plus the wilderness wanderers plus everyone chasing a
        // scout easily exceeds eight cached routes, and eviction happened while
        // another titan was asking for its own path. Twenty-four entries hold a
        // full wave; the frame budget allows a few searches per frame so a whole
        // group can path in the same frame instead of only one of them.
        //
        // The node ceiling is much higher now because a timed budget below bounds
        // the real cost: reaching a distant target across a winding wall used to
        // hit the ceiling and give up half way, which is what left titans pressed
        // against masonry. Time, not node count, is the honest limit.
        internal const int MaxNodes = 60000, MaxRoutes = 24, MaxWaypoints = 1024;
        private const int SearchesPerFrame = 4;
        private static int searchFrame = -1, searchesThisFrame;
        // Wall-clock budget for pathfinding in one frame. Beyond it the remaining
        // titans fall back to a straight line this frame and try again next.
        private const float SearchBudgetMs = 2f;
        private static float searchMsThisFrame;

        /// <summary>
        /// A path shared by goal, not by titan. A whole pack chasing the same
        /// scout was running the identical search dozens of times per second;
        /// the route only depends on where it starts and where it is going.
        /// </summary>
        private sealed class SharedRoute
        {
            internal bool CanCrossFire;
            internal Vector2 Goal;
            internal List<Vector2> Points;
            internal float ComputedAt, UsedAt;
        }
        private static readonly Dictionary<long, SharedRoute> Shared = new Dictionary<long, SharedRoute>();
        private const int MaxShared = 32;
        private const float SharedLifetime = 6f;
        private const float SharedGoalTolerance = 6f;
        private sealed class Route
        {
            internal Actor Actor;
            internal bool CanCrossFire;
            internal Vector2 Target;
            internal List<Vector2> Points;
            internal int Next;
            internal float RetryAt, UsedAt;
        }
        private sealed class Node
        {
            internal int Key, Parent;
            internal float Cost;
            internal bool Closed;
        }
        private struct Entry
        {
            internal int Key;
            internal float Score, Cost;
            internal Entry(int key,float score,float cost){Key=key;Score=score;Cost=cost;}
        }
        private static readonly Dictionary<long,Route> Routes = new Dictionary<long,Route>();
        private static readonly int[] DX={1,0,-1,0,1,-1,-1,1};
        private static readonly int[] DY={0,1,0,-1,1,1,-1,-1};
        private static MapBox world;
        private static WorldTile worldAnchor;

        internal static void Clear()
        {Routes.Clear();Shared.Clear();searchFrame=-1;searchesThisFrame=0;searchMsThisFrame=0;world=null;worldAnchor=null;}

        private static WorldTile Tile(int x,int y)
        {return x<0 || y<0 || x>=MapBox.width || y>=MapBox.height?null:World.world.GetTile(x,y);}
        private static bool Open(int x, int y, bool canCrossFire)
        { return Titans.WalkableGround(Tile(x, y), canCrossFire); }
        private static Vector2 Center(int x,int y){return new Vector2(x+0.5f,y+0.5f);}
        private static bool Stand(Vector2 p, bool canCrossFire)
        {
            for(int x=Mathf.FloorToInt(p.x-0.2f);x<=Mathf.FloorToInt(p.x+0.2f);x++)
                for(int y=Mathf.FloorToInt(p.y-0.2f);y<=Mathf.FloorToInt(p.y+0.2f);y++)
                    if (!Open(x, y, canCrossFire)) return false;
            return true;
        }
        private static bool ClearLine(Vector2 from, Vector2 to, bool canCrossFire)
        {
            if (Vector2.Distance(from, to) > 500 || !Stand(from, canCrossFire) || !Stand(to, canCrossFire)) return false;
            // Trace all four foot corners exactly across the tile grid. Point
            // samples can miss the tiny blocked interval when a smoothed path
            // clips a wall corner, then invalidate that path on the next tick.
            for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)
            {
                Vector2 offset=new Vector2(x*0.2f,y*0.2f);
                if (!Trace(from + offset, to + offset, canCrossFire)) return false;
            }
            return true;
        }
        private static bool Trace(Vector2 from, Vector2 to, bool canCrossFire)
        {
            int x=Mathf.FloorToInt(from.x),y=Mathf.FloorToInt(from.y);
            int endX=Mathf.FloorToInt(to.x),endY=Mathf.FloorToInt(to.y);
            float dx=to.x-from.x,dy=to.y-from.y;
            int stepX=dx>0?1:-1,stepY=dy>0?1:-1;
            float deltaX=dx==0?float.PositiveInfinity:1/System.Math.Abs(dx);
            float deltaY=dy==0?float.PositiveInfinity:1/System.Math.Abs(dy);
            float nextX=dx==0?float.PositiveInfinity:((stepX>0?x+1:x)-from.x)/dx;
            float nextY=dy==0?float.PositiveInfinity:((stepY>0?y+1:y)-from.y)/dy;
            for(int budget=0;budget<2004;budget++)
            {
                if (!Open(x, y, canCrossFire)) return false;
                if(x==endX && y==endY)return true;
                if(nextX<nextY){x+=stepX;nextX+=deltaX;}
                else if(nextY<nextX){y+=stepY;nextY+=deltaY;}
                else
                {
                    if (!Open(x + stepX, y, canCrossFire) || !Open(x, y + stepY, canCrossFire)) return false;
                    x+=stepX;y+=stepY;nextX+=deltaX;nextY+=deltaY;
                }
            }
            return false;
        }

        private static bool GroundGoal(Vector2 target, Vector2 from, bool canCrossFire, out int gx, out int gy)
        {
            int tx=Mathf.FloorToInt(target.x),ty=Mathf.FloorToInt(target.y);
            gx=tx;gy=ty;
            if (Open(tx, ty, canCrossFire)) return true;
            // A wall-top defender is a useful target, but the titan needs a
            // reachable point beside the deck rather than a blocked wall cell.
            for(int r=1;r<=8;r++)
            {
                float score=float.MaxValue;bool found=false;
                for(int dx=-r;dx<=r;dx++)for(int dy=-r;dy<=r;dy++)
                {
                    if(Mathf.Abs(dx)!=r && Mathf.Abs(dy)!=r)continue;
                    int x = tx + dx, y = ty + dy;
                    if (!Open(x, y, canCrossFire)) continue;
                    float candidate=(Center(x,y)-from).sqrMagnitude;
                    if(candidate<score){score=candidate;gx=x;gy=y;found=true;}
                }
                if(found)return true;
            }
            return false;
        }

        internal static Vector2 DesiredDirection(TitanState state,Vector2 target)
        {
            Vector2 from=state.Actor.current_position,original=(target-from).normalized;
            bool canCrossFire = Shifters.IsForm(state.Actor);
            WorldTile anchor=Tile(0,0);
            if(world!=World.world || worldAnchor!=anchor)
            {Clear();world=World.world;worldAnchor=anchor;}
            int gx,gy;
            if (!GroundGoal(target, from, canCrossFire, out gx, out gy)) return original;
            Vector2 goal=Center(gx,gy);
            if (ClearLine(from, goal, canCrossFire)) return (goal-from).sqrMagnitude<0.04f?original:(goal-from).normalized;
            float now=Main.SimulationTime;
            Route route;
            if (Routes.TryGetValue(state.Id, out route) && (route.Actor != state.Actor || route.CanCrossFire != canCrossFire))
            {Routes.Remove(state.Id);route=null;}
            if(route!=null)
            {
                route.UsedAt=now;
                bool moved=(route.Target-goal).sqrMagnitude>36;
                // A failed search is never repeated for every simulation tick.
                if(route.Points==null && now<route.RetryAt)return original;
                if(route.Points!=null && (!moved || now<route.RetryAt))
                {
                    // Do not cut a corner merely because its centre is near.
                    // A one-cell breach needs the next leg to be clear from the
                    // actor's actual position before advancing the waypoint.
                    while(route.Next<route.Points.Count && (route.Points[route.Next]-from).sqrMagnitude<0.3f*0.3f &&
                        (route.Next==route.Points.Count-1 || ClearLine(from, route.Points[route.Next+1], canCrossFire)))route.Next++;
                    if(route.Next<route.Points.Count)
                    {
                        Vector2 next=route.Points[route.Next];
                        if (ClearLine(from, next, canCrossFire))
                        {
                            // Smooth only short, proven-clear segments. This
                            // preserves the turn around a three-tile wall edge.
                            int look=Mathf.Min(route.Points.Count-1,route.Next+6);
                            while (look > route.Next && !ClearLine(from, route.Points[look], canCrossFire)) look--;
                            route.Next=look;return (route.Points[look]-from).normalized;
                        }
                        route.Points=null;route.RetryAt=now;
                    }
                    else if(now<route.RetryAt)return original;
                }
            }
            if(route==null)
            {
                if(Routes.Count>=MaxRoutes)
                {
                    long oldest=0;float used=float.MaxValue;
                    foreach(var entry in Routes)if(entry.Value.UsedAt<used){oldest=entry.Key;used=entry.Value.UsedAt;}
                    Routes.Remove(oldest);
                }
                Routes[state.Id] = route = new Route { Actor = state.Actor, CanCrossFire = canCrossFire };
            }
            route.Target=goal;route.UsedAt=now;route.RetryAt=now+2;route.Next=0;
            route.Points = SharedPath(from, gx, gy, canCrossFire);
            if(route.Points==null || route.Points.Count==0)return original;
            // The shared path was traced from another titan's position, so join it
            // at the nearest point this one can see. Taking the first visible point
            // outright could skip a necessary turn and send the titan through the
            // wall the path was routed around; the nearest visible point keeps it
            // on the same side of the obstacle as the original.
            int first = -1;
            float bestGap = float.MaxValue;
            for (int i = 0; i < route.Points.Count; i++)
            {
                if (!ClearLine(from, route.Points[i], canCrossFire)) continue;
                float gap = (route.Points[i] - from).sqrMagnitude;
                if (gap >= bestGap) continue;
                bestGap = gap; first = i;
            }
            if (first < 0) return original;
            route.Next = first;
            return (route.Points[first]-from).normalized;
        }

        /// <summary>
        /// Path shared by goal rather than by titan.
        ///
        /// A pack chasing one scout all sit within a few tiles of each other and
        /// ask for exactly the same route; each one ran a full search of its own,
        /// dozens of times a second. Sharing the result by rounded goal keeps the
        /// individual behaviour identical while collapsing that work to one search
        /// per goal.
        /// </summary>
        private static List<Vector2> SharedPath(Vector2 from, int gx, int gy, bool canCrossFire)
        {
            float now = Main.SimulationTime;
            // Round the goal so nearby titans aiming at the same spot share an
            // entry, and fold the side of the wall into the key.
            int qx = gx >> 2, qy = gy >> 2;
            long key = ((long)qx << 32) ^ (uint)(qy * 4 + (canCrossFire ? 2 : 0) + 1);
            SharedRoute shared;
            if (Shared.TryGetValue(key, out shared) && shared != null &&
                shared.CanCrossFire == canCrossFire &&
                (shared.Goal - Center(gx, gy)).sqrMagnitude <= SharedGoalTolerance * SharedGoalTolerance &&
                now - shared.ComputedAt <= SharedLifetime)
            {
                shared.UsedAt = now;
                return shared.Points;
            }
            if (searchFrame != Time.frameCount) { searchFrame = Time.frameCount; searchesThisFrame = 0; searchMsThisFrame = 0; }
            if (searchesThisFrame >= SearchesPerFrame || searchMsThisFrame >= SearchBudgetMs) return null;
            searchesThisFrame++;
            float startedAt = Time.realtimeSinceStartup;
            var points = Search(from, gx, gy, canCrossFire, startedAt, SearchBudgetMs - searchMsThisFrame);
            searchMsThisFrame += (Time.realtimeSinceStartup - startedAt) * 1000f;
            // Only share complete routes. A truncated search or dead end may
            // work differently for another titan approaching from elsewhere.
            if (points == null || points[points.Count - 1] != Center(gx, gy)) return points;
            if (Shared.Count >= MaxShared && !Shared.ContainsKey(key))
            {
                long oldest = 0; float used = float.MaxValue;
                foreach (var entry in Shared)
                    if (entry.Value.UsedAt < used) { oldest = entry.Key; used = entry.Value.UsedAt; }
                Shared.Remove(oldest);
            }
            if (shared == null) Shared[key] = shared = new SharedRoute();
            shared.CanCrossFire = canCrossFire;
            shared.Goal = Center(gx, gy);
            shared.Points = points;
            shared.ComputedAt = now;
            shared.UsedAt = now;
            return points;
        }

        private static float Heuristic(int x,int y,int gx,int gy)
        {
            int dx=Mathf.Abs(x-gx),dy=Mathf.Abs(y-gy);
            return Mathf.Max(dx,dy)+(1.414214f-1)*Mathf.Min(dx,dy);
        }
        // Search scratch space, reused between searches. Allocating a dictionary
        // and a node object per expanded cell for every search, dozens of times a
        // second, was pure garbage: the collector ran constantly during a siege.
        private static readonly Dictionary<int, Node> SearchNodes = new Dictionary<int, Node>(4096);
        private static readonly List<Entry> SearchHeap = new List<Entry>(1024);
        private static readonly List<Node> NodePool = new List<Node>(4096);

        private static void ResetSearchScratch()
        {
            SearchNodes.Clear();
            SearchHeap.Clear();
            NodePool.Clear();
        }

        private static Node TakeNode()
        {
            if (NodePool.Count > 0)
            {
                Node reused = NodePool[NodePool.Count - 1];
                NodePool.RemoveAt(NodePool.Count - 1);
                reused.Key = 0; reused.Parent = -1; reused.Cost = 0; reused.Closed = false;
                return reused;
            }
            return new Node { Parent = -1 };
        }

        private static List<Vector2> Search(Vector2 from, int gx, int gy, bool canCrossFire,
            float startedAt, float budgetMs)
        {
            int width=MapBox.width,sx=Mathf.FloorToInt(from.x),sy=Mathf.FloorToInt(from.y);
            if (!Open(sx, sy, canCrossFire)) return null;
            int start=sy*width+sx,goal=gy*width+gx,best=start;
            float bestH=Heuristic(sx,sy,gx,gy),startH=bestH;
            ResetSearchScratch();
            Dictionary<int, Node> nodes = SearchNodes;
            List<Entry> heap = SearchHeap;
            Node first = TakeNode();
            first.Key = start; first.Parent = -1; first.Cost = 0;
            nodes[start]=first;
            Push(heap,new Entry(start,bestH,0));
            int expanded=0;
            while(heap.Count>0 && expanded<MaxNodes)
            {
                // Stop on time, not on an arbitrary node count. The best partial
                // route found so far is still returned, so a titan walks as far as
                // it could get rather than standing still.
                if (expanded > 0 && (expanded & 255) == 0 &&
                    (Time.realtimeSinceStartup - startedAt) * 1000f >= budgetMs) break;
                Entry entry=Pop(heap);Node current=nodes[entry.Key];
                if(current.Closed || entry.Cost>current.Cost+0.001f)continue;
                current.Closed=true;expanded++;
                int x=current.Key%width,y=current.Key/width;
                float h=Heuristic(x,y,gx,gy);
                if(h<bestH){bestH=h;best=current.Key;}
                if(current.Key==goal){best=goal;break;}
                for(int i=0;i<8;i++)
                {
                    int nx=x+DX[i],ny=y+DY[i];
                    if (!Open(nx, ny, canCrossFire)) continue;
                    if (i >= 4 && (!Open(x + DX[i], y, canCrossFire) || !Open(x, y + DY[i], canCrossFire))) continue;
                    int key=ny*width+nx;float cost=current.Cost+(i<4?1:1.414214f);
                    Node next;
                    if(nodes.TryGetValue(key,out next))
                    {if(next.Closed || cost>=next.Cost)continue;}
                    else
                    {
                        // Bound discovered records as well as expanded nodes.
                        if(nodes.Count>=MaxNodes)continue;
                        next=TakeNode();next.Key=key;
                        nodes[key]=next;
                    }
                    next.Parent=current.Key;next.Cost=cost;
                    Push(heap,new Entry(key,cost+Heuristic(nx,ny,gx,gy),cost));
                }
            }
            // An intact inner ring can make the final target unreachable.
            // A partial route still lets the titan enter a breached outer ring
            // and approach the next barrier instead of idling outside forever.
            // The old cut-off demanded half a tile of heuristic progress, which
            // a titan pressed against a wall can never show: its remaining
            // distance barely moves, so every such search returned null and the
            // titan walked straight into the masonry instead of along it.
            if (best == start) return null;
            var reverse=new List<Vector2>();int cursor=best;
            while(cursor!=start && reverse.Count<MaxWaypoints)
            {
                reverse.Add(Center(cursor%width,cursor/width));
                Node node=nodes[cursor];cursor=node.Parent;
                if(cursor<0)return null;
            }
            if(cursor!=start)return null;
            reverse.Reverse();
            return reverse;
        }
        private static void Push(List<Entry> heap,Entry value)
        {
            int i=heap.Count;heap.Add(value);
            while(i>0)
            {
                int parent=(i-1)/2;if(heap[parent].Score<=value.Score)break;
                heap[i]=heap[parent];i=parent;
            }
            heap[i]=value;
        }
        private static Entry Pop(List<Entry> heap)
        {
            Entry result=heap[0],last=heap[heap.Count-1];heap.RemoveAt(heap.Count-1);
            if(heap.Count==0)return result;
            int i=0;
            while(true)
            {
                int child=i*2+1;if(child>=heap.Count)break;
                if(child+1<heap.Count && heap[child+1].Score<heap[child].Score)child++;
                if(heap[child].Score>=last.Score)break;
                heap[i]=heap[child];i=child;
            }
            heap[i]=last;return result;
        }
    }
}
