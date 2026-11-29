using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Commands;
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
    private readonly IBanguatExchangeRateClient _client = Substitute.For<IBanguatExchangeRateClient>();
    private readonly ICurrencyAliasCatalog _aliasCatalog = new BundledCurrencyAliasCatalog();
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
        _client.GetCurrentRateAsync(new CurrencyCode(24)).Returns(Result.Success(new GetCurrentRate.Response(
            [new GetCurrentRate.RatePoint(new DateOnly(2026, 8, 18), 1.1596m, 1.1597m)])));
        return new RateCommand(_client, new CurrencyResolver(_client, _aliasCatalog), _testConsole, _aliasCatalog)
        {
            Currency = currency, Output = output, IsOutputRedirected = () => redirected
        };
    }

    private RateHistoryCommand History(string? output, bool redirected, GetRateHistory.Response response)
    {
        _client.GetRateHistoryAsync(new CurrencyCode(24), new DateOnly(2026, 8, 1), null, null)
            .Returns(Result.Success(response));
        return new RateHistoryCommand(
            _client, new CurrencyResolver(_client, _aliasCatalog), _testConsole, _aliasCatalog)
        {
            Since = "2026-08-01", Currency = "24", Output = output, IsOutputRedirected = () => redirected
        };
    }

    [Fact]
    public async Task Rate_WhenRedirectedAndNoOutputFlag_WritesToon()
    {
        string stdOut = await CaptureStdOutAsync(
            () => Rate(null, redirected: true).ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("2026-08-18", stdOut);
        Assert.Contains("buy: 1.1596", stdOut);
        Assert.Contains("currency: 24", stdOut);
        Assert.Empty(_testConsole.Output);
    }

    [Fact]
    public async Task Rate_WhenInteractiveAndNoOutputFlag_RendersRich()
    {
        string stdOut = await CaptureStdOutAsync(
            () => Rate(null, redirected: false).ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Empty(stdOut);
        Assert.Contains("Buy", _testConsole.Output);
    }

    [Fact]
    public async Task RateHistory_WhenRedirected_WritesTabularToon()
    {
        GetRateHistory.Response response = new(
            [new GetRateHistory.RatePoint(new DateOnly(2026, 8, 18), 1.1596m, 1.1597m)]);

        string stdOut = await CaptureStdOutAsync(
            () => History(null, true, response).ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("history[1]{date,buy,sell}:", stdOut);
    }

    [Fact]
    public async Task RateHistory_WhenEmptyAndToon_MatchesEncodedJsonPayload()
    {
        string stdOut = await CaptureStdOutAsync(
            () => History("toon", false, new GetRateHistory.Response([])).ExecuteAsync(new FakeInMemoryConsole()));

        string expected = OutputWriter.ToToon(new
        {
            currency = 24, currencyAlias = "EUR", count = 0, history = Array.Empty<object>()
        });
        Assert.Equal(expected + Environment.NewLine, stdOut);
    }

    [Fact]
    public async Task Currencies_WhenRedirected_WritesTabularToon()
    {
        _client.GetAvailableCurrenciesAsync().Returns(Result.Success(new GetAvailableCurrencies.Response(
            [new GetAvailableCurrencies.CurrencyCatalogEntry(new CurrencyCode(24), "Euro")])));
        CurrenciesCommand command = new(_client, _testConsole, _aliasCatalog)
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
            await Rate("plain", redirected: false).ExecuteAsync(new FakeInMemoryConsole());

            Assert.Equal(1, Environment.ExitCode);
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
            string stdOut = await CaptureStdOutAsync(
                () => Rate("toon", redirected: false, currency: "nope").ExecuteAsync(new FakeInMemoryConsole()));

            Assert.StartsWith("error:", stdOut);
            Assert.Equal(1, Environment.ExitCode);
        }
        finally
        {
            Environment.ExitCode = 0;
        }
    }
}
