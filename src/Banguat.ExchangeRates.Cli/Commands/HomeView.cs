using Banguat.ExchangeRates.Cli.Output;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace Banguat.ExchangeRates.Cli.Commands;

internal static class HomeView
{
    public static IRenderable Render(HomeResult result)
    {
        Grid quickStart = new Grid().AddColumn().AddColumn();
        foreach (QuickStartItem item in result.QuickStart)
        {
            quickStart.AddRow(
                $"[bold green]{Markup.Escape(item.Command)}[/]", $"[dim]{Markup.Escape(item.Answers)}[/]");
        }

        Grid footer = new Grid().AddColumn().AddColumn().AddColumn();
        footer.AddRow("[dim]→[/]", "[dim]rate --help[/]", "[dim]options for the rate command[/]");
        footer.AddRow("[dim]→[/]", "[dim]--help[/]", "[dim]the full command reference[/]");

        return new Rows(
            HeaderCard.Create("banguat", result.Banguat.Version),
            new Markup($"[dim]{Markup.Escape(result.Banguat.Description)}[/]"),
            new Text(string.Empty),
            new Markup("[bold]Quick start[/]"),
            new Padder(quickStart, new Padding(2, 0, 0, 0)),
            new Text(string.Empty),
            new Padder(footer, new Padding(2, 0, 0, 0)));
    }
}
