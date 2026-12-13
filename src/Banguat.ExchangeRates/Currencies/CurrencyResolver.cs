using System.Globalization;
using Banguat.ExchangeRates.Common;

namespace Banguat.ExchangeRates;

/// <summary>Turns what a caller typed, an alias or a numeric code, into a <see cref="CurrencyCode"/>.</summary>
public sealed class CurrencyResolver(
    CurrencyCatalog catalog,
    ICurrencyAliasCatalog aliasCatalog)
{
    private const int MaxSuggestDistance = 2;

    // Aliases are 3 letters and codes fit in an int, so anything longer is unknown. Checking first spares a huge
    // input a fuzzy match against every alias.
    private const int MaxInputLength = 16;

    /// <summary>
    /// Resolves an alias or numeric code. An unknown alias fails with a suggestion when one is close.
    /// </summary>
    public async Task<Result<CurrencyCode>> ResolveAsync(
        string currency, CancellationToken cancellationToken = default)
    {
        if (currency.Length > MaxInputLength)
        {
            return Result.Failure<CurrencyCode>(BanguatErrors.UnknownCurrency(currency, null));
        }

        if (aliasCatalog.TryResolve(currency, out CurrencyCode aliased))
        {
            return Result.Success(aliased);
        }

        if (!int.TryParse(currency, NumberStyles.None, CultureInfo.InvariantCulture, out int numeric))
        {
            return Result.Failure<CurrencyCode>(
                BanguatErrors.UnknownCurrency(currency, SuggestNearestAlias(currency)));
        }

        CurrencyCode code = new(numeric);

        // A bundled alias means the code exists, so no live lookup.
        if (aliasCatalog.GetAlias(code) is not null)
        {
            return Result.Success(code);
        }

        if (numeric == 0)
        {
            return Result.Failure<CurrencyCode>(BanguatErrors.UnknownCurrencyCode(numeric));
        }

        Result<IReadOnlyList<CurrencyCatalogEntry>> available =
            await catalog.GetAllAsync(cancellationToken);

        if (available.IsFailure)
        {
            // Banguat is down, so stop here and return the gateway error after one call instead of two. Any other
            // catalog failure fails open and the rate request reports its own result.
            return BanguatErrors.IndicatesUnreachable(available.Error)
                ? Result.Failure<CurrencyCode>(available.Error)
                : Result.Success(code);
        }

        return available.Value.Any(entry => entry.Code == code)
            ? Result.Success(code)
            : Result.Failure<CurrencyCode>(BanguatErrors.UnknownCurrencyCode(numeric));
    }

    private string? SuggestNearestAlias(string value)
    {
        string? best = null;
        int bestDistance = int.MaxValue;

        foreach (string candidate in aliasCatalog.AllAliases)
        {
            int distance = LevenshteinDistance(value.ToUpperInvariant(), candidate.ToUpperInvariant());
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = candidate;
            }
        }

        return bestDistance <= MaxSuggestDistance ? best : null;
    }

    private static int LevenshteinDistance(string a, string b)
    {
        int[,] distances = new int[a.Length + 1, b.Length + 1];

        for (int i = 0; i <= a.Length; i++)
        {
            distances[i, 0] = i;
        }

        for (int j = 0; j <= b.Length; j++)
        {
            distances[0, j] = j;
        }

        for (int i = 1; i <= a.Length; i++)
        {
            for (int j = 1; j <= b.Length; j++)
            {
                int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                distances[i, j] = Math.Min(
                    Math.Min(distances[i - 1, j] + 1, distances[i, j - 1] + 1),
                    distances[i - 1, j - 1] + cost);
            }
        }

        return distances[a.Length, b.Length];
    }
}