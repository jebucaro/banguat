using System.Net;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using NSubstitute;

namespace Banguat.ExchangeRates.Api.Tests.Pipeline;

public sealed class QueryBindingTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _http;

    public QueryBindingTests()
    {
        _http = _factory.CreateClient();
    }

    public void Dispose()
    {
        _http.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task GetRateHistory_BindsSinceFromAndToFromTheQueryString()
    {
        _factory.Client.LookupRateHistoryAsync("usd", null, "2026-08-01", "2026-08-02", Arg.Any<CancellationToken>())
            .Returns(Result.Success(new LookupRateHistory.Response(2, "USD", 0, [])));

        using HttpResponseMessage
            response = await _http.GetAsync("/v1/rates/usd/history?from=2026-08-01&to=2026-08-02");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task GetRateHistory_BadDate_Returns400WithTheInvalidDateCode()
    {
        _factory.Client.LookupRateHistoryAsync("usd", "nope", null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRateHistory.Response>(BanguatErrors.InvalidDate("since", "nope")));

        using HttpResponseMessage response = await _http.GetAsync("/v1/rates/usd/history?since=nope");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Banguat.InvalidDate", await response.Content.ReadAsStringAsync());
    }
}