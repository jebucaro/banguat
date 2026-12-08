using System.Globalization;
using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using CliFx.Infrastructure;
using NSubstitute;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests;

[Collection("ConsoleOutRedirect")]
public class RateCommandTests
{
    private readonly GetRate _getRate = Substitute.For<GetRate>();
    private readonly TestConsole _testConsole = new TestConsole().Width(200);

    private static GetRate.Response Euro(decimal buy = 1.1596m, decimal sell = 1.1597m)
    {
        return new GetRate.Response(24, "EUR", new DateOnly(2026, 8, 18), buy, sell);
    }

    private void GivenLookup(string currency, GetRate.Response response)
    {
        _getRate.ExecuteAsync(currency, Arg.Any<CancellationToken>()).Returns(Result.Success(response));
    }

    private void GivenLookupFails(string currency, Error error)
    {
        _getRate.ExecuteAsync(currency, Arg.Any<CancellationToken>()).Returns(Result.Failure<GetRate.Response>(error));
    }

    // JSON mode writes to System.Console.Out directly (Spectre would wrap it), so these tests capture real stdout
    // instead of the TestConsole.
    private static async Task<string> CaptureStdOutAsync(Func<ValueTask> action)
    {
        TextWriter original = Console.Out;
        StringWriter writer = new();
        Console.SetOut(writer);
        try
        {
            await action();
        }
        finally
        {
            Console.SetOut(original);
        }

        return writer.ToString();
    }

    [Fact]
    public async Task ExecuteAsync_RichMode_RendersRateAndHint()
    {
        GivenLookup("24", Euro());
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "24", Output = "rich"
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("2026-08-18", _testConsole.Output);
        Assert.Contains("24", _testConsole.Output);
        Assert.Contains(1.1596m.ToString(CultureInfo.InvariantCulture), _testConsole.Output);
        Assert.Contains("Next steps:", _testConsole.Output);
        Assert.Contains("→ rate history --since <date> --currency EUR", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_CurrencyWithoutAlias_HintFallsBackToTheNumericCode()
    {
        GivenLookup("22", new GetRate.Response(22, null, new DateOnly(2026, 8, 18), 2144.6m, 2150m));
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "22", Output = "rich"
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("rate history --since <date> --currency 22", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_JsonMode_WritesStructuredPayloadWithAlias()
    {
        GivenLookup("24", Euro());
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "24", Output = "json"
        };

        string stdOut = await CaptureStdOutAsync(() => command.ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("\"currency\": 24", stdOut);
        Assert.Contains("\"currencyAlias\": \"EUR\"", stdOut);
        Assert.Contains("\"buy\": 1.1596", stdOut);
        Assert.Contains("\"help\"", stdOut);
    }

    [Fact]
    public async Task ExecuteAsync_WhenCurrencyNotSet_DefaultsToUsd()
    {
        GivenLookup("2", new GetRate.Response(2, "USD", new DateOnly(2026, 8, 18), 7.6m, 7.6m));
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole));

        await command.ExecuteAsync(new FakeInMemoryConsole());

        await _getRate.Received(1).ExecuteAsync("2", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoRatePublished_RichMode_WritesEmptyMessage()
    {
        GivenLookup("24", new GetRate.Response(24, "EUR", null, null, null));
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "24", Output = "rich"
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("No rate data available for today.", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoRatePublished_JsonMode_OmitsRateFields()
    {
        GivenLookup("24", new GetRate.Response(24, "EUR", null, null, null));
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "24", Output = "json"
        };

        string stdOut = await CaptureStdOutAsync(() => command.ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("\"currency\": 24", stdOut);
        Assert.DoesNotContain("\"buy\"", stdOut);
        Assert.DoesNotContain("\"date\"", stdOut);
    }

    [Fact]
    public async Task ExecuteAsync_WhenOutputNotSet_DefaultsToRich()
    {
        GivenLookup("24", Euro());
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "24", IsOutputRedirected = () => false
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("2026-08-18", _testConsole.Output);
        Assert.Contains("Next steps", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WhenClientFails_WritesErrorToOutput()
    {
        GivenLookupFails("24", Error.Failure("Banguat.Transport", "boom"));
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "24", IsOutputRedirected = () => false
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("boom", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WhenCurrencyIsUnknown_WritesErrorWithSuggestionAndCurrenciesHint()
    {
        GivenLookupFails("USSD", BanguatErrors.UnknownCurrency("USSD", "USD"));
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "USSD", IsOutputRedirected = () => false
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("Unknown currency 'USSD'", _testConsole.Output);
        Assert.Contains("USD", _testConsole.Output);
        Assert.Contains("help: currencies", _testConsole.Output);
        Assert.Equal(2, Environment.ExitCode);
        Environment.ExitCode = 0;
    }

    [Fact]
    public async Task ExecuteAsync_WhenNumericCodeIsNotInCatalog_WritesJsonErrorWithIsoHint()
    {
        GivenLookupFails("840", BanguatErrors.UnknownCurrencyCode(840));
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "840", Output = "json"
        };

        string output = await CaptureStdOutAsync(() => command.ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("\"error\"", output);
        Assert.Contains("ISO 4217", output);
        Assert.Contains("\"help\": \"currencies\"", output);
        Assert.Equal(2, Environment.ExitCode);
        Environment.ExitCode = 0;
    }

    [Fact]
    public async Task ExecuteAsync_WhenRateTimesOut_WritesGenericErrorWithoutHintAndSetsExitCode()
    {
        GivenLookupFails("USD", BanguatErrors.Timeout());
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "USD", Output = "json"
        };
        Environment.ExitCode = 0;
        try
        {
            string output = await CaptureStdOutAsync(() => command.ExecuteAsync(new FakeInMemoryConsole()));

            Assert.Contains(BanguatErrors.Timeout().Description, output);
            Assert.DoesNotContain("Run 'currencies'", output);
            Assert.Equal(1, Environment.ExitCode);
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenOutputIsInvalid_ExitsWithUsageCodeWithoutCallingBanguat()
    {
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Output = "xml", IsOutputRedirected = () => false
        };

        try
        {
            await command.ExecuteAsync(new FakeInMemoryConsole());

            Assert.Equal(ExitCodes.Usage, Environment.ExitCode);
            Assert.Contains("help: rate --output toon", _testConsole.Output);
            await _getRate.DidNotReceive().ExecuteAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public async Task ExecuteAsync_WhenTheClientThrows_ReportsAnUnexpectedErrorAndExitsOne()
    {
        _getRate.ExecuteAsync("24", Arg.Any<CancellationToken>())
            .Returns<Result<GetRate.Response>>(_ => throw new InvalidOperationException("boom"));
        RateCommand command = new(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "24", IsOutputRedirected = () => false
        };

        try
        {
            await command.ExecuteAsync(new FakeInMemoryConsole());

            Assert.Equal(ExitCodes.Failure, Environment.ExitCode);
            Assert.Contains("error: An unexpected error occurred.", _testConsole.Output);
            Assert.DoesNotContain("boom", _testConsole.Output);
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }
}