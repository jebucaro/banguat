namespace Banguat.ExchangeRates.Common;

/// <summary>The kinds of failure a host tells apart.</summary>
public enum ErrorType
{
    /// <summary>Anything not covered below.</summary>
    Failure = 0,
    /// <summary>The caller's input is invalid.</summary>
    Validation = 1,
    /// <summary>Banguat could not be reached, or its reply could not be used.</summary>
    Problem = 2,
    /// <summary>The requested currency does not exist.</summary>
    NotFound = 3,
    /// <summary>Banguat did not answer in time.</summary>
    Timeout = 4,
    /// <summary>Banguat is temporarily unavailable.</summary>
    Unavailable = 5
}