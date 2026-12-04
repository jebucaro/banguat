using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;
using CliFx;
using CliFx.Infrastructure;

namespace Banguat.ExchangeRates.Cli.Commands;

// CliFx dumps stack traces on stderr, this turns a bug into one structured error.
public abstract class GuardedCommand(IErrorReporter reporter) : ICommand
{
    // So tests can fake a terminal or a pipe.
    internal Func<bool> IsOutputRedirected { get; set; } = () => System.Console.IsOutputRedirected;

    protected IErrorReporter Reporter { get; } = reporter;

    // False means CliFx gave up on the arguments before running us.
    public bool HasStarted { get; private set; }

    protected virtual string? RequestedFormat => null;

    public async ValueTask ExecuteAsync(IConsole console)
    {
        HasStarted = true;

        try
        {
            await RunAsync();
        }
        // No cancellation token here, so a cancellation is just another failure.
        catch (Exception exception)
        {
            ReportUnexpected(exception);
        }
    }

    protected abstract ValueTask RunAsync();

    // Never fails on a bad --output, we're already reporting an error.
    protected OutputFormat ResolveFormatLeniently()
    {
        OutputFormat? requested = OutputFormatResolver.TryParse(RequestedFormat, out OutputFormat parsed)
            ? parsed
            : null;

        return OutputFormatResolver.Resolve(requested, IsOutputRedirected());
    }

    private void ReportUnexpected(Exception exception)
    {
        CliError.WriteDetails(exception);
        Reporter.Report(CliError.Unexpected(), ResolveFormatLeniently());
    }
}