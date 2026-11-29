using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using CliFx;
using CliFx.Binding;
using CliFx.Infrastructure;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

public sealed record CurrencyItem(int Code, string Description, string? Alias);

public sealed record CurrenciesResult(int Count, IReadOnlyList<CurrencyItem> Currencies, string[] Help);

[Command("currencies", Description = "List the currencies available from the Banguat exchange rate service.")]
public sealed partial class CurrenciesCommand(
    IBanguatExchangeRateClient client,
    IAnsiConsole console,
    ICurrencyAliasCatalog aliasCatalog)
    : BanguatCommandBase(console, aliasCatalog), ICommand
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

        if (!TryUnwrap(await client.GetAvailableCurrenciesAsync(), format,
                out GetAvailableCurrencies.Response response))
        {
            return;
        }

        CurrenciesResult result = new(
            response.Currencies.Count,
            response.Currencies.Select(c => new CurrencyItem(c.Code.Value, c.Description, GetAliasFor(c.Code)))
                .ToList(),
            Hints);

        if (format != OutputFormat.Rich)
        {
            await OutputWriter.WriteAsync(result, format);
            return;
        }

        Console.Write(CurrenciesView.Render(result));

        WriteNextSteps(Hints);
    }
}