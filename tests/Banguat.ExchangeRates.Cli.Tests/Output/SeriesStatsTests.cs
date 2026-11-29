using Banguat.ExchangeRates.Cli.Output;

namespace Banguat.ExchangeRates.Cli.Tests.Output;

public class SeriesStatsTests
{
    private static (DateOnly Date, decimal Value) P(int day, decimal value)
    {
        return (new DateOnly(2026, 1, day), value);
    }

    [Fact]
    public void From_Series_ComputesLowHighAverageAndChange()
    {
        SeriesStats stats = SeriesStats.From([P(1, 7.60m), P(2, 7.70m), P(3, 7.65m)])!;

        Assert.Equal(7.60m, stats.Low);
        Assert.Equal(new DateOnly(2026, 1, 1), stats.LowDate);
        Assert.Equal(7.70m, stats.High);
        Assert.Equal(new DateOnly(2026, 1, 2), stats.HighDate);
        Assert.Equal(7.65m, stats.Average);
        Assert.Equal(0.05m, stats.ChangeAbsolute);
        Assert.Equal(0.658m, stats.ChangePercent!.Value, 3);
    }

    [Fact]
    public void From_Empty_ReturnsNull()
    {
        Assert.Null(SeriesStats.From([]));
    }

    [Fact]
    public void From_FirstValueZero_HasNoPercentChange()
    {
        SeriesStats stats = SeriesStats.From([P(1, 0m), P(2, 1m)])!;

        Assert.Null(stats.ChangePercent);
        Assert.Equal(1m, stats.ChangeAbsolute);
    }

    [Fact]
    public void From_SinglePoint_HasNoChange()
    {
        SeriesStats stats = SeriesStats.From([P(1, 7.65m)])!;

        Assert.Equal(stats.Low, stats.High);
        Assert.Equal(0m, stats.ChangeAbsolute);
    }
}
