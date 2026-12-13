namespace Banguat.ExchangeRates;

/// <summary>How to reach the Banguat SOAP service. Bound from the <c>Banguat</c> configuration section.</summary>
public sealed class BanguatExchangeRateClientOptions
{
    public const string SectionName = "Banguat";

    /// <summary>The SOAP endpoint. Must be an absolute URI.</summary>
    public Uri BaseAddress { get; set; } = new("https://www.banguat.gob.gt/variables/ws/TipoCambio.asmx");

    /// <summary>The longest a single call may take. Must be greater than zero.</summary>
    public TimeSpan TotalTimeout { get; set; } = TimeSpan.FromSeconds(10);
}