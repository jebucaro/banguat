using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Banguat.ExchangeRates.Tests.Features;
using NSubstitute;

namespace Banguat.ExchangeRates.Tests.Currencies;

public class CurrencyResolverTests
{
    private static readonly IRateCalendar Calendar =
        new GuatemalaRateCalendar(new FixedTimeProvider(new DateTimeOffset(2026, 9, 23, 1, 0, 0, TimeSpan.Zero)));

    private FakeBanguatSoapClient _soap = new(Result.Failure<XDocument>(BanguatErrors.TransportFailure()));

    private CurrencyResolver NewResolver(ICurrencyAliasCatalog? aliases = null)
    {
        return new CurrencyResolver(new CurrencyCatalog(_soap, Calendar), aliases ?? new BundledCurrencyAliasCatalog());
    }

    private void GivenAvailableCurrencies(params int[] codes)
    {
        string rows = string.Concat(codes.Select(code =>
            $"<Variable><moneda>{code}</moneda><descripcion>Currency {code}</descripcion></Variable>"));
        _soap = new FakeBanguatSoapClient(Result.Success(XDocument.Parse(
            $"""<?xml version="1.0" encoding="utf-8"?><soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body><VariablesDisponiblesResponse xmlns="http://www.banguat.gob.gt/variables/ws/"><VariablesDisponiblesResult><Variables>{rows}</Variables><TotalItems>{codes.Length}</TotalItems></VariablesDisponiblesResult></VariablesDisponiblesResponse></soap:Body></soap:Envelope>""")));
    }

    private void GivenCatalogFails(Error error)
    {
        _soap = new FakeBanguatSoapClient(Result.Failure<XDocument>(error));
    }

    [Theory]
    [InlineData("USD")]
    [InlineData("usd")]
    [InlineData("Usd")]
    public async Task ResolveAsync_Should_ReturnCode_WhenAliasKnown(string currency)
    {
        Result<CurrencyCode> result = await NewResolver().ResolveAsync(currency);

        Assert.True(result.IsSuccess);
        Assert.Equal(new CurrencyCode(2), result.Value);
        Assert.Equal(0, _soap.CallCount);
    }

    [Fact]
    public async Task ResolveAsync_Should_SkipLiveLookup_WhenNumericCodeHasBundledAlias()
    {
        Result<CurrencyCode> result = await NewResolver().ResolveAsync("24");

        Assert.True(result.IsSuccess);
        Assert.Equal(new CurrencyCode(24), result.Value);
        Assert.Equal(0, _soap.CallCount);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReturnCode_WhenNumericCodeIsInLiveCatalog()
    {
        GivenAvailableCurrencies(2, 24, 99);

        Result<CurrencyCode> result = await NewResolver().ResolveAsync("99");

        Assert.True(result.IsSuccess);
        Assert.Equal(new CurrencyCode(99), result.Value);
    }

    [Fact]
    public async Task ResolveAsync_Should_FailWithIsoHint_WhenNumericCodeIsNotInLiveCatalog()
    {
        GivenAvailableCurrencies(2, 24);

        Result<CurrencyCode> result = await NewResolver().ResolveAsync("840");

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnknownCurrency", result.Error.Code);
        Assert.Equal(ErrorType.NotFound, result.Error.Type);
        Assert.Contains("'840'", result.Error.Description);
        Assert.Contains("ISO 4217", result.Error.Description);
    }

    [Fact]
    public async Task ResolveAsync_Should_FailWithoutLiveLookup_WhenCodeIsZero()
    {
        Result<CurrencyCode> result = await NewResolver().ResolveAsync("0");

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnknownCurrency", result.Error.Code);
        Assert.Equal(0, _soap.CallCount);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReturnUpstreamError_WhenCatalogTimesOut()
    {
        GivenCatalogFails(BanguatErrors.Timeout());

        Result<CurrencyCode> result = await NewResolver().ResolveAsync("99");

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.Timeout", result.Error.Code);
    }

    [Fact]
    public async Task ResolveAsync_Should_ReturnUpstreamError_WhenCatalogUnreachable()
    {
        GivenCatalogFails(BanguatErrors.TransportFailure());

        Result<CurrencyCode> result = await NewResolver().ResolveAsync("99");

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.TransportFailure", result.Error.Code);
    }

    [Fact]
    public async Task ResolveAsync_Should_FailOpen_WhenCatalogReturnsSoapFault()
    {
        GivenCatalogFails(BanguatErrors.SoapFault());

        Result<CurrencyCode> result = await NewResolver().ResolveAsync("99");

        Assert.True(result.IsSuccess);
        Assert.Equal(new CurrencyCode(99), result.Value);
    }

    [Fact]
    public async Task ResolveAsync_Should_FailOpen_WhenCatalogReplyIsMalformed()
    {
        _soap = new FakeBanguatSoapClient(Result.Success(XDocument.Parse("<empty/>")));

        Result<CurrencyCode> result = await NewResolver().ResolveAsync("99");

        Assert.True(result.IsSuccess);
        Assert.Equal(new CurrencyCode(99), result.Value);
    }

    [Theory]
    [InlineData("-2")]
    [InlineData("+2")]
    [InlineData(" 2")]
    [InlineData("2 ")]
    [InlineData("2.0")]
    [InlineData("99999999999")]
    [InlineData("")]
    public async Task ResolveAsync_Should_Fail_WhenValueIsNotStrictDigits(string currency)
    {
        Result<CurrencyCode> result = await NewResolver().ResolveAsync(currency);

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnknownCurrency", result.Error.Code);
        Assert.Equal(0, _soap.CallCount);
    }

    [Fact]
    public async Task ResolveAsync_Should_SuggestNearestAlias_WhenAliasIsMistyped()
    {
        Result<CurrencyCode> result = await NewResolver().ResolveAsync("USSD");

        Assert.True(result.IsFailure);
        Assert.Equal("Unknown currency 'USSD'. Did you mean: USD?", result.Error.Description);
    }

    [Fact]
    public async Task ResolveAsync_Should_NotSuggest_WhenNoAliasIsClose()
    {
        Result<CurrencyCode> result = await NewResolver().ResolveAsync("not-a-currency");

        Assert.True(result.IsFailure);
        Assert.Equal("Unknown currency 'not-a-currency'.", result.Error.Description);
    }

    [Fact]
    public async Task ResolveAsync_Should_PassCancellationTokenToLiveLookup()
    {
        GivenAvailableCurrencies(99);
        using CancellationTokenSource cts = new();

        await NewResolver().ResolveAsync("99", cts.Token);

        Assert.Equal(cts.Token, _soap.LastCancellationToken);
    }

    // Aliases are 3 letters, so nothing this long is an alias, a code or a plausible suggestion. Rejecting it up
    // front spares a huge input a fuzzy match per alias.
    [Fact]
    public async Task ResolveAsync_Should_RejectOverlongInput_WithoutTouchingTheCatalog()
    {
        ICurrencyAliasCatalog catalog = Substitute.For<ICurrencyAliasCatalog>();

        Result<CurrencyCode> result = await NewResolver(catalog).ResolveAsync(new string('U', 1_000_000));

        Assert.True(result.IsFailure);
        Assert.Equal("Banguat.UnknownCurrency", result.Error.Code);
        Assert.True(result.Error.Description.Length < 100);
        Assert.Empty(catalog.ReceivedCalls());
        Assert.Equal(0, _soap.CallCount);
    }
}
