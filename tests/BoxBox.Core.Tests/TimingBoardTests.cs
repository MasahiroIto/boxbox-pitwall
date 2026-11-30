using System.Collections.Generic;
using System.Linq;
using BoxBox.Core.Model;
using BoxBox.Core.Timing;
using Xunit;

namespace BoxBox.Core.Tests;

public class TimingBoardTests
{
    private static CarSnapshot Car(string id, int classPos, double? gap, int laps = 10, double pct = 0.5,
        string cls = "GT3", bool player = false, bool pit = false, double? best = 140, double? last = 141) =>
        new CarSnapshot
        {
            CarId = id, Number = id, TeamName = "Team " + id, ClassName = cls,
            Position = classPos, ClassPosition = classPos, GapToClassLeaderSec = gap,
            CompletedLaps = laps, LapDistPct = pct, IsPlayer = player, InPitLane = pit,
            BestLapSec = best, LastLapSec = last,
        };

    private static SessionSnapshot Session(double time, params CarSnapshot[] cars) =>
        new SessionSnapshot { SessionTimeSec = time, Cars = cars.ToList() };

    [Fact]
    public void ShowsOnlyPlayersClassInClassOrder()
    {
        var board = new TimingBoard();
        var rows = board.Update(Session(0,
            Car("2", 2, 5.0, player: true),
            Car("9", 1, 0.0, cls: "LMP2"),
            Car("1", 1, 0.0),
            Car("3", 3, 7.5)));

        Assert.Equal(new[] { "1", "2", "3" }, rows.Select(r => r.Number));
        Assert.True(rows[1].IsPlayer);
    }

    [Fact]
    public void GapAndIntervalText()
    {
        var board = new TimingBoard();
        var rows = board.Update(Session(0,
            Car("1", 1, 0.0),
            Car("2", 2, 12.34),
            Car("3", 3, 18.6)));

        Assert.Equal("Leader", rows[0].GapText);
        Assert.Equal("+12.3", rows[1].GapText);
        Assert.Equal("12.3", rows[1].IntervalText);
        Assert.Equal("+18.6", rows[2].GapText);
        Assert.Equal("6.3", rows[2].IntervalText);
    }

    [Fact]
    public void LappedCarsShowLaps()
    {
        var board = new TimingBoard();
        var rows = board.Update(Session(0,
            Car("1", 1, 0.0, laps: 10, pct: 0.6),
            Car("2", 2, null, laps: 9, pct: 0.4)));

        Assert.Equal("+1 Lap", rows[1].GapText);
        Assert.Equal("1 Lap", rows[1].IntervalText);
    }

    [Fact]
    public void CarJustAcrossTheLineIsNotALapAhead()
    {
        var board = new TimingBoard();
        // Leader has just crossed the line (10 laps, 1%), the second car is about to (9 laps, 99%).
        var rows = board.Update(Session(0,
            Car("1", 1, 0.0, laps: 10, pct: 0.01),
            Car("2", 2, 2.0, laps: 9, pct: 0.99)));

        Assert.Equal("+2.0", rows[1].GapText);
    }

    [Fact]
    public void MarksClassBestLap()
    {
        var board = new TimingBoard();
        var rows = board.Update(Session(0,
            Car("1", 1, 0.0, best: 138.5),
            Car("2", 2, 3.0, best: 138.1),
            Car("3", 3, 5.0, best: null)));

        Assert.False(rows[0].IsClassBest);
        Assert.True(rows[1].IsClassBest);
        Assert.False(rows[2].IsClassBest);
        Assert.Equal("2:18.100", rows[1].BestLapText);
        Assert.Equal("—", rows[2].BestLapText);
    }

    [Fact]
    public void TracksIntervalTrendPerLap()
    {
        var board = new TimingBoard();
        IReadOnlyList<TimingRow> rows = new List<TimingRow>();
        for (var lap = 0; lap < 4; lap++)
        {
            // Car 2 closes 0.3 s per lap on car 1.
            rows = board.Update(Session(lap * 140,
                Car("1", 1, 0.0, laps: lap),
                Car("2", 2, 5.0 - 0.3 * lap, laps: lap)));
        }

        Assert.Equal(IntervalTrend.Closing, rows[1].IntervalTrend);
        Assert.Equal(-0.3, board.Trend.ChangePerLap("2")!.Value, 3);
    }

    [Fact]
    public void TimesPitLaneVisits()
    {
        var board = new TimingBoard();
        board.Update(Session(100, Car("1", 1, 0.0), Car("2", 2, 3.0)));
        board.Update(Session(110, Car("1", 1, 0.0), Car("2", 2, 3.0, pit: true)));
        var during = board.Update(Session(134.3, Car("1", 1, 0.0), Car("2", 2, 3.0, pit: true)));
        Assert.True(during[1].InPitLane);
        Assert.Equal(24.3, during[1].PitElapsedSec!.Value, 3);

        var after = board.Update(Session(177.8, Car("1", 1, 0.0), Car("2", 2, 3.0)));
        Assert.Equal(1, after[1].PitStops);
        Assert.Equal(67.8, after[1].LastPitLaneSec!.Value, 3);
        Assert.Equal("1 · 67.8", after[1].PitText);
    }

    [Fact]
    public void IgnoresPitVisitAlreadyRunningWhenFirstSeen()
    {
        var board = new TimingBoard();
        board.Update(Session(100, Car("1", 1, 0.0, pit: true)));
        board.Update(Session(120, Car("1", 1, 0.0, pit: true)));
        var rows = board.Update(Session(150, Car("1", 1, 0.0)));
        Assert.Equal(0, rows[0].PitStops);
        Assert.Null(rows[0].LastPitLaneSec);
    }
}
