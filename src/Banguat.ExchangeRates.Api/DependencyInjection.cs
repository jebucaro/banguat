using Banguat.ExchangeRates.Api.Common;
using Banguat.ExchangeRates.Api.Endpoints;

namespace Banguat.ExchangeRates.Api;

public static class DependencyInjection
{
    public static IServiceCollection AddApiEndpoints(this IServiceCollection services)
    {
        services.AddSingleton<IEndpoint, GetCurrenciesEndpoint>();
        services.AddSingleton<IEndpoint, GetRateEndpoint>();
        services.AddSingleton<IEndpoint, GetRateHistoryEndpoint>();

        return services;
    }
}