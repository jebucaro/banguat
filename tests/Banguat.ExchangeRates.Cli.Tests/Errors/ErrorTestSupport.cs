using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;

namespace Banguat.ExchangeRates.Cli.Tests.Errors;

internal sealed class RecordingErrorReporter : IErrorReporter
{
    public List<(CliError Error, OutputFormat Format)> Reports { get; } = [];

    public void Report(CliError error, OutputFormat format)
    {
        Reports.Add((error, format));
    }
}

internal static class StdOut
{
    public static async Task<string> CaptureAsync(Func<Task> action)
    {
        TextWriter original = Console.Out;
        StringWriter writer = new();
        Console.SetOut(writer);
        try
        {
            await action();
        }
        finally
        {
            Console.SetOut(original);
        }

        return writer.ToString();
    }
}