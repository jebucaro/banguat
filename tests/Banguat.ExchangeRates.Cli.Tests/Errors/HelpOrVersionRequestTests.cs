using Banguat.ExchangeRates.Cli.Errors;

namespace Banguat.ExchangeRates.Cli.Tests.Errors;

public class HelpOrVersionRequestTests
{
    [Theory]
    [InlineData("--help")]
    [InlineData("-h")]
    [InlineData("--HELP")]
    [InlineData("rate --help")]
    [InlineData("rate -h --bogus")]
    [InlineData("rate --help --output json")]
    [InlineData("rate history --help")]
    [InlineData("--version")]
    [InlineData("--version --output json")]
    public void IsRequested_Should_BeTrueWhenCliFxPrintsHelpOrVersion(string line)
    {
        Assert.True(HelpOrVersionRequest.IsRequested(line.Split(' ')));
    }

    // CliFx rejects these, so they must reach the structured error.
    [Theory]
    [InlineData("rate --version")]
    [InlineData("--help rate")]
    [InlineData("rate --help extra")]
    [InlineData("rate --help extra --help")]
    [InlineData("--help --version foo")]
    [InlineData("-h --version foo")]
    [InlineData("--version rate")]
    [InlineData("rate")]
    [InlineData("rate --currency eur")]
    [InlineData("-o json")]
    public void IsRequested_Should_BeFalseWhenCliFxRejectsTheCall(string line)
    {
        Assert.False(HelpOrVersionRequest.IsRequested(line.Split(' ')));
    }

    [Fact]
    public void IsRequested_Should_BeFalseWithoutArguments()
    {
        Assert.False(HelpOrVersionRequest.IsRequested([]));
    }
}