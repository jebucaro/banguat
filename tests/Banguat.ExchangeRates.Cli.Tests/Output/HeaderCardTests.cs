using Banguat.ExchangeRates.Cli.Output;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests.Output;

public class HeaderCardTests
{
    [Fact]
    public void CurrencyLabel_WithAlias_ShowsAliasAndCode()
    {
        Assert.Equal("USD (code 2)", HeaderCard.CurrencyLabel(2, "USD"));
    }

    [Fact]
    public void CurrencyLabel_WithoutAlias_FallsBackToCode()
    {
        Assert.Equal("Currency 41", HeaderCard.CurrencyLabel(41, null));
    }

    [Fact]
    public void Create_RendersTitleInsideRoundedBorder()
    {
        TestConsole console = new TestConsole().Width(60);

        console.Write(HeaderCard.Create("x"));

        Assert.Contains("x", console.Output);
        Assert.Contains("╭", console.Output);
    }

    [Fact]
    public void Create_TitleWithMarkupCharacters_DoesNotThrow()
    {
        TestConsole console = new TestConsole().Width(60);

        console.Write(HeaderCard.Create("[old] Bolívar", "a [b]"));

        Assert.Contains("[old] Bolívar", console.Output);
    }

    [Fact]
    public void Create_WithBody_RendersItInsideTheSameBorder()
    {
        TestConsole console = new TestConsole().Width(60);

        console.Write(HeaderCard.Create("x", "y", new Spectre.Console.Text("body line")));

        string[] lines = console.Output.Split('\n');
        Assert.Single(lines, l => l.Contains('╭'));
        Assert.Contains(lines, l => l.Contains("body line") && l.StartsWith('│'));
    }
}
