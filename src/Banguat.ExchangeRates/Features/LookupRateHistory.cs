using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Common.Dates;
using Banguat.ExchangeRates.Common.Messaging;

namespace Banguat.ExchangeRates.Features;

public static class LookupRateHistory
{
    public sealed record Query(string Currency, string? Since = null, string? From = null, string? To = null)
        : IQuery<Response>;

    public sealed record RatePoint(DateOnly Date, decimal Buy, decimal Sell);

    public sealed record Response(int Currency, string? CurrencyAlias, int Count, IReadOnlyList<RatePoint> History);

    internal sealed class Handler(
        ICurrencyResolver resolver,
        ICurrencyAliasCatalog aliases,
        IQueryHandler<GetRateHistory.Query, GetRateHistory.Response> history)
        : IQueryHandler<Query, Response>
    {
        private const string SinceName = "since";
        private const string FromName = "from";
        private const string ToName = "to";

        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            Result<CurrencyCode> resolved = await resolver.ResolveAsync(query.Currency, cancellationToken);
            if (resolved.IsFailure)
            {
                return Result.Failure<Response>(resolved.Error);
            }

            CurrencyCode code = resolved.Value;
            Result<GetRateHistory.Query> request = BuildRequest(code, query);
            if (request.IsFailure)
            {
                return Result.Failure<Response>(request.Error);
            }

            Result<GetRateHistory.Response> result = await history.Handle(request.Value, cancellationToken);
            if (result.IsFailure)
            {
                return Result.Failure<Response>(result.Error);
            }

            List<RatePoint> points = result.Value.Rates
                .Select(rate => new RatePoint(rate.Date, rate.Buy, rate.Sell))
                .ToList();

            return Result.Success(new Response(code.Value, aliases.GetAlias(code), points.Count, points));
        }

        private static Result<GetRateHistory.Query> BuildRequest(CurrencyCode code, Query query)
        {
            Result<DateOnly?> since = IsoDate.ParseOptional(SinceName, query.Since);
            Result<DateOnly?> from = IsoDate.ParseOptional(FromName, query.From);
            Result<DateOnly?> to = IsoDate.ParseOptional(ToName, query.To);

            foreach (Result<DateOnly?> parsed in new[] { since, from, to })
            {
                if (parsed.IsFailure)
                {
                    return Result.Failure<GetRateHistory.Query>(parsed.Error);
                }
            }

            return Result.Success(new GetRateHistory.Query(code, since.Value, from.Value, to.Value));
        }
    }
}