using System.Text.Json.Nodes;
using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Errors;
using CliFx.Infrastructure;

namespace Banguat.ExchangeRates.Cli.Tests.Errors;

// The real pipeline, checking both streams like a caller would.
[Collection("ConsoleOutRedirect")]
public class CliPipelineTests
{
    private static string[] Split(string line)
    {
        return line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    }

    private static async Task<(int Exit, string Out, string Err)> RunAsync(params string[] args)
    {
        TextWriter originalOut = Console.Out;
        TextWriter originalError = Console.Error;
        StringWriter stdOut = new();
        StringWriter stdErr = new();
        using FakeInMemoryConsole terminal = new();
        Console.SetOut(stdOut);
        Console.SetError(stdErr);
        Environment.ExitCode = 0;

        try
        {
            int exit = await Program.RunAsync(args, terminal);
            return (exit, stdOut + terminal.ReadOutputString(), stdErr + terminal.ReadErrorString());
        }
        finally
        {
            Console.SetOut(originalOut);
            Console.SetError(originalError);
            Environment.ExitCode = 0;
        }
    }

    [Theory]
    [InlineData("rate --bogus", "Unknown flag --bogus for 'rate'.", "--currency")]
    [InlineData("currencies --currency eur", "Unknown flag --currency for 'currencies'.", "--output (-o)")]
    [InlineData("rate --format toon", "Unknown flag --format", "Use --output instead of --format.")]
    [InlineData("rate history --date 2024-01-01", "Unknown flag --date", "Use --since instead of --date.")]
    [InlineData("bogus", "Unknown command 'bogus'.", "rate history")]
    [InlineData("skill", "Unknown command 'skill'.", "skill install")]
    [InlineData("rte --version", "Unknown command 'rte'.", "rate")]
    [InlineData("[x]", "Unknown command '[x]'.", "rate")]
    [InlineData("rate [x]", "Unexpected argument '[x]' for 'rate'.", "--currency")]
    [InlineData("rate histroy", "Unexpected argument 'histroy' for 'rate'.", "rate history")]
    [InlineData("rate --version", "Unknown flag --version for 'rate'.", "--currency")]
    [InlineData("rate --currency", "Flag --currency for 'rate' needs a value.", "rate --currency <value>")]
    [InlineData("rate -o", "Flag --output for 'rate' needs a value.", "rate --output <value>")]
    [InlineData("rate history --since 2026-11-30 --to", "needs a value",
        "rate history --since 2026-11-30 --to <value>")]
    [InlineData("skill install --scope", "Flag --scope for 'skill install' needs a value.", "--scope <value>")]
    [InlineData("rate --currency eur --currency usd", "more than once", "a single time")]
    [InlineData("rate --currency eur extra", "Unexpected argument 'extra' for 'rate'.", "--currency")]
    [InlineData("rate --currency=eur", "--currency=eur", "--currency eur")]
    [InlineData("rate -otoon", "-otoon", "-o toon")]
    [InlineData("-h rate", "--help or --version", "rate --help")]
    [InlineData("rate --help foo", "--help or --version", "rate --help")]
    public async Task Rejected_Should_PrintOneErrorOnStdoutAndExitTwo(string line, string message, string help)
    {
        string[] args = Split(line);

        (int exit, string stdOut, string stdErr) = await RunAsync(args);

        Assert.Equal(ExitCodes.Usage, exit);
        string text = Readable(stdOut);
        Assert.StartsWith("error:", text);
        Assert.Contains(message, text);
        Assert.Contains(help, text);
        Assert.DoesNotContain("USAGE", text);
        Assert.Empty(stdErr);
    }

    // toon and rich quote differently, so compare without quotes.
    private static string Readable(string output)
    {
        return output.Replace("\"", string.Empty);
    }

    [Theory]
    [InlineData("currencies -o xml", "currencies --output toon")]
    [InlineData("rate history -o xml", "rate history --output toon")]
    [InlineData("rate history --from 2026-01-01 --to bad", "rate history --from <yyyy-MM-dd> --to <yyyy-MM-dd>")]
    [InlineData("rate history --since bad --currency eur", "rate history --since <yyyy-MM-dd> --currency eur")]
    [InlineData("rate history --from 2099-01-01 --to 2099-02-01 --currency eur",
        "rate history --from <yyyy-MM-dd> --to <yyyy-MM-dd> --currency eur")]
    [InlineData("rate --currency eur -o xml", "rate --currency eur --output toon")]
    [InlineData("rate history --since 2026-01-01 -o xml", "rate history --since 2026-01-01 --output toon")]
    [InlineData("rate history --since 2026-01-01 --from 2026-01-01 --currency eur",
        "rate history --from <yyyy-MM-dd> --to <yyyy-MM-dd> --currency eur")]
    [InlineData("rate --currency eur -o", "rate --currency eur --output <value>")]
    [InlineData("rate history --since 2026-01-01 --to", "rate history --since 2026-01-01 --to <value>")]
    public async Task Help_Should_PointBackAtTheSameQuery(string line, string help)
    {
        (int exit, string stdOut, _) = await RunAsync(Split(line));

        Assert.Equal(ExitCodes.Usage, exit);
        Assert.Contains("help: " + help + "\n", Readable(stdOut).ReplaceLineEndings("\n") + "\n");
    }

