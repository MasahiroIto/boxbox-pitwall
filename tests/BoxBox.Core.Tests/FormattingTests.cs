using Xunit;

namespace BoxBox.Core.Tests;

public class FormattingTests
{
    [Theory]
    [InlineData(138.412, "2:18.412")]
    [InlineData(59.9996, "1:00.000")]
    [InlineData(45.1, "45.100")]
    [InlineData(null, "—")]
    [InlineData(0.0, "—")]
    public void LapTime(double? seconds, string expected) => Assert.Equal(expected, Formatting.LapTime(seconds));

    [Theory]
    [InlineData(6138.9, "1:42:18")]
    [InlineData(59.0, "0:00:59")]
    [InlineData(-5.0, "0:00:00")]
    public void Clock(double seconds, string expected) => Assert.Equal(expected, Formatting.Clock(seconds));

    [Theory]
    [InlineData(51780.0, "14:23")]
    [InlineData(90000.0, "01:00")]
    public void TimeOfDay(double seconds, string expected) => Assert.Equal(expected, Formatting.TimeOfDay(seconds));

    [Fact]
    public void Liters()
    {
        Assert.Equal("23.1 L", Formatting.Liters(23.14));
        Assert.Equal("+51.8 L", Formatting.Liters(51.8, signed: true));
        Assert.Equal("—", Formatting.Liters(null));
    }
}
