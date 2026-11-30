using System.Linq;
using BoxBox.Core.Model;
using Xunit;

namespace BoxBox.Core.Tests;

public class PitwallEngineTests
{
    private static SessionSnapshot Snap(int laps, double fuel, double timeLeft, string track = "Spa") =>
        new SessionSnapshot
        {
            SimName = "iRacing",
            TrackName = track,
            SessionTimeSec = laps * 120,
            SessionTimeLeftSec = timeLeft,
            PlayerCompletedLaps = laps,
            PlayerFuelLiters = fuel,
            Cars = new[]
            {
                new CarSnapshot { CarId = "24", Number = "24", ClassName = "GT3", ClassPosition = 1, Position = 1,
                    CompletedLaps = laps, LapDistPct = 0, IsPlayer = true, LastLapSec = 120 },
            }.ToList(),
        };

    [Fact]
    public void CombinesFuelAndTiming()
    {
        var engine = new PitwallEngine();
        engine.Update(Snap(0, 60, 3600));
        engine.Update(Snap(1, 57, 3480));
        var state = engine.Update(Snap(2, 54, 3360));

        Assert.Equal(3.0, state.FuelPerLap!.Value, 3);
        Assert.Equal(18.0, state.FuelLapsRemaining!.Value, 3);
        Assert.Equal(3, state.PlayerLap);
        // 3360 s left at 120 s per lap: 28 laps fit, plus the lap running at zero.
        Assert.Equal(29.0, state.LapsToGo!.Value, 3);
        Assert.Equal(87.0, state.FuelToFinish!.Value, 3);
        Assert.Equal(33.0, state.FuelToAddToFinish!.Value, 3);
        Assert.Single(state.Rows);
        Assert.True(state.Rows[0].IsPlayer);
    }

    [Fact]
    public void NewTrackResetsHistory()
    {
        var engine = new PitwallEngine();
        engine.Update(Snap(0, 60, 3600));
        engine.Update(Snap(1, 57, 3480));
        var state = engine.Update(Snap(2, 54, 3360, track: "Monza"));
        Assert.Null(state.FuelPerLap);
    }
}
