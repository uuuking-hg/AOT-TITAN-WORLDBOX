using System.Collections.Generic;
using UnityEngine;

namespace AotWings
{
    // Return small pixel poses through the actor's normal renderer, so
    // animation scales with the world camera and keeps native sorting/occlusion.
    internal static class Motions
    {
        private const int TitanStrikeLast=11;
        // Two levels, not one flattened string key.
        //
        // This used to be a single dictionary keyed on "kind/action_index". Frame()
        // runs once per visible unit per frame from the render patch, and building
        // that key allocated two or three strings every single call - hundreds of
        // allocations a frame, which is GC pressure rather than frame cost, and it
        // showed up as periodic hitches rather than steady slowness. Loading now
        // groups frames by action into arrays, so the lookup passes the caller's
        // existing string references and allocates nothing.
        private static readonly Dictionary<string, Dictionary<string, Sprite[]>> Frames =
            new Dictionary<string, Dictionary<string, Sprite[]>>();
        private sealed class HumanMotion
        {
            internal Vector2 Position;
            internal bool HasPosition, WasFlying;
            internal float Speed, Move, GroundCycle, MountedCycle, FlightCycle, Boost, Roll, Seen, MovingUntil;
        }
        private struct HumanContext
        {
            internal bool Flying, Boosting;
            internal Vector2 Velocity;
            internal float SlashAt, LaunchAt, LandAt, Impact;
            internal int Combo;
        }
        private static readonly Dictionary<long, HumanMotion> Humans = new Dictionary<long, HumanMotion>();
        private static readonly Dictionary<long, Actor> Scouts = new Dictionary<long, Actor>();
        private static readonly List<long> Expired = new List<long>();
        private static float PruneAt;
        private static readonly Dictionary<long, float> Fallen = new Dictionary<long, float>();
        private static readonly Dictionary<long, bool> FacingLeft = new Dictionary<long, bool>();
        private static readonly HashSet<string> LoadedFolders=new HashSet<string>();
        internal static string ScoutAction = "idle";
        internal static void Clear()
        {
            Scouts.Clear(); Humans.Clear(); Expired.Clear(); PruneAt=0; Fallen.Clear(); FacingLeft.Clear();
            AppearanceCache.Clear();
            ScoutAction = "idle";
        }
        internal static void BeginDiscovery() { Scouts.Clear(); }
        internal static void TrackScout(Actor a) { Scouts[a.id] = a; }

