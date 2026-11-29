using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common;
using CliFx.Binding;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

public abstract class BanguatCommandBase(IAnsiConsole console)
{
    protected const string DefaultCurrency = "2";

    protected const string CurrencyOptionDescription =
        "Currency code or alias (see 'currencies'). Defaults to 2 (USD).";

    private const string CurrenciesHint = "Run 'currencies' to see all codes.";

    [CommandOption("output", 'o',
        Description = "Output format: rich, toon, or json. Defaults to rich in a terminal and toon when piped.")]
    public string? Output { get; set; }

    // A seam so tests can pretend to be a terminal or a pipe.
    internal Func<bool> IsOutputRedirected { get; set; } = () => System.Console.IsOutputRedirected;

    protected IAnsiConsole Console { get; } = console;

    protected bool TryResolveFormat(out OutputFormat format)
    {
        OutputFormat? explicitFormat = null;

        if (Output is not null)
        {
            if (!OutputFormatResolver.TryParse(Output, out OutputFormat parsed))
            {
                format = OutputFormatResolver.Resolve(null, IsOutputRedirected());
                Fail($"Invalid value for --output: '{Output}'. Expected one of: rich, toon, json.", format);
                return false;
            }

            explicitFormat = parsed;
        }

        format = OutputFormatResolver.Resolve(explicitFormat, IsOutputRedirected());
        return true;
    }

    // Rich only. Toon and json carry hints and counts inside the payload.
    protected void WriteNextSteps(IReadOnlyList<string> hints)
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

    protected bool TryUnwrap<T>(Result<T> result, OutputFormat format, out T value)
    {
        if (result.IsFailure)
        {
            Fail(DescribeFailure(result.Error), format);
            value = default!;
            return false;
        }

        value = result.Value;
        return true;
    }

    private static string DescribeFailure(Error error)
    {
        return error.Type == ErrorType.NotFound ? $"{error.Description} {CurrenciesHint}" : error.Description;
    }

    protected void Fail(string message, OutputFormat format)
    {
        if (format == OutputFormat.Rich)
        {
            Console.MarkupLine($"[red]{Markup.Escape(message)}[/]");
        }
        else
        {
            System.Console.Out.WriteLine(OutputWriter.Serialize(new { error = message }, format));
        }

        Environment.ExitCode = 1;
    }
}