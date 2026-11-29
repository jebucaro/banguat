using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using CliFx;
using CliFx.Binding;
using CliFx.Infrastructure;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

public sealed record RateHistoryPoint(DateOnly Date, decimal Buy, decimal Sell);

public sealed record RateHistoryResult(
    int Currency,
    string? CurrencyAlias,
    int Count,
    IReadOnlyList<RateHistoryPoint> History);

[Command("rate history",
    Description = "Show a currency's rate history, either from a date to today (--since) or over a bounded " +
                  "range (--from/--to), at most 366 days from 1989-11-06 onward. Defaults to USD (2) if " +
                  "--currency is omitted.")]
public sealed partial class RateHistoryCommand(
    IBanguatExchangeRateClient client,
    ICurrencyResolver currencyResolver,
    IAnsiConsole console,
    ICurrencyAliasCatalog aliasCatalog)
    : BanguatCommandBase(console, aliasCatalog), ICommand
{
    [CommandOption("since", Description = "Start date, format yyyy-MM-dd. Mutually exclusive with --from/--to.")]
    public string? Since { get; set; }

    [CommandOption("from", Description = "Start date, format yyyy-MM-dd. Requires --to.")]
    public string? From { get; set; }

    [CommandOption("to", Description = "End date, format yyyy-MM-dd. Requires --from.")]
    public string? To { get; set; }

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

        if (!TryParseOptionalDate("since", Since, format, out DateOnly? since) ||
            !TryParseOptionalDate("from", From, format, out DateOnly? from) ||
            !TryParseOptionalDate("to", To, format, out DateOnly? to))
        {
            return;
        }

        if (!TryUnwrap(await client.GetRateHistoryAsync(currency, since, from, to), format,
                out GetRateHistory.Response response))
        {
            return;
        }

        List<RateHistoryPoint> points =
            response.Rates.Select(r => new RateHistoryPoint(r.Date, r.Buy, r.Sell)).ToList();
        RateHistoryResult result = new(currency.Value, currencyAlias, points.Count, points);

        if (format != OutputFormat.Rich)
        {
            await OutputWriter.WriteAsync(result, format);
            return;
        }

        if (points.Count == 0)
        {
            WriteNotice("No rate data found for the given range.");
            return;
        }

        Console.Write(RateHistoryView.Render(result));
    }

    private bool TryParseOptionalDate(string optionName, string? value, OutputFormat format, out DateOnly? date)
    {
        date = null;

        if (string.IsNullOrWhiteSpace(value))
        {
            return true;
        }

        if (!TryParseDate(optionName, value, format, out DateOnly parsed))
        {
            return false;
        }

        date = parsed;
        return true;
    }
}