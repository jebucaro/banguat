using Spectre.Console;
using Spectre.Console.Rendering;

namespace Banguat.ExchangeRates.Cli.Output;

public static class HeaderCard
{
    public static Panel Create(string title, string? subtitle = null, IRenderable? body = null)
    {
        string text = $"[bold]{Markup.Escape(title)}[/]";
        if (subtitle is not null)
        {
            text += $"   [grey]{Markup.Escape(subtitle)}[/]";
        }

        IRenderable content = new Markup(text);
        if (body is not null)
        {
            content = new Rows(content, new Text(string.Empty), body);
        }

        return new Panel(content) { Border = BoxBorder.Rounded, Expand = false };
    }

    // The service only has a description for the currencies listing, so the other views label by alias and code.
    public static string CurrencyLabel(int code, string? alias)
    {
        return alias is null ? $"Currency {code}" : $"{alias} (code {code})";
    }
}
