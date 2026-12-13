using System.Globalization;

namespace Banguat.ExchangeRates.Common.Dates;

/// <summary>Parses the <c>yyyy-MM-dd</c> dates callers pass in.</summary>
public static class IsoDate
{
    public const string Format = "yyyy-MM-dd";

    /// <summary>Parses an optional date. A missing or blank value succeeds with <c>null</c>.</summary>
    /// <param name="name">The argument name, used in the error message.</param>
    /// <param name="value">The text to parse.</param>
    public static Result<DateOnly?> ParseOptional(string name, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return Result.Success<DateOnly?>(null);
        }

        bool isValid = DateOnly.TryParseExact(
            value, Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly date);

        return isValid
            ? Result.Success<DateOnly?>(date)
            : Result.Failure<DateOnly?>(BanguatErrors.InvalidDate(name, value));
    }
}