    [Theory]
    [InlineData("--help")]
    [InlineData("rate --help")]
    [InlineData("rate --bogus --help")]
    [InlineData("rate --currency --help")]
    [InlineData("bogus -h")]
    public async Task Help_Should_PassAndExitZero(string line)
    {
        (int exit, string stdOut, string stdErr) = await RunAsync(Split(line));

        Assert.Equal(0, exit);
        Assert.Contains("USAGE", stdOut);
        Assert.DoesNotContain("error:", stdOut);
        Assert.Empty(stdErr);
    }

    // The up-front check misses this one, CliFx reads the word as the switch's value. The captured help is replayed.
    [Fact]
    public async Task HelpWithAValue_Should_StillPrintHelp()
    {
        (int exit, string stdOut, string stdErr) = await RunAsync("rate", "--help", "true", "-o", "json");

        Assert.Equal(0, exit);
        Assert.Contains("USAGE", stdOut);
        Assert.Empty(stdErr);
    }

    [Fact]
    public async Task VersionWithAValue_Should_StillPrintTheVersion()
    {
        (int exit, string stdOut, _) = await RunAsync("--version", "true");

        Assert.Equal(0, exit);
        Assert.Equal(HomeCommand.Version, stdOut.Trim());
    }

    // CliFx lets help win over a bad flag after it.
    [Theory]
    [InlineData("rate --help")]
    [InlineData("rate --help --bogus -o json")]
    public async Task HelpBeforeAnOption_Should_PrintHelpAndExitZero(string line)
    {
        (int exit, string stdOut, string stdErr) = await RunAsync(Split(line));

        Assert.Equal(0, exit);
        Assert.Contains("USAGE", stdOut);
        Assert.Empty(stdErr);
    }

    // CliFx follows these with a help dump, an agent must see only the error.
    [Theory]
    [InlineData("rate --version -o json", "Unknown flag --version for 'rate'.")]
    [InlineData("--help rate -o json", "Unexpected argument for --help or --version.")]
    [InlineData("rate --help extra -o json", "Unexpected argument for --help or --version.")]
    [InlineData("rate --help extra --help -o json", "Unexpected argument for --help or --version.")]
    [InlineData("--help --version foo -o json", "Unexpected argument for --help or --version.")]
    public async Task HelpOrVersionInTheWrongPlace_Should_PrintOnlyTheJsonError(string line, string message)
    {
        (int exit, string stdOut, string stdErr) = await RunAsync(Split(line));

        Assert.Equal(ExitCodes.Usage, exit);
        JsonObject error = Assert.IsType<JsonObject>(JsonNode.Parse(stdOut));
        Assert.Equal(message, error["error"]!.GetValue<string>());
        Assert.DoesNotContain("USAGE", stdOut);
        Assert.Empty(stdErr);
    }

    [Fact]
    public async Task ACommandFailure_Should_KeepTheCommandsExitCode()
    {
        (int exit, string stdOut, _) = await RunAsync("rate", "--currency", "zzz", "-o", "json");

        Assert.Equal(ExitCodes.Usage, exit);
        Assert.Contains("Unknown currency 'zzz'", JsonNode.Parse(stdOut)!["error"]!.GetValue<string>());
    }

    [Fact]
    public async Task Version_Should_PrintTheSameVersionTheHomeViewShows()
    {
        (int exit, string stdOut, _) = await RunAsync("--version");

        Assert.Equal(0, exit);
        Assert.Equal(HomeCommand.Version, stdOut.Trim());
    }

    [Fact]
    public async Task NamesInAnyCase_Should_ReachTheCommand()
    {
        (int exit, string stdOut, _) = await RunAsync("RATE", "--Currency", "zzz", "-o", "toon");

        Assert.Equal(ExitCodes.Usage, exit);
        Assert.Contains("Unknown currency 'zzz'", stdOut);
        Assert.Contains("help: currencies", stdOut);
    }

    [Fact]
    public async Task Rejected_Should_HonorTheOutputFlagInAnyCase()
    {
        (int exit, string stdOut, _) = await RunAsync("rate", "--bogus", "--OUTPUT", "json");

        Assert.Equal(ExitCodes.Usage, exit);
        Assert.Equal("Unknown flag --bogus for 'rate'.", JsonNode.Parse(stdOut)!["error"]!.GetValue<string>());
    }

    [Fact]
    public async Task AnEmptyArgument_Should_BeAnUnknownCommand()
    {
        (int exit, string stdOut, string stdErr) = await RunAsync("");

        Assert.Equal(ExitCodes.Usage, exit);
        Assert.Contains("Unknown command ''", stdOut);
        Assert.Empty(stdErr);
    }

    [Fact]
    public async Task ABlankValue_Should_NeedAValue()
    {
        (int exit, string stdOut, _) = await RunAsync("rate", "history", "--since", "   ", "-o", "toon");

        Assert.Equal(ExitCodes.Usage, exit);
        Assert.Contains("Flag --since for 'rate history' needs a value.", stdOut);
    }

    [Fact]
    public async Task AnInvalidScope_Should_ExitTwoWithAHelpLine()
    {
        (int exit, string stdOut, _) = await RunAsync("skill", "install", "--scope", "nowhere");

        Assert.Equal(ExitCodes.Usage, exit);
        Assert.Contains("skill install --scope local", stdOut);
    }

    [Fact]
    public async Task ALongEchoedValue_Should_BeShortened()
    {
        (_, string stdOut, _) = await RunAsync("rate", "--" + new string('x', 200), "-o", "json");

        Assert.True(JsonNode.Parse(stdOut)!["error"]!.GetValue<string>().Length < 100);
    }
}