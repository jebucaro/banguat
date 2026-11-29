using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using CliFx.Infrastructure;
using NSubstitute;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests;

// Pins the exact JSON each command writes, so reshaping the payload code can't change what consumers parse.
[Collection("ConsoleOutRedirect")]
public class JsonShapeTests
{
    private readonly IBanguatExchangeRateClient _client = Substitute.For<IBanguatExchangeRateClient>();
    private readonly ICurrencyAliasCatalog _aliasCatalog = new BundledCurrencyAliasCatalog();
    private readonly TestConsole _testConsole = new TestConsole().Width(200);

    private static string Lines(params string[] lines)
    {
        return string.Join(Environment.NewLine, lines) + Environment.NewLine;
    }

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

    private RateCommand RateCommand(string output)
    {
        return new RateCommand(_client, new CurrencyResolver(_client, _aliasCatalog), _testConsole, _aliasCatalog)
        {
            Currency = "24", Output = output
        };
    }

    [Fact]
    public async Task Rate_Json_HasExactShape()
    {
        _client.GetCurrentRateAsync(new CurrencyCode(24)).Returns(Result.Success(new GetCurrentRate.Response(
            [new GetCurrentRate.RatePoint(new DateOnly(2026, 8, 18), 1.1596m, 1.1597m)])));

        string stdOut = await CaptureStdOutAsync(() => RateCommand("json").ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Equal(Lines(
            "{",
            "  \"date\": \"2026-08-18\",",
            "  \"currency\": 24,",
            "  \"currencyAlias\": \"EUR\",",
            "  \"buy\": 1.1596,",
            "  \"sell\": 1.1597,",
            "  \"help\": [",
            "    \"rate history --since <date> --currency EUR\"",
            "  ]",
            "}"), stdOut);
    }

    [Fact]
    public async Task Rate_NoData_Json_HasExactShape()
    {
        _client.GetCurrentRateAsync(new CurrencyCode(24)).Returns(Result.Success(new GetCurrentRate.Response([])));

        string stdOut = await CaptureStdOutAsync(() => RateCommand("json").ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Equal(Lines("{", "  \"currency\": 24,", "  \"currencyAlias\": \"EUR\"", "}"), stdOut);
    }

    [Fact]
    public async Task RateHistory_Json_HasExactShape()
    {
        _client.GetRateHistoryAsync(new CurrencyCode(24), new DateOnly(2026, 8, 1), null, null).Returns(
            Result.Success(new GetRateHistory.Response(
                [new GetRateHistory.RatePoint(new DateOnly(2026, 8, 18), 1.1596m, 1.1597m)])));
        RateHistoryCommand command = new(
            _client, new CurrencyResolver(_client, _aliasCatalog), _testConsole, _aliasCatalog)
        {
            Since = "2026-08-01", Currency = "24", Output = "json"
        };

        string stdOut = await CaptureStdOutAsync(() => command.ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Equal(Lines(
            "{",
            "  \"currency\": 24,",
            "  \"currencyAlias\": \"EUR\",",
            "  \"count\": 1,",
            "  \"history\": [",
            "    {",
            "      \"date\": \"2026-08-18\",",
            "      \"buy\": 1.1596,",
            "      \"sell\": 1.1597",
            "    }",
            "  ]",
            "}"), stdOut);
    }

    [Fact]
    public async Task Currencies_Json_HasExactShape()
    {
        _client.GetAvailableCurrenciesAsync().Returns(Result.Success(new GetAvailableCurrencies.Response(
            [new GetAvailableCurrencies.CurrencyCatalogEntry(new CurrencyCode(24), "Euro")])));
        CurrenciesCommand command = new(_client, _testConsole, _aliasCatalog) { Output = "json" };

        string stdOut = await CaptureStdOutAsync(() => command.ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Equal(Lines(
            "{",
            "  \"count\": 1,",
            "  \"currencies\": [",
            "    {",
            "      \"code\": 24,",
            "      \"description\": \"Euro\",",
            "      \"alias\": \"EUR\"",
            "    }",
            "  ],",
            "  \"help\": [",
            "    \"rate --currency <id|alias>\",",
            "    \"rate history --since <date> --currency <id|alias>\"",
            "  ]",
            "}"), stdOut);
    }
}
