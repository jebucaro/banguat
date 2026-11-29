namespace Banguat.ExchangeRates.Cli.Output;

public static class OutputFormatResolver
{
    public static bool TryParse(string? value, out OutputFormat format)
    {
        switch (value?.ToLowerInvariant())
        {
            case "rich":
                format = OutputFormat.Rich;
                return true;
            case "toon":
                format = OutputFormat.Toon;
                return true;
            case "json":
                format = OutputFormat.Json;
                return true;
            default:
                format = OutputFormat.Rich;
                return false;
        }
    }

    // Redirected stdout means a pipe, a file or an agent, so it gets the compact format.
    public static OutputFormat Resolve(OutputFormat? explicitFormat, bool stdoutRedirected)
    {
        return explicitFormat ?? (stdoutRedirected ? OutputFormat.Toon : OutputFormat.Rich);
    }
}
