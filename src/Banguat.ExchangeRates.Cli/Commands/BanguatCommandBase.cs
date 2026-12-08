using System.Reflection;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common;
using CliFx.Binding;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace Banguat.ExchangeRates.Cli.Commands;

public abstract class BanguatCommandBase(IAnsiConsole console, IErrorReporter reporter) : GuardedCommand(reporter)
{
    protected const string DefaultCurrency = "2";

    protected const string CurrencyOptionDescription =
        "Currency code or alias (see 'currencies'). Defaults to 2 (USD).";

    [CommandOption("output", 'o', Converter = typeof(RequiredValueConverter),
        Description = "Output format: rich, toon, or json. Defaults to rich in a terminal and toon when piped.")]
    public string? Output { get; set; }

    protected IAnsiConsole Console { get; } = console;

    protected override string? RequestedFormat => Output;

    // What picks the data, so a suggested rerun asks for the same thing.
    protected virtual IEnumerable<string> QueryArguments => [];

    private string CommandName =>
        GetType().GetCustomAttribute<CommandAttribute>()?.Name ?? "banguat-exchangerates-cli";

    protected bool TryResolveFormat(out OutputFormat format)
    {
        format = ResolveFormatLeniently();

        if (Output is null || OutputFormatResolver.TryParse(Output, out _))
        {
            return true;
        }

        Reporter.Report(
            CliError.Usage(
                $"Invalid value for --output: '{Output}'. Expected one of: rich, toon, json.",
                string.Join(' ', [CommandName, .. QueryArguments.Select(CommandText.Quote), "--output", "toon"])),
            format);
        return false;
    }

    // Toon and json write the payload as is. Rich renders the view, then the next steps.
    protected async Task WriteResultAsync(
        OutputFormat format, object payload, Func<IRenderable> view, IReadOnlyList<string> hints)
    {
        if (format != OutputFormat.Rich)
        {
            await OutputWriter.WriteAsync(payload, format);
            return;
        }

        Console.Write(view());
        WriteNextSteps(hints);
    }

    // Rich only. Toon and json carry hints and counts inside the payload.
    private void WriteNextSteps(IReadOnlyList<string> hints)
    {
        if (hints.Count == 0)
        {
            return;
        }

        Console.WriteLine();
        Console.MarkupLine("[bold]Next steps:[/]");
        foreach (string hint in hints)
        {
            Console.MarkupLine($"[dim]  → {Markup.Escape(hint)}[/]");
        }
    }

    protected void WriteNotice(string message)
    {
        Console.MarkupLine($"[yellow]{Markup.Escape(message)}[/]");
    }

    protected bool TryUnwrap<T>(
        Result<T> result, OutputFormat format, out T value, Func<Error, CliError>? mapError = null)
    {
        if (result.IsFailure)
        {
            Reporter.Report((mapError ?? CliError.From)(result.Error), format);
            value = default!;
            return false;
        }

        value = result.Value;
        return true;
    }
}