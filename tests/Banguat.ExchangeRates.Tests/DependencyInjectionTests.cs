using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Banguat.ExchangeRates.Features;
using Banguat.ExchangeRates.Soap;
using Banguat.ExchangeRates.Tests.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Banguat.ExchangeRates.Tests;

public class DependencyInjectionTests
{
    [Fact]
    public void AddBanguatExchangeRates_Should_ApplyOptions()
    {
        ServiceCollection services = new();
        Uri customAddress = new("https://example.test/TipoCambio.asmx");

        services.AddBanguatExchangeRates(options => options.BaseAddress = customAddress);

        using ServiceProvider provider = services.BuildServiceProvider();
        IHttpClientFactory httpClientFactory = provider.GetRequiredService<IHttpClientFactory>();
        HttpClient httpClient = httpClientFactory.CreateClient(nameof(IBanguatSoapClient));

        Assert.Equal(customAddress, httpClient.BaseAddress);
    }

    [Fact]
    public void AddBanguatExchangeRates_Should_ResolveEachSlice()
    {
        ServiceCollection services = new();
        services.AddBanguatExchangeRates();

        using ServiceProvider provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
        using IServiceScope scope = provider.CreateScope();

        Assert.NotNull(scope.ServiceProvider.GetRequiredService<GetRate>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<ListCurrencies>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<GetRateHistory>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<CurrencyResolver>());
        Assert.NotNull(scope.ServiceProvider.GetRequiredService<CurrencyCatalog>());
    }

    [Fact]
    public async Task AddBanguatExchangeRates_Should_ResolveGetRate_ThroughTheWholeChain()
    {
        XDocument document = XDocument.Parse(
            """<?xml version="1.0" encoding="utf-8"?><soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body><VariablesResponse xmlns="http://www.banguat.gob.gt/variables/ws/"><VariablesResult><CambioDia><Var><moneda>18</moneda><fecha>17/08/2026</fecha><venta>17.0271</venta><compra>17.0241</compra></Var></CambioDia><TotalItems>1</TotalItems></VariablesResult></VariablesResponse></soap:Body></soap:Envelope>""");
        ServiceCollection services = new();
        services.AddBanguatExchangeRates();
        services.AddScoped<IBanguatSoapClient>(_ => new FakeBanguatSoapClient(Result.Success(document)));

        using ServiceProvider provider = services.BuildServiceProvider(true);
        using IServiceScope scope = provider.CreateScope();
        GetRate getRate = scope.ServiceProvider.GetRequiredService<GetRate>();

        Result<GetRate.Response> result = await getRate.ExecuteAsync("18");

        Assert.True(result.IsSuccess);
        Assert.Equal(new DateOnly(2026, 8, 17), result.Value.Date);
        Assert.Equal(17.0241m, result.Value.Buy);
    }

