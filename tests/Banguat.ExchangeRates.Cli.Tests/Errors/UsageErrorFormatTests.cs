using Banguat.ExchangeRates.Cli.Errors;
using Banguat.ExchangeRates.Cli.Output;

namespace Banguat.ExchangeRates.Cli.Tests.Errors;

public class UsageErrorFormatTests
{
    [Theory]
    [InlineData("rate --bogus -o json", true, OutputFormat.Json)]
    [InlineData("rate --bogus --output toon", false, OutputFormat.Toon)]
    [InlineData("rate --bogus", true, OutputFormat.Toon)]
    [InlineData("rate --bogus", false, OutputFormat.Rich)]
    [InlineData("rate --bogus -o xml", true, OutputFormat.Toon)]
    public void ResolveFormat_Should_UseTheRequestedFormatOrTheDefault(
        string line, bool redirected, OutputFormat expected)
    {
        Assert.Equal(expected, UsageErrorTranslator.ResolveFormat(line.Split(' '), redirected));
    }
}