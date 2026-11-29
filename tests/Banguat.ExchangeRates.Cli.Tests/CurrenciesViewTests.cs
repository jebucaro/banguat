using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Features;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests;

public class CurrenciesViewTests
{
    [Fact]
    public void Render_ShowsCountInHeaderAndEveryCurrency()
    {
        CurrenciesResult result = new(
            2,
            [
                new ListCurrencies.CurrencyEntry(24, "Euro", "EUR"),
                new ListCurrencies.CurrencyEntry(22, "Bolívar [old]", null)
            ],
            []);
        TestConsole console = new TestConsole().Width(100);

        console.Write(CurrenciesView.Render(result));

        Assert.Contains("Currencies", console.Output);
        Assert.Contains("2 available", console.Output);
        Assert.Contains("Euro", console.Output);
        Assert.Contains("EUR", console.Output);
        Assert.Contains("Bolívar [old]", console.Output);
    }
}