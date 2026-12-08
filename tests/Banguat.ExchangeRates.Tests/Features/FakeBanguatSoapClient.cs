using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Soap;

namespace Banguat.ExchangeRates.Tests.Features;

internal sealed class FakeBanguatSoapClient(Result<XDocument> response) : IBanguatSoapClient
{
    public string? LastOperationName { get; private set; }

    public XElement? LastOperation { get; private set; }

    public TimeSpan? LastCacheFor { get; private set; }

    public CancellationToken LastCancellationToken { get; private set; }

    public int CallCount { get; private set; }

    public Task<Result<T>> InvokeAsync<T>(
        string operationName,
        XElement operation,
        TimeSpan cacheFor,
        Func<XDocument, Result<T>> parse,
        CancellationToken cancellationToken = default)
    {
        LastOperationName = operationName;
        LastOperation = operation;
        LastCacheFor = cacheFor;
        LastCancellationToken = cancellationToken;
        CallCount++;

        return Task.FromResult(response.IsFailure ? Result.Failure<T>(response.Error) : parse(response.Value));
    }
}