using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using CliFx.Infrastructure;
using NSubstitute;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests;

[Collection("ConsoleOutRedirect")]
public class CurrenciesCommandTests
{
    private readonly ListCurrencies _listCurrencies = Substitute.For<ListCurrencies>();

    private static ListCurrencies.Response OneCurrency()
    {
        return new ListCurrencies.Response(1, [new ListCurrencies.CurrencyEntry(24, "Euro", "EUR")]);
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
    public async Task ExecuteAsync_RichMode_RendersBorderlessTableWithCountAndHints()
    {
        _listCurrencies.ExecuteAsync(Arg.Any<CancellationToken>()).Returns(Result.Success(OneCurrency()));
        TestConsole testConsole = new TestConsole().Width(200);
        CurrenciesCommand command =
            new(_listCurrencies, testConsole, new ErrorReporter(testConsole)) { Output = "rich" };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("Code", testConsole.Output);
        Assert.Contains("Description", testConsole.Output);
        Assert.Contains("Alias", testConsole.Output);
        Assert.Contains("24", testConsole.Output);
        Assert.Contains("Euro", testConsole.Output);
        Assert.Contains("1 available", testConsole.Output);
        Assert.DoesNotContain("Showing", testConsole.Output);
        Assert.Contains("Next steps:", testConsole.Output);
        Assert.Contains("→ rate --currency <id|alias>", testConsole.Output);
        Assert.Contains("→ rate history --since <date> --currency <id|alias>", testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_RichMode_RendersDecoratedTableWithCaptionAndHintsPanel()
    {
        _listCurrencies.ExecuteAsync(Arg.Any<CancellationToken>()).Returns(Result.Success(OneCurrency()));
        TestConsole testConsole = new TestConsole().Width(200);
        CurrenciesCommand command =
            new(_listCurrencies, testConsole, new ErrorReporter(testConsole)) { Output = "rich" };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("24", testConsole.Output);
        Assert.Contains("Euro", testConsole.Output);
        Assert.Contains("1 available", testConsole.Output);
        Assert.DoesNotContain("Showing", testConsole.Output);
        Assert.Contains("Next steps", testConsole.Output);
        Assert.Contains("rate --currency <id|alias>", testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_JsonMode_WritesStructuredPayload()
    {
        _listCurrencies.ExecuteAsync(Arg.Any<CancellationToken>()).Returns(Result.Success(OneCurrency()));
        TestConsole testConsole = new TestConsole().Width(200);
        CurrenciesCommand command =
            new(_listCurrencies, testConsole, new ErrorReporter(testConsole)) { Output = "json" };

        string stdOut = await CaptureStdOutAsync(() => command.ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("\"count\": 1", stdOut);
        Assert.Contains("\"code\": 24", stdOut);
        Assert.Contains("\"description\": \"Euro\"", stdOut);
        Assert.Contains("\"help\"", stdOut);
        Assert.Contains("rate --currency <id|alias>", stdOut);
    }

    [Fact]
    public async Task ExecuteAsync_WhenOutputNotSet_DefaultsToRich()
    {
        _listCurrencies.ExecuteAsync(Arg.Any<CancellationToken>()).Returns(Result.Success(OneCurrency()));
        TestConsole testConsole = new TestConsole().Width(200);
        CurrenciesCommand command =
            new(_listCurrencies, testConsole, new ErrorReporter(testConsole)) { IsOutputRedirected = () => false };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("24", testConsole.Output);
        Assert.Contains("Euro", testConsole.Output);
        Assert.Contains("1 available", testConsole.Output);
        Assert.DoesNotContain("Showing", testConsole.Output);
        Assert.Contains("Next steps", testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WhenClientFails_WritesErrorToOutput()
    {
        _listCurrencies.ExecuteAsync(Arg.Any<CancellationToken>()).Returns(
            Result.Failure<ListCurrencies.Response>(Error.Failure("Banguat.Transport", "boom")));
        TestConsole testConsole = new TestConsole().Width(200);
        CurrenciesCommand command =
            new(_listCurrencies, testConsole, new ErrorReporter(testConsole)) { IsOutputRedirected = () => false };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("boom", testConsole.Output);
    }

    [Fact]
    public async Task ExecuteAsync_WhenOutputValueInvalid_WritesErrorNamingValidValues()
    {
        TestConsole testConsole = new TestConsole().Width(200);
        CurrenciesCommand command =
            new(_listCurrencies, testConsole, new ErrorReporter(testConsole))
            {
                IsOutputRedirected = () => false, Output = "xml"
            };

        await command.ExecuteAsync(new FakeInMemoryConsole());

        Assert.Contains("rich, toon, json", testConsole.Output);
    }

    private static ListCurrencies.Response TwoCurrencies()
    {
        return new ListCurrencies.Response(
            2,
            [
                new ListCurrencies.CurrencyEntry(1, "Quetzales", "GTQ"),
                new ListCurrencies.CurrencyEntry(2, "Dólares de EE.UU.", "USD")
            ]);
    }

    [Fact]
    public async Task ExecuteAsync_JsonMode_WhenCurrencyHasKnownAlias_IncludesAlias()
    {
        _listCurrencies.ExecuteAsync(Arg.Any<CancellationToken>()).Returns(Result.Success(TwoCurrencies()));
        TestConsole testConsole = new TestConsole().Width(200);
        CurrenciesCommand command =
            new(_listCurrencies, testConsole, new ErrorReporter(testConsole)) { Output = "json" };

        string stdOut = await CaptureStdOutAsync(() => command.ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("\"alias\": \"GTQ\"", stdOut);
        Assert.Contains("\"alias\": \"USD\"", stdOut);
    }
}