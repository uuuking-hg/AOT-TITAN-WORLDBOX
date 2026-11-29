using UnityEngine;

namespace AotWings
{
    internal static partial class Titans
    {
        internal static Actor ChoosePrey(TitanState state, Actor current = null)
        {
            return SelectPrey(state, current, false, out _);
        }

        private static Actor SelectPrey(TitanState state, Actor current, bool locked, out bool switched)
        {
            CountPreyClaims(state);
            Vector2 origin = state.Actor.current_position;
            float reach = SwipeReach(state.Actor);
            float now = Main.SimulationTime;
            float chaseTime = Mathf.Clamp(now - state.ChaseStartedAt, 0, 5);
            float currentScore = current == null ? float.MaxValue :
                PreyScore(state, current, Vector2.Distance(current.current_position, origin), reach);
            Actor best = current;
            float bestScore = currentScore - 10 + chaseTime * 1.5f;
            bool canSwitch = current != null && now >= state.OpportunityReadyAt;
            Actor opportunity = null;
            float opportunityScore = currentScore;
            float searchRange = locked ? OpportunityRange : Shifters.IsForm(state.Actor) ? PreyRange : MountedPreyRange;
            foreach (Actor prey in NearbyCombatActors(state, origin, searchRange))
            {
                if (prey == current || !NaturalPrey(state, prey) ||
                    (prey.id == state.AbandonedPreyId && now < state.AbandonedUntil)) continue;

                float distance = Vector2.Distance(prey.current_position, origin);
                if (distance > DetectionRange(prey)) continue;
                float score = PreyScore(state, prey, distance, reach);
                bool better = !locked && score < bestScore;
                bool close = canSwitch && distance < OpportunityRange && score < opportunityScore && !PreyClaims.ContainsKey(prey);
                if ((!better && !close) || !ClearStrike(origin, prey.current_position)) continue;

                if (better) { best = prey; bestScore = score; }
                if (close) { opportunity = prey; opportunityScore = score; }
            }
            PreyClaims.Clear();
            switched = opportunity != null;
            return opportunity ?? best;
        }

        internal static Vector2 PreyVelocity(Actor actor)
        {
            if(actor==Grapple.Scout && Grapple.Flying)return Grapple.Velocity;
            Corps.Member member = Corps.StateOf(actor);
            return member!=null && member.Flying?member.Velocity:Vector2.zero;
        }

        internal static float SwipeReach(Actor titan)
        {return 6.5f+Mathf.Max(0,HeightOf(titan)-.78f)*2;}
        internal static bool EvadesSwipe(Actor actor,Actor titan=null)
        {
            float altitude=PreyAltitude(actor);
            // Speed alone is never invulnerability. A committed swing misses
            // when the scout actually leaves its arc, reach or vertical reach.
            return altitude>(titan==null?8:5.5f+HeightOf(titan)*2);
        }

        internal static Vector2 PursuitPoint(TitanState state,Actor prey)
        {
            float distance=Vector2.Distance(prey.current_position,state.Actor.current_position);
            float lead=Mathf.Clamp(distance/20,.12f,.4f);
            return prey.current_position+Vector2.ClampMagnitude(PreyVelocity(prey)*lead,6);
        }

        // Substeps prevent a rush from skipping a one-tile wall at a low frame rate.
        internal static bool Advance(TitanState state, Vector2 direction, float distance)
        {
            Vector2 start = state.Actor.current_position;
            Vector2 wanted = start + direction.normalized * Mathf.Max(0, distance);
            // Nudge overlapping titans apart before the move is clipped, so a
            // group converging on one target spreads out instead of stacking.
            Vector2 avoid = Separation(state.Actor, start);
            if (avoid.sqrMagnitude > 0) wanted += avoid;
            Vector2 destination = ClipMovement(state.Actor, start, wanted);
            state.Actor.current_position = destination;
            float moved = Vector2.Distance(start, destination);
            state.Moving = moved > 0.001f;
            state.WalkCycle += moved * 2.5f;
            return Vector2.Distance(destination, wanted) < 0.001f;
        }

