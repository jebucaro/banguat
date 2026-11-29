using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Common.Messaging;
using Banguat.ExchangeRates.Features;

namespace Banguat.ExchangeRates;

public sealed class BanguatExchangeRateClient(
    IQueryHandler<ListCurrencies.Query, ListCurrencies.Response> listCurrencies,
    IQueryHandler<LookupRate.Query, LookupRate.Response> lookupRate,
    IQueryHandler<LookupRateHistory.Query, LookupRateHistory.Response> lookupRateHistory)
    : IBanguatExchangeRateClient
{
    public Task<Result<ListCurrencies.Response>> ListCurrenciesAsync(CancellationToken cancellationToken = default)
    {
        return listCurrencies.Handle(new ListCurrencies.Query(), cancellationToken);
    }

    public Task<Result<LookupRate.Response>> LookupRateAsync(
        string currency, CancellationToken cancellationToken = default)
    {
        return lookupRate.Handle(new LookupRate.Query(currency), cancellationToken);
    }

    public Task<Result<LookupRateHistory.Response>> LookupRateHistoryAsync(
        string currency,
        string? since = null,
        string? from = null,
        string? to = null,
        CancellationToken cancellationToken = default)
    {
        return lookupRateHistory.Handle(new LookupRateHistory.Query(currency, since, from, to), cancellationToken);
    }
}