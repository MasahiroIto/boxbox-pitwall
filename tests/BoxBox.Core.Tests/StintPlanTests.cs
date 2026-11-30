using System.Linq;
using BoxBox.Core.Fuel;
using BoxBox.Core.Map;
using BoxBox.Core.Model;
using BoxBox.Core.Timing;
using Xunit;

namespace BoxBox.Core.Tests;

public class StintPlanTests
{
    [Fact]
    public void SprintWithEnoughFuelNeedsNoStop()
    {
        var plan = StintPlan.Build(fuel: 60, perLap: 3, lapsToGo: 15, tankCapacity: 100)!;
        Assert.Equal(0, plan.Stops);
        Assert.Equal(0, plan.AddNow!.Value, 3);
        Assert.Null(plan.WindowOpensInLaps);
    }

    [Fact]
    public void SprintShortOfFuelAddsOnlyWhatIsMissing()
    {
        var plan = StintPlan.Build(fuel: 30, perLap: 3, lapsToGo: 15, tankCapacity: 100)!;
        Assert.Equal(1, plan.Stops);
        Assert.Equal(15, plan.AddNow!.Value, 3);
        Assert.Equal(15, plan.TotalToAdd, 3);
    }

    [Fact]
    public void EnduranceCapsAddNowAtTheTank()
    {
        // 6 h race: 150 laps at 3 L = 450 L, 80 L tank, 50 L in the tank now.
        var plan = StintPlan.Build(fuel: 50, perLap: 3, lapsToGo: 150, tankCapacity: 80)!;
        Assert.Equal(450, plan.FuelToFinish, 3);
        Assert.Equal(400, plan.TotalToAdd, 3);
        Assert.Equal(30, plan.AddNow!.Value, 3);        // only 30 L fit, not 400 L
        Assert.Equal(5, plan.Stops);                     // 400 / 80
        Assert.Equal(80 / 3.0, plan.FullTankLaps!.Value, 3);
        // 5 full tanks from a stop now carry 400 L; 450 L are needed, so wait 50 L = 16.7 laps.
        Assert.Equal(50 / 3.0, plan.WindowOpensInLaps!.Value, 3);
        Assert.Equal(50 / 3.0, plan.WindowClosesInLaps!.Value, 3);
    }

    [Fact]
    public void LastStopWindowOpensWhenTheRestFitsInOneTank()
    {
        // 30 laps to go = 90 L; 40 L in, 80 L tank: one stop, open once 80 L covers the rest.
        var plan = StintPlan.Build(fuel: 40, perLap: 3, lapsToGo: 30, tankCapacity: 80)!;
        Assert.Equal(1, plan.Stops);
        Assert.Equal(10 / 3.0, plan.WindowOpensInLaps!.Value, 3);
        Assert.Equal(40 / 3.0, plan.WindowClosesInLaps!.Value, 3);
        Assert.Equal(40, plan.AddNow!.Value, 3);
    }

    [Fact]
    public void UnknownTankFallsBackToSprintAnswer()
    {
        var plan = StintPlan.Build(fuel: 30, perLap: 3, lapsToGo: 150, tankCapacity: null)!;
        Assert.Null(plan.AddNow);
        Assert.Equal(420, plan.TotalToAdd, 3);
    }

    [Fact]
    public void NoPlanWithoutFuelAverage()
    {
        Assert.Null(StintPlan.Build(fuel: 30, perLap: null, lapsToGo: 10, tankCapacity: 80));
    }
}

public class LapTimeTrackerTests
{
    [Fact]
    public void MedianIgnoresOneSlowLapAndPitLaps()
    {
        var t = new LapTimeTracker();
        t.Update(null, false);
        t.Update(120, false);           // first value only remembered
        t.Update(121, false);
        t.Update(119, false);
        t.Update(119, true);            // entered the pit lane
        t.Update(180, true);            // in-lap: ignored
        t.Update(150, false);           // out-lap: ignored
        t.Update(150.5, false);         // spin lap counts but the median holds
        t.Update(120, false);
        // Recorded: 121, 119, 150.5, 120 -> median 120.5, far from the 150.5 spin lap.
        Assert.Equal(120.5, t.Typical!.Value, 3);
    }
}

public class TrackMapTests
{
    /// <summary>Drive round a circle of radius 100 with lap distance pct.</summary>
    private static void DriveLap(TrackMap map, double from, double to, int steps, bool inPit = false)
    {
        for (var i = 0; i <= steps; i++)
        {
            var pct = from + (to - from) * i / steps;
            var a = pct * 2 * System.Math.PI;
            map.Feed(pct - System.Math.Floor(pct), 100 * System.Math.Cos(a), 100 * System.Math.Sin(a), inPit);
        }
    }

    [Fact]
    public void LearnsOutlineFromOneCleanLap()
    {
        var map = new TrackMap();
        DriveLap(map, 0.5, 0.999, 200);  // first partial lap: no map yet
        Assert.False(map.IsReady);
        DriveLap(map, 1.001, 2.001, 800);
        Assert.True(map.IsReady);
        Assert.True(map.RecordedNow);

        var quarter = map.PointAt(0.25)!.Value;
        Assert.Equal(0, quarter.X, 0);
        Assert.Equal(100, quarter.Y, 0);
        var start = map.PointAt(0)!.Value;
        Assert.Equal(100, start.X, 0);
    }

    [Fact]
    public void LapThroughThePitLaneIsNotUsed()
    {
        var map = new TrackMap();
        DriveLap(map, 0.9, 0.999, 50);
        DriveLap(map, 1.001, 1.5, 300);
        DriveLap(map, 1.5, 1.6, 50, inPit: true);
        DriveLap(map, 1.6, 2.001, 300);
        Assert.False(map.IsReady);
    }

    [Fact]
    public void DriftIsSpreadOverTheLap()
    {
        var map = new TrackMap();
        map.Feed(0.95, 0, 0, false);
        // Straight-line "lap" whose end lands 10 m off the start; after correction the loop closes.
        for (var i = 0; i <= 500; i++)
        {
            var pct = 0.001 + 0.999 * i / 500.0;
            map.Feed(pct >= 1 ? pct - 1 : pct, i, 10.0 * i / 500, false);
        }

        map.Feed(0.002, 500, 10, false);
        Assert.True(map.IsReady);
        var p0 = map.Points[0];
        var pEnd = map.PointAt(0.9999)!.Value;
        Assert.True(System.Math.Abs(p0.Y - pEnd.Y) < 1);
    }
}

public class EngineLapRaceTests
{
    [Fact]
    public void LapLimitedRaceCountsLaps()
    {
        var engine = new PitwallEngine();
        SessionSnapshot Snap(int laps, double fuel) => new SessionSnapshot
        {
            SimName = "iRacing",
            TrackName = "Spa",
            TotalLaps = 20,
            SessionTimeLeftSec = 99999,
            TankCapacityLiters = 100,
            PlayerCompletedLaps = laps,
            PlayerFuelLiters = fuel,
            Cars = new[] { new CarSnapshot { CarId = "1", IsPlayer = true, LastLapSec = 120, LapDistPct = 0 } }.ToList(),
        };

        engine.Update(Snap(0, 60));
        engine.Update(Snap(1, 57));
        var s = engine.Update(Snap(2, 54));
        Assert.Equal(18, s.LapsToGo!.Value, 3);
        Assert.Equal(54, s.FuelToFinish!.Value, 3);
        Assert.Equal(0, s.StopsToFinish);
    }
}