        internal static void Tick(float dt)
        {
            if(dt<=0)return;
            float now=Main.SimulationTime;
            float follow=1-Mathf.Exp(-dt*12f);
            float boostFollow=1-Mathf.Exp(-dt*10), rollFollow=1-Mathf.Exp(-dt*9);
            float inverseStep=1/Mathf.Max(.001f,dt);
            foreach (var pair in Scouts)
            {
                Actor a=pair.Value;
                if (!Titans.IsScout(a) || a.id!=pair.Key) continue;
                HumanMotion v=Visual(a);
                Vector2 delta=v.HasPosition?a.current_position-v.Position:Vector2.zero;
                bool moving=delta.sqrMagnitude>.000001f;
                if(moving&&Mathf.Abs(delta.x)>.002f)FacingLeft[a.id]=delta.x<0;
                v.Position=a.current_position;v.HasPosition=true;v.Seen=now;
                HumanContext c=Context(a);
                bool fixedPose=TitanGrab.Owns(a)||WallCannons.Owns(a);
                if(moving)v.MovingUntil=now+.12f;
                if (Corps.IsMounted(a))
                    v.MountedCycle = Mathf.Repeat(v.MountedCycle + Mathf.Min(delta.magnitude, 1f) / 2.8f, 1f);
                float speed=Mathf.Min(28,delta.magnitude*inverseStep);
                v.Speed=Mathf.Lerp(v.Speed,speed,follow);
                // Native ground movement can update in batches. Keep a short
                // grace interval so a running actor does not stutter idle/run.
                v.Move=Mathf.Lerp(v.Move,now<v.MovingUntil&&!c.Flying&&!fixedPose?1:0,follow);
                // Distance/speed drives footfalls; starting and stopping pass
                // through smaller strides instead of snapping to a full run.
                if(v.Move>.035f)
                    v.GroundCycle=Mathf.Repeat(v.GroundCycle+dt*Mathf.Clamp(.55f+v.Speed*.08f,.85f,1.65f),1);
                if(c.Flying)
                {
                    if(!v.WasFlying)v.FlightCycle=0;
                    else if(now-c.LaunchAt>=.28f)
                        v.FlightCycle=Mathf.Repeat(v.FlightCycle+dt*1.25f,1);
                }
                v.Boost=Mathf.Lerp(v.Boost,c.Boosting?1:0,boostFollow);
                float target=c.Flying&&!fixedPose?Mathf.Clamp(-c.Velocity.x*1.1f,-30,30):0;
                // Follow the velocity with a short visual lag, including a
                // smooth return to upright on landing. Collision is unchanged.
                v.Roll=Mathf.Lerp(v.Roll,target,rollFollow);
                if(fixedPose)v.Roll=0;
                v.WasFlying=c.Flying;
            }
            if(now<PruneAt)return;
            PruneAt=now+5;Expired.Clear();
            foreach(var pair in Humans)if(now-pair.Value.Seen>3)Expired.Add(pair.Key);
            foreach(long id in Expired){Humans.Remove(id);FacingLeft.Remove(id);}
        }
        private static HumanMotion Visual(Actor a)
        {
            HumanMotion v;
            if(!Humans.TryGetValue(a.id,out v))
            {
                v=new HumanMotion { GroundCycle=(a.id%37)/37f,Seen=Main.SimulationTime };
                Humans[a.id]=v;
            }
            return v;
        }
        private static HumanContext Context(Actor a)
        {
            if(a==Grapple.Scout)return new HumanContext {
                Flying=Grapple.Flying,Boosting=Grapple.Boosting,Velocity=Grapple.Velocity,
                SlashAt=Grapple.SlashAtTime,LaunchAt=Grapple.LaunchAt,LandAt=Grapple.LandAt,
                Combo=Grapple.SlashCombo,Impact=.10f * Levi.Timing(a) };
            Corps.Member m=Corps.StateOf(a);
            if(m==null)return new HumanContext { SlashAt=-100,LaunchAt=-100,LandAt=-100,Impact=.14f };
            return new HumanContext { Flying=m.Flying,Boosting=m.Boosting,Velocity=m.Velocity,
                SlashAt=m.Flying ? m.SlashAt : Mathf.Max(m.SlashAt, m.TrainingStrikeAt),
                LaunchAt=m.LaunchAt,LandAt=m.LandAt,Combo=m.SlashCombo,Impact=.14f * (m.Flying ? Levi.Timing(a) : 1f) };
        }
        internal static float HumanRoll(Actor a)
        {
            HumanMotion v;
            return Humans.TryGetValue(a.id,out v)?v.Roll:0;
        }
        private static Sprite Frame(string kind, string action, int index)
        {
            Dictionary<string, Sprite[]> folders;
            if (LoadedFolders.Add(kind))
            {
                    // Create Unity sprites only for this identity/direction.
                    var sprites = SpriteTextureLoader.getSpriteList("aot/animation/" + kind);
                    if (sprites == null) { LoadedFolders.Remove(kind); return null; }
                    bool horse = kind.EndsWith("_horse");
                    float referenceWidth = horse ? Horses.SpriteWidth : StartsWithScout(kind) ? 24f : 30f;
                    // Group by action while loading, once per folder. Each action
                    // gets a dense array indexed by its trailing frame number.
                    var byAction = new Dictionary<string, List<(int order, Sprite sprite)>>();
                    foreach (Sprite s in sprites)
                    {
                        // Normalize by source width, including 64 px humans
                        // and the 80 px Colossal, preserving their world size.
                        Vector2 pivot = horse ? new Vector2(.5f, 13f / s.rect.height) :
                            new Vector2(s.pivot.x / s.rect.width, s.pivot.y / s.rect.height);
                        Sprite pose = Sprite.Create(s.texture, s.rect, pivot,
                            s.pixelsPerUnit * s.rect.width / referenceWidth);
                        pose.name = kind + "/" + s.name; pose.texture.filterMode = FilterMode.Point;
                        // "<action>_<frame>"; the action itself may contain underscores.
                        string stem = s.name;
                        int cut = stem.LastIndexOf('_');
                        if (cut <= 0 || !int.TryParse(stem.Substring(cut + 1), out int order)) continue;
                        string verb = stem.Substring(0, cut);
                        if (!byAction.TryGetValue(verb, out var list))
                            byAction[verb] = list = new List<(int, Sprite)>(16);
                        list.Add((order, pose));
                    }
                    var packed = new Dictionary<string, Sprite[]>(byAction.Count);
                    foreach (var pair in byAction)
                    {
                        int max = 0;
                        foreach (var entry in pair.Value) if (entry.order > max) max = entry.order;
                        var array = new Sprite[max + 1];
                        foreach (var entry in pair.Value)
                            if (entry.order < array.Length) array[entry.order] = entry.sprite;
                        packed[pair.Key] = array;
                    }
                    Frames[kind] = packed;
            }
            if (!Frames.TryGetValue(kind, out folders)) return null;
            if (!folders.TryGetValue(action, out Sprite[] frames)) return null;
            return index >= 0 && index < frames.Length ? frames[index] : null;
        }