    [Fact]
    public async Task AddBanguatExchangeRates_Should_ResolveGetRateHistory_ThroughTheWholeChain()
    {
        XDocument document = XDocument.Parse(
            """<?xml version="1.0" encoding="utf-8"?><soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body><TipoCambioFechaInicialMonedaResponse xmlns="http://www.banguat.gob.gt/variables/ws/"><TipoCambioFechaInicialMonedaResult><Vars><Var><moneda>2</moneda><fecha>17/08/2026</fecha><venta>7.62</venta><compra>7.61</compra></Var></Vars><TotalItems>1</TotalItems></TipoCambioFechaInicialMonedaResult></TipoCambioFechaInicialMonedaResponse></soap:Body></soap:Envelope>""");
        ServiceCollection services = new();
        services.AddBanguatExchangeRates();
        services.AddScoped<IBanguatSoapClient>(_ => new FakeBanguatSoapClient(Result.Success(document)));
        services.AddSingleton<TimeProvider>(new FixedTimeProvider(new DateTimeOffset(2026, 9, 23, 1, 0, 0, TimeSpan.Zero)));

        using ServiceProvider provider = services.BuildServiceProvider(true);
        using IServiceScope scope = provider.CreateScope();
        GetRateHistory history = scope.ServiceProvider.GetRequiredService<GetRateHistory>();

        Result<GetRateHistory.Response> result = await history.ExecuteAsync("usd", since: "2026-08-17");

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.Count);
        Assert.Equal(7.61m, result.Value.History[0].Buy);
    }

    [Fact]
    public void AddBanguatExchangeRates_Should_ApplyCachingOptions()
    {
        ServiceCollection services = new();

        services.AddBanguatExchangeRates(
            configureCaching: caching => caching.DurationOverrides["Test"] = TimeSpan.FromMinutes(1));

        using ServiceProvider provider = services.BuildServiceProvider();
        CachingOptions options = provider.GetRequiredService<IOptions<CachingOptions>>().Value;

        Assert.Equal(TimeSpan.FromMinutes(1), options.DurationOverrides["Test"]);
    }

    [Fact]
    public void AddBanguatExchangeRates_Should_RejectRelativeBaseAddress()
    {
        ServiceCollection services = new();
        services.AddBanguatExchangeRates(options => options.BaseAddress = new Uri("/relative", UriKind.Relative));

        using ServiceProvider provider = services.BuildServiceProvider();

        OptionsValidationException exception = Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<BanguatExchangeRateClientOptions>>().Value);
        Assert.Contains("Banguat:BaseAddress", exception.Message);
    }

    [Fact]
    public void AddBanguatExchangeRates_Should_RejectNonPositiveTimeout()
    {
        ServiceCollection services = new();
        services.AddBanguatExchangeRates(options => options.TotalTimeout = TimeSpan.Zero);

        using ServiceProvider provider = services.BuildServiceProvider();

        OptionsValidationException exception = Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<BanguatExchangeRateClientOptions>>().Value);
        Assert.Contains("Banguat:TotalTimeout", exception.Message);
    }

    [Fact]
    public void AddBanguatExchangeRates_Should_RejectNegativeCacheDurationOverride()
    {
        ServiceCollection services = new();
        services.AddBanguatExchangeRates(
            configureCaching: caching => caching.DurationOverrides["Test"] = TimeSpan.FromMinutes(-1));

        using ServiceProvider provider = services.BuildServiceProvider();

        OptionsValidationException exception = Assert.Throws<OptionsValidationException>(() =>
            provider.GetRequiredService<IOptions<CachingOptions>>().Value);
        Assert.Contains("Caching:DurationOverrides", exception.Message);
    }

    [Fact]
    public void AddBanguatExchangeRates_OnHostBuilder_Should_BindConfigurationSections()
    {
        HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Banguat:BaseAddress"] = "https://example.test/TipoCambio.asmx",
            ["Banguat:TotalTimeout"] = "00:00:20",
            ["Caching:DurationOverrides:Variables"] = "00:05:00"
        });

        builder.AddBanguatExchangeRates();
        using IHost host = builder.Build();

        BanguatExchangeRateClientOptions client =
            host.Services.GetRequiredService<IOptions<BanguatExchangeRateClientOptions>>().Value;
        CachingOptions caching = host.Services.GetRequiredService<IOptions<CachingOptions>>().Value;
        Assert.Equal(new Uri("https://example.test/TipoCambio.asmx"), client.BaseAddress);
        Assert.Equal(TimeSpan.FromSeconds(20), client.TotalTimeout);
        Assert.Equal(TimeSpan.FromMinutes(5), caching.DurationOverrides["Variables"]);
    }

    [Fact]
    public void AddBanguatExchangeRates_OnHostBuilder_Should_LetCodeOverrideConfiguration()
    {
        HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Banguat:TotalTimeout"] = "00:00:20"
        });

        builder.AddBanguatExchangeRates(options => options.TotalTimeout = TimeSpan.FromSeconds(5));
        using IHost host = builder.Build();

        Assert.Equal(TimeSpan.FromSeconds(5),
            host.Services.GetRequiredService<IOptions<BanguatExchangeRateClientOptions>>().Value.TotalTimeout);
    }

    [Fact]
    public async Task AddBanguatExchangeRates_OnHostBuilder_Should_FailStartup_WhenConfigurationIsInvalid()
    {
        HostApplicationBuilder builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Banguat:TotalTimeout"] = "00:00:00"
        });

        builder.AddBanguatExchangeRates();
        using IHost host = builder.Build();

        await Assert.ThrowsAsync<OptionsValidationException>(() => host.StartAsync());
    }
}