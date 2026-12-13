namespace Banguat.ExchangeRates.Diagnostics;

/// <summary>Cache settings, bound from the <c>Caching</c> configuration section.</summary>
public sealed class CachingOptions
{
    public const string SectionName = "Caching";

    // Keyed by SOAP operation name, e.g. "TipoCambioRangoMoneda".
    /// <summary>
    /// Replaces the cache duration of a SOAP operation. Zero turns caching off; negative values are rejected.
    /// </summary>
    public Dictionary<string, TimeSpan> DurationOverrides { get; init; } = new();
}