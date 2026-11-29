using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;

namespace Banguat.ExchangeRates;

public interface IBanguatExchangeRateClient
{
    Task<Result<ListCurrencies.Response>> ListCurrenciesAsync(CancellationToken cancellationToken = default);

    Task<Result<LookupRate.Response>> LookupRateAsync(
        string currency, CancellationToken cancellationToken = default);

    /// <summary>
    /// Pass since alone for an open-ended range, or from and to for a bounded one. Anything else fails with
    /// Banguat.InvalidHistoryRange.
    /// </summary>
    Task<Result<LookupRateHistory.Response>> LookupRateHistoryAsync(
        string currency,
        string? since = null,
        string? from = null,
        string? to = null,
        CancellationToken cancellationToken = default);
}