using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Common.Messaging;

namespace Banguat.ExchangeRates.Features;

public static class ListCurrencies
{
    public sealed record Query : IQuery<Response>;

    public sealed record CurrencyEntry(int Code, string Description, string? Alias);

    public sealed record Response(int Count, IReadOnlyList<CurrencyEntry> Currencies);

    internal sealed class Handler(
        ICurrencyAliasCatalog aliases,
        IQueryHandler<GetAvailableCurrencies.Query, GetAvailableCurrencies.Response> catalog)
        : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            Result<GetAvailableCurrencies.Response> result =
                await catalog.Handle(new GetAvailableCurrencies.Query(), cancellationToken);

            if (result.IsFailure)
            {
                return Result.Failure<Response>(result.Error);
            }

            // Ordered by code so the payload doesn't depend on SOAP's order, and every client lists the same way.
            List<CurrencyEntry> currencies = result.Value.Currencies
                .OrderBy(entry => entry.Code.Value)
                .Select(entry => new CurrencyEntry(entry.Code.Value, entry.Description, aliases.GetAlias(entry.Code)))
                .ToList();

            return Result.Success(new Response(currencies.Count, currencies));
        }
    }
}