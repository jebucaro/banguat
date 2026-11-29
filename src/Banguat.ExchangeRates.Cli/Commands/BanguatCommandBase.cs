using System.Globalization;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common;
using CliFx.Binding;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

public abstract class BanguatCommandBase(
    IAnsiConsole console,
    ICurrencyAliasCatalog aliasCatalog)
{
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

    protected bool TryParseDate(string optionName, string value, OutputFormat format, out DateOnly date)
    {
        if (DateOnly.TryParseExact(
                value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
        {
            return true;
        }

        Fail(
            $"Invalid value for --{optionName}: '{value}' is not a valid date. Expected format yyyy-MM-dd.",
            format);
        return false;
    }

    protected string? GetAliasFor(CurrencyCode code)
    {
        return aliasCatalog.GetAlias(code);
    }

    protected async Task<CurrencyCode?> ResolveCurrencyAsync(
        ICurrencyResolver currencyResolver, string value, OutputFormat format)
    {
        Result<CurrencyCode> resolved = await currencyResolver.ResolveAsync(value);
        if (resolved.IsFailure)
        {
            Fail(resolved.Error.Type == ErrorType.NotFound
                ? $"{resolved.Error.Description} Run 'currencies' to see all codes."
                : resolved.Error.Description, format);
            return null;
        }

        return resolved.Value;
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
            Fail(result.Error.Description, format);
            value = default!;
            return false;
        }

        value = result.Value;
        return true;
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
