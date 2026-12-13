namespace Banguat.ExchangeRates.Common;

/// <summary>Banguat's own numeric currency code. These are not ISO 4217 numbers.</summary>
public readonly record struct CurrencyCode(int Value)
{
    public override string ToString()
    {
        return Value.ToString();
    }
}