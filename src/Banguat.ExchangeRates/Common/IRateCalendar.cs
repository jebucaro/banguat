namespace Banguat.ExchangeRates.Common;

/// <summary>
/// Banguat publishes one rate per Guatemala business day, so cached values live until the next local day starts
/// instead of for a rolling duration.
/// </summary>
public interface IRateCalendar
{
    /// <summary>Today in Guatemala.</summary>
    DateOnly Today { get; }

    /// <summary>When the next Guatemala day starts.</summary>
    DateTimeOffset NextDayBoundary { get; }

    /// <summary>Time left until <see cref="NextDayBoundary"/>.</summary>
    TimeSpan TimeUntilNextDay { get; }
}