using System.Linq;
using BoxBox.Core.Map;
using BoxBox.Core.Model;
using Xunit;

namespace BoxBox.Core.Tests;

public class CarInfoTests
{
    [Theory]
    [InlineData("Ferrari 296 GT3", "Ferrari")]
    [InlineData("Aston Martin Vantage GT3 EVO", "Aston Martin")]
    [InlineData("Mercedes-AMG GT3 2020", "Mercedes")]
    [InlineData("Chevrolet Corvette Z06 GT3.R", "Chevrolet")]
    [InlineData("2023 Porsche 963", "Porsche")]
    [InlineData("Unknownmake X1", "Unknownmake")]
    [InlineData("", "")]
    public void MakeFromCarName(string car, string make)
    {
        Assert.Equal(make, CarInfo.Make(car));
    }

    [Theory]
    [InlineData("Wet", TyreType.Wet, "W")]
    [InlineData("Hard", TyreType.Dry, "D")]
    [InlineData("S", TyreType.Dry, "D")]   // iRacing GT3 dry compound as SimHub reports it
    [InlineData("W", TyreType.Wet, "W")]
    [InlineData("Intermediate", TyreType.Wet, "W")]
    [InlineData("", TyreType.Unknown, "")]
    public void TyreFromCompound(string compound, TyreType type, string letter)
    {
        Assert.Equal(type, CarInfo.TyreTypeOf(compound));
        Assert.Equal(letter, CarInfo.TyreLetter(compound));
    }
}

public class TrackMapLoadTests
{
    [Fact]
    public void LoadsUnorderedSamplesCoveringTheLap()
    {
        var samples = Enumerable.Range(0, 1000)
            .Select(i => (i * 7919 % 1000) / 1000.0)
            .Select(p => (Pct: p, X: 100 * System.Math.Cos(p * 2 * System.Math.PI), Y: 100 * System.Math.Sin(p * 2 * System.Math.PI)));
        var map = new TrackMap();
        Assert.True(map.LoadSamples(samples));
        Assert.False(map.RecordedNow);
        Assert.Equal(100, map.PointAt(0.25)!.Value.Y, 0);
    }

    [Fact]
    public void RejectsSamplesWithAHole()
    {
        var samples = Enumerable.Range(0, 1000).Select(i => i / 1000.0).Where(p => p < 0.4 || p > 0.6)
            .Select(p => (Pct: p, X: p, Y: p));
        Assert.False(new TrackMap().LoadSamples(samples));
    }
}
