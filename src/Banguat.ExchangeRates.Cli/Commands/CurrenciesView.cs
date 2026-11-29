using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Features;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace Banguat.ExchangeRates.Cli.Commands;

internal static class CurrenciesView
{
    public static IRenderable Render(CurrenciesResult result)
    {
        Table table = new Table().Border(TableBorder.Rounded);
        table.AddColumn(new TableColumn("[bold]Code[/]").RightAligned());
        table.AddColumn("[bold]Description[/]");
        table.AddColumn("[bold]Alias[/]");

        foreach (ListCurrencies.CurrencyEntry currency in result.Currencies)
        {
            table.AddRow(
                new Markup($"[yellow]{currency.Code}[/]"),
                new Text(currency.Description),
                new Markup($"[bold cyan]{Markup.Escape(currency.Alias ?? string.Empty)}[/]"));
        }

        return new Rows(HeaderCard.Create("Currencies", $"{result.Count} available"), table);
    }
}