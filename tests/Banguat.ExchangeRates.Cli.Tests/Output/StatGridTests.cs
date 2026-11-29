using Banguat.ExchangeRates.Cli.Output;
using Spectre.Console.Testing;

namespace Banguat.ExchangeRates.Cli.Tests.Output;

public class StatGridTests
{
    private static readonly (string Label, string Value)[] Cells =
    [
        ("Low", "1.1142 (11-06)"),
        ("High", "1.1259 (11-04)"),
        ("Average", "1.1199"),
        ("Change", "▼ -0.0044 (-0.39%)")
    ];

    private static string[] Lines(int width, params (string Label, string Value)[] cells)
    {
        TestConsole console = new TestConsole().Width(width);
        console.Write(new StatGrid(cells.Length == 0 ? Cells : cells));
        return console.Output.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0).ToArray();
    }

    [Theory]
    [InlineData(120)]
    [InlineData(62)]
    public void Render_WithRoom_PutsEveryStatInOneRow(int width)
    {
        string[] lines = Lines(width);

        Assert.Equal(2, lines.Length);
        Assert.All(["Low", "High", "Average", "Change"], label => Assert.Contains(label, lines[0]));
        Assert.Contains("▼ -0.0044 (-0.39%)", lines[1]);
    }

    [Theory]
    [InlineData(61)]
    [InlineData(40)]
    public void Render_Medium_PutsTwoStatsPerRow(int width)
    {
        string[] lines = Lines(width);

        Assert.Equal(4, lines.Length);
        Assert.Contains("Low", lines[0]);
        Assert.Contains("High", lines[0]);
        Assert.Contains("Average", lines[2]);
        Assert.Contains("Change", lines[2]);
        Assert.Contains("▼ -0.0044 (-0.39%)", lines[3]);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(27)]
    public void Render_Narrow_PutsEachStatOnItsOwnLineWithItsLabel(int width)
    {
        string[] lines = Lines(width);

        Assert.Equal(4, lines.Length);
        Assert.Matches(@"^Low\s+1\.1142 \(11-06\)$", lines[0]);
        Assert.Matches(@"^Change\s+▼ -0\.0044 \(-0\.39%\)$", lines[3]);
    }

    [Fact]
    public void Render_OddNumberOfStats_LeavesTheLastPairHalfEmpty()
    {
        string[] lines = Lines(36, ("Low", "1.1"), ("High", "1.2"), ("Average", "1.15 and then some padding"));

        Assert.Contains("Average", lines[2]);
        Assert.Contains("1.15 and then some padding", lines[3]);
    }

    [Fact]
    public void Render_StatsWithMarkup_RendersTheirText()
    {
        string[] lines = Lines(120, ("Low", "[green]1.1142[/] [grey](11-06)[/]"));

        Assert.Contains("1.1142 (11-06)", lines[1]);
    }
}
