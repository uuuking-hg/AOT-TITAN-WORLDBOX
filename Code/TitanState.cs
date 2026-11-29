using System.Collections.Generic;
using UnityEngine;

// ===== 单个巨人的运行时状态结构。字段只增不改，兼容旧存档。 =====

namespace AotWings
{
    internal enum TitanMove { Swipe, Palm, Reach, Rake, Lunge, Shoulder, Jab, Hook, Uppercut }
    internal enum TitanDefense { None, NapeCover, Guard, Sidestep, Brace }
    internal struct SwingSample
    {
        internal Actor Actor;
        internal Vector2 Position;
        internal float Altitude, Time;
    }

    internal sealed class TitanState
    {
        internal Actor Actor;
        internal long Id;
        internal Vector2 Facing = Vector2.down, SavedFacing;
        internal readonly List<Actor> NearbyActors = new List<Actor>();
        internal float LastHit = -100;
        internal float RegenFraction;
        internal float NextHunt;
        internal Vector2 WanderDirection;
        internal float WanderUntil, WanderAfter;
        internal uint WanderSequence;
        internal bool FrontWanderer;
        internal int WildernessRegion = -1;
        internal Vector2 WildernessOrigin;
        internal float AttackAt;
        internal float SwingAimAt;
        internal float SwingWindup;
        internal string SwingAnimation;
        internal int ComboStep, ComboLeft;
        internal bool ComboQueued;
        internal Actor ComboTarget;
        internal long ComboTargetId;
        internal float ComboReadyAt, ColossalComboAt;
        internal TitanMove Move;
        internal int AttackSequence;
        internal float MoveTravel;
        internal float SkirmishReadyAt;
        internal Actor FootworkPrey;
        internal long FootworkPreyId;
        internal Vector2 FootworkGoal, FootworkStart;
        internal float FootworkStartedAt, FootworkUntil, FootworkDecisionAt;
        internal float Poise, PoiseHitAt=-100, RecoilReadyAt, DownReadyAt;
        internal float ReactionStartedAt, ReactionUntil;
        internal float DownHitAt=-100;
        internal bool KnockedDown;
        internal Vector2 ReactionDirection;
        internal float ReactionTravel;
        internal TitanDefense Defense;
        internal float DefenseStartedAt, DefenseUntil, DefenseReadyAt, DefenseDecisionAt;
        internal Vector2 DefenseDirection;
        internal float DefenseMoved;
        internal float DefenseStepDistance;
        internal Actor Captive;
        internal long CaptiveId;
        internal float GrabStartedAt, EatAt;
        internal float SwallowAt=-100;
        internal float LandingAt=-100;
        internal Vector2 CaptiveGround;
        internal readonly Dictionary<long, SwingSample> SwingSamples = new Dictionary<long, SwingSample>();
        internal readonly HashSet<long> SwingVictims = new HashSet<long>();
        internal float PounceReadyAt, PounceDecisionAt, PounceWindupUntil, PounceStartedAt, PounceUntil, PounceStepAt;
        internal float PounceRemaining, PounceHeight;
        internal Actor PouncePrey;
        internal long PouncePreyId;
        internal Vector2 PounceDirection;
        internal readonly HashSet<long> PounceVictims = new HashSet<long>();
        internal Vector2 AttackDirection;
        internal float SwingAt = -100, HurtAt = -100, WalkCycle;
        internal bool Moving, Running;
        internal bool Abnormal;
        internal float RushReadyAt, RushWindupUntil, RushUntil, ExposedUntil;
        internal Vector2 RushDirection;
        internal Actor Prey;
        internal long PreyId;
        internal float NextPreyCheck;
        internal Actor TrackedPrey;
        internal float ChaseStartedAt, LastProgressAt, PreyDistance;
        internal float OpportunityReadyAt, AbandonedUntil;
        internal long AbandonedPreyId;
        internal bool FollowingCoordinate;
        internal Actor CoordinateVictim;
        internal long CoordinateVictimId;

        internal float FocusUntil, ThreatSeenAt, ThreatScanAt, AttackBufferedUntil;
        internal Actor ObservedThreat;
        internal long ObservedThreatId;
        internal Vector2 PursuitVelocity;
        internal bool SwingConnected;
        internal bool PlayerControlled;
        internal float ControlRefresh;
        internal float NextFootstep;
        internal bool Armored, Colossal, SiegeSpent;
        internal float SteamReadyAt, SteamWindupUntil, SteamUntil, SteamPulseAt, SteamVisualAt;
        internal float SteamCostAt, SteamCostFraction, SteamRegenUntil;
        internal float KickAt, KickReadyAt;

        internal float GrabBlockedUntil;

        internal float KickBlockedAt;
        internal WorldTile KickRejected;
        internal float KickRejectedUntil;
        internal Vector2 KickDirection;
        internal int ColossalMeleeKind, LastColossalAttack;
        internal float ColossalMeleeAt, ColossalMeleeStartedAt, ColossalMeleeReadyAt;
        internal Vector2 ColossalMeleePoint, ColossalMeleeDirection;
        internal WorldTile SiegeTarget;
        internal float SiegeSearchAt;
        internal bool ColossalSiegeLoaded, ColossalHolding;
        internal int ColossalBreachedRing=-1;
        internal float ColossalDefenseCheckAt;
        internal Vector2 ColossalRetreatPoint;
    }

}
