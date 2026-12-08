using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Errors;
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
    private readonly GetRateHistory _getRateHistory = Substitute.For<GetRateHistory>();
    private readonly GetRate _getRate = Substitute.For<GetRate>();
    private readonly ListCurrencies _listCurrencies = Substitute.For<ListCurrencies>();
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
        return new RateCommand(_getRate, _testConsole, new ErrorReporter(_testConsole))
        {
            Currency = "24", Output = output
        };
    }

    [Fact]
    public async Task Rate_Json_HasExactShape()
    {
        _getRate.ExecuteAsync("24", Arg.Any<CancellationToken>()).Returns(Result.Success(
            new GetRate.Response(24, "EUR", new DateOnly(2026, 8, 18), 1.1596m, 1.1597m)));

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
        _getRate.ExecuteAsync("24", Arg.Any<CancellationToken>()).Returns(Result.Success(new GetRate.Response(24, "EUR", null, null, null)));

        string stdOut = await CaptureStdOutAsync(() => RateCommand("json").ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Equal(
            Lines(
                "{",
                "  \"currency\": 24,",
                "  \"currencyAlias\": \"EUR\",",
                "  \"message\": \"No rate data available for today.\",",
                "  \"help\": [",
                "    \"rate history --since <date> --currency EUR\"",
                "  ]",
                "}"),
            stdOut);
    }

    [Fact]
    public async Task RateHistory_Json_HasExactShape()
    {
        _getRateHistory.ExecuteAsync("24", "2026-08-01", null, null).Returns(
            Result.Success(new GetRateHistory.Response(
                24, "EUR", 1, [new GetRateHistory.RatePoint(new DateOnly(2026, 8, 18), 1.1596m, 1.1597m)])));
        RateHistoryCommand command = new(_getRateHistory, _testConsole, new ErrorReporter(_testConsole))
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
        _listCurrencies.ExecuteAsync(Arg.Any<CancellationToken>()).Returns(Result.Success(
            new ListCurrencies.Response(1, [new ListCurrencies.CurrencyEntry(24, "Euro", "EUR")])));
        CurrenciesCommand command = new(_listCurrencies, _testConsole, new ErrorReporter(_testConsole)) { Output = "json" };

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