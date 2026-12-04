using Banguat.ExchangeRates.Cli.Commands;
using CliFx;
using CliFx.Binding;

namespace Banguat.ExchangeRates.Cli.Tests.Errors;

public class RequiredValueTests
{
    private static readonly CommandDescriptor[] Commands =
    [
        HomeCommand.Descriptor,
        CurrenciesCommand.Descriptor,
        RateCommand.Descriptor,
        RateHistoryCommand.Descriptor,
        SkillInstallCommand.Descriptor
    ];

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Convert_Should_RejectAMissingValue(string? raw)
    {
        FormatException exception = Assert.Throws<FormatException>(() => new RequiredValueConverter().Convert(raw));

        Assert.Equal(RequiredValueConverter.Message, exception.Message);
    }

    [Fact]
    public void Convert_Should_KeepAGivenValue()
    {
        Assert.Equal("eur", new RequiredValueConverter().Convert("eur"));
    }

    [Fact]
    public void EveryValueOption_Should_UseTheConverter()
    {
        List<CommandOptionDescriptor> options = Commands
            .SelectMany(command => command.Inputs.OfType<CommandOptionDescriptor>())
            .Where(option => option.Property.Type != typeof(bool))
            .ToList();

        Assert.NotEmpty(options);
        Assert.All(options, option => Assert.IsType<RequiredValueConverter>(option.Converter));
    }

    // Keeps new commands from skipping the check above.
    [Fact]
    public void Commands_Should_AllBeInTheList()
    {
        int declared = typeof(Program).Assembly.GetTypes()
            .Count(type => !type.IsAbstract && type.IsAssignableTo(typeof(ICommand)));

        Assert.Equal(Commands.Length, declared);
    }
}