using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Common.Messaging;

namespace Banguat.ExchangeRates.Features;

public static class LookupRate
{
    public sealed record Query(string Currency) : IQuery<Response>;

    /// <summary>Date, Buy and Sell are null when Banguat has no rate published for today.</summary>
    public sealed record Response(int Currency, string? CurrencyAlias, DateOnly? Date, decimal? Buy, decimal? Sell);

    internal sealed class Handler(
        ICurrencyResolver resolver,
        ICurrencyAliasCatalog aliases,
        IQueryHandler<GetCurrentRate.Query, GetCurrentRate.Response> rates)
        : IQueryHandler<Query, Response>
    {
        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            Result<CurrencyCode> resolved = await resolver.ResolveAsync(query.Currency, cancellationToken);
            if (resolved.IsFailure)
            {
                return Result.Failure<Response>(resolved.Error);
            }

            CurrencyCode code = resolved.Value;
            Result<GetCurrentRate.Response> result =
                await rates.Handle(new GetCurrentRate.Query(code), cancellationToken);
            if (result.IsFailure)
            {
                return Result.Failure<Response>(result.Error);
            }

            string? alias = aliases.GetAlias(code);

            return Result.Success(result.Value.Rates.Count == 0
                ? new Response(code.Value, alias, null, null, null)
                : ToResponse(code, alias, result.Value.Rates[0]));
        }

        private static Response ToResponse(CurrencyCode code, string? alias, GetCurrentRate.RatePoint point)
        {
            return new Response(code.Value, alias, point.Date, point.Buy, point.Sell);
        }
    }
}