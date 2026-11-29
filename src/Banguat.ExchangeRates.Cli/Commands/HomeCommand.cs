using System.Reflection;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common;
using CliFx;
using CliFx.Binding;
using CliFx.Infrastructure;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli.Commands;

public sealed record QuickStartItem(string Command, string Answers);

public sealed record HomeInfo(string Version, string Description);

public sealed record HomeResult(HomeInfo Banguat, IReadOnlyList<QuickStartItem> QuickStart);

// The unnamed command, so running the CLI with no arguments lands here instead of CliFx's "pick a command" error.
[Command(Description = HomeCommand.AppDescription)]
public sealed partial class HomeCommand(IAnsiConsole console, ICurrencyAliasCatalog aliasCatalog)
    : BanguatCommandBase(console, aliasCatalog), ICommand
{
    internal const string AppDescription = "Exchange rates from Guatemala's central bank (Banguat).";

    internal static readonly IReadOnlyList<QuickStartItem> QuickStartItems =
    [
        new("rate", "Today's buy/sell for USD"),
        new("rate --currency eur", "Any currency, by code or alias"),
        new("rate history --since <date>", "Every rate from a date to today"),
        new("currencies", "All currencies and their aliases")
    ];

    internal static string Version { get; } = ReadVersion();

    public async ValueTask ExecuteAsync(IConsole console)
    {
        if (!TryResolveFormat(out OutputFormat format))
        {
            return;
        }

        HomeResult result = new(new HomeInfo(Version, AppDescription), QuickStartItems);

        if (format != OutputFormat.Rich)
        {
            await OutputWriter.WriteAsync(result, format);
            return;
        }

        Console.Write(HomeView.Render(result));
    }

    // Drops the "+commit" build metadata the SDK appends.
    private static string ReadVersion()
    {
        string? version = typeof(HomeCommand).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

        return string.IsNullOrWhiteSpace(version) ? "dev" : version.Split('+')[0];
    }
}
