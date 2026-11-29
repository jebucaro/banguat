using NSubstitute;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;

namespace Banguat.ExchangeRates.Tests.Features;

public class LookupRateHistoryTests
{
    private readonly ICurrencyResolver _resolver = Substitute.For<ICurrencyResolver>();

    public LookupRateHistoryTests()
    {
        _resolver.ResolveAsync("usd", Arg.Any<CancellationToken>()).Returns(Result.Success(new CurrencyCode(2)));
    }

    [Fact]
    public async Task Handle_Should_ParseDatesAndMapPoints_ForABoundedRange()
    {
        GetRateHistory.Response rates = new(
        [
            new GetRateHistory.RatePoint(new DateOnly(2026, 1, 5), 7.65m, 7.66m),
            new GetRateHistory.RatePoint(new DateOnly(2026, 1, 6), 7.67m, 7.68m)
        ]);
        RecordingQueryHandler<GetRateHistory.Query, GetRateHistory.Response> raw = new(Result.Success(rates));
        LookupRateHistory.Handler handler = CreateHandler(raw);

        Result<LookupRateHistory.Response> result = await handler.Handle(
            new LookupRateHistory.Query("usd", From: "2026-01-05", To: "2026-01-06"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(2, result.Value.Currency);
        Assert.Equal("USD", result.Value.CurrencyAlias);
        Assert.Equal(2, result.Value.Count);
        Assert.Equal(new LookupRateHistory.RatePoint(new DateOnly(2026, 1, 6), 7.67m, 7.68m), result.Value.History[1]);
        Assert.Equal(
            new GetRateHistory.Query(new CurrencyCode(2), null, new DateOnly(2026, 1, 5), new DateOnly(2026, 1, 6)),
            raw.LastQuery);
    }

    [Fact]
    public async Task Handle_Should_TreatWhitespaceDatesAsOmitted()
    {
        RecordingQueryHandler<GetRateHistory.Query, GetRateHistory.Response> raw = EmptyHistory();
        LookupRateHistory.Handler handler = CreateHandler(raw);

        await handler.Handle(
            new LookupRateHistory.Query("usd", "2026-01-05", " ", ""), CancellationToken.None);

        Assert.Equal(new GetRateHistory.Query(new CurrencyCode(2), new DateOnly(2026, 1, 5), null, null),
            raw.LastQuery);
    }

    [Fact]
    public async Task Handle_Should_ReportTheCurrencyFirst_WhenBothCurrencyAndDateAreBad()
    {
        Error error = BanguatErrors.UnknownCurrency("nope", null);
        _resolver.ResolveAsync("nope", Arg.Any<CancellationToken>()).Returns(Result.Failure<CurrencyCode>(error));
        RecordingQueryHandler<GetRateHistory.Query, GetRateHistory.Response> raw = EmptyHistory();
        LookupRateHistory.Handler handler = CreateHandler(raw);

        Result<LookupRateHistory.Response> result =
            await handler.Handle(new LookupRateHistory.Query("nope", "garbage"), CancellationToken.None);

        Assert.Equal(error, result.Error);
        Assert.Null(raw.LastQuery);
    }

    [Theory]
    [InlineData("garbage", null, null, "since")]
    [InlineData(null, "2026-01-05", "garbage", "to")]
    [InlineData(null, "garbage", "2026-01-06", "from")]
    public async Task Handle_Should_ReturnInvalidDateNamingTheParameter(
        string? since, string? from, string? to, string expectedName)
    {
        RecordingQueryHandler<GetRateHistory.Query, GetRateHistory.Response> raw = EmptyHistory();
        LookupRateHistory.Handler handler = CreateHandler(raw);

        Result<LookupRateHistory.Response> result = await handler.Handle(
            new LookupRateHistory.Query("usd", since, from, to), CancellationToken.None);

        Assert.Equal("Banguat.InvalidDate", result.Error.Code);
        Assert.Contains($"'{expectedName}'", result.Error.Description);
        Assert.Null(raw.LastQuery);
    }

    [Fact]
    public async Task Handle_Should_PassMixedSinceAndFromThroughForTheRawHandlerToReject()
    {
        Error error = BanguatErrors.InvalidHistoryRange();
        RecordingQueryHandler<GetRateHistory.Query, GetRateHistory.Response> raw =
            new(Result.Failure<GetRateHistory.Response>(error));
        LookupRateHistory.Handler handler = CreateHandler(raw);

        Result<LookupRateHistory.Response> result = await handler.Handle(
            new LookupRateHistory.Query("usd", "2026-01-05", "2026-01-05"), CancellationToken.None);

        Assert.Equal(error, result.Error);
    }

    private static RecordingQueryHandler<GetRateHistory.Query, GetRateHistory.Response> EmptyHistory()
    {
        return new RecordingQueryHandler<GetRateHistory.Query, GetRateHistory.Response>(
            Result.Success(new GetRateHistory.Response([])));
    }

    private LookupRateHistory.Handler CreateHandler(
        RecordingQueryHandler<GetRateHistory.Query, GetRateHistory.Response> raw)
    {
        return new LookupRateHistory.Handler(_resolver, new BundledCurrencyAliasCatalog(), raw);
    }
}