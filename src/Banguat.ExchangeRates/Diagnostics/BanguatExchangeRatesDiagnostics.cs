using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace Banguat.ExchangeRates.Diagnostics;

/// <summary>Names a host subscribes to in order to receive the library's traces and metrics.</summary>
public static class BanguatExchangeRatesDiagnostics
{
    /// <summary>The <c>ActivitySource</c> name for traces.</summary>
    public const string ActivitySourceName = "Banguat.ExchangeRates";

    /// <summary>The <c>Meter</c> name for metrics.</summary>
    public const string MeterName = "Banguat.ExchangeRates";

    internal static readonly ActivitySource ActivitySource = new(ActivitySourceName);

    internal static readonly Meter Meter = new(MeterName);

    internal static readonly Counter<long> CallCount = Meter.CreateCounter<long>(
        "banguat.exchangerates.calls",
        "{call}",
        "Number of Banguat exchange rate SOAP operations invoked.");

    internal static readonly Histogram<double> CallDuration = Meter.CreateHistogram<double>(
        "banguat.exchangerates.call.duration",
        "ms",
        "Duration of Banguat exchange rate SOAP operations.");

    internal static readonly Counter<long> CacheLookupCount = Meter.CreateCounter<long>(
        "banguat.exchangerates.cache.lookups",
        "{lookup}",
        "Number of cache lookups performed by BanguatSoapClient, tagged by outcome (hit/miss/error).");
}