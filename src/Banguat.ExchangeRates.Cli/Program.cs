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

    // CliFx follows a usage error with a help dump on stdout, so everything but a help or version request runs
    // against a buffer and its errors are replaced.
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
        (CommandLineApplication app, IReadOnlyList<CommandDescriptor> commands) =
            BuildApp(captured, scope.ServiceProvider);

        if (UsageErrorTranslator.FindUnknownCommand(commands, args) is { } unknownCommand)
        {
            reporter.Report(unknownCommand, format);
            return Environment.ExitCode;
        }

        // Straight to the terminal, to keep the colors.
        if (HelpOrVersionRequest.IsRequested(args))
        {
            (CommandLineApplication visible, _) = BuildApp(terminal, scope.ServiceProvider);
            return await visible.RunAsync(args);
        }

        int exitCode = await app.RunAsync(args);

        if (exitCode == 0)
        {
            // Commands write through Spectre, never to CliFx's console, so anything here is help or version.
            string printed = captured.ReadOutputString();

            if (printed.Length > 0)
            {
                await terminal.Output.WriteAsync(printed);
                return exitCode;
            }

            // Expected failures already printed and set Environment.ExitCode, CliFx still returns 0.
            return Environment.ExitCode != 0 ? Environment.ExitCode : exitCode;
        }

        string cliFxError = captured.ReadErrorString();

        if (UsageErrorTranslator.IsCrash(cliFxError))
        {
            CliError.WriteDetails(cliFxError);
            reporter.Report(CliError.Unexpected(), format);
            return Environment.ExitCode;
        }

        reporter.Report(UsageErrorTranslator.Translate(commands, args, cliFxError), format);
        return Environment.ExitCode;
    }

    private static (CommandLineApplication App, IReadOnlyList<CommandDescriptor> Commands) BuildApp(
        IConsole console, IServiceProvider services)
    {
        IReadOnlyList<CommandDescriptor> commands = [];

        CommandLineApplication app = new CommandLineApplicationBuilder()
            // CliFx's own discovery; CreateServices registers the same commands in DI, ProgramServicesTests guards it.
            .AddCommandsFromThisAssembly()
            .SetExecutableName("banguat-exchangerates-cli")
            .SetVersion(HomeCommand.Version)
            .UseConsole(console)
            .UseTypeInstantiator(declared =>
            {
                commands = declared;
                return services;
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

        services.AddTransient<HomeCommand>();
        services.AddTransient<RateCommand>();
        services.AddTransient<RateHistoryCommand>();
        services.AddTransient<CurrenciesCommand>();
        services.AddTransient<SkillInstallCommand>();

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