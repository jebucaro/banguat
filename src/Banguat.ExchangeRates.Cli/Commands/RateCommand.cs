using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using CliFx;
using CliFx.Binding;
using CliFx.Infrastructure;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

public sealed record RateResult(
    DateOnly Date,
    int Currency,
    string? CurrencyAlias,
    decimal Buy,
    decimal Sell,
    string[] Help);

public sealed record RateEmptyResult(int Currency, string? CurrencyAlias);

[Command("rate",
    Description = "Show today's buy/sell rate for a currency. Defaults to USD (2) if --currency is omitted.")]
public sealed partial class RateCommand(
    IBanguatExchangeRateClient client,
    ICurrencyResolver currencyResolver,
    IAnsiConsole console,
    ICurrencyAliasCatalog aliasCatalog)
    : BanguatCommandBase(console, aliasCatalog), ICommand
{
    [CommandOption("currency", Description = "Currency code or alias (see 'currencies'). Defaults to 2 (USD).")]
    public string Currency { get; set; } = "2";

    public async ValueTask ExecuteAsync(IConsole console)
    {
        if (!TryResolveFormat(out OutputFormat format))
        {
            return;
        }

        if (await ResolveCurrencyAsync(currencyResolver, Currency, format) is not CurrencyCode currency)
        {
            return;
        }

        string? currencyAlias = GetAliasFor(currency);

        if (!TryUnwrap(await client.GetCurrentRateAsync(currency), format, out GetCurrentRate.Response response))
        {
            return;
        }

        if (response.Rates.Count == 0)
        {
            if (format != OutputFormat.Rich)
            {
                await OutputWriter.WriteAsync(new RateEmptyResult(currency.Value, currencyAlias), format);
                return;
            }

            WriteNotice("No rate data available for today.");
            return;
        }

        GetCurrentRate.RatePoint point = response.Rates[0];
        string hint = $"rate history --since <date> --currency {currencyAlias ?? currency.Value.ToString()}";

        RateResult result = new(point.Date, currency.Value, currencyAlias, point.Buy, point.Sell, [hint]);

        if (format != OutputFormat.Rich)
        {
            await OutputWriter.WriteAsync(result, format);
            return;
        }

        Console.Write(RateView.Render(result));

        WriteNextSteps([hint]);
    }
}