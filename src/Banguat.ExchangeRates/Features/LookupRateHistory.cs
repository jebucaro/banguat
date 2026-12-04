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
        IQueryHandler<GetRateHistory.Query, GetRateHistory.Response> history,
        IRateCalendar calendar)
        : IQueryHandler<Query, Response>
    {
        private const string SinceName = "since";
        private const string FromName = "from";
        private const string ToName = "to";

        public async Task<Result<Response>> Handle(Query query, CancellationToken cancellationToken)
        {
            // Dates first, resolving can call Banguat and an outage would hide the bad input.
            Result<Dates> dates = ParseDates(query);
            if (dates.IsFailure)
            {
                return Result.Failure<Response>(dates.Error);
            }

            (DateOnly? since, DateOnly? from, DateOnly? to) = dates.Value;
            Result valid = GetRateHistory.ValidateDates(since, from, to, calendar);
            if (valid.IsFailure)
            {
                return Result.Failure<Response>(valid.Error);
            }

            Result<CurrencyCode> resolved = await resolver.ResolveAsync(query.Currency, cancellationToken);
            if (resolved.IsFailure)
            {
                return Result.Failure<Response>(resolved.Error);
            }

            CurrencyCode code = resolved.Value;
            GetRateHistory.Query request = new(code, since, from, to);

            Result<GetRateHistory.Response> result = await history.Handle(request, cancellationToken);
            if (result.IsFailure)
            {
                return Result.Failure<Response>(result.Error);
            }

            List<RatePoint> points = result.Value.Rates
                .Select(rate => new RatePoint(rate.Date, rate.Buy, rate.Sell))
                .ToList();

            return Result.Success(new Response(code.Value, aliases.GetAlias(code), points.Count, points));
        }

        private static Result<Dates> ParseDates(Query query)
        {
            Result<DateOnly?> since = IsoDate.ParseOptional(SinceName, query.Since);
            Result<DateOnly?> from = IsoDate.ParseOptional(FromName, query.From);
            Result<DateOnly?> to = IsoDate.ParseOptional(ToName, query.To);

            foreach (Result<DateOnly?> parsed in new[] { since, from, to })
            {
                if (parsed.IsFailure)
                {
                    return Result.Failure<Dates>(parsed.Error);
                }
            }

            return Result.Success(new Dates(since.Value, from.Value, to.Value));
        }

        private sealed record Dates(DateOnly? Since, DateOnly? From, DateOnly? To);
    }
}