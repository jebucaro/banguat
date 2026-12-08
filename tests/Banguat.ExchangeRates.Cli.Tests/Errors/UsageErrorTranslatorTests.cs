using Banguat.ExchangeRates.Cli.Commands;
using Banguat.ExchangeRates.Cli.Errors;
using CliFx.Binding;

namespace Banguat.ExchangeRates.Cli.Tests.Errors;

public class UsageErrorTranslatorTests
{
    private static readonly CommandDescriptor[] Commands =
    [
        HomeCommand.Descriptor,
        CurrenciesCommand.Descriptor,
        RateCommand.Descriptor,
        RateHistoryCommand.Descriptor,
        SkillInstallCommand.Descriptor
    ];

    [Fact]
    public void IsCrash_Should_BeTrueForAnException()
    {
        Assert.True(UsageErrorTranslator.IsCrash("ERROR\nSystem.InvalidOperationException: x"));
    }

    [Fact]
    public void IsCrash_Should_BeFalseForAUsageError()
    {
        Assert.False(UsageErrorTranslator.IsCrash("Missing required option(s):\n--name"));
    }

    // A value that fails to convert also reaches CliFx as an exception, but it's a usage error.
    [Theory]
    [InlineData("ERROR\nSystem.FormatException: String 'rate' was not recognized as a valid Boolean.")]
    [InlineData("ERROR\nSystem.FormatException: A value is required.")]
    public void IsCrash_Should_BeFalseForAValueThatFailsToConvert(string cliFxError)
    {
        Assert.False(UsageErrorTranslator.IsCrash(cliFxError));
    }

    [Fact]
    public void Translate_Should_FindTheCommandFromTheArguments()
    {
        CliError error = UsageErrorTranslator.Translate(
            Commands, ["rate", "--bogus"], "Unrecognized option(s):\n--bogus");

        Assert.Equal("Unknown flag --bogus for 'rate'.", error.Message);
        Assert.StartsWith("Valid flags for 'rate': --currency", error.Help);
    }

    [Fact]
    public void Translate_Should_PreferTheLongestCommandName()
    {
        CliError error = UsageErrorTranslator.Translate(
            Commands, ["rate", "history", "--bogus"], "Unrecognized option(s):\n--bogus");

        Assert.Equal("Unknown flag --bogus for 'rate history'.", error.Message);
    }

    [Fact]
    public void Translate_Should_ListSubcommandsForAnUnexpectedWord()
    {
        CliError error = UsageErrorTranslator.Translate(
            Commands, ["rate", "histroy"], "Unrecognized parameter(s):\n<histroy>");

        Assert.Equal("Unexpected argument 'histroy' for 'rate'.", error.Message);
        Assert.EndsWith("Subcommands: rate history.", error.Help);
    }
}