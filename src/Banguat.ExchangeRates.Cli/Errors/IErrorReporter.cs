using Banguat.ExchangeRates.Cli.Output;

namespace Banguat.ExchangeRates.Cli.Errors;

public interface IErrorReporter
{
    // Prints on stdout and sets the exit code.
    void Report(CliError error, OutputFormat format);
}