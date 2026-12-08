using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using CliFx.Infrastructure;
using NSubstitute;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests;

[Collection("ConsoleOutRedirect")]
public class FormatSelectionTests
{
    private readonly GetRateHistory _getRateHistory = Substitute.For<GetRateHistory>();
    private readonly GetRate _getRate = Substitute.For<GetRate>();
    private readonly ListCurrencies _listCurrencies = Substitute.For<ListCurrencies>();
    private readonly TestConsole _testConsole = new TestConsole().Width(200);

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

    private RateCommand Rate(string? output, bool redirected, string currency = "24")
    {
        _getRate.ExecuteAsync("24", Arg.Any<CancellationToken>()).Returns(Result.Success(
            new GetRate.Response(24, "EUR", new DateOnly(2026, 8, 18), 1.1596m, 1.1597m)));
        _getRate.ExecuteAsync("nope", Arg.Any<CancellationToken>()).Returns(
            Result.Failure<GetRate.Response>(BanguatErrors.UnknownCurrency("nope", null)));
        return new RateCommand(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = currency, Output = output, IsOutputRedirected = () => redirected
        };
    }

    private RateHistoryCommand History(string? output, bool redirected, GetRateHistory.Response response)
    {
        _getRateHistory.ExecuteAsync("24", "2026-08-01", null, null).Returns(Result.Success(response));
        return new RateHistoryCommand(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
        {
            Since = "2026-08-01", Currency = "24", Output = output, IsOutputRedirected = () => redirected
        };
    }

    [Fact]
    public async Task Rate_WhenRedirectedAndNoOutputFlag_WritesToon()
    {
        string stdOut = await CaptureStdOutAsync(() => Rate(null, true).ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("2026-08-18", stdOut);
        Assert.Contains("buy: 1.1596", stdOut);
        Assert.Contains("currency: 24", stdOut);
        Assert.Empty(_testConsole.Output);
    }

    [Fact]
    public async Task Rate_WhenInteractiveAndNoOutputFlag_RendersRich()
    {
        string stdOut = await CaptureStdOutAsync(() => Rate(null, false).ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Empty(stdOut);
        Assert.Contains("Buy", _testConsole.Output);
    }

    [Fact]
    public async Task RateHistory_WhenRedirected_WritesTabularToon()
    {
        GetRateHistory.Response response = new(
            24, "EUR", 1, [new GetRateHistory.RatePoint(new DateOnly(2026, 8, 18), 1.1596m, 1.1597m)]);

        string stdOut =
            await CaptureStdOutAsync(() => History(null, true, response).ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("history[1]{date,buy,sell}:", stdOut);
    }

    [Fact]
    public async Task RateHistory_WhenEmptyAndToon_MatchesEncodedJsonPayload()
    {
        string stdOut = await CaptureStdOutAsync(() =>
            History("toon", false, new GetRateHistory.Response(24, "EUR", 0, []))
                .ExecuteAsync(new FakeInMemoryConsole()));

        string expected = OutputWriter.ToToon(new
        {
            currency = 24, currencyAlias = "EUR", count = 0, history = Array.Empty<object>()
        });
        Assert.Equal(expected + Environment.NewLine, stdOut);
    }

    [Fact]
    public async Task Currencies_WhenRedirected_WritesTabularToon()
    {
        _listCurrencies.ExecuteAsync(Arg.Any<CancellationToken>()).Returns(Result.Success(
            new ListCurrencies.Response(1, [new ListCurrencies.CurrencyEntry(24, "Euro", "EUR")])));
        CurrenciesCommand command = new(_listCurrencies, _testConsole, new ErrorReporter(_testConsole))
        {
            IsOutputRedirected = () => true
        };

        string stdOut = await CaptureStdOutAsync(() => command.ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("currencies[1]{code,description,alias}:", stdOut);
    }

    [Fact]
    public async Task Rate_WhenOutputIsPlain_FailsNamingTheValidFormats()
    {
        Environment.ExitCode = 0;
        try
        {
            await Rate("plain", false).ExecuteAsync(new FakeInMemoryConsole());

            Assert.Equal(ExitCodes.Usage, Environment.ExitCode);
            Assert.Contains("rich, toon, json", _testConsole.Output);
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }

    [Fact]
    public async Task Rate_WhenToonAndCurrencyUnknown_WritesErrorObjectAndSetsExitCode()
    {
        Environment.ExitCode = 0;
        try
        {
            string stdOut =
                await CaptureStdOutAsync(() => Rate("toon", false, "nope").ExecuteAsync(new FakeInMemoryConsole()));

            Assert.StartsWith("error:", stdOut);
            Assert.Contains("help: currencies", stdOut);
            Assert.Equal(ExitCodes.Usage, Environment.ExitCode);
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }
}