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
public class RateHistoryCommandTests
{
    private readonly GetRateHistory _getRateHistory = Substitute.For<GetRateHistory>();
    private readonly TestConsole _testConsole = new TestConsole().Width(200);

    private static GetRateHistory.Response OnePoint()
    {
        return new GetRateHistory.Response(
            24, "EUR", 1, [new GetRateHistory.RatePoint(new DateOnly(2026, 8, 18), 1.1596m, 1.1597m)]);
    }

    private static GetRateHistory.Response NoPoints(int currency = 24, string? alias = "EUR")
    {
        return new GetRateHistory.Response(currency, alias, 0, []);
    }

    private void GivenHistory(string currency, string? since, string? from, string? to,
        GetRateHistory.Response response)
    {
        _getRateHistory.ExecuteAsync(currency, since, from, to).Returns(Result.Success(response));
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
    public async Task ExecuteAsync_WithSince_RichMode_RendersHistoryTableAndCount()
    {
        GivenHistory("24", "2026-08-01", null, null, OnePoint());
        RateHistoryCommand command =
            new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
            {
                Since = "2026-08-01", Currency = "24", Output = "rich"
            };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        await _getRateHistory.Received(1).ExecuteAsync("24", "2026-08-01", null, null);
        Assert.Contains("2026-08-18", _testConsole.Output);
        Assert.Contains(1.1596m.ToString(CultureInfo.InvariantCulture), _testConsole.Output);
        Assert.Contains("1 point", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WithFromTo_RichMode_ForwardsTheRawDates()
    {
        GivenHistory("24", null, "2026-08-01", "2026-08-18", OnePoint());
        RateHistoryCommand command = new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
        {
            From = "2026-08-01", To = "2026-08-18", Currency = "24", Output = "rich"
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        await _getRateHistory.Received(1).ExecuteAsync("24", null, "2026-08-01", "2026-08-18");
        Assert.Contains("2026-08-18", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_RichMode_RendersCaptionAndNoHintsPanel()
    {
        GivenHistory("24", "2026-08-01", null, null, OnePoint());
        RateHistoryCommand command =
            new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
            {
                Since = "2026-08-01", Currency = "24", Output = "rich"
            };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("1 point", _testConsole.Output);
        Assert.DoesNotContain("Next steps", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_JsonMode_WritesStructuredPayloadWithNoHelpKey()
    {
        GivenHistory("24", "2026-08-01", null, null, OnePoint());
        RateHistoryCommand command =
            new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
            {
                Since = "2026-08-01", Currency = "24", Output = "json"
            };

        string stdOut = await CaptureStdOutAsync(() => command.ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("\"currency\": 24", stdOut);
        Assert.Contains("\"currencyAlias\": \"EUR\"", stdOut);
        Assert.Contains("\"count\": 1", stdOut);
        Assert.DoesNotContain("\"help\"", stdOut);
    }

    [Fact]
    public async Task ExecuteAsync_WhenCurrencyNotSet_DefaultsToUsd()
    {
        GivenHistory("2", "2026-08-01", null, null, NoPoints(2, "USD"));
        RateHistoryCommand command = new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
        {
            Since = "2026-08-01"
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        await _getRateHistory.Received(1).ExecuteAsync("2", "2026-08-01", null, null);
    }

    // Validity rules live in the library (see GetRateHistoryTests). The command prints the library's message.
    [Fact]
    public async Task ExecuteAsync_WhenHistoryRangeIsInvalid_WritesValidationError()
    {
        _getRateHistory.ExecuteAsync("2", null, null, null)
            .Returns(Result.Failure<GetRateHistory.Response>(BanguatErrors.InvalidHistoryRange()));
        RateHistoryCommand command = new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
        {
            IsOutputRedirected = () => false
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("Provide either a since date, or both from and to dates", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WhenADateIsInvalid_WritesTheLibraryDateError()
    {
        _getRateHistory.ExecuteAsync("2", "08/17/2026", null, null)
            .Returns(Result.Failure<GetRateHistory.Response>(BanguatErrors.InvalidDate("since", "08/17/2026")));
        RateHistoryCommand command = new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
        {
            IsOutputRedirected = () => false, Since = "08/17/2026"
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("Invalid value for 'since'", _testConsole.Output);
        Assert.Contains("yyyy-MM-dd", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WhenNoPointsReturned_RichMode_WritesEmptyMessage()
    {
        GivenHistory("24", "2026-08-01", null, null, NoPoints());
        RateHistoryCommand command =
            new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
            {
                Since = "2026-08-01", Currency = "24", Output = "rich"
            };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("No rate data found for the given range.", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WhenOutputNotSet_DefaultsToRich()
    {
        GivenHistory("24", "2026-08-01", null, null, OnePoint());
        RateHistoryCommand command = new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
        {
            Since = "2026-08-01", Currency = "24", IsOutputRedirected = () => false
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("1 point", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WhenClientFails_WritesErrorToOutput()
    {
        _getRateHistory.ExecuteAsync("24", "2026-08-01", null, null).Returns(
            Result.Failure<GetRateHistory.Response>(Error.Failure("Banguat.Transport", "boom")));
        RateHistoryCommand command = new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
        {
            IsOutputRedirected = () => false, Since = "2026-08-01", Currency = "24"
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("boom", _testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WhenCurrencyIsUnknown_WritesErrorWithSuggestionAndCurrenciesHint()
    {
        _getRateHistory.ExecuteAsync("USSD", "2026-08-01", null, null).Returns(
            Result.Failure<GetRateHistory.Response>(BanguatErrors.UnknownCurrency("USSD", "USD")));
        RateHistoryCommand command = new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
        {
            IsOutputRedirected = () => false, Since = "2026-08-01", Currency = "USSD"
        };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("Unknown currency 'USSD'", _testConsole.Output);
        Assert.Contains("help: currencies", _testConsole.Output);
        Assert.Equal(2, Environment.ExitCode);
        Environment.ExitCode = 0;
    }
}