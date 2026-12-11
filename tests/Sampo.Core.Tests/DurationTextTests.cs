using Sampo.Core.Settings;

namespace Sampo.Core.Tests;

public class DurationTextTests
{
    [Theory]
    [InlineData("90s", 90)]
    [InlineData("15m", 900)]
    [InlineData("1h30m", 5400)]
    [InlineData("2d", 172800)]
    [InlineData("1.5h", 5400)]
    [InlineData(" 10M ", 600)]
    [InlineData("01:00:00", 3600)]
    public void Parses(string text, int seconds) => Assert.Equal(TimeSpan.FromSeconds(seconds), DurationText.Parse(text));

    [Theory]
    [InlineData("")]
    [InlineData("15")]
    [InlineData("m")]
    [InlineData("0m")]
    [InlineData("1x")]
    [InlineData("-5m")]
    [InlineData("99999999999999999999d")]
    public void Rejects(string text) => Assert.False(DurationText.TryParse(text, out _));

    [Theory]
    [InlineData(5400, "1h30m")]
    [InlineData(30, "30s")]
    [InlineData(90061, "1d1h1m1s")]
    [InlineData(0, "0s")]
    public void Formats(int seconds, string expected) => Assert.Equal(expected, DurationText.Format(TimeSpan.FromSeconds(seconds)));

    [Theory]
    [InlineData("7:30", 7, 30)]
    [InlineData("07:30", 7, 30)]
    [InlineData("23:59", 23, 59)]
    public void Parses_times_of_day(string text, int hour, int minute) =>
        Assert.Equal(new TimeOnly(hour, minute), DurationText.ParseTimeOfDay(text));

    [Theory]
    [InlineData("24:00")]
    [InlineData("7h30")]
    [InlineData("")]
    public void Rejects_bad_times_of_day(string text) => Assert.False(DurationText.TryParseTimeOfDay(text, out _));
}
