using Spectre.Console;
using Spectre.Console.Rendering;

namespace Banguat.ExchangeRates.Cli.Output;

// Labelled values that reflow to the room they are given: all in one row, then two per row, then one per line.
// Each layout is chosen by measuring it, so a stat is never split from its label and nothing wraps mid-value.
public sealed class StatGrid(IReadOnlyList<(string Label, string Value)> cells) : IRenderable
{
    private const int MeasureLimit = 1000;

    public Measurement Measure(RenderOptions options, int maxWidth)
    {
        return new Measurement(
            ((IRenderable)List()).Measure(options, MeasureLimit).Min,
            ((IRenderable)Across()).Measure(options, MeasureLimit).Max);
    }

    public IEnumerable<Segment> Render(RenderOptions options, int maxWidth)
    {
        foreach (IRenderable layout in new IRenderable[] { Across(), Pairs() })
        {
            if (layout.Measure(options, MeasureLimit).Max <= maxWidth)
            {
                return layout.Render(options, maxWidth);
            }
        }

        return ((IRenderable)List()).Render(options, maxWidth);
    }

    private Grid Across()
    {
        Grid grid = NewGrid(cells.Count);
        grid.AddRow(cells.Select(c => (IRenderable)new Markup($"[grey]{c.Label}[/]")).ToArray());
        grid.AddRow(cells.Select(c => (IRenderable)new Markup(c.Value)).ToArray());
        return grid;
    }

    private Grid Pairs()
    {
        Grid grid = NewGrid(2);
        for (int i = 0; i < cells.Count; i += 2)
        {
            (string Label, string Value)? second = i + 1 < cells.Count ? cells[i + 1] : null;
            grid.AddRow(new Markup($"[grey]{cells[i].Label}[/]"), new Markup($"[grey]{second?.Label}[/]"));
            grid.AddRow(new Markup(cells[i].Value), new Markup(second?.Value ?? string.Empty));
        }

        return grid;
    }

    private Grid List()
    {
        Grid grid = new();
        grid.AddColumn(new GridColumn().PadRight(2));
        grid.AddColumn(new GridColumn().PadRight(0));
        foreach ((string label, string value) in cells)
        {
            grid.AddRow(new Markup($"[grey]{label}[/]"), new Markup(value));
        }

        return grid;
    }

    private static Grid NewGrid(int columns)
    {
        Grid grid = new();
        for (int i = 0; i < columns; i++)
        {
            grid.AddColumn(new GridColumn().NoWrap().PadRight(i == columns - 1 ? 0 : 3));
        }

        return grid;
    }
}
