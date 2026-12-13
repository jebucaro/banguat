using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using System.Net;

namespace Banguat.ExchangeRates.Gateway.Tests;

public sealed class RateLimitingTests : IAsyncLifetime
{
    private readonly WebApplication _backend = CreateBackend();

    public Task InitializeAsync()
    {
        return _backend.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _backend.DisposeAsync();
    }

    [Fact]
    public async Task OverTheLimit_Returns429WithRetryAfter_AcrossBothRoutes()
    {
        await using WebApplicationFactory<Program> factory = CreateGateway();
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage first = await client.GetAsync("/api/v1/currencies");
        using HttpResponseMessage second = await client.GetAsync("/mcp");
        using HttpResponseMessage third = await client.GetAsync("/api/v1/currencies");

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.NotNull(third.Headers.RetryAfter);
        Assert.Contains("\"code\":\"rate-limited\"", await third.Content.ReadAsStringAsync());
    }

    // Behind the Container Apps ingress every connection comes from the proxy, so the client is in X-Forwarded-For.
    [Fact]
    public async Task WithForwardedHeaders_EachClientHasItsOwnLimit()
    {
        await using WebApplicationFactory<Program> factory = CreateGateway(forwardedHeaders: true);
        using HttpClient client = factory.CreateClient();

        await SendFromAsync(client, "203.0.113.1");
        await SendFromAsync(client, "203.0.113.1");
        HttpStatusCode sameClient = await SendFromAsync(client, "203.0.113.1");
        HttpStatusCode otherClient = await SendFromAsync(client, "203.0.113.2");

        Assert.Equal(HttpStatusCode.TooManyRequests, sameClient);
        Assert.Equal(HttpStatusCode.OK, otherClient);
    }

    [Fact]
    public async Task WithoutForwardedHeaders_ASpoofedClientAddressDoesNotBuyANewLimit()
    {
        await using WebApplicationFactory<Program> factory = CreateGateway();
        using HttpClient client = factory.CreateClient();

        await SendFromAsync(client, "203.0.113.1");
        await SendFromAsync(client, "203.0.113.2");
        HttpStatusCode third = await SendFromAsync(client, "203.0.113.3");

        Assert.Equal(HttpStatusCode.TooManyRequests, third);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    public void ALimitBelowOne_StopsTheGatewayAtStartup(string permits)
    {
        using WebApplicationFactory<Program> factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => builder.UseSetting("RateLimiting:PermitsPerMinute", permits));

        InvalidOperationException exception = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());

        Assert.Contains("RateLimiting:PermitsPerMinute", exception.Message);
    }

    // One subscriber usually holds a whole IPv6 /64, so its addresses have to share a limit.
    [Theory]
    [InlineData("2001:db8:1:1::1", "2001:db8:1:1:ffff::2", HttpStatusCode.TooManyRequests)]
    [InlineData("2001:db8:1:1::1", "2001:db8:1:2::1", HttpStatusCode.OK)]
    [InlineData("203.0.113.1", "::ffff:203.0.113.1", HttpStatusCode.TooManyRequests)]
    [InlineData("::ffff:203.0.113.1", "::ffff:203.0.113.2", HttpStatusCode.OK)]
    public async Task ClientAddresses_AreGroupedByNetwork(string first, string second, HttpStatusCode expected)
    {
        await using WebApplicationFactory<Program> factory = CreateGateway(forwardedHeaders: true);
        using HttpClient client = factory.CreateClient();

        await SendFromAsync(client, first);
        await SendFromAsync(client, first);
        HttpStatusCode status = await SendFromAsync(client, second);

        Assert.Equal(expected, status);
    }

    // Without these headers a browser hides the 429 behind a generic network error.
    [Fact]
    public async Task ARejectedCrossOriginRequest_CanBeReadByTheBrowser()
    {
        await using WebApplicationFactory<Program> factory = CreateGateway();
        using HttpClient client = factory.CreateClient();
        await client.GetAsync("/api/v1/currencies");
        await client.GetAsync("/api/v1/currencies");
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/v1/currencies");
        request.Headers.Add("Origin", "https://client.example");

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("*", Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Equal("Retry-After", Assert.Single(response.Headers.GetValues("Access-Control-Expose-Headers")));
    }

    [Fact]
    public async Task Preflights_AreNeitherCountedNorRejected()
    {
        await using WebApplicationFactory<Program> factory = CreateGateway();
        using HttpClient client = factory.CreateClient();

        HttpStatusCode[] preflights =
        [
            await PreflightAsync(client), await PreflightAsync(client), await PreflightAsync(client)
        ];
        using HttpResponseMessage first = await client.GetAsync("/api/v1/currencies");
        using HttpResponseMessage second = await client.GetAsync("/api/v1/currencies");
        using HttpResponseMessage third = await client.GetAsync("/api/v1/currencies");
        HttpStatusCode preflightOverTheLimit = await PreflightAsync(client);

        Assert.All(preflights, status => Assert.Equal(HttpStatusCode.OK, status));
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, third.StatusCode);
        Assert.Equal(HttpStatusCode.OK, preflightOverTheLimit);
    }

    // A bare OPTIONS is not a preflight and would otherwise be a way around the limit.
    [Fact]
    public async Task APlainOptionsRequest_IsLimited()
    {
        await using WebApplicationFactory<Program> factory = CreateGateway();
        using HttpClient client = factory.CreateClient();
        await client.GetAsync("/api/v1/currencies");
        await client.GetAsync("/api/v1/currencies");
        using HttpRequestMessage request = new(HttpMethod.Options, "/api/v1/currencies");

        using HttpResponseMessage response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
    }

    private static async Task<HttpStatusCode> PreflightAsync(HttpClient client)
    {
        using HttpRequestMessage request = new(HttpMethod.Options, "/api/v1/currencies");
        request.Headers.Add("Origin", "https://client.example");
        request.Headers.Add("Access-Control-Request-Method", "GET");

        using HttpResponseMessage response = await client.SendAsync(request);

        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> SendFromAsync(HttpClient client, string address)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, "/api/v1/currencies");
        request.Headers.Add("X-Forwarded-For", address);

        using HttpResponseMessage response = await client.SendAsync(request);

        return response.StatusCode;
    }

    private WebApplicationFactory<Program> CreateGateway(bool forwardedHeaders = false)
    {
        string backendAddress = _backend.Urls.Single();

        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseSetting("Destinations:Api", backendAddress);
            builder.UseSetting("Destinations:Mcp", backendAddress);
            builder.UseSetting("RateLimiting:PermitsPerMinute", "2");

            if (forwardedHeaders)
            {
                // What ASPNETCORE_FORWARDEDHEADERS_ENABLED=true sets.
                builder.UseSetting("ForwardedHeaders_Enabled", "true");
            }
        });
    }

    private static WebApplication CreateBackend()
    {
        WebApplicationBuilder builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        WebApplication app = builder.Build();
        app.Run(context => context.Response.WriteAsync("ok"));
        return app;
    }
}