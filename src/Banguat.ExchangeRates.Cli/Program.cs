using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;
using Banguat.ExchangeRates.Diagnostics;
using CliFx;
using CliFx.Binding;
using CliFx.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Scrutor;
using Spectre.Console;

namespace Banguat.ExchangeRates.Cli;

public static class Program
{
    // Catches lifetime mistakes (like a scoped service resolved from the root) at startup instead of mid-command.
    internal static readonly ServiceProviderOptions ProviderOptions = new()
    {
        ValidateScopes = true, ValidateOnBuild = true
    };

    public static async Task<int> Main(string[] args)
    {
        try
        {
            return await RunAsync(args, new SystemConsole());
        }
        catch (Exception exception)
        {
            return ReportCrash(args, exception);
        }
    }

    // CliFx's errors and help dumps go to a buffer so we can replace them. Only help and version reach the
    // terminal.
    internal static async Task<int> RunAsync(string[] args, IConsole terminal)
    {
        await using ServiceProvider serviceProvider = CreateServices().BuildServiceProvider(ProviderOptions);

        // The OTel SDK normally starts from a generic-host hosted service, which this CLI doesn't use, so poke it
        // here. Disposing the provider below flushes the exporter.
        serviceProvider.GetService<TracerProvider>();
        serviceProvider.GetService<MeterProvider>();

        // One invocation is one unit of work, like a web request: the command and its scoped client and resolver
        // live in this scope.
        await using AsyncServiceScope scope = serviceProvider.CreateAsyncScope();

        IErrorReporter reporter = scope.ServiceProvider.GetRequiredService<IErrorReporter>();
        OutputFormat format = UsageErrorTranslator.ResolveFormat(args, Console.IsOutputRedirected);

        using FakeInMemoryConsole captured = new();
        ActivationRecorder recorder = new(scope.ServiceProvider);
        (CommandLineApplication app, IReadOnlyList<CommandDescriptor> commands) = BuildApp(captured, recorder);

        if (UsageErrorTranslator.FindUnknownCommand(commands, args) is { } unknownCommand)
        {
            reporter.Report(unknownCommand, format);
            return Environment.ExitCode;
        }

        int exitCode = await app.RunAsync(args);

        // Expected failures already printed and set Environment.ExitCode, CliFx still returns 0.
        if (recorder.Command is GuardedCommand { HasStarted: true })
        {
            return Environment.ExitCode != 0 ? Environment.ExitCode : exitCode;
        }

        if (exitCode == 0)
        {
            // Help or version, rerun on the real terminal to keep the colors.
            (CommandLineApplication visible, _) = BuildApp(terminal, new ActivationRecorder(scope.ServiceProvider));
            return await visible.RunAsync(args);
        }

        if (recorder.Failure is { } failure)
        {
            CliError.WriteDetails(failure);
            reporter.Report(CliError.Unexpected(), format);
            return Environment.ExitCode;
        }

        CliError usage = UsageErrorTranslator.Translate(
            commands, recorder.CommandType, args, captured.ReadErrorString());
        reporter.Report(usage, format);
        return Environment.ExitCode;
    }

    private static (CommandLineApplication App, IReadOnlyList<CommandDescriptor> Commands) BuildApp(
        IConsole console, ActivationRecorder recorder)
    {
        IReadOnlyList<CommandDescriptor> commands = [];

        CommandLineApplication app = new CommandLineApplicationBuilder()
            .AddCommandsFromThisAssembly()
            .SetExecutableName("banguat-exchangerates-cli")
            .SetVersion(HomeCommand.Version)
            .UseConsole(console)
            .UseTypeInstantiator(declared =>
            {
                commands = declared;
                return recorder;
            })
            .Build();

        return (app, commands);
    }

    // Startup trouble, or a stdout we can't write to.
    private static int ReportCrash(string[] args, Exception exception)
    {
        try
        {
            CliError.WriteDetails(exception);
            new ErrorReporter(AnsiConsole.Console).Report(
                CliError.Unexpected(), UsageErrorTranslator.ResolveFormat(args, Console.IsOutputRedirected));
        }
        catch (IOException)
        {
            // Nowhere left to say it.
        }

        return ExitCodes.Failure;
    }

    internal static ServiceCollection CreateServices()
    {
        ServiceCollection services = new();

        services.AddBanguatExchangeRates();
        services.AddSingleton(AnsiConsole.Console);
        services.AddSingleton<IErrorReporter, ErrorReporter>();

        services.Scan(scan => scan.FromAssembliesOf(typeof(Program))
            .AddClasses(classes => classes.AssignableTo<ICommand>())
            .AsSelf()
            .WithTransientLifetime());

        // Opt-in: telemetry only goes out over OTLP when OTEL_EXPORTER_OTLP_ENDPOINT is set (the Aspire dashboard,
        // say). The CLI never needs Aspire to run.
        string? otlpEndpoint = Environment.GetEnvironmentVariable("OTEL_EXPORTER_OTLP_ENDPOINT");
        if (!string.IsNullOrWhiteSpace(otlpEndpoint))
        {
            services.AddOpenTelemetry()
                .ConfigureResource(resource => resource.AddService("banguat-exchangerates-cli"))
                .WithTracing(tracing => tracing
                    .AddSource(BanguatExchangeRatesDiagnostics.ActivitySourceName)
                    .AddOtlpExporter())
                .WithMetrics(metrics => metrics
                    .AddMeter(BanguatExchangeRatesDiagnostics.MeterName)
                    .AddOtlpExporter());
        }

        return services;
    }
}