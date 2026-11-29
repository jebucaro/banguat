using System.Globalization;
using Banguat.ExchangeRates.Cli.Output;
using Toon.Format;

namespace Banguat.ExchangeRates.Cli.Tests.Output;

[Collection("ConsoleOutRedirect")]
public class OutputWriterTests
{
    private sealed record Sample(int CurrencyCode, string? Alias);

    [Fact]
    public void ToJson_UsesCamelCaseIndentedAndKeepsNulls()
    {
        string json = OutputWriter.ToJson(new { currency = 2, currencyAlias = (string?)null });

        string expected = string.Join(Environment.NewLine, "{", "  \"currency\": 2,", "  \"currencyAlias\": null", "}");
        Assert.Equal(expected, json);
    }

    [Fact]
    public void ToToon_TabularArray_UsesHeaderWithFields()
    {
        string toon = OutputWriter.ToToon(new
        {
            count = 2, items = new[] { new { code = 1, name = "A" }, new { code = 2, name = "B" } }
        });

        Assert.Contains("items[2]{code,name}:", toon);
    }

    [Fact]
    public void PascalCaseProperties_AreCamelCaseInBothFormats()
    {
        Sample sample = new(2, "USD");

        Assert.Contains("\"currencyCode\"", OutputWriter.ToJson(sample));
        Assert.Contains("currencyCode:", OutputWriter.ToToon(sample));
    }

    [Fact]
    public void ToToon_StringWithSpecialCharacters_RoundTrips()
    {
        const string name = "Euro, \"quoted\": [x]";

        string? decoded = ToonDecoder.Decode(OutputWriter.ToToon(new { name }))?["name"]?.GetValue<string>();

        Assert.Equal(name, decoded);
    }

    [Fact]
    public void ToToon_Decimal_SurvivesRoundTrip()
    {
        double decoded = ToonDecoder.Decode(OutputWriter.ToToon(new { buy = 7.65123m }))!["buy"]!.GetValue<double>();

        Assert.Equal(7.65123, decoded, 10);
        Assert.Contains(7.65123m.ToString(CultureInfo.InvariantCulture), OutputWriter.ToToon(new { buy = 7.65123m }));
    }

    [Fact]
    public async Task WriteAsync_Toon_WritesToStdOut()
    {
        TextWriter original = Console.Out;
        StringWriter writer = new();
        Console.SetOut(writer);
        try
        {
            await OutputWriter.WriteAsync(new { count = 1 }, OutputFormat.Toon);
        }
        finally
        {
            Console.SetOut(original);
        }

        Assert.Contains("count: 1", writer.ToString());
    }

    [Fact]
    public async Task WriteAsync_Rich_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => OutputWriter.WriteAsync(new { count = 1 }, OutputFormat.Rich));
    }
}