        internal static bool WalkableGround(WorldTile tile, bool canCrossFire)
        { return Land(tile) && (canCrossFire || !tile.isOnFire()); }

        internal static Vector2 ClipMovement(Actor actor, Vector2 start, Vector2 destination)
        {
            // Test the entire swept path, including a small foot footprint.
            // Floor matches WorldTile.posV3 centres at x+.5, y+.5.
            bool canCrossFire = Shifters.IsForm(actor);
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(start, destination) / 0.15f));
            Vector2 safe = start;
            for (int i = 0; i < steps; i++)
            {
                Vector2 next = Vector2.Lerp(start, destination, (i + 1f) / steps);
                if (!CanStand(next, canCrossFire, actor)) break;
                safe = next;
            }
            return safe;
        }

        /// <summary>
        /// Push overlapping titans apart.
        ///
        /// Nothing in the movement code considered other titans, so a group
        /// chasing one target converged onto the same few tiles and drew on top
        /// of each other: visually one titan, mechanically several attacks from
        /// the same spot. This returns a small outward nudge for a titan that is
        /// standing inside another one's footprint.
        /// </summary>
        internal static Vector2 Separation(Actor actor, Vector2 position)
        {
            Vector2 push = Vector2.zero;
            int count = 0;
            TitanState self = StateOf(actor);
            float ownSpacing = self != null && self.Colossal ? 2.6f : 1.9f;
            foreach (TitanState other in Active)
            {
                if (other.Actor == actor || !Valid(other)) continue;
                if (!Hostile(other.Actor) || other.Actor.current_position == position) continue;
                Vector2 away = position - other.Actor.current_position;
                float spacing = other.Colossal ? 2.6f : ownSpacing;
                float gap = away.magnitude;
                if (gap >= spacing || gap < .0001f) continue;
                push += away / gap * (spacing - gap);
                if (++count >= 4) break;
            }
            return count == 0 ? Vector2.zero : Vector2.ClampMagnitude(push, .35f);
        }

        private static bool CanStand(Vector2 p, bool canCrossFire, Actor self = null)
        {
            for (int x = Mathf.FloorToInt(p.x-0.2f); x <= Mathf.FloorToInt(p.x+0.2f); x++)
                for (int y = Mathf.FloorToInt(p.y-0.2f); y <= Mathf.FloorToInt(p.y+0.2f); y++)
                {
                    WorldTile tile = World.world.GetTile(x,y);
                    if (!WalkableGround(tile, canCrossFire)) return false;
                }
            return true;
        }

        internal static bool ClearStrike(Vector2 start, Vector2 target)
        {
            // One sample per tile, not per fifth of a tile. The old 0.2 spacing
            // walked a seventy-six tile sight line almost four hundred times,
            // and the survey planner calls this for every scout against every
            // titan each pass; at one sample per tile the same check is five
            // times cheaper and the answer is unchanged, because a wall is a
            // whole tile wide.
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(start,target)));
            for(int i=1;i<steps;i++)
            {
                Vector2 p=Vector2.Lerp(start,target,(float)i/steps);
                WorldTile tile=World.world.GetTile(Mathf.FloorToInt(p.x),Mathf.FloorToInt(p.y));
                if(tile==null || tile.Type.block)return false;
            }
            return true;
        }

        private static readonly System.Reflection.MethodInfo StopForce = HarmonyLib.AccessTools.Method(typeof(Actor),"stopForce");
        internal static float SwipeDamage(Actor actor)
        { return Main.Options.TitanDamage*(1+Mathf.Max(0,HeightOf(actor)-0.78f)*0.5f); }
        private static readonly System.Reflection.FieldInfo UnderForces = HarmonyLib.AccessTools.Field(typeof(Actor),"under_forces");
        private static readonly System.Reflection.MethodInfo AddControl = HarmonyLib.AccessTools.Method(typeof(ControllableUnit),"addStatus");
        internal static void GroundTitan(Actor actor)
        { if(actor.position_height!=0 || (bool)UnderForces.GetValue(actor))StopForce.Invoke(actor,null); }

        internal static void PlayerTick(TitanState state,float dt)
        {
            Actor actor=state.Actor;float now=Main.SimulationTime;
            actor.stopMovement();actor.clearAttackTarget();GroundTitan(actor);
            if(now>=state.ControlRefresh)
            {state.ControlRefresh=now+1;AddControl.Invoke(null,new object[]{actor});actor.stopSleeping();}
            Drive(state,dt,ControllableUnit.getMovementVector(),World.world.getMousePos()-actor.current_position,
                Controls.Down(Controls.Slash),Controls.Down(Controls.Boost),Main.PointerBlocked,Controls.Held(Controls.Boost));
        }

        // Shared with entity checks: real actor movement and attacks, without
        // depending on where the diagnostic runner left the mouse pointer.
        internal static void Drive(TitanState state,float dt,Vector2 movement,Vector2 aim,bool attack,bool rush,bool blocked,bool sprint=false)
        {
            Actor actor=state.Actor;float now=Main.SimulationTime;
            state.Running=false;
            if(attack&&!blocked)state.AttackBufferedUntil=now+.22f;
            if(TitanGrab.Tick(state))return;
            if(TickPounce(state))return;
            if(state.PlayerControlled&&state.AttackAt>0&&attack&&!blocked)state.ComboQueued=true;
            if(ResolveSwing(state))return;
            if(now<state.NextHunt || now<state.ExposedUntil)return;
            if(state.RushWindupUntil>0)
            {
                if(now<state.RushWindupUntil)return;
                state.RushWindupUntil=0;state.RushUntil=now+0.9f;
            }
            if(state.RushUntil>0)
            {
                state.Running=true;
                if(now>=state.RushUntil || !Advance(state,state.RushDirection,10*Main.Options.TitanMoveRate*dt))EndRush(state,false);
                return;
            }
            if(blocked)return;
            if(aim.sqrMagnitude>0.25f)state.Facing=aim.normalized;
            if(attack||now<state.AttackBufferedUntil)
            {state.AttackBufferedUntil=0;BeginSwing(state,state.Facing,Agile(state)?.23f:.45f);return;}
            if(rush && movement.sqrMagnitude<=0.001f && now>=state.PounceReadyAt)
            {BeginPounce(state,actor.current_position+state.Facing*(Agile(state)?19:14));return;}
            if(movement.sqrMagnitude>0.001f||state.PursuitVelocity.sqrMagnitude>.001f)
            {
                state.Running=sprint;
                Vector2 desired=movement.normalized*(Agile(state)?(sprint?9:4.5f):(sprint?7:3.5f))*Main.Options.TitanMoveRate;
                state.PursuitVelocity=Vector2.MoveTowards(state.PursuitVelocity,desired,
                    (movement.sqrMagnitude>.001f?42:56)*Mathf.Max(0,dt));
                Vector2 start=actor.current_position,delta=state.PursuitVelocity*Mathf.Max(0,dt);
                float cycle=state.WalkCycle;
                Advance(state,delta,delta.magnitude);
                // Slide along a wall instead of sticking on a diagonal input.
                if(Vector2.Distance(start,actor.current_position)<delta.magnitude*0.5f)
                {Advance(state,Vector2.right*Mathf.Sign(delta.x),Mathf.Abs(delta.x));Advance(state,Vector2.up*Mathf.Sign(delta.y),Mathf.Abs(delta.y));}
                float moved=Vector2.Distance(start,actor.current_position);
                state.Moving=moved>0.001f;state.WalkCycle=cycle+moved*2.5f;
                if(moved<delta.magnitude*.5f)state.PursuitVelocity=Vector2.zero;
            }
        }

        private static void EndRush(TitanState state, bool swipe)
        {
            state.RushUntil = state.RushWindupUntil = 0;
            state.RushReadyAt = Main.SimulationTime + 8;
            if (swipe)
            { BeginSwing(state,state.RushDirection,SwingWindupFor(state)); }
            else
            { state.ExposedUntil = state.NextHunt = Main.SimulationTime + 2.8f; state.SwingAt = state.LandingAt = Main.SimulationTime; }
            Main.LogInfo("AOT_RUSH end id=" + state.Id + " swipe=" + swipe);
        }

        internal static void Wander(TitanState state, float dt)
        {
            float now = Main.SimulationTime;
            if (now < state.WanderAfter || dt <= 0) return;
            if (now >= state.WanderUntil)
            {
                if (state.WanderUntil > 0)
                {
                    state.WanderUntil = 0;
                    state.WanderAfter = now + 1.5f + state.WanderSequence % 4 * .75f;
                    return;
                }
                uint seed = unchecked((uint)state.Id * 747796405u + ++state.WanderSequence * 2891336453u);
                seed ^= seed >> 16;
                float angle = (seed & 1023) * Mathf.PI / 512f;
                if (state.WildernessRegion >= 0 || state.FrontWanderer)
                {
                    Vector2 toOrigin = state.WildernessOrigin - state.Actor.current_position;
                    if (toOrigin.sqrMagnitude > 18 * 18)
                        angle = Mathf.Atan2(toOrigin.y, toOrigin.x);
                }
                for (int i = 0; i < 8; i++, angle += Mathf.PI / 4)
                {
                    Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    Vector2 origin = state.Actor.current_position;
                    Vector2 probe = origin + direction * 2.2f;
                    if ((ClipMovement(state.Actor, origin, probe) - probe).sqrMagnitude > .01f) continue;
                    state.WanderDirection = direction;
                    state.WanderUntil = now + 4 + (seed >> 10) % 7;
                    break;
                }
                if (state.WanderUntil <= 0)
                {
                    state.WanderAfter = now + 2;
                    return;
                }
            }
            state.Facing = Turn(state.Facing, state.WanderDirection, 85f * dt);
            if (Vector2.Dot(state.Facing, state.WanderDirection) < .65f) return;
            float pace = state.Colossal ? .85f : state.Abnormal ? 2.7f : 1.7f;
            if (Advance(state, state.Facing, pace * WanderSpeedMultiplier * dt)) return;
            state.WanderUntil = 0;
            state.WanderAfter = now + 1.25f;
        }

        internal static void Hunt(TitanState state, float dt)
        {
            bool wasRunning=state.Running;state.Running=false;
            float now = Main.SimulationTime;
            Actor actor = state.Actor;
            // Finish the current action before perceiving/selecting another.
            if (TitanGrab.Tick(state)) { ResetFlow(state); return; }
            if (TickPounce(state)) { ResetFlow(state); return; }
            if (ResolveSwing(state)) return;
            if (RecoverFlow(state,dt))
            {
                if (state.Prey != null && (!CombatPrey(state, state.Prey) || state.Prey.id != state.PreyId))
                    UpdateFocus(state);
                return;
            }
            bool rushing=state.RushUntil>0||state.RushWindupUntil>0;
            if(!rushing)UpdateFocus(state);
            Actor prey=state.Prey;
            if (!rushing && CoordinatePower.For(state) == null &&
                SiegeEvents.ApproachBreach(state, out Vector2 opening) &&
                (!CombatPrey(state, prey) || !ClearStrike(actor.current_position, prey.current_position) ||
                 (actor.current_position - prey.current_position).sqrMagnitude > 16 * 16))
            {
                ResetFlow(state);
                if ((opening - actor.current_position).sqrMagnitude <= 2.5f * 2.5f) return;
                Vector2 path = TitanNavigation.DesiredDirection(state, opening);
                if (path.sqrMagnitude > .001f)
                {
                    state.Facing = path;
                    state.Running = true;
                    Advance(state, path, 7 * WanderSpeedMultiplier * dt);
                }
                return;
            }
            if(!CombatPrey(state,prey)||prey.id!=state.PreyId)
            {
                ResetFlow(state);
                if(rushing)EndRush(state,false);
                if (!rushing && !Shifters.IsForm(actor)) Wander(state, dt);
                return;
            }
            state.WanderUntil = 0;
            Vector2 offset = prey.current_position - actor.current_position;
            float distance = offset.magnitude;
            if (state.RushWindupUntil > 0)
            {
                if (now < state.RushWindupUntil) return;
                state.RushWindupUntil = 0; state.RushUntil = now + 1.15f;
                Main.LogInfo("AOT_RUSH start id=" + state.Id);
            }
            if (state.RushUntil > 0)
            {
                state.Running=true;
                bool inFront = Vector2.Dot(offset.normalized, state.RushDirection) > 0.3f;
                Actor commanded=CoordinatePower.For(state);
                if (distance < 4.5f && inFront && (commanded==null||commanded==prey)) { EndRush(state, true); return; }
                if (now >= state.RushUntil || !Advance(state, state.RushDirection, 10 * WanderSpeedMultiplier * dt))
                    EndRush(state, false);
                return;
            }
            // Footwork requires crowding, a crossing pass or being too close.
            if(CombatStep(state,prey,dt))return;
            Vector2 intercept=PursuitPoint(state,prey);
            Vector2 direction=(intercept-actor.current_position).normalized;
            bool covered=distance<=SwipeReach(actor)&&
                !ClearStrike(actor.current_position,prey.current_position);
            if(distance>SwipeReach(actor)||covered)direction=TitanNavigation.DesiredDirection(state,intercept);
            if(direction.sqrMagnitude<.001f)direction=state.Facing;
            float angle = Mathf.Atan2(state.Facing.y, state.Facing.x) * Mathf.Rad2Deg;
            float targetAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            bool airborne=IsAirbornePrey(prey);
            float turning=Agile(state)?(airborne?245:185):airborne?145:wasRunning?94:72;
            angle = Mathf.MoveTowardsAngle(angle, targetAngle, turning * dt) * Mathf.Deg2Rad;
            state.Facing = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            float alignment = Vector2.Dot(direction, state.Facing);
            if (!state.Armored && !state.Colossal && now >= state.PounceReadyAt && distance >= 7 && distance <= PounceRange(state)*.75f &&
                alignment > .72f && (airborne || Agile(state) || HumanPrey(prey)) && PreyAltitude(prey) <= PounceReachHeight(state) &&
                ClearStrike(actor.current_position,intercept) && TryAutoPounce(state,intercept))
            {
                return;
            }
            else if (state.Abnormal && now >= state.RushReadyAt && distance >= 24 && distance <= 38 && alignment > 0.9f &&
                (!state.FollowingCoordinate||ClearStrike(actor.current_position,intercept)))
            {
                state.RushDirection = state.Facing; state.RushWindupUntil = now + 0.9f;
                Main.LogInfo("AOT_RUSH telegraph id=" + state.Id);
            }
            else if(distance<=SwipeReach(actor)*(Shifters.IsForm(actor)&&PreyAltitude(prey)>3?.85f:1) &&
                (offset.sqrMagnitude<.01f||Vector2.Dot(offset.normalized,state.Facing)>.65f) &&
                CanReachSwing(state,prey) && ClearStrike(actor.current_position,prey.current_position))
            {
                BeginSwing(state,Turn(state.Facing,offset.normalized,18),SwingWindupFor(state));
            }
            else if(distance>2.5f||covered)
            {
                // Separate enter/exit distances avoid flickering between gaits.
                state.Running=distance>(wasRunning?9:13) && alignment>.55f;
                float speed=state.Running?RunSpeed(state):(Agile(state)?4.8f:3.1f);
                float turnScale=Mathf.Clamp01((alignment+.1f)/1.1f);
                float braking=Mathf.Clamp((distance-SwipeReach(actor)*.8f)/4,.22f,1);
                PursuitMove(state,state.Facing,speed*turnScale*braking,dt);
            }
            else state.PursuitVelocity=Vector2.zero;
        }
    }
}
