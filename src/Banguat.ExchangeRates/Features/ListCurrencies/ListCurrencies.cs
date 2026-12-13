using Banguat.ExchangeRates.Common;

namespace Banguat.ExchangeRates.Features;

/// <summary>Lists the currencies Banguat publishes, with their aliases.</summary>
public class ListCurrencies(CurrencyCatalog catalog, ICurrencyAliasCatalog aliases)
{
    // Lets host tests substitute this class.
    protected ListCurrencies() : this(null!, null!) { }

    /// <summary>One currency. <c>Alias</c> is null when it has none.</summary>
    public sealed record CurrencyEntry(int Code, string Description, string? Alias);

    /// <summary>The currencies, ordered by code.</summary>
    public sealed record Response(int Count, IReadOnlyList<CurrencyEntry> Currencies);

    /// <summary>Gets the list.</summary>
    public virtual async Task<Result<Response>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        Result<IReadOnlyList<CurrencyCatalogEntry>> result = await catalog.GetAllAsync(cancellationToken);

        if (result.IsFailure)
        {
            return Result.Failure<Response>(result.Error);
        }

        // Ordered by code so the payload doesn't depend on SOAP's order, and every client lists the same way.
        List<CurrencyEntry> currencies = result.Value
            .OrderBy(entry => entry.Code.Value)
            .Select(entry => new CurrencyEntry(entry.Code.Value, entry.Description, aliases.GetAlias(entry.Code)))
            .ToList();

        return Result.Success(new Response(currencies.Count, currencies));
    }
}
