using System.Collections.Generic;
using BoxBox.Core.Model;
using BoxBox.Core.Timing;
using Xunit;

namespace BoxBox.Core.Tests;

public class PitExitTests
{
    private static CarSnapshot Car(string no, double gap, bool me = false, int laps = 10, double pct = 0.5, string cls = "GT3") =>
        new CarSnapshot { CarId = no, Number = no, ClassName = cls, GapToClassLeaderSec = gap, IsPlayer = me, CompletedLaps = laps, LapDistPct = pct };

    [Fact]
    public void DropsBehindCarsWithinThePitLoss()
    {
        var cars = new List<CarSnapshot>
        {
            Car("1", 0), Car("2", 5, me: true), Car("3", 20), Car("4", 40), Car("5", 80),
            Car("GTP", 0, cls: "GTP"),
        };

        var p = PitExit.Predict(cars, lossSec: 50, lapTimeSec: 120, lossLearned: false)!;

        // 5 + 50 = 55 s behind the leader: behind #3 (20) and #4 (40), ahead of #5 (80).
        Assert.Equal(4, p.ClassPosition);
        Assert.Equal("4", p.AheadNumber);
        Assert.Equal(15, p.AheadGapSec!.Value, 3);
        Assert.Equal("5", p.BehindNumber);
        Assert.Equal(25, p.BehindGapSec!.Value, 3);
    }

    [Fact]
    public void LappedCarsUseDistanceTimesLapTime()
    {
        var cars = new List<CarSnapshot>
        {
            Car("1", 0, me: true, laps: 10, pct: 0.5),
            Car("2", 999, laps: 8, pct: 0.9),   // 1.6 laps = 192 s behind; the sim gap is ignored
        };

        var p = PitExit.Predict(cars, lossSec: 60, lapTimeSec: 120, lossLearned: false)!;
        Assert.Equal(1, p.ClassPosition);
        Assert.Equal(132, p.BehindGapSec!.Value, 3);
    }

    [Fact]
    public void MarkerIsThePitLossBackAlongTheLap()
    {
        var cars = new List<CarSnapshot> { Car("1", 0, me: true, pct: 0.1) };
        var p = PitExit.Predict(cars, lossSec: 30, lapTimeSec: 120, lossLearned: false)!;
        Assert.Equal(0.85, p.MapPct!.Value, 3);
    }

    [Fact]
    public void LearnsLossFromInLapAndOutLap()
    {
        var l = new PitLossLearner();
        l.Update(120, false, 120);       // first value only remembered
        l.Update(120.5, false, 120);
        l.Update(120.5, true, 120);      // enters the pit lane
        l.Update(150, true, 120);        // in-lap done while still in the pit lane
        l.Update(150, false, 120);
        l.Update(160, false, 120);       // out-lap
        l.Update(121, false, 120);       // clean lap closes the stop
        Assert.Equal(150 + 160 - 240, l.LossSec!.Value, 3);
    }
}
