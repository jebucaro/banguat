using Banguat.ExchangeRates.Cli.Output;

namespace Banguat.ExchangeRates.Cli.Tests.Output;

public class OutputFormatResolverTests
{
    [Theory]
    [InlineData("rich", OutputFormat.Rich)]
    [InlineData("TOON", OutputFormat.Toon)]
    [InlineData("Json", OutputFormat.Json)]
    public void TryParse_KnownValue_IgnoresCase(string value, OutputFormat expected)
    {
        Assert.True(OutputFormatResolver.TryParse(value, out OutputFormat format));
        Assert.Equal(expected, format);
    }

    [Theory]
    [InlineData("plain")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_UnknownOrEmpty_ReturnsFalse(string? value)
    {
        Assert.False(OutputFormatResolver.TryParse(value, out _));
    }

    [Theory]
    [InlineData(null, true, OutputFormat.Toon)]
    [InlineData(null, false, OutputFormat.Rich)]
    [InlineData(OutputFormat.Json, false, OutputFormat.Json)]
    [InlineData(OutputFormat.Rich, true, OutputFormat.Rich)]
    public void Resolve_ExplicitWinsOtherwiseRedirectDecides(
        OutputFormat? explicitFormat, bool redirected, OutputFormat expected)
    {
        Assert.Equal(expected, OutputFormatResolver.Resolve(explicitFormat, redirected));
    }
}
