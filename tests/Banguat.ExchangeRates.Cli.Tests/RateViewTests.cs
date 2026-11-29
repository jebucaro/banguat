using Banguat.ExchangeRates.Cli.Commands;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests;

public class RateViewTests
{
    private static string Render(RateResult result)
    {
        TestConsole console = new TestConsole().Width(100);
        console.Write(RateView.Render(result));
        return console.Output;
    }

    private static RateResult Result(int currency, string? alias, decimal buy, decimal sell)
    {
        return new RateResult(new DateOnly(2026, 11, 27), currency, alias, buy, sell, []);
    }

    [Fact]
    public void Render_ShowsHeaderBuySellAndSpread()
    {
        string output = Render(Result(24, "EUR", 8.9120m, 8.9871m));

        Assert.Contains("EUR (code 24)", output);
        Assert.Contains("2026-11-27", output);
        Assert.Contains("Buy", output);
        Assert.Contains("8.9120", output);
        Assert.Contains("Sell", output);
        Assert.Contains("8.9871", output);
        Assert.Contains("Spread", output);
        Assert.Contains("0.0751", output);
        Assert.Contains("0.84%", output);
    }

    [Fact]
    public void Render_CurrencyWithoutAlias_LabelsByCode()
    {
        Assert.Contains("Currency 22", Render(Result(22, null, 1m, 1m)));
    }

    [Fact]
    public void Render_BuyEqualsSell_ShowsZeroSpread()
    {
        string output = Render(Result(2, "USD", 7.6m, 7.6m));

        Assert.Contains("Spread", output);
        Assert.Contains("0.0000", output);
        Assert.Contains("0.00%", output);
    }

    [Fact]
    public void Render_BuyIsZero_ShowsNotApplicablePercent()
    {
        Assert.Contains("n/a", Render(Result(2, "USD", 0m, 1m)));
    }
}
