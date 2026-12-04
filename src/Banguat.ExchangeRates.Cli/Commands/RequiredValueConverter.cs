using CliFx.Activation;

namespace Banguat.ExchangeRates.Cli.Commands;

// CliFx binds a valueless flag as null, silently dropping it or crashing. Rejecting it here keeps CliFx
// in charge of what's valid.
public sealed class RequiredValueConverter : ScalarInputConverter<string>
{
    public const string Message = "A value is required.";

    public override string Convert(string? rawValue)
    {
        return string.IsNullOrWhiteSpace(rawValue) ? throw new FormatException(Message) : rawValue;
    }
}