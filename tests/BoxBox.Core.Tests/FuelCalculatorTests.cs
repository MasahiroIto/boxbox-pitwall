using BoxBox.Core.Fuel;
using Xunit;

namespace BoxBox.Core.Tests;

public class FuelCalculatorTests
{
    private static void RunLaps(FuelCalculator calc, int fromLap, double startFuel, params double[] perLap)
    {
        var fuel = startFuel;
        calc.Update(fromLap, fuel, false);
        for (var i = 0; i < perLap.Length; i++)
        {
            fuel -= perLap[i];
            calc.Update(fromLap + i + 1, fuel, false);
        }
    }

    [Fact]
    public void NoAverageBeforeFirstLap()
    {
        var calc = new FuelCalculator();
        calc.Update(0, 50, false);
        Assert.Null(calc.AveragePerLap);
        Assert.Null(calc.LapsRemaining());
    }

    [Fact]
    public void AveragesTheLastFiveLaps()
    {
        var calc = new FuelCalculator(5);
        RunLaps(calc, 0, 100, 4.0, 3.0, 3.0, 3.0, 3.0, 3.0);
        Assert.Equal(5, calc.SampleCount);
        Assert.Equal(3.0, calc.AveragePerLap!.Value, 3);
    }

    [Fact]
    public void LapsRemainingUsesCurrentFuel()
    {
        var calc = new FuelCalculator();
        RunLaps(calc, 0, 40, 3.0, 3.0);
        // 34 L left at 3 L per lap.
        Assert.Equal(34 / 3.0, calc.LapsRemaining()!.Value, 3);
    }

    [Fact]
    public void IgnoresLapsWithPitLane()
    {
        var calc = new FuelCalculator();
        calc.Update(0, 50, false);
        calc.Update(1, 47, false);       // 3 L, valid
        calc.Update(1, 46, true);        // enters pit lane during lap 2
        calc.Update(1, 90, true);        // refuelled
        calc.Update(2, 88, false);       // lap 2 touched pit lane: ignored
        calc.Update(3, 85, false);       // 3 L, valid
        Assert.Equal(2, calc.SampleCount);
        Assert.Equal(3.0, calc.AveragePerLap!.Value, 3);
    }

    [Fact]
    public void IgnoresOutliers()
    {
        var calc = new FuelCalculator();
        RunLaps(calc, 0, 100, 3.0, 3.0, 1.0, 3.0);
        Assert.Equal(3, calc.SampleCount);
        Assert.Equal(3.0, calc.AveragePerLap!.Value, 3);
    }

    [Fact]
    public void SessionRestartStartsFresh()
    {
        var calc = new FuelCalculator();
        RunLaps(calc, 0, 100, 3.0, 3.0);
        calc.Update(0, 60, false); // laps went backwards
        calc.Update(1, 57, false);
        Assert.Equal(3, calc.SampleCount);
    }

    [Fact]
    public void FuelToAddAccountsForFuelInTank()
    {
        var calc = new FuelCalculator();
        RunLaps(calc, 0, 30, 3.0, 3.0); // 24 L left
        Assert.Equal(30.0, calc.FuelForLaps(10)!.Value, 3);
        Assert.Equal(6.0, calc.FuelToAddForLaps(10)!.Value, 3);
        Assert.Equal(0.0, calc.FuelToAddForLaps(5)!.Value, 3);
    }

    [Theory]
    [InlineData(600, 120, 0.0, 6.0)]   // 5 laps fit, plus the lap running at zero
    [InlineData(600, 120, 0.5, 5.5)]   // half a lap done already
    [InlineData(0, 120, 0.25, 0.75)]   // clock is out: finish this lap
    public void EstimatesLapsToGo(double timeLeft, double lapTime, double fraction, double expected)
    {
        Assert.Equal(expected, FuelCalculator.EstimateLapsToGo(timeLeft, lapTime, fraction)!.Value, 3);
    }
}
