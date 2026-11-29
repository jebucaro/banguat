namespace Banguat.ExchangeRates.Cli.Output;

public sealed record SeriesStats(
    decimal Low,
    DateOnly LowDate,
    decimal High,
    DateOnly HighDate,
    decimal Average,
    decimal ChangeAbsolute,
    decimal? ChangePercent)
{
    public static SeriesStats? From(IReadOnlyList<(DateOnly Date, decimal Value)> points)
    {
        if (points.Count == 0)
        {
            return null;
        }

        (DateOnly Date, decimal Value) low = points.MinBy(p => p.Value);
        (DateOnly Date, decimal Value) high = points.MaxBy(p => p.Value);
        decimal first = points[0].Value;
        decimal change = points[^1].Value - first;

        return new SeriesStats(
            low.Value, low.Date, high.Value, high.Date,
            points.Average(p => p.Value),
            change,
            first == 0 ? null : change / first * 100);
    }
}
