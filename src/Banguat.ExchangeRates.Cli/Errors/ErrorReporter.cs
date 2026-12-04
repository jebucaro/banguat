using Banguat.ExchangeRates.Cli.Output;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Errors;

public sealed class ErrorReporter(IAnsiConsole console) : IErrorReporter
{
    public void Report(CliError error, OutputFormat format)
    {
        // Messages echo user input, don't let control characters fake extra lines.
        string message = StripControlCharacters(error.Message);
        string help = StripControlCharacters(error.Help);

        if (format == OutputFormat.Rich)
        {
            console.MarkupLine($"[red]error:[/] {Markup.Escape(message)}");
            console.MarkupLine($"[dim]help: {Markup.Escape(help)}[/]");
        }
        else
        {
            // stdout on purpose, so agents see it.
            System.Console.Out.WriteLine(OutputWriter.Serialize(new { error = message, help }, format));
        }

        Environment.ExitCode = error.ExitCode;
    }

    private static string StripControlCharacters(string value)
    {
        return string.Concat(value.Where(character => !char.IsControl(character)));
    }
}