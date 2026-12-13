using System.Xml.Linq;
using Banguat.ExchangeRates.Common;

namespace Banguat.ExchangeRates.Soap;

/// <summary>Calls Banguat's SOAP service, with caching.</summary>
public interface IBanguatSoapClient
{
    /// <param name="operationName">The SOAP operation, also the cache key prefix and the override key.</param>
    /// <param name="operation">The operation element to wrap in the SOAP envelope.</param>
    /// <param name="cacheFor">How long to cache a reply. <see cref="TimeSpan.Zero"/> means do not cache.</param>
    /// <param name="parse">The caller's parser. A reply is cached only after it accepts it.</param>
    /// <param name="cancellationToken">The caller's cancellation.</param>
    Task<Result<T>> InvokeAsync<T>(
        string operationName,
        XElement operation,
        TimeSpan cacheFor,
        Func<XDocument, Result<T>> parse,
        CancellationToken cancellationToken = default);
}