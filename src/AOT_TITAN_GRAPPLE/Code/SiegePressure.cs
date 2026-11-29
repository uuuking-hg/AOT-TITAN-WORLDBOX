using System;

namespace AotWings
{
    internal enum SiegeKind { None, Armored, Colossal }

    [Serializable]
    internal sealed class WallDefense
    {
        public long[] Defenders = Array.Empty<long>();
        public bool Withdrawing;

        internal static bool Overwhelmed(int initial, int surviving) =>
            initial > 0 && (initial - surviving) * 5 > initial * 4;

        internal static int Face(float x, float y) =>
            Math.Abs(x) > Math.Abs(y) ? (x > 0 ? 1 : 3) : (y > 0 ? 2 : 0);
    }

    [Serializable]
    internal sealed class SiegeProgress
    {
        public float Cooldown = 150, Countdown, ActiveSeconds, Sample;
        public float ScheduledWarning;
        public int Side = -1, TargetX, TargetY, SpawnX, SpawnY;
        public bool LanePlanned;
        public float RallyWait;
        public long Attacker;
        public SiegeKind Kind;
        public bool Breached;
        // After the wall opens, reinforcements keep arriving for a while through
        // the gap instead of all being enlisted at once.
        public float BreachPourUntil;
        public float BreachPourAt;
        public int Ring, Attacks, InitialGuards, InvasionCount;
        // Escort escalation, carried across battles. Attacks resets every time a
        // siege ends, so it cannot be used to grow the waves: this survives and
        // only steps back when the defenders actually hold.
        public int Escalation;
        public bool Withdrawing, Rebuilding;
        public float WithdrawalSeconds, DangerSeconds;
        public long[] AssaultTitans = Array.Empty<long>();
        public int[] LostBreachX = new int[3], LostBreachY = new int[3];
        public int LostBreaches;
        public float RepairDelay;
        public bool RepairOrdered;
        public WallDefense[] Defenses = new WallDefense[12];
        // Troops are committed to a wall in waves rather than thrown in all at
        // once. Batch holds the ids of the wave currently on the wall, and the
        // next wave is released only after this one is badly mauled. Committed
        // remembers everyone ever sent this siege, so a surviving veteran is
        // never re-drafted into a later wave.
        public long[] Batch = Array.Empty<long>();
        public long[] Committed = Array.Empty<long>();
        public int BatchNumber;
        public const int BatchSize = 5;
        internal const float RepairQuietSeconds = 30, RepairBatchSeconds = 5;

        internal bool RepairBatchDue(float dt, bool danger)
        {
            if (danger)
            {
                RepairDelay = RepairQuietSeconds;
                return false;
            }
            RepairDelay = Math.Max(0, RepairDelay - dt);
            if (!RepairOrdered || RepairDelay > 0) return false;
            RepairDelay = RepairBatchSeconds;
            return true;
        }

        internal bool Fallen => Ring >= 3;

        /// <summary>
        /// Size of the escort wave.
        ///
        /// The escort now escalates as the siege drags on instead of hovering at
        /// a flat eight to ten. Each assault adds one step, a successful defence
        /// steps it back down, and the wave tops out at twenty-four so the battle
        /// keeps growing without a losing colony being buried instantly. Ring
        /// still matters: pressing into an inner wall brings more of them.
        /// </summary>
        internal static int EscortCount(int escalation, int ring, int guards)
        {
            int step = Math.Max(0, Math.Min(EscortSteps, escalation));
            int size = EscortBase + step * EscortStep + ring * 2 + guards / 12;
            return Math.Max(4, Math.Min(EscortMax, size));
        }

        private const int EscortBase = 8;
        private const int EscortStep = 2;
        private const int EscortMax = 24;
        private const int EscortSteps = (EscortMax - EscortBase) / EscortStep;

        /// <summary>
        /// How far outward from the impact the escort is rallied from. Raise it
        /// with the wave size or a large escort simply cannot be gathered: the
        /// straight-line band is the only place they are recruited from.
        /// </summary>
        internal static float EscortRadius(int radius) => Math.Max(140, Math.Min(260, 130 + radius * .22f));

        internal static bool EscortInRange(int radius, float distanceSquared, float outwardDot) =>
            outwardDot > 0 && distanceSquared <= EscortRadius(radius) * EscortRadius(radius);

        internal SiegeKind NextKind => Attacks % 2 == 0 ? SiegeKind.Armored : SiegeKind.Colossal;
        internal static float PeaceSeconds(int outerRadius, bool victory) =>
            Math.Min(720, (victory ? 295 : 210) + Math.Max(0, outerRadius - 50) * 1.2f);

