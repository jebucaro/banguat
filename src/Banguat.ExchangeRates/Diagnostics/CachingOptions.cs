namespace Banguat.ExchangeRates.Diagnostics;

public sealed class CachingOptions
{
    public const string SectionName = "Caching";

    // Keyed by SOAP operation name, e.g. "TipoCambioRangoMoneda".
    public Dictionary<string, TimeSpan> DurationOverrides { get; init; } = new();
}