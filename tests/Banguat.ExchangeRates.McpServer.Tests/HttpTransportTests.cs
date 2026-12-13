using Banguat.ExchangeRates.Features;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using NSubstitute;
using System.Net;

namespace Banguat.ExchangeRates.McpServer.Tests;

public sealed class HttpTransportTests : IDisposable
{
    private const string AllowedOrigin = "https://client.example";

    private readonly GetRate _getRate = Substitute.For<GetRate>();
    private readonly WebApplicationFactory<Program> _factory;

    public HttpTransportTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:cache", "localhost:6379,abortConnect=false");
            builder.UseSetting("Aspire:StackExchange:Redis:DisableHealthChecks", "true");
            builder.UseSetting("Aspire:StackExchange:Redis:DisableTracing", "true");
            builder.UseSetting("Mcp:AllowedOrigins:0", AllowedOrigin);

            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IDistributedCache>(
                    new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));
                services.AddScoped(_ => _getRate);
            });
        });
    }

    public void Dispose()
    {
        _factory.Dispose();
    }

    [Fact]
    public async Task Http_ListsTheThreeTools()
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
        await using McpClient client = await ConnectAsync(timeout.Token);

        IList<McpClientTool> tools = await client.ListToolsAsync(cancellationToken: timeout.Token);

        Assert.Equal(
            ["get_currencies", "get_rate", "get_rate_history"],
            tools.Select(tool => tool.Name).Order().ToArray());
    }

    [Fact]
    public async Task Http_CallingATool_ReturnsTheSliceResult()
    {
        _getRate.ExecuteAsync("eur", Arg.Any<CancellationToken>()).Returns(
            Common.Result.Success(new GetRate.Response(24, "EUR", new DateOnly(2026, 8, 18), 8.5m, 9.5m)));
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
        await using McpClient client = await ConnectAsync(timeout.Token);

        CallToolResult result = await client.CallToolAsync(
            "get_rate", new Dictionary<string, object?> { ["currency"] = "eur" }, cancellationToken: timeout.Token);

        Assert.NotEqual(true, result.IsError);
        TextContentBlock text = Assert.IsType<TextContentBlock>(Assert.Single(result.Content));
        Assert.Contains("\"currencyAlias\":\"EUR\"", text.Text);
    }

    [Theory]
    [InlineData(AllowedOrigin, true)]
    [InlineData("https://other.example", false)]
    public async Task Http_Preflight_AllowsOnlyConfiguredOrigins(string origin, bool allowed)
    {
        using HttpClient client = _factory.CreateClient();
        using HttpRequestMessage request = new(HttpMethod.Options, "/");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(allowed, response.Headers.Contains("Access-Control-Allow-Origin"));
    }

    private Task<McpClient> ConnectAsync(CancellationToken cancellationToken)
    {
        HttpClientTransport transport = new(
            new HttpClientTransportOptions { Endpoint = new Uri("http://localhost/") },
            _factory.CreateClient(), ownsHttpClient: true);

        return McpClient.CreateAsync(transport, cancellationToken: cancellationToken);
    }
}