using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;
using CliFx.Infrastructure;

namespace Banguat.ExchangeRates.Cli.Tests.Errors;

public class GuardedCommandTests
{
    private readonly RecordingErrorReporter _reporter = new();

    [Fact]
    public async Task ExecuteAsync_WhenTheCommandThrows_ReportsAGenericErrorWithoutTheExceptionText()
    {
        ThrowingCommand command = new(_reporter, new InvalidOperationException("secret detail from a dependency"))
        {
            IsOutputRedirected = () => true
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        (CliError error, OutputFormat format) = Assert.Single(_reporter.Reports);
        Assert.Equal(ExitCodes.Failure, error.ExitCode);
        Assert.Equal("An unexpected error occurred.", error.Message);
        Assert.DoesNotContain("secret detail", error.Message + error.Help);
        Assert.Equal(OutputFormat.Toon, format);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheCommandThrows_HonorsTheRequestedOutputFormat()
    {
        ThrowingCommand command = new(_reporter, new NullReferenceException()) { Format = "json" };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Equal(OutputFormat.Json, Assert.Single(_reporter.Reports).Format);
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheRequestedFormatIsInvalid_FallsBackToTheDefault()
    {
        ThrowingCommand command = new(_reporter, new NullReferenceException())
        {
            Format = "xml", IsOutputRedirected = () => false
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Equal(OutputFormat.Rich, Assert.Single(_reporter.Reports).Format);
    }

    // No cancellation token, so this isn't the user giving up.
    [Fact]
    public async Task ExecuteAsync_WhenCancelled_ReportsAFailure()
    {
        ThrowingCommand command = new(_reporter, new OperationCanceledException());

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Equal(ExitCodes.Failure, Assert.Single(_reporter.Reports).Error.ExitCode);
        Assert.True(command.HasStarted);
    }

    private sealed class ThrowingCommand(IErrorReporter reporter, Exception exception) : GuardedCommand(reporter)
    {
        public string? Format { get; init; }

        protected override string? RequestedFormat => Format;

        protected override ValueTask RunAsync()
        {
            throw exception;
        }
    }
}