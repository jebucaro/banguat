using NSubstitute;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;

namespace Banguat.ExchangeRates.Tests.Features;

public class LookupRateTests
{
    private readonly ICurrencyResolver _resolver = Substitute.For<ICurrencyResolver>();

    [Fact]
    public async Task Handle_Should_ResolveCurrencyAndMapTheFirstRate()
    {
        _resolver.ResolveAsync("usd", Arg.Any<CancellationToken>()).Returns(Result.Success(new CurrencyCode(2)));
        GetCurrentRate.Response rates = new([new GetCurrentRate.RatePoint(new DateOnly(2026, 8, 18), 7.62m, 7.63m)]);
        RecordingQueryHandler<GetCurrentRate.Query, GetCurrentRate.Response> raw = new(Result.Success(rates));
        LookupRate.Handler handler = CreateHandler(raw);

        Result<LookupRate.Response> result = await handler.Handle(new LookupRate.Query("usd"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new LookupRate.Response(2, "USD", new DateOnly(2026, 8, 18), 7.62m, 7.63m), result.Value);
        Assert.Equal(new CurrencyCode(2), raw.LastQuery!.Currency);
    }

    [Fact]
    public async Task Handle_Should_ReturnNullsWithCurrencyAndAlias_WhenNoRateIsPublishedToday()
    {
        _resolver.ResolveAsync("24", Arg.Any<CancellationToken>()).Returns(Result.Success(new CurrencyCode(24)));
        RecordingQueryHandler<GetCurrentRate.Query, GetCurrentRate.Response> raw =
            new(Result.Success(new GetCurrentRate.Response([])));
        LookupRate.Handler handler = CreateHandler(raw);

        Result<LookupRate.Response> result = await handler.Handle(new LookupRate.Query("24"), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(new LookupRate.Response(24, "EUR", null, null, null), result.Value);
    }

    [Fact]
    public async Task Handle_Should_ReturnResolverError_WithoutCallingRates()
    {
        Error error = BanguatErrors.UnknownCurrency("nope", null);
        _resolver.ResolveAsync("nope", Arg.Any<CancellationToken>()).Returns(Result.Failure<CurrencyCode>(error));
        RecordingQueryHandler<GetCurrentRate.Query, GetCurrentRate.Response> raw =
            new(Result.Success(new GetCurrentRate.Response([])));
        LookupRate.Handler handler = CreateHandler(raw);

        Result<LookupRate.Response> result =
            await handler.Handle(new LookupRate.Query("nope"), CancellationToken.None);

        Assert.Equal(error, result.Error);
        Assert.Null(raw.LastQuery);
    }

    [Fact]
    public async Task Handle_Should_ReturnTheSameError_WhenRatesFail()
    {
        Error error = BanguatErrors.Timeout();
        _resolver.ResolveAsync("usd", Arg.Any<CancellationToken>()).Returns(Result.Success(new CurrencyCode(2)));
        LookupRate.Handler handler = CreateHandler(
            new RecordingQueryHandler<GetCurrentRate.Query, GetCurrentRate.Response>(
                Result.Failure<GetCurrentRate.Response>(error)));

        Result<LookupRate.Response> result = await handler.Handle(new LookupRate.Query("usd"), CancellationToken.None);

        Assert.Equal(error, result.Error);
    }

    private LookupRate.Handler CreateHandler(RecordingQueryHandler<GetCurrentRate.Query, GetCurrentRate.Response> raw)
    {
        return new LookupRate.Handler(_resolver, new BundledCurrencyAliasCatalog(), raw);
    }
}