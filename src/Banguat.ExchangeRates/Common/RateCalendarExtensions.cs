using Banguat.ExchangeRates.Diagnostics;

namespace Banguat.ExchangeRates.Common;

/// <summary>Cache lifetimes derived from an <see cref="IRateCalendar"/>.</summary>
public static class RateCalendarExtensions
{
    /// <summary>
    /// How long to cache a history range. One that ended before today cannot change, so it keeps longer than one that
    /// still reaches today.
    /// </summary>
    public static TimeSpan LifetimeForRangeEnding(this IRateCalendar calendar, DateOnly to)
    {
        ArgumentNullException.ThrowIfNull(calendar);

        return to < calendar.Today
            ? CacheDurationDefaults.StableHistory
            : calendar.TimeUntilNextDay;
    }
}