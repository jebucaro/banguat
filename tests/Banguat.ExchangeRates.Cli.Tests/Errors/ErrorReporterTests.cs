using System.Text.Json.Nodes;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests.Errors;

// Touches the process-wide exit code, hence the collection.
[Collection("ConsoleOutRedirect")]
public class ErrorReporterTests
{
    private readonly TestConsole _console = new TestConsole().Width(200);

    private ErrorReporter Reporter()
    {
        return new ErrorReporter(_console);
    }

    [Fact]
    public async Task Report_Toon_WritesErrorAndHelpToStdoutAndSetsTheExitCode()
    {
        Environment.ExitCode = 0;
        try
        {
            string stdOut = await StdOut.CaptureAsync(() =>
            {
                Reporter().Report(CliError.Usage("Bad thing.", "rate --currency <id>"), OutputFormat.Toon);
                return Task.CompletedTask;
            });

            Assert.Contains("error: Bad thing.", stdOut);
            Assert.Contains("help: rate --currency <id>", stdOut);
            Assert.Equal(ExitCodes.Usage, Environment.ExitCode);
            Assert.Empty(_console.Output);
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public async Task Report_Json_WritesAnObjectWithErrorAndHelp()
    {
        Environment.ExitCode = 0;
        try
        {
            string stdOut = await StdOut.CaptureAsync(() =>
            {
                Reporter().Report(CliError.Failure("Down.", "Try later."), OutputFormat.Json);
                return Task.CompletedTask;
            });

            JsonNode node = JsonNode.Parse(stdOut)!;
            Assert.Equal("Down.", node["error"]!.GetValue<string>());
            Assert.Equal("Try later.", node["help"]!.GetValue<string>());
            Assert.Equal(ExitCodes.Failure, Environment.ExitCode);
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public void Report_Rich_WritesLabelledLinesToTheConsole()
    {
        Environment.ExitCode = 0;
        try
        {
            Reporter().Report(CliError.Usage("Bad thing.", "currencies"), OutputFormat.Rich);

            Assert.Contains("error: Bad thing.", _console.Output);
            Assert.Contains("help: currencies", _console.Output);
            Assert.Equal(ExitCodes.Usage, Environment.ExitCode);
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public void Report_Rich_ShowsMarkupLikeTextLiterally()
    {
        try
        {
            Reporter().Report(CliError.Usage("Unknown flag [red]x[/].", "[bold]help[/]"), OutputFormat.Rich);

            Assert.Contains("[red]x[/]", _console.Output);
            Assert.Contains("[bold]help[/]", _console.Output);
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public async Task Report_StripsControlCharactersSoInputCantFakeExtraLines()
    {
        try
        {
            string stdOut = await StdOut.CaptureAsync(() =>
            {
                Reporter().Report(CliError.Usage("Unknown 'a\nhelp: fake'.", "ok"), OutputFormat.Toon);
                return Task.CompletedTask;
            });

            Assert.Equal(2, stdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }
}