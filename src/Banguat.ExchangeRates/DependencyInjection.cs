using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Banguat.ExchangeRates.Features;
using Banguat.ExchangeRates.Soap;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Banguat.ExchangeRates;

/// <summary>Registers the library's services.</summary>
public static class DependencyInjection
{
    /// <summary>
    /// Binds the options from configuration. The delegates run after binding, so code wins over config.
    /// </summary>
    public static IHostApplicationBuilder AddBanguatExchangeRates(
        this IHostApplicationBuilder builder,
        Action<BanguatExchangeRateClientOptions>? configure = null,
        Action<CachingOptions>? configureCaching = null)
    {
        builder.Services.AddOptions<BanguatExchangeRateClientOptions>()
            .BindConfiguration(BanguatExchangeRateClientOptions.SectionName);
        builder.Services.AddOptions<CachingOptions>()
            .BindConfiguration(CachingOptions.SectionName);

        builder.Services.AddBanguatExchangeRates(configure, configureCaching);

        return builder;
    }

    /// <summary>Code-only registration, for hosts without configuration like the CLI.</summary>
    public static IServiceCollection AddBanguatExchangeRates(
        this IServiceCollection services,
        Action<BanguatExchangeRateClientOptions>? configure = null,
        Action<CachingOptions>? configureCaching = null)
    {
        OptionsBuilder<BanguatExchangeRateClientOptions> clientOptions =
            services.AddOptions<BanguatExchangeRateClientOptions>();
        if (configure is not null)
        {
            clientOptions.Configure(configure);
        }

        // ValidateOnStart stops a generic host on a bad value. Hosts without one (the CLI) fail on first use with
        // the same message instead of a confusing HttpClient error.
        clientOptions
            .Validate(o => o.BaseAddress is { IsAbsoluteUri: true },
                $"{BanguatExchangeRateClientOptions.SectionName}:BaseAddress must be an absolute URI.")
            .Validate(o => o.TotalTimeout > TimeSpan.Zero,
                $"{BanguatExchangeRateClientOptions.SectionName}:TotalTimeout must be greater than zero.")
            .ValidateOnStart();

        OptionsBuilder<CachingOptions> cachingOptions = services.AddOptions<CachingOptions>();
        if (configureCaching is not null)
        {
            cachingOptions.Configure(configureCaching);
        }

        cachingOptions
            .Validate(o => o.DurationOverrides.Values.All(duration => duration >= TimeSpan.Zero),
                $"{CachingOptions.SectionName}:DurationOverrides must not contain negative durations.")
            .ValidateOnStart();

        services.AddDistributedMemoryCache();

        // Hosts that call AddServiceDefaults get the standard resilience pipeline on top. This timeout is what
        // bounds hosts without it, like the CLI.
        services.AddHttpClient<IBanguatSoapClient, BanguatSoapClient>((provider, http) =>
        {
            BanguatExchangeRateClientOptions options =
                provider.GetRequiredService<IOptions<BanguatExchangeRateClientOptions>>().Value;
            http.BaseAddress = options.BaseAddress;
            http.Timeout = options.TotalTimeout;
        });

        services.AddSingleton<ICurrencyAliasCatalog, BundledCurrencyAliasCatalog>();
        services.AddScoped<CurrencyCatalog>();
        services.AddScoped<ListCurrencies>();
        services.AddScoped<GetRate>();
        services.AddScoped<GetRateHistory>();
        services.AddScoped<CurrencyResolver>();

        // TryAdd so a host or a test can bring its own clock.
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<IRateCalendar, GuatemalaRateCalendar>();

        return services;
    }
}