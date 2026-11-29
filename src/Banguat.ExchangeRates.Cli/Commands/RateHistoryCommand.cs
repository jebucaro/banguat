using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Features;
using CliFx;
using CliFx.Binding;
using CliFx.Infrastructure;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

[Command("rate history",
    Description = "Show a currency's rate history, either from a date to today (--since) or over a bounded " +
                  "range (--from/--to), at most 366 days from 1989-11-06 onward. Defaults to USD (2) if " +
                  "--currency is omitted.")]
public sealed partial class RateHistoryCommand(IBanguatExchangeRateClient client, IAnsiConsole console)
    : BanguatCommandBase(console), ICommand
{
    [CommandOption("since", Description = "Start date, format yyyy-MM-dd. Mutually exclusive with --from/--to.")]
    public string? Since { get; set; }

    [CommandOption("from", Description = "Start date, format yyyy-MM-dd. Requires --to.")]
    public string? From { get; set; }

    [CommandOption("to", Description = "End date, format yyyy-MM-dd. Requires --from.")]
    public string? To { get; set; }

    [CommandOption("currency", Description = CurrencyOptionDescription)]
    public string Currency { get; set; } = DefaultCurrency;

    public async ValueTask ExecuteAsync(IConsole console)
    {
        if (!TryResolveFormat(out OutputFormat format))
        {
            return;
        }

        if (!TryUnwrap(await client.LookupRateHistoryAsync(Currency, Since, From, To), format,
                out LookupRateHistory.Response history))
        {
            return;
        }

        if (format != OutputFormat.Rich)
        {
            await OutputWriter.WriteAsync(history, format);
            return;
        }

        if (history.Count == 0)
        {
            WriteNotice("No rate data found for the given range.");
            return;
        }

        Console.Write(RateHistoryView.Render(history));
    }
}