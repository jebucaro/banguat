using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Features;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests;

public class RateHistoryViewTests
{
    private static string Render(IReadOnlyList<(int Day, decimal Buy, decimal Sell)> rows, int width = 100)
    {
        DateOnly start = new(2026, 1, 1);
        List<LookupRateHistory.RatePoint> points = rows
            .Select(r => new LookupRateHistory.RatePoint(start.AddDays(r.Day - 1), r.Buy, r.Sell)).ToList();
        LookupRateHistory.Response result = new(2, "USD", points.Count, points);

        TestConsole console = new TestConsole().Width(width);
        console.Write(RateHistoryView.Render(result));
        return console.Output;
    }

    [Fact]
    public void Render_Series_ShowsSummaryStatsAndEveryRow()
    {
        string output = Render([(1, 7.60m, 7.61m), (2, 7.70m, 7.71m), (3, 7.65m, 7.66m)]);

        Assert.Contains("USD (code 2)", output);
        Assert.Contains("3 points", output);
        Assert.Contains("Low", output);
        Assert.Contains("7.60", output);
        Assert.Contains("2026-01-01", output);
        Assert.Contains("High", output);
        Assert.Contains("7.70", output);
        Assert.Contains("Average", output);
        Assert.Contains("7.65", output);
        Assert.Contains("▲", output);
        Assert.Contains("2026-01-03", output);
    }

    [Fact]
    public void Render_Series_PutsTheStatsInsideTheHeaderCard()
    {
        string[] lines = Render([(1, 7.60m, 7.61m), (2, 7.70m, 7.71m)]).Split('\n');

        Assert.Single(lines, l => l.Contains('╭') && l.Trim().StartsWith('╭') && !l.Contains('┬'));
        Assert.Contains(lines, l => l.Contains("Average") && l.StartsWith('│'));
    }

    [Fact]
    public void Render_SeriesWithinOneYear_ShowsShortDatesInTheStats()
    {
        string stats = string.Join('\n', Render([(1, 7.60m, 7.61m), (3, 7.70m, 7.71m)]).Split('\n').Take(5));

        Assert.Contains("(01-01)", stats);
        Assert.Contains("(01-03)", stats);
    }

    [Fact]
    public void Render_SeriesAcrossYears_KeepsTheYearInTheStats()
    {
        string stats = string.Join('\n', Render([(1, 7.60m, 7.61m), (400, 7.70m, 7.71m)], 120).Split('\n').Take(5));

        Assert.Contains("(2026-01-01)", stats);
        Assert.Contains("(2027-02-04)", stats);
    }

    [Fact]
    public void Render_FallingSeries_ShowsDownArrow()
    {
        Assert.Contains("▼", Render([(1, 7.70m, 7.71m), (2, 7.60m, 7.61m)]));
    }

    [Fact]
    public void Render_FlatSeries_ShowsNeutralChange()
    {
        Assert.Contains("■", Render([(1, 7.65m, 7.66m), (2, 7.65m, 7.66m), (3, 7.65m, 7.66m)]));
    }

    [Fact]
    public void Render_Series_DoesNotDrawASparkline()
    {
        string output = Render([(1, 7.60m, 7.61m), (2, 7.70m, 7.71m), (3, 7.65m, 7.66m)]);

        Assert.DoesNotContain(output, c => "▁▂▃▄▅▆▇█".Contains(c));
    }

    [Fact]
    public void Render_SinglePoint_ShowsTheRowWithoutChange()
    {
        string output = Render([(1, 7.65m, 7.66m)]);

        Assert.Contains("1 point", output);
        Assert.Contains("2026-01-01", output);
        Assert.DoesNotContain("Change", output);
    }

    [Fact]
    public void Render_FirstBuyIsZero_ShowsNotApplicablePercent()
    {
        Assert.Contains("n/a", Render([(1, 0m, 0m), (2, 1m, 1m)]));
    }

    [Fact]
    public void Render_YearOfRows_KeepsEveryRow()
    {
        List<(int Day, decimal Buy, decimal Sell)> rows =
            Enumerable.Range(1, 366).Select(i => (i, 7m + (i / 1000m), 7m + (i / 1000m))).ToList();

        string output = Render(rows, 80);

        Assert.Contains("2026-01-01", output);
        Assert.Contains("2027-01-01", output);
    }
}