        /// <summary>Cheap prefix test that allocates nothing.</summary>
        private static bool StartsWithScout(string kind) =>
            kind.Length >= 5 && kind[0] == 's' && kind[1] == 'c' && kind[2] == 'o' &&
            kind[3] == 'u' && kind[4] == 't';
        internal static Sprite PreviewFrame(string kind, int variant, string action, int index)
        { return Frame(variant == 0 ? kind : kind + "_v" + variant, action, index); }
        internal static Sprite DirectionFrame(string kind, int variant, bool left, string action, int index)
        { return Frame((variant == 0 ? kind : kind + "_v" + variant) + (left ? "_left" : "_right"), action, index); }
        internal static bool IsMountedPose(Sprite sprite) =>
            sprite != null && sprite.name.IndexOf("_horse/", System.StringComparison.Ordinal) >= 0;

        internal static Vector2 ModelSize(Actor actor)
        {
            bool titan=Titans.IsTitan(actor);
            bool special=Colossal.Is(actor)||Armored.Is(actor)||Shifters.Eligible(actor);
            Sprite pose=titan?DirectionFrame(Shifters.IsForm(actor)?"titan_attack":Colossal.Is(actor)?"titan_colossal":Armored.Is(actor)?"titan_armored":"titan",special?0:Titans.LookOf(actor),false,"idle",0):Frame(HumanLooks.Folder(actor)+"_right","idle",0);
            if(pose==null)return Vector2.one;
            return Vector2.Scale(pose.bounds.size,new Vector2(Mathf.Abs(actor.current_scale.x),Mathf.Abs(actor.current_scale.y)));
        }
        internal static Vector2 BodyPoint(Actor actor)
        {
            float fraction=.55f;
            TitanState s=Titans.StateOf(actor);
            if(Titans.Downed(s))
            {
                float fall=s.Colossal?.65f:.5f;
                float lower=Mathf.Min(Mathf.Clamp01((Main.SimulationTime-s.ReactionStartedAt)/fall),
                    Mathf.Clamp01((s.ReactionUntil-Main.SimulationTime)/.85f));
                fraction=Mathf.Lerp(.55f,s.Colossal?.4f:.22f,Mathf.SmoothStep(0,1,lower));
            }
            return actor.current_position+Vector2.up*(actor.position_height+ModelSize(actor).y*fraction);
        }

        internal static Sprite DeathPose(Actor actor,float elapsed)
        {
            if(actor==null || !actor.exists)return null;
            return Frame(Appearance(actor,"titan"),"fall",Mathf.Clamp((int)(elapsed*12),0,7));
        }

