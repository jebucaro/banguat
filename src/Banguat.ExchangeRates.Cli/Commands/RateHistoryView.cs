using System.Globalization;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common.Dates;
using Banguat.ExchangeRates.Features;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace Banguat.ExchangeRates.Cli.Commands;

internal static class RateHistoryView
{
    public static IRenderable Render(LookupRateHistory.Response result)
    {
        SeriesStats? stats = SeriesStats.From(result.History.Select(p => (p.Date, p.Buy)).ToList());
        StatGrid? summary = stats is null
            ? null
            : BuildSummary(stats, result.History, result.History.Count > 1);

        return new Rows(BuildHeader(result, summary), BuildTable(result.History));
    }

    private static Panel BuildHeader(LookupRateHistory.Response result, StatGrid? summary)
    {
        string first = Format(result.History.Min(p => p.Date));
        string last = Format(result.History.Max(p => p.Date));
        string points = result.Count == 1 ? "1 point" : $"{result.Count} points";

        return HeaderCard.Create(
            HeaderCard.CurrencyLabel(result.Currency, result.CurrencyAlias),
            $"{first} → {last}   {points}",
            summary);
    }

    private static StatGrid BuildSummary(SeriesStats stats, IReadOnlyList<LookupRateHistory.RatePoint> points,
        bool includeChange)
    {
        // The header already names the range, so the year is only repeated when the series crosses a year boundary.
        string dateFormat = points.Min(p => p.Date).Year == points.Max(p => p.Date).Year ? "MM-dd" : IsoDate.Format;

        List<(string Label, string Value)> cells =
        [
            ("Low", $"[green]{Plain(stats.Low)}[/] [grey]({Format(stats.LowDate, dateFormat)})[/]"),
            ("High", $"[red]{Plain(stats.High)}[/] [grey]({Format(stats.HighDate, dateFormat)})[/]"),
            ("Average", $"[yellow]{stats.Average.ToString("F4", CultureInfo.InvariantCulture)}[/]")
        ];

        if (includeChange)
        {
            cells.Add(("Change", BuildChange(stats)));
        }

        return new StatGrid(cells);
    }

    private static string BuildChange(SeriesStats stats)
    {
        (string arrow, string color) = stats.ChangeAbsolute switch
        {
            > 0 => ("▲", "green"),
            < 0 => ("▼", "red"),
            _ => ("■", "grey")
        };

        string absolute = stats.ChangeAbsolute.ToString("+0.0000;-0.0000;0.0000", CultureInfo.InvariantCulture);
        string percent = stats.ChangePercent is { } value
            ? value.ToString("+0.00;-0.00;0.00", CultureInfo.InvariantCulture) + "%"
            : "n/a";

        return $"[{color}]{arrow} {absolute}[/] [grey]({percent})[/]";
    }

    private static Table BuildTable(IReadOnlyList<LookupRateHistory.RatePoint> points)
    {
        Table table = new Table().Border(TableBorder.Rounded);
        table.AddColumn("[bold]Date[/]");
        table.AddColumn(new TableColumn("[bold]Buy[/]").RightAligned());
        table.AddColumn(new TableColumn("[bold]Sell[/]").RightAligned());

        foreach (LookupRateHistory.RatePoint point in points)
        {
            table.AddRow(
                new Markup($"[grey]{Format(point.Date)}[/]"),
                new Markup($"[green]{Plain(point.Buy)}[/]"),
                new Markup($"[green]{Plain(point.Sell)}[/]"));
        }

        return table;
    }

    private static string Format(DateOnly date, string format = IsoDate.Format)
    {
        return date.ToString(format, CultureInfo.InvariantCulture);
    }

    private static string Plain(decimal value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}