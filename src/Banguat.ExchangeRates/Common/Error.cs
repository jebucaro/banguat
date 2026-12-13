namespace Banguat.ExchangeRates.Common;

/// <summary>Why an operation failed. Each host maps <see cref="Type"/> to its own status or exit code.</summary>
public sealed record Error
{
    /// <summary>The error of a successful result.</summary>
    public static readonly Error None = new(string.Empty, string.Empty, ErrorType.Failure);

    public Error(string code, string description, ErrorType type)
    {
        Code = code;
        Description = description;
        Type = type;
    }

    /// <summary>A stable identifier such as <c>Banguat.UnknownCurrency</c>.</summary>
    public string Code { get; }

    /// <summary>A message that is safe to show to callers.</summary>
    public string Description { get; }

    /// <summary>The kind of failure.</summary>
    public ErrorType Type { get; }

    public static Error Failure(string code, string description)
    {
        return new Error(code, description, ErrorType.Failure);
    }

    public static Error Validation(string code, string description)
    {
        return new Error(code, description, ErrorType.Validation);
    }

    public static Error Problem(string code, string description)
    {
        return new Error(code, description, ErrorType.Problem);
    }

    public static Error NotFound(string code, string description)
    {
        return new Error(code, description, ErrorType.NotFound);
    }

    public static Error Timeout(string code, string description)
    {
        return new Error(code, description, ErrorType.Timeout);
    }

    public static Error Unavailable(string code, string description)
    {
        return new Error(code, description, ErrorType.Unavailable);
    }
}