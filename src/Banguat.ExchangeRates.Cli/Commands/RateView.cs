using System.Globalization;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Common.Dates;
using Spectre.Console;
using Spectre.Console.Rendering;

namespace Banguat.ExchangeRates.Cli.Commands;

internal static class RateView
{
    public static IRenderable Render(RateResult result)
    {
        decimal spread = result.Sell - result.Buy;

        // USD has one reference rate, so its spread is 0. Still shown so every currency's card looks the same.
        string percent = result.Buy == 0
            ? "n/a"
            : $"{(spread / result.Buy * 100).ToString("F2", CultureInfo.InvariantCulture)}%";

        Grid values = new Grid().AddColumn().AddColumn();
        values.AddRow("[bold]Buy[/]", $"[green]{result.Buy.ToString(CultureInfo.InvariantCulture)}[/]");
        values.AddRow("[bold]Sell[/]", $"[green]{result.Sell.ToString(CultureInfo.InvariantCulture)}[/]");
        values.AddRow(
            "[bold]Spread[/]",
            $"[yellow]{spread.ToString("F4", CultureInfo.InvariantCulture)}[/] [grey]({percent})[/]");

        return new Rows(
            HeaderCard.Create(
                HeaderCard.CurrencyLabel(result.Currency, result.CurrencyAlias),
                result.Date.ToString(IsoDate.Format, CultureInfo.InvariantCulture)),
            values);
    }
}