        internal void ScheduleRaid(float peaceSeconds, int customSeconds)
        {
            // A custom delay includes the warning phase. Short delays still
            // show a warning, while longer ones keep a distinct peace phase.
            ScheduledWarning = customSeconds > 0 ? Math.Min(135, Math.Max(1, customSeconds / 2)) : 0;
            Cooldown = customSeconds > 0 ? customSeconds - ScheduledWarning : peaceSeconds;
        }
        internal void LoseLine(float cooldown)
        {
            if (Breached && Ring >= 0 && Ring < 3)
            {
                LostBreachX[Ring] = TargetX;
                LostBreachY[Ring] = TargetY;
                LostBreaches |= 1 << Ring;
            }
            // Giving up a line makes the next assault larger. The defender lost
            // ground, so the pressure goes up rather than resetting with the
            // battle.
            Escalation = Math.Min(EscortSteps, Escalation + 1);
            End(cooldown);
            Ring = Math.Min(3, Ring + 1);
            Rebuilding = false;
        }

        internal bool Warning => Kind != SiegeKind.None && Attacker == 0;
        internal bool Active => Kind != SiegeKind.None && Attacker > 0;
        internal bool Confirmed(bool attackerPresent) => Active && (attackerPresent || Breached || Withdrawing);

        /// <summary>
        /// Whether the wave on the wall has been mauled enough to commit the
        /// next one. Four fifths gone counts as spent: the survivors keep
        /// fighting, but they are no longer a line, so reinforcements are
        /// released. An empty batch also counts, so the first wave ever sent
        /// is treated as spent and the second can follow it.
        /// </summary>
        internal static bool BatchSpent(int sent, int alive)
        {
            if (sent <= 0) return true;
            return (sent - alive) * 5 >= sent * 4;
        }

        internal bool WaitForGuards(int ready)
        {
            const float maxWait = 30, interval = 5;
            if (ready >= 3 || RallyWait >= maxWait) return false;
            Countdown = Math.Min(interval, maxWait - RallyWait);
            RallyWait += Countdown;
            return true;
        }

        internal void End(float cooldown)
        {
            Countdown = ActiveSeconds = Sample = 0;
            Cooldown = cooldown;
            ScheduledWarning = 0;
            Attacker = 0;
            Kind = SiegeKind.None;
            Side = -1;
            LanePlanned = false;
            RallyWait = 0;
            Breached = Withdrawing = false;
            WithdrawalSeconds = DangerSeconds = 0;
            InitialGuards = InvasionCount = 0;
            BreachPourUntil = BreachPourAt = 0;
            AssaultTitans = Array.Empty<long>();
            Batch = Array.Empty<long>();
            Committed = Array.Empty<long>();
            BatchNumber = 0;
        }

        internal void Validate()
        {
            if ((int)Kind < 0 || Kind > SiegeKind.Colossal || Attacker < 0 ||
                (Kind != SiegeKind.None && (Side < 0 || Side > 3))) { End(90); return; }
            if (Kind == SiegeKind.None) Attacker = 0;
            Sample = Bound(Sample,5);
            Cooldown = Bound(Cooldown, 720);
            ScheduledWarning = Bound(ScheduledWarning, 135);
            Countdown = Bound(Countdown, 135);
            RallyWait = Bound(RallyWait, 30);
            ActiveSeconds = Bound(ActiveSeconds, 720);
            Ring = Math.Max(0, Math.Min(3, Ring));
            Attacks = Math.Max(0, Math.Min(10000, Attacks));
            Escalation = Math.Max(0, Math.Min(EscortSteps, Escalation));
            InitialGuards = Math.Max(0, Math.Min(256, InitialGuards));
            InvasionCount = Math.Max(0, Math.Min(256, InvasionCount));
            WithdrawalSeconds = Bound(WithdrawalSeconds, 240);
            DangerSeconds = Bound(DangerSeconds, 120);
            RepairDelay = Bound(RepairDelay, 60);
            BatchNumber = Math.Max(0, Math.Min(1000, BatchNumber));
            Batch = Batch ?? Array.Empty<long>();
            if (Batch.Length > BatchSize) Array.Resize(ref Batch, BatchSize);
            Committed = Committed ?? Array.Empty<long>();
            if (Committed.Length > 256) Array.Resize(ref Committed, 256);
            if (Defenses == null || Defenses.Length != 12) Defenses = new WallDefense[12];
            foreach (WallDefense defense in Defenses)
                if (defense != null)
                {
                    defense.Defenders = defense.Defenders ?? Array.Empty<long>();
                    if (defense.Defenders.Length > 125) Array.Resize(ref defense.Defenders, 125);
                }
            AssaultTitans = AssaultTitans ?? Array.Empty<long>();
            if (AssaultTitans.Length > 11) Array.Resize(ref AssaultTitans, 11);
            LostBreachX = LostBreachX != null && LostBreachX.Length == 3 ? LostBreachX : new int[3];
            LostBreachY = LostBreachY != null && LostBreachY.Length == 3 ? LostBreachY : new int[3];
            LostBreaches &= 7;
            if (Fallen) { End(0); Rebuilding = false; }
        }

        private static float Bound(float value,float max) =>
            float.IsNaN(value) || float.IsInfinity(value) ? 0 : Math.Max(0, Math.Min(max,value));
    }
}
