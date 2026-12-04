using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using CliFx.Binding;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

[Command("rate history",
    Description = "Show a currency's rate history, either from a date to today (--since) or over a bounded " +
                  "range (--from/--to), at most 366 days from 1989-11-06 onward. Defaults to USD (2) if " +
                  "--currency is omitted.")]
public sealed partial class RateHistoryCommand(
    IBanguatExchangeRateClient client,
    IAnsiConsole console,
    IErrorReporter reporter)
    : BanguatCommandBase(console, reporter)
{
    [CommandOption("since", Converter = typeof(RequiredValueConverter),
        Description = "Start date, format yyyy-MM-dd. Mutually exclusive with --from/--to.")]
    public string? Since { get; set; }

    [CommandOption("from", Converter = typeof(RequiredValueConverter),
        Description = "Start date, format yyyy-MM-dd. Requires --to.")]
    public string? From { get; set; }

    [CommandOption("to", Converter = typeof(RequiredValueConverter),
        Description = "End date, format yyyy-MM-dd. Requires --from.")]
    public string? To { get; set; }

    [CommandOption("currency", Converter = typeof(RequiredValueConverter), Description = CurrencyOptionDescription)]
    public string Currency { get; set; } = DefaultCurrency;

    protected override IEnumerable<string> QueryArguments
    {
        get
        {
            (string Flag, string? Value)[] flags =
            [
                ("--since", Since),
                ("--from", From),
                ("--to", To),
                ("--currency", Currency == DefaultCurrency ? null : Currency)
            ];

            return flags.Where(flag => flag.Value is not null).SelectMany(flag => new[] { flag.Flag, flag.Value! });
        }
    }

    protected override async ValueTask RunAsync()
    {
        if (!TryResolveFormat(out OutputFormat format))
        {
            return;
        }

        if (!TryUnwrap(await client.LookupRateHistoryAsync(Currency, Since, From, To), format,
                out LookupRateHistory.Response history, MapError))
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

    // The error code doesn't know which range you typed, and the other one fetches different data.
    private CliError MapError(Error error)
    {
        CliError mapped = CliError.From(error);

        if (!IsDateError(error))
        {
            return mapped;
        }

        string help = RangeAsTyped() ?? mapped.Help;
        string currency = Currency == DefaultCurrency ? string.Empty : $" --currency {CommandText.Quote(Currency)}";

        return mapped with { Help = help + currency };
    }

    private static bool IsDateError(Error error)
    {
        return error.Type == ErrorType.Validation
               && (error.Code.Contains("Date", StringComparison.Ordinal)
                   || error.Code == "Banguat.InvalidHistoryRange");
    }

    // Null when it's both forms or neither.
    private string? RangeAsTyped()
    {
        bool bounded = From is not null || To is not null;

        if (bounded == (Since is not null))
        {
            return null;
        }

        string range = bounded ? "--from <yyyy-MM-dd> --to <yyyy-MM-dd>" : "--since <yyyy-MM-dd>";
        return $"rate history {range}";
    }
}