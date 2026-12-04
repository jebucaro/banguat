using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Features;
using CliFx.Binding;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

public sealed record RateResult(
    DateOnly Date,
    int Currency,
    string? CurrencyAlias,
    decimal Buy,
    decimal Sell,
    string[] Help);

public sealed record RateEmptyResult(int Currency, string? CurrencyAlias, string Message, string[] Help);

[Command("rate",
    Description = "Show today's buy/sell rate for a currency. Defaults to USD (2) if --currency is omitted.")]
public sealed partial class RateCommand(
    IBanguatExchangeRateClient client,
    IAnsiConsole console,
    IErrorReporter reporter)
    : BanguatCommandBase(console, reporter)
{
    [CommandOption("currency", Converter = typeof(RequiredValueConverter), Description = CurrencyOptionDescription)]
    public string Currency { get; set; } = DefaultCurrency;

    protected override IEnumerable<string> QueryArguments =>
        Currency == DefaultCurrency ? [] : ["--currency", Currency];

    protected override async ValueTask RunAsync()
    {
        if (!TryResolveFormat(out OutputFormat format))
        {
            return;
        }

        if (!TryUnwrap(await client.LookupRateAsync(Currency), format, out LookupRate.Response lookup))
        {
            return;
        }

        if (lookup is not { Date: { } date, Buy: { } buy, Sell: { } sell })
        {
            await WriteNoRateAsync(lookup, format);
            return;
        }

        string hint = HistoryHint(lookup);
        RateResult result = new(date, lookup.Currency, lookup.CurrencyAlias, buy, sell, [hint]);

        if (format != OutputFormat.Rich)
        {
            await OutputWriter.WriteAsync(result, format);
            return;
        }

        Console.Write(RateView.Render(result));

        WriteNextSteps([hint]);
    }

    private async Task WriteNoRateAsync(LookupRate.Response lookup, OutputFormat format)
    {
        if (format == OutputFormat.Rich)
        {
            WriteNotice("No rate data available for today.");
            return;
        }

        RateEmptyResult empty = new(
            lookup.Currency,
            lookup.CurrencyAlias,
            "No rate data available for today.",
            [HistoryHint(lookup)]);

        await OutputWriter.WriteAsync(empty, format);
    }

    private static string HistoryHint(LookupRate.Response lookup)
    {
        return $"rate history --since <date> --currency {lookup.CurrencyAlias ?? lookup.Currency.ToString()}";
    }
}