        /// <summary>
        /// Folder name for an actor's current pose.
        ///
        /// Called once per visible unit per frame, and it used to concatenate two
        /// or three strings every time. The result only changes when the facing
        /// flips, so it is cached per actor and reused until then - the same
        /// allocation problem the frame lookup had.
        /// </summary>
        private static string Appearance(Actor a, string kind)
        {
            // Stable actor ID survives possession changes and native world saves.
            int variant = kind == "titan" ? Titans.LookOf(a) : HumanRoles.Of(a);
            bool left; FacingLeft.TryGetValue(a.id, out left);
            Vector2 facing = kind == "titan" ? Titans.Track(a).Facing :
                a == Grapple.Scout && Grapple.Flying ? Grapple.Facing :
                Corps.OwnsMovement(a) ? Corps.StateOf(a).Facing : Vector2.zero;
            if (Mathf.Abs(facing.x) > 0.1f) left = facing.x < 0;

            if (AppearanceCache.TryGetValue(a.id, out var cached) && cached.Left == left &&
                cached.Variant == variant && cached.Kind == kind && cached.Stamp == a.id)
                return cached.Folder;

            string folder;
            if(kind=="titan" && Shifters.IsForm(a)) folder = "titan_attack"+(left?"_left":"_right");
            else if(kind=="scout") folder = HumanLooks.Folder(a)+(left?"_left":"_right");
            else if(kind=="titan" && Colossal.Is(a)) folder = "titan_colossal"+(left?"_left":"_right");
            else if(kind=="titan" && Armored.Is(a)) folder = "titan_armored"+(left?"_left":"_right");
            else folder = (variant == 0 ? kind : kind + "_v" + variant) + (left ? "_left" : "_right");

            AppearanceCache[a.id] = new AppearanceEntry
            {
                Folder = folder, Left = left, Variant = variant, Kind = kind, Stamp = a.id
            };
            if (AppearanceCache.Count > 512) AppearanceCache.Clear();
            return folder;
        }

        private struct AppearanceEntry
        {
            internal string Folder, Kind;
            internal bool Left;
            internal int Variant;
            internal long Stamp;
        }

        private static readonly Dictionary<long, AppearanceEntry> AppearanceCache =
            new Dictionary<long, AppearanceEntry>();

        internal static Sprite CaptivePose(TitanState s)
        {
            Actor a=s.Captive;
            if(a==null)return null;
            string action=!Titans.IsScout(a)?"eat_civilian":Shifters.Eligible(a)?"eat_inheritor":
                HumanRoles.Of(a)==1?"eat_guard":HumanRoles.Of(a)==2?"eat_police":"eat";
            string appearance=Appearance(s.Actor,"titan");
            if(Titans.IsScout(a))
            {
                Sprite detailed=Frame(appearance,HumanLooks.CaptiveAction(a),TitanGrab.HoldFrame(s));
                if(detailed!=null)return detailed;
            }
            return Frame(appearance,action,TitanGrab.HoldFrame(s))??Frame(appearance,"eat",TitanGrab.HoldFrame(s));
        }
        internal static bool HidesCaptive(Actor a)
        {
            TitanState s=TitanGrab.CaptorOf(a);
            return s!=null&&CaptivePose(s)!=null;
        }

