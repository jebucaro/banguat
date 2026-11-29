using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Features;

namespace Banguat.ExchangeRates.Tests.Features;

public class ListCurrenciesTests
{
    [Fact]
    public async Task Handle_Should_ReturnEntriesOrderedByCodeWithAliases()
    {
        GetAvailableCurrencies.Response catalog = new(
        [
            new GetAvailableCurrencies.CurrencyCatalogEntry(new CurrencyCode(24), "Euros"),
            new GetAvailableCurrencies.CurrencyCatalogEntry(new CurrencyCode(2), "Dólares"),
            new GetAvailableCurrencies.CurrencyCatalogEntry(new CurrencyCode(999), "Unlisted")
        ]);
        ListCurrencies.Handler handler = CreateHandler(Result.Success(catalog));

        Result<ListCurrencies.Response> result =
            await handler.Handle(new ListCurrencies.Query(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(3, result.Value.Count);
        Assert.Equal([2, 24, 999], result.Value.Currencies.Select(c => c.Code));
        Assert.Equal("USD", result.Value.Currencies[0].Alias);
        Assert.Equal("Dólares", result.Value.Currencies[0].Description);
        Assert.Null(result.Value.Currencies[2].Alias);
    }

    [Fact]
    public async Task Handle_Should_ReturnTheSameError_WhenCatalogFails()
    {
        Error error = BanguatErrors.Unavailable();
        ListCurrencies.Handler handler = CreateHandler(Result.Failure<GetAvailableCurrencies.Response>(error));

        Result<ListCurrencies.Response> result =
            await handler.Handle(new ListCurrencies.Query(), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(error, result.Error);
    }

    private static ListCurrencies.Handler CreateHandler(Result<GetAvailableCurrencies.Response> catalog)
    {
        return new ListCurrencies.Handler(
            new BundledCurrencyAliasCatalog(),
            new RecordingQueryHandler<GetAvailableCurrencies.Query, GetAvailableCurrencies.Response>(catalog));
    }
}