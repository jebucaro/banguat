using System.Globalization;

namespace Banguat.ExchangeRates.Common.Dates;

public static class IsoDate
{
    public const string Format = "yyyy-MM-dd";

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