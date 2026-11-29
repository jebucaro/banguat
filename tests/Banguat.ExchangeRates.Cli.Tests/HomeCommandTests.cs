using System.Text.Json.Nodes;
using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Common;
using CliFx.Infrastructure;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests;

[Collection("ConsoleOutRedirect")]
public class HomeCommandTests
{
    private readonly TestConsole _testConsole = new TestConsole().Width(120);

    private HomeCommand Command(string output)
    {
        return new HomeCommand(_testConsole, new BundledCurrencyAliasCatalog()) { Output = output };
    }

    private static async Task<string> CaptureStdOutAsync(Func<Task> action)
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
    public async Task ExecuteAsync_Rich_ShowsVersionAndQuickStart()
    {
        await Command("rich").ExecuteAsync(new FakeInMemoryConsole());

        Assert.False(string.IsNullOrWhiteSpace(HomeCommand.Version));
        Assert.Contains(HomeCommand.Version, _testConsole.Output);
        Assert.Contains("Quick start", _testConsole.Output);
        foreach (QuickStartItem item in HomeCommand.QuickStartItems)
        {
            Assert.Contains(item.Command, _testConsole.Output);
        }
    }

    [Fact]
    public async Task ExecuteAsync_Toon_WritesTabularQuickStart()
    {
        string stdOut = await CaptureStdOutAsync(
            async () => await Command("toon").ExecuteAsync(new FakeInMemoryConsole()));

        Assert.Contains("banguat:", stdOut);
        Assert.Contains("quickStart[4]{command,answers}:", stdOut);
    }

    [Fact]
    public async Task ExecuteAsync_Json_HasFourQuickStartItems()
    {
        string stdOut = await CaptureStdOutAsync(
            async () => await Command("json").ExecuteAsync(new FakeInMemoryConsole()));

        JsonNode node = JsonNode.Parse(stdOut)!;
        Assert.Equal(4, node["quickStart"]!.AsArray().Count);
        Assert.Equal(HomeCommand.Version, node["banguat"]!["version"]!.GetValue<string>());
    }

    [Fact]
    public async Task Main_WithNoCommand_ShowsHomeViewAndExitsZero()
    {
        Environment.ExitCode = 0;
        int exitCode = 0;

        string stdOut = await CaptureStdOutAsync(async () => exitCode = await Program.Main(["-o", "toon"]));

        Assert.Equal(0, exitCode);
        Assert.Contains("quickStart", stdOut);
        Assert.DoesNotContain("Use one of the available named commands", stdOut);
    }
}
