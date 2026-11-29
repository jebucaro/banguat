using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Toon.Format;

namespace Banguat.ExchangeRates.Cli.Output;

public static class OutputWriter
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    public static string ToJson(object payload)
    {
        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    // Going through a JsonNode keeps the property names and number precision identical to the JSON output.
    public static string ToToon(object payload)
    {
        return ToonEncoder.Encode(JsonSerializer.SerializeToNode(payload, JsonOptions));
    }

    public static string Serialize(object payload, OutputFormat format)
    {
        return format switch
        {
            OutputFormat.Toon => ToToon(payload),
            OutputFormat.Json => ToJson(payload),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Rich output goes through Spectre.")
        };
    }

    // Straight to stdout so Spectre never wraps or styles it.
    public static Task WriteAsync(object payload, OutputFormat format)
    {
        return Console.Out.WriteLineAsync(Serialize(payload, format));
    }
}
