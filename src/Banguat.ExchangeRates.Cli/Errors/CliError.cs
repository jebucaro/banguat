using Banguat.ExchangeRates.Common;

namespace Banguat.ExchangeRates.Cli.Errors;

public sealed record CliError(string Message, string Help, int ExitCode)
{
    private const string DebugVariable = "BANGUAT_DEBUG";

    private const string RetryHelp = "Run the same command again in a few seconds.";

    private const string SinceHelp = "rate history --since <yyyy-MM-dd>";

    private const string RangeHelp = "rate history --from <yyyy-MM-dd> --to <yyyy-MM-dd>";

    public static CliError Usage(string message, string help)
    {
        return new CliError(message, help, ExitCodes.Usage);
    }

    public static CliError Failure(string message, string help)
    {
        return new CliError(message, help, ExitCodes.Failure);
    }

    public static CliError Unexpected()
    {
        return Failure(
            "An unexpected error occurred.",
            $"Run the command again. Set {DebugVariable}=1 to print details on stderr.");
    }

    // Opt in and on stderr, agents shouldn't see this.
    public static void WriteDetails(object details)
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable(DebugVariable)))
        {
            Console.Error.WriteLine(details);
        }
    }

    // Bad input exits 2, Banguat or machine trouble exits 1.
    public static CliError From(Error error)
    {
        int exitCode = error.Type is ErrorType.Validation or ErrorType.NotFound
            ? ExitCodes.Usage
            : ExitCodes.Failure;

        return new CliError(error.Description, HelpFor(error), exitCode);
    }

    private static string HelpFor(Error error)
    {
        return error.Code switch
        {
            "Banguat.UnknownCurrency" => "currencies",
            "Banguat.InvalidDate" or "Banguat.DateInFuture" or "Banguat.DateBeforeEarliest" => SinceHelp,
            "Banguat.InvalidDateRange" or "Banguat.DateRangeTooLong" or "Banguat.InvalidHistoryRange" => RangeHelp,
            _ => RetryHelp
        };
    }
}