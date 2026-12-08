using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Cli.Tests.Errors;
using Spectre.Console;
using Spectre.Console.Rendering;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests;

[Collection("ConsoleOutRedirect")]
public class WriteResultTests
{
    private readonly TestConsole _console = new TestConsole().Width(200);

    [Fact]
    public async Task WriteResultAsync_Should_WriteSerializedPayload_AndSkipTheView_WhenFormatIsJson()
    {
        ResultCommand command = new(_console);

        string stdout = await StdOut.CaptureAsync(() => command.WriteAsync(
            OutputFormat.Json,
            new { Answer = 42 },
            () => throw new InvalidOperationException("The view must not be built."),
            ["a hint"]));

        Assert.Contains("\"answer\"", stdout, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("42", stdout);
        Assert.Empty(_console.Output);
    }

    [Fact]
    public async Task WriteResultAsync_Should_RenderTheView_AndPrintNextSteps_WhenFormatIsRich()
    {
        ResultCommand command = new(_console);

        await command.WriteAsync(OutputFormat.Rich, new { Answer = 42 }, () => new Markup("the view"),
            ["first hint", "second hint"]);

        Assert.Contains("the view", _console.Output);
        Assert.Contains("Next steps:", _console.Output);
        Assert.Contains("→ first hint", _console.Output);
        Assert.Contains("→ second hint", _console.Output);
    }

    [Fact]
    public async Task WriteResultAsync_Should_PrintNoNextSteps_WhenHintsAreEmpty()
    {
        ResultCommand command = new(_console);

        await command.WriteAsync(OutputFormat.Rich, new { Answer = 42 }, () => new Markup("the view"), []);

        Assert.Contains("the view", _console.Output);
        Assert.DoesNotContain("Next steps:", _console.Output);
    }

    private sealed class ResultCommand(IAnsiConsole console) : BanguatCommandBase(console, new RecordingErrorReporter())
    {
        public Task WriteAsync(
            OutputFormat format, object payload, Func<IRenderable> view, IReadOnlyList<string> hints)
        {
            return WriteResultAsync(format, payload, view, hints);
        }

        protected override ValueTask RunAsync()
        {
            return ValueTask.CompletedTask;
        }
    }
}