using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Banguat.ExchangeRates.Api.Tests.Pipeline;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public ListCurrencies ListCurrencies { get; } = Substitute.For<ListCurrencies>();

    public GetRate GetRate { get; } = Substitute.For<GetRate>();

    public GetRateHistory GetRateHistory { get; } = Substitute.For<GetRateHistory>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:cache", "localhost:6379,abortConnect=false");
        builder.UseSetting("Aspire:StackExchange:Redis:DisableHealthChecks", "true");
        builder.UseSetting("Aspire:StackExchange:Redis:DisableTracing", "true");

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IDistributedCache>(
                new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));
            services.AddScoped(_ => ListCurrencies);
            services.AddScoped(_ => GetRate);
            services.AddScoped(_ => GetRateHistory);
        });
    }
}