        internal static Sprite SpriteFor(Actor a)
        {
            float now = Main.SimulationTime;
            if (Horses.IsHorse(a)) return Horses.Pose(a);
            if (Titans.IsTitan(a))
            {
                string appearance = Appearance(a, "titan");
                if (!a.isAlive())
                {
                    float at;
                    if (!Fallen.TryGetValue(a.id, out at))
                    { if (Fallen.Count > 256) Fallen.Clear(); at = now; Fallen[a.id] = at; }
                    return Frame(appearance, "fall", Mathf.Clamp((int)((now - at) * 16), 0, 7));
                }
                TitanState s = Titans.Track(a);
                if(Titans.Reacting(s))
                {
                    int reactionFrame;string reactionAction=Titans.ReactionAction(s,out reactionFrame);
                    return Frame(appearance,reactionAction,reactionFrame);
                }
                if(s.Captive!=null)return CaptivePose(s);
                if(Titans.DefenseActive(s))
                {
                    float age=now-s.DefenseStartedAt,remaining=s.DefenseUntil-now;
                    int frame=s.Defense==TitanDefense.Sidestep?
                        Mathf.RoundToInt(age/Mathf.Max(.01f,s.DefenseUntil-s.DefenseStartedAt)*19):
                        age<.25f?Mathf.RoundToInt(age/.25f*3):remaining<.18f?5+Mathf.RoundToInt((1-remaining/.18f)*2):4;
                    return Frame(appearance,s.Defense==TitanDefense.Sidestep?"soft_dodge":Titans.DefenseAction(s.Defense),Mathf.Clamp(frame,0,s.Defense==TitanDefense.Sidestep?19:7));
                }
                if(s.Colossal)
                {
                    if(s.ColossalMeleeAt>now)
                    {
                        float duration=s.ComboStep>0?s.SwingWindup:Colossal.MeleeWindup(s.ColossalMeleeKind);
                        return Frame(appearance,s.ComboStep>0?s.SwingAnimation:Colossal.MeleeAction(s.ColossalMeleeKind)+"windup",
                            Mathf.Clamp(Mathf.RoundToInt((now-s.ColossalMeleeStartedAt)/duration*TitanStrikeLast),0,TitanStrikeLast));
                    }
                    if((s.LastColossalAttack==1||s.LastColossalAttack==2||s.LastColossalAttack==5||s.LastColossalAttack==6)&&now-s.SwingAt<.8f)
                        return Frame(appearance,Colossal.MeleeAction(s.LastColossalAttack),Mathf.Clamp(Mathf.RoundToInt((now-s.SwingAt)/.8f*TitanStrikeLast),0,s.ColossalComboAt>0?6:TitanStrikeLast));
                    if(s.KickAt>now)return Frame(appearance,"kickwindup",Mathf.Clamp(Mathf.RoundToInt((1-(s.KickAt-now)/Colossal.KickWindup)*TitanStrikeLast),0,TitanStrikeLast));
                    if(s.SteamWindupUntil>now)return Frame(appearance,"steamwindup",Mathf.Clamp(Mathf.RoundToInt((1-(s.SteamWindupUntil-now)/Colossal.SteamWindup)*7),0,7));
                    if(s.SteamUntil>now)return Frame(appearance,"steam",(int)(now*8)%8);
                    if(now-s.SwingAt<.8f)return Frame(appearance,"kick",Mathf.Clamp(Mathf.RoundToInt((now-s.SwingAt)/.8f*TitanStrikeLast),0,TitanStrikeLast));
                    if(s.ExposedUntil>now)return Frame(appearance,"recover",(int)(now*6)%8);
                    if(now-s.HurtAt<.22f)return Frame(appearance,"hurt",Mathf.Clamp(Mathf.RoundToInt((now-s.HurtAt)/.22f*5),0,5));
                    return Frame(appearance,s.Moving?"walk":"idle",s.Moving?(int)s.WalkCycle%12:(int)(now*4)%8);
                }
                // Small wounds do not visually cancel a committed strike.
                // Real stagger/knockdown owns animation above this branch.
                if (now-s.HurtAt<.22f&&s.AttackAt<=0&&s.PounceUntil<=0&&s.PounceWindupUntil<=0&&
                    s.RushUntil<=0&&s.RushWindupUntil<=0&&now-s.SwingAt>=Titans.MoveDuration(s))
                    return Frame(appearance,"hurt",Mathf.Clamp(Mathf.RoundToInt((now-s.HurtAt)/.22f*5),0,5));
                if(now-s.SwallowAt<.7f)return Frame(appearance,"swallow",Mathf.Clamp(Mathf.RoundToInt((now-s.SwallowAt)/.7f*7),0,7));
                if(now-s.LandingAt<.55f)return Frame(appearance,"pounceland",Mathf.Clamp(Mathf.RoundToInt((now-s.LandingAt)/.55f*7),0,7));
                if (s.PounceWindupUntil > now) return Frame(appearance,"pouncewindup",
                    Mathf.Clamp(Mathf.RoundToInt((1-(s.PounceWindupUntil-now)/Titans.PounceWindup(s))*7),0,7));
                if (s.PounceUntil > 0) return Frame(appearance,"pounce",
                    Mathf.Clamp(Mathf.RoundToInt((now-s.PounceStartedAt)/Mathf.Max(.01f,s.PounceUntil-s.PounceStartedAt)*11),0,11));
                if (s.RushWindupUntil > now) return Frame(appearance, "rushwindup", Mathf.Clamp(Mathf.RoundToInt((1 - (s.RushWindupUntil - now) / (s.Armored?1.1f:s.PlayerControlled?0.6f:0.9f)) * 7), 0, 7));
                if (s.RushUntil > now) return Frame(appearance, "run", (int)(s.WalkCycle*2) % 12);
                if (s.AttackAt > now) return Frame(appearance, s.SwingAnimation??Titans.MoveWindup(s.Move), Mathf.Clamp(Mathf.RoundToInt((1 - (s.AttackAt - now) / Mathf.Max(.01f,s.SwingWindup)) * TitanStrikeLast), 0, TitanStrikeLast));
                float moveLength=Titans.MoveDuration(s);
                if (now - s.SwingAt < moveLength) return Frame(appearance, Titans.MoveAction(s.Move), Mathf.Clamp(Mathf.RoundToInt((now - s.SwingAt) / moveLength*TitanStrikeLast),0,Titans.ComboAnticipating(s)?6:TitanStrikeLast));
                if (now < s.NextHunt) return Frame(appearance, "recover", Mathf.Clamp((int)((now-s.SwingAt-moveLength)*14),0,7));
                return Frame(appearance, s.Moving ? (s.Running?"run":"walk") : "idle", s.Moving ? (int)(s.WalkCycle*2) % 12 : (int)(now * 6) % 8);
            }
            if (!Titans.IsScout(a)) return null;
            HumanMotion visual=Visual(a);
            HumanContext context=Context(a);
            float offset=(a.id%37)/37f;
            if(TitanGrab.Owns(a))return Frame(Appearance(a,"scout"),"caught",(int)((now*1.5f+offset)*8)%8);
            if(WallCannons.Owns(a))return Frame(Appearance(a,"scout"),"gunner",(int)((now*.7f+offset)*8)%8);
            if (Corps.IsMounted(a))
            {
                string mounted = Appearance(a, "scout") + "_horse";
                int coat = Horses.Coat(Corps.StateOf(a).Horse.Id);
                int gait = now < visual.MovingUntil
                    ? 1 + (int)(visual.MountedCycle * 4) : 0;
                Sprite pose = Frame(mounted, coat == 0 ? "ride" : "ride" + coat, gait);
                if (pose != null) return pose;
            }
            string action="idle";int index=(int)((now*.7f+offset)*8)%8;
            float slashAge=now-context.SlashAt;
            float slashDuration = .42f * Levi.Timing(a);
            if(slashAge>=0&&slashAge<slashDuration)
            {
                action=(context.Flying?"slashair":"slash")+(context.Combo==1?"1":"2");
                // Keep the established gameplay hit moment inside the fast
                // blade sweep, then spend the remaining frames on recovery.
                float phase=slashAge<context.Impact?slashAge/context.Impact*.32f:
                    .32f+(slashAge-context.Impact)/(slashDuration-context.Impact)*.68f;
                index=Mathf.Clamp(Mathf.RoundToInt(phase*11),0,11);
            }
            else if(context.Flying&&now-context.LaunchAt<.28f)
            { action="launch";index=Mathf.Clamp(Mathf.RoundToInt((now-context.LaunchAt)/.28f*7),0,7); }
            else if(!context.Flying&&now-context.LandAt<.36f)
            { action="land";index=Mathf.Clamp(Mathf.RoundToInt((now-context.LandAt)/.36f*7),0,7); }
            else if(context.Flying)
            {
                action=visual.Boost>.75f?"boost":visual.Boost>.25f?"flightmid":"flight";
                index=Mathf.Clamp((int)(visual.FlightCycle*12),0,11);
            }
            else if(visual.Move>.06f)
            {
                action=visual.Move>.8f?"run":visual.Move>.4f?"jog":"step";
                index=Mathf.Clamp((int)(visual.GroundCycle*12),0,11);
            }
            if (a == Grapple.Scout) ScoutAction = action;
            return Frame(Appearance(a, "scout"), action, index);
        }
    }
}
