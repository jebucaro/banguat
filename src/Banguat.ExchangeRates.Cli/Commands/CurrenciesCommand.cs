using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Features;
using CliFx;
using CliFx.Binding;
using CliFx.Infrastructure;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

public sealed record CurrenciesResult(int Count, IReadOnlyList<ListCurrencies.CurrencyEntry> Currencies, string[] Help);

[Command("currencies", Description = "List the currencies available from the Banguat exchange rate service.")]
public sealed partial class CurrenciesCommand(IBanguatExchangeRateClient client, IAnsiConsole console)
    : BanguatCommandBase(console), ICommand
{
    private static readonly string[] Hints =
    [
        "rate --currency <id|alias>",
        "rate history --since <date> --currency <id|alias>"
    ];

    public async ValueTask ExecuteAsync(IConsole console)
    {
        if (!TryResolveFormat(out OutputFormat format))
        {
            return;
        }

        if (!TryUnwrap(await client.ListCurrenciesAsync(), format, out ListCurrencies.Response response))
        {
            return;
        }

        CurrenciesResult result = new(response.Count, response.Currencies, Hints);

        if (format != OutputFormat.Rich)
        {
            await OutputWriter.WriteAsync(result, format);
            return;
        }

        Console.Write(CurrenciesView.Render(result));

        WriteNextSteps(Hints);
    }
}