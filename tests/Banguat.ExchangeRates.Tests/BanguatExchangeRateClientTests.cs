using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;

namespace Banguat.ExchangeRates.Tests;

public class BanguatExchangeRateClientTests
{
    [Fact]
    public async Task ListCurrenciesAsync_Should_DelegateToHandler()
    {
        Result<ListCurrencies.Response> expected = Result.Success(new ListCurrencies.Response(0, []));
        RecordingQueryHandler<ListCurrencies.Query, ListCurrencies.Response> handler = new(expected);
        IBanguatExchangeRateClient client = CreateClient(handler);

        Result<ListCurrencies.Response> result = await client.ListCurrenciesAsync();

        Assert.Same(expected, result);
        Assert.NotNull(handler.LastQuery);
    }

    [Fact]
    public async Task LookupRateAsync_Should_DelegateToHandler_WithCurrency()
    {
        Result<LookupRate.Response> expected = Result.Success(new LookupRate.Response(18, null, null, null, null));
        RecordingQueryHandler<LookupRate.Query, LookupRate.Response> handler = new(expected);
        IBanguatExchangeRateClient client = CreateClient(lookupRate: handler);

        Result<LookupRate.Response> result = await client.LookupRateAsync("18");

        Assert.Same(expected, result);
        Assert.Equal(new LookupRate.Query("18"), handler.LastQuery);
    }

    [Fact]
    public async Task LookupRateHistoryAsync_Should_DelegateToHandler_WithSince()
    {
        Result<LookupRateHistory.Response> expected = Result.Success(new LookupRateHistory.Response(18, null, 0, []));
        RecordingQueryHandler<LookupRateHistory.Query, LookupRateHistory.Response> handler = new(expected);
        IBanguatExchangeRateClient client = CreateClient(lookupRateHistory: handler);

        Result<LookupRateHistory.Response> result = await client.LookupRateHistoryAsync("18", "2026-08-01");

        Assert.Same(expected, result);
        Assert.Equal(new LookupRateHistory.Query("18", "2026-08-01"), handler.LastQuery);
    }

    [Fact]
    public async Task LookupRateHistoryAsync_Should_DelegateToHandler_WithDateRange()
    {
        Result<LookupRateHistory.Response> expected = Result.Success(new LookupRateHistory.Response(18, null, 0, []));
        RecordingQueryHandler<LookupRateHistory.Query, LookupRateHistory.Response> handler = new(expected);
        IBanguatExchangeRateClient client = CreateClient(lookupRateHistory: handler);

        Result<LookupRateHistory.Response> result =
            await client.LookupRateHistoryAsync("18", from: "2026-08-01", to: "2026-08-05");

        Assert.Same(expected, result);
        Assert.Equal(new LookupRateHistory.Query("18", From: "2026-08-01", To: "2026-08-05"), handler.LastQuery);
    }

    private static BanguatExchangeRateClient CreateClient(
        RecordingQueryHandler<ListCurrencies.Query, ListCurrencies.Response>? listCurrencies = null,
        RecordingQueryHandler<LookupRate.Query, LookupRate.Response>? lookupRate = null,
        RecordingQueryHandler<LookupRateHistory.Query, LookupRateHistory.Response>? lookupRateHistory = null)
    {
        return new BanguatExchangeRateClient(
            listCurrencies ?? new RecordingQueryHandler<ListCurrencies.Query, ListCurrencies.Response>(
                Result.Success(new ListCurrencies.Response(0, []))),
            lookupRate ?? new RecordingQueryHandler<LookupRate.Query, LookupRate.Response>(
                Result.Success(new LookupRate.Response(0, null, null, null, null))),
            lookupRateHistory ?? new RecordingQueryHandler<LookupRateHistory.Query, LookupRateHistory.Response>(
                Result.Success(new LookupRateHistory.Response(0, null, 0, []))));
    }
}