using Banguat.ExchangeRates;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;
using Banguat.ExchangeRates.McpServer.Tools;
using ModelContextProtocol;
using NSubstitute;

namespace Banguat.ExchangeRates.McpServer.Tests.Tools;

public class GetRateHistoryToolTests
{
    private readonly IBanguatExchangeRateClient _client = Substitute.For<IBanguatExchangeRateClient>();

    [Fact]
    public async Task GetRateHistoryAsync_ForwardsTheRawArgumentsAndReturnsTheHistoryAsIs()
    {
        LookupRateHistory.Response response = new(
            24, "EUR", 1, [new LookupRateHistory.RatePoint(new DateOnly(2026, 8, 1), 1.1523m, 1.1523m)]);
        _client.LookupRateHistoryAsync("24", null, "2026-08-01", "2026-08-02", Arg.Any<CancellationToken>())
            .Returns(Result.Success(response));
        GetRateHistoryTool tool = new(_client);

        LookupRateHistory.Response result = await tool.GetRateHistoryAsync(
            "24", null, "2026-08-01", "2026-08-02", CancellationToken.None);

        Assert.Equal(response, result);
    }

    // Validity rules live in the library (see LookupRateHistoryTests). The tool surfaces the library's message.
    [Fact]
    public async Task GetRateHistoryAsync_InvalidHistoryRange_ThrowsMcpException()
    {
        _client.LookupRateHistoryAsync("usd", null, null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRateHistory.Response>(BanguatErrors.InvalidHistoryRange()));
        GetRateHistoryTool tool = new(_client);

        McpException exception = await Assert.ThrowsAsync<McpException>(() =>
            tool.GetRateHistoryAsync("usd", null, null, null, CancellationToken.None));

        Assert.Equal(BanguatErrors.InvalidHistoryRange().Description, exception.Message);
    }

    [Fact]
    public async Task GetRateHistoryAsync_InvalidDate_ThrowsMcpExceptionNamingTheParameter()
    {
        _client.LookupRateHistoryAsync("usd", "08/01/2026", null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRateHistory.Response>(BanguatErrors.InvalidDate("since", "08/01/2026")));
        GetRateHistoryTool tool = new(_client);

        McpException exception = await Assert.ThrowsAsync<McpException>(() =>
            tool.GetRateHistoryAsync("usd", "08/01/2026", null, null, CancellationToken.None));

        Assert.Contains("'since'", exception.Message);
    }

    [Fact]
    public async Task GetRateHistoryAsync_TransportFailure_ThrowsMcpException()
    {
        _client.LookupRateHistoryAsync("usd", "2026-08-01", null, null, Arg.Any<CancellationToken>())
            .Returns(Result.Failure<LookupRateHistory.Response>(Error.Failure("transport", "boom")));
        GetRateHistoryTool tool = new(_client);

        McpException exception = await Assert.ThrowsAsync<McpException>(() =>
            tool.GetRateHistoryAsync("usd", "2026-08-01", null, null, CancellationToken.None));

        Assert.Equal("boom", exception.Message);
    }
}