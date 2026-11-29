using System;
using AotWings;

internal static class SiegePressureTests
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static void Main()
    {
        var state = new SiegeProgress { InitialGuards = 6 };
        Require(state.NextKind == SiegeKind.Armored && !state.Fallen, "Start with the outer wall and an armored attack.");
        Require(!WallDefense.Overwhelmed(0, 0), "An empty patrol does not have casualties.");
        Require(SiegeProgress.EscortCount(1, 0, 0) == 8, "Initial raid calls for eight local escorts.");
        Require(SiegeProgress.EscortCount(5, 2, 60) == 10, "Raid growth is capped.");
        Require(SiegeProgress.EscortInRange(384, 185 * 185, 1) &&
            !SiegeProgress.EscortInRange(384, 221 * 221, 1) &&
            !SiegeProgress.EscortInRange(384, 90 * 90, -1),
            "Large maps rally nearby wanderers on the attacked side and exclude distant or opposite-side titans.");
        var warning = new SiegeProgress { Kind = SiegeKind.Armored, Side = 0, Countdown = 105 };
        warning.Validate();
        Require(warning.Warning && warning.Countdown == 105, "Large maps retain their longer evacuation warning on reload.");
        Require(!warning.Confirmed(false) && !warning.Confirmed(true),
            "A scheduled assault must not report contact even if another titan is nearby.");
        var missingAttacker = new SiegeProgress { Kind = SiegeKind.Armored, Side = 0, Attacker = 99 };
        Require(!missingAttacker.Confirmed(false) && missingAttacker.Confirmed(true),
            "A boss ID alone is not proof of contact.");
        missingAttacker.Breached = true;
        Require(missingAttacker.Confirmed(false), "Confirmed breaches remain visible after the breacher leaves.");
        warning.LanePlanned = true;
        warning.TargetX = 112;
        warning.TargetY = 97;
        warning.SpawnX = 112;
        warning.SpawnY = 80;
        var savedWarning = Newtonsoft.Json.JsonConvert.DeserializeObject<SiegeProgress>(
            Newtonsoft.Json.JsonConvert.SerializeObject(warning));
        savedWarning.Validate();
        Require(savedWarning.LanePlanned && savedWarning.TargetX == 112 && savedWarning.TargetY == 97 &&
            savedWarning.SpawnX == 112 && savedWarning.SpawnY == 80 && savedWarning.Side == 0,
            "The warned approach must survive save and reload.");
        Require(!savedWarning.WaitForGuards(3), "A ready defense needs no added delay.");
        for (int interval = 0; interval < 6; interval++)
            Require(savedWarning.WaitForGuards(0), "Give the defense a finite extra muster period.");
        Require(!savedWarning.WaitForGuards(0) && savedWarning.RallyWait == 30,
            "An empty line cannot pause an assault indefinitely.");
        savedWarning.End(25);
        Require(!savedWarning.LanePlanned && savedWarning.RallyWait == 0, "The next raid prepares its own lane.");
        state.Attacks++;
        state.InvasionCount = 3;
        state.Breached = true;
        state.ActiveSeconds = 45;
        Require(!WallDefense.Overwhelmed(10, 2), "Exactly 80% casualties does not trigger withdrawal.");
        Require(WallDefense.Overwhelmed(10, 1), "Above 80% casualties triggers withdrawal.");
        Require(!WallDefense.Overwhelmed(5, 1) && WallDefense.Overwhelmed(5, 0),
            "Small patrols use the same strict percentage.");
        state.ActiveSeconds = 101;
        Require(WallDefense.Face(-14, 2) == 3 && WallDefense.Face(0, -14) == 0 &&
            WallDefense.Face(14, 0) == 1 && WallDefense.Face(2, 11) == 2,
            "Patrol sectors match the phase's south, east, north and west faces.");
        state.Withdrawing = true;
        state.TargetX = 112;
        state.TargetY = 97;
        state.LoseLine(260);
        Require(state.Ring == 1 && !state.Withdrawing && !state.Active && state.Cooldown == 260 &&
            state.NextKind == SiegeKind.Colossal, "A defeat advances one line and schedules the next attack.");
        Require(state.LostBreaches == 1 && state.LostBreachX[0] == 112 && state.LostBreachY[0] == 97,
            "The former breach remains available for routing.");

        state.End(350);
        state.Rebuilding = true;
        Require(state.Ring == 1 && state.Rebuilding && state.Cooldown == 350, "Victory retains the current line.");
        state.LoseLine(300);
        Require(state.Ring == 2 && !state.Fallen, "The final wall remains after two defeats.");
        state.LoseLine(0);
        Require(state.Ring == 3 && state.Fallen, "The third defeat ends scheduled attacks.");
        state.Validate();
        Require(state.Fallen && !state.Active && !state.Warning && state.LostBreachX[0] == 112,
            "Restoring a fallen world preserves its history.");

        var active = new SiegeProgress { Ring = 1, Attacker = 24, Kind = SiegeKind.Colossal,
            Side = 1, Breached = true, Withdrawing = true, WithdrawalSeconds = 18, AssaultTitans = new long[] { 25, 26 } };
        active.RepairDelay = 30;
        active.RepairOrdered = true;
        active.Defenses[5] = new WallDefense { Defenders = new long[] { 7, 8 }, Withdrawing = true };
        string json = Newtonsoft.Json.JsonConvert.SerializeObject(active);
        var resumed = Newtonsoft.Json.JsonConvert.DeserializeObject<SiegeProgress>(json);
        resumed.Validate();
        Require(resumed.Active && resumed.Withdrawing && resumed.WithdrawalSeconds == 18 &&
            resumed.AssaultTitans.Length == 2, "An active retreat survives a save and load.");
        Require(resumed.RepairOrdered && resumed.RepairDelay == 30 && resumed.Defenses[5].Withdrawing &&
            resumed.Defenses[5].Defenders[1] == 8 && resumed.Defenses[4] == null,
            "Repair and the affected sector's independent withdrawal survive save and load.");
        Require(!resumed.RepairBatchDue(75, true), "A queued repair never advances during an attack.");
        Require(!resumed.RepairBatchDue(29, false) && resumed.RepairBatchDue(1, false),
            "The first batch waits for thirty peaceful seconds.");
        Require(!resumed.RepairBatchDue(4, false) && resumed.RepairBatchDue(1, false),
            "Subsequent batches are spaced five seconds apart.");
        Require(!resumed.RepairBatchDue(1, true) && !resumed.RepairBatchDue(29, false),
            "New contact stops repairs and resets the safe interval.");
        Require(SiegeProgress.PeaceSeconds(200, true) > SiegeProgress.PeaceSeconds(70, true),
            "Longer routes receive a longer peace window.");
        Console.WriteLine("PASS recurring siege, invasion thresholds, three wall losses, rebuilding and active retreat save.");
    }
}
