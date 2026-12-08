using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Common.Dates;

namespace Banguat.ExchangeRates.Features;

/// <summary>
/// Banguat has separate SOAP operations for open-ended and bounded history. This checks the dates before any network
/// call, so every host shares one rule for valid inputs.
/// </summary>
internal static class HistoryDates
{
    internal static Result<(DateOnly? Since, DateOnly? From, DateOnly? To)> Parse(
        string? since, string? from, string? to, IRateCalendar calendar)
    {
        Result<DateOnly?> parsedSince = IsoDate.ParseOptional("since", since);
        Result<DateOnly?> parsedFrom = IsoDate.ParseOptional("from", from);
        Result<DateOnly?> parsedTo = IsoDate.ParseOptional("to", to);

        foreach (Result<DateOnly?> parsed in new[] { parsedSince, parsedFrom, parsedTo })
        {
            if (parsed.IsFailure)
            {
                return Result.Failure<(DateOnly?, DateOnly?, DateOnly?)>(parsed.Error);
            }
        }

        Result valid = Validate(parsedSince.Value, parsedFrom.Value, parsedTo.Value, calendar);

        return valid.IsFailure
            ? Result.Failure<(DateOnly?, DateOnly?, DateOnly?)>(valid.Error)
            : Result.Success((parsedSince.Value, parsedFrom.Value, parsedTo.Value));
    }

    private static Result Validate(DateOnly? since, DateOnly? from, DateOnly? to, IRateCalendar calendar)
    {
        if (since is { } start && from is null && to is null)
        {
            return RateHistoryLimits.Validate(start, calendar.Today, calendar);
        }

        if (since is null && from is { } first && to is { } last)
        {
            return RateHistoryLimits.Validate(first, last, calendar);
        }

        return Result.Failure(BanguatErrors.InvalidHistoryRange());
    }
}