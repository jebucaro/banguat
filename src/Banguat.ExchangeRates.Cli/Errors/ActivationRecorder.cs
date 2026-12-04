using Microsoft.Extensions.DependencyInjection;

namespace Banguat.ExchangeRates.Cli.Errors;

// CliFx won't say which command it picked or why it gave up, so we watch it build one.
internal sealed class ActivationRecorder(IServiceProvider services) : IServiceProvider
{
    public Type? CommandType { get; private set; }

    public object? Command { get; private set; }

    public Exception? Failure { get; private set; }

    public object? GetService(Type serviceType)
    {
        CommandType = serviceType;

        try
        {
            Command = services.GetRequiredService(serviceType);
            return Command;
        }
        catch (Exception exception)
        {
            Failure = exception;
            throw;
        }
    }
}