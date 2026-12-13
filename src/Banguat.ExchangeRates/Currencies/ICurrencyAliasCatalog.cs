namespace Banguat.ExchangeRates.Common;

/// <summary>Short names, such as <c>usd</c>, for Banguat's numeric currency codes.</summary>
public interface ICurrencyAliasCatalog
{
    /// <summary>Looks up the code for an alias, ignoring case.</summary>
    bool TryResolve(string alias, out CurrencyCode code);

    /// <summary>The alias for a code, or <c>null</c> when it has none.</summary>
    string? GetAlias(CurrencyCode code);

    /// <summary>Every known alias.</summary>
    IReadOnlyList<string> AllAliases { get; }
}