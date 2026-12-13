using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Polly;
using Polly.Timeout;

namespace Banguat.ExchangeRates.Soap;

/// <summary>
/// The only place that talks to Banguat. Owns the HTTP call, the response cache and the call metrics.
/// </summary>
public sealed partial class BanguatSoapClient(
    HttpClient httpClient,
    IDistributedCache cache,
    IOptions<CachingOptions> cachingOptions,
    ILogger<BanguatSoapClient> logger,
    TimeProvider timeProvider)
    : IBanguatSoapClient
{
    private static readonly ConcurrentDictionary<string, DateTimeOffset> LastWarningLoggedAtUtc = new();
    private static readonly TimeSpan WarningSampleInterval = TimeSpan.FromMinutes(1);

    public async Task<Result<T>> InvokeAsync<T>(
        string operationName,
        XElement operation,
        TimeSpan cacheFor,
        Func<XDocument, Result<T>> parse,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationName);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(parse);

        // A zero cacheFor or override turns caching off for the operation. Negative override values are rejected at
        // startup by the options validation in DependencyInjection.
        TimeSpan duration = cachingOptions.Value.DurationOverrides.GetValueOrDefault(operationName, cacheFor);
        bool useCache = duration > TimeSpan.Zero;
        string cacheKey = $"banguat:{operationName}:{operation.ToString(SaveOptions.DisableFormatting)}";

        if (useCache)
        {
            XDocument? cached = await TryGetAsync(cacheKey, operationName, cancellationToken);
            if (cached is not null)
            {
                Result<T> fromCache = parse(cached);
                if (fromCache.IsSuccess)
                {
                    RecordLookup("hit");
                    return fromCache;
                }

                // An entry the parser rejects is a miss too, and the fresh response overwrites it.
                RecordLookup("miss");
            }
        }

        long startTimestamp = Stopwatch.GetTimestamp();
        (Result<T> result, XDocument? reply) = await FetchAsync(operationName, operation, parse, cancellationToken);
        double elapsedMs = Stopwatch.GetElapsedTime(startTimestamp).TotalMilliseconds;

        BanguatExchangeRatesDiagnostics.CallCount.Add(
            1,
            new KeyValuePair<string, object?>("operation", operationName),
            new KeyValuePair<string, object?>("outcome", result.IsSuccess ? "success" : "failure"));
        BanguatExchangeRatesDiagnostics.CallDuration.Record(
            elapsedMs,
            new KeyValuePair<string, object?>("operation", operationName));

        // Only a reply the caller's parser accepted is cached, so one malformed reply is never replayed.
        if (reply is not null && useCache)
        {
            await TrySetAsync(cacheKey, operationName, reply, duration, cancellationToken);
        }

        return result;
    }

    private static void RecordLookup(string outcome)
    {
        BanguatExchangeRatesDiagnostics.CacheLookupCount.Add(1, new KeyValuePair<string, object?>("outcome", outcome));
    }

    private async Task<XDocument?> TryGetAsync(
        string cacheKey, string operationName, CancellationToken cancellationToken)
    {
        try
        {
            byte[]? cached = await cache.GetAsync(cacheKey, cancellationToken);
            if (cached is null)
            {
                RecordLookup("miss");
                return null;
            }

            try
            {
                // The caller records the hit, once its parser has accepted the entry.
                return XDocument.Parse(Encoding.UTF8.GetString(cached));
            }
            catch (XmlException)
            {
                // An entry we can't read is a miss, and the fresh response overwrites it.
                RecordLookup("miss");
                return null;
            }
        }
        // A cache backend's own timeout looks like a cancellation too, so only the
        // caller's cancellation propagates.
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            RecordLookup("error");
            LogCacheFailure(operationName, "read", ex);
            return null;
        }
    }

    private async Task TrySetAsync(
        string cacheKey, string operationName, XDocument value, TimeSpan duration,
        CancellationToken cancellationToken)
    {
        try
        {
            byte[] serialized = Encoding.UTF8.GetBytes(value.ToString(SaveOptions.DisableFormatting));
            await cache.SetAsync(
                cacheKey,
                serialized,
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = duration },
                cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            LogCacheFailure(operationName, "write", ex);
        }
    }

    private void LogCacheFailure(string operationName, string operationKind, Exception ex)
    {
        string key = $"{operationName}:{operationKind}";
        DateTimeOffset now = timeProvider.GetUtcNow();
        bool shouldWarn = !LastWarningLoggedAtUtc.TryGetValue(key, out DateTimeOffset last)
                          || now - last >= WarningSampleInterval;

        if (shouldWarn)
        {
            LastWarningLoggedAtUtc[key] = now;
            Log.CacheFailed(logger, LogLevel.Warning, ex, operationKind, operationName);
        }
        else
        {
            Log.CacheFailed(logger, LogLevel.Debug, ex, operationKind, operationName);
        }
    }

    private static partial class Log
    {
        [LoggerMessage("Cache {OperationKind} failed for {Operation}")]
        public static partial void CacheFailed(
            ILogger logger, LogLevel level, Exception ex, string operationKind, string operation);
    }

    /// <returns>The parsed result, and the reply to cache: null unless the parser accepted it.</returns>
    private async Task<(Result<T> Result, XDocument? Reply)> FetchAsync<T>(
        string operationName,
        XElement operation,
        Func<XDocument, Result<T>> parse,
        CancellationToken cancellationToken)
    {
        using Activity? activity = BanguatExchangeRatesDiagnostics.ActivitySource.StartActivity(
            $"Banguat.ExchangeRates.Soap.{operationName}", ActivityKind.Client);
        activity?.SetTag("banguat.soap.operation", operationName);
        activity?.SetTag("server.address", httpClient.BaseAddress?.Host);
        activity?.SetTag("http.request.method", "POST");

        Result<XDocument> reply = await SendAsync(activity, operationName, operation, cancellationToken);
        if (reply.IsFailure)
        {
            return (Result.Failure<T>(reply.Error), null);
        }

        Result<T> parsed = parse(reply.Value);
        if (parsed.IsFailure)
        {
            // Banguat answered, but not in the shape the caller expects. Log and trace it like any other failure.
            Fail(activity, operationName, parsed.Error, parsed.Error.Description);
            return (parsed, null);
        }

        activity?.SetStatus(ActivityStatusCode.Ok);
        return (parsed, reply.Value);
    }

    private async Task<Result<XDocument>> SendAsync(
        Activity? activity,
        string operationName,
        XElement operation,
        CancellationToken cancellationToken)
    {
        XDocument envelope = CreateEnvelope(operation);
        string envelopeXml = envelope.Declaration + envelope.ToString(SaveOptions.DisableFormatting);

        using HttpRequestMessage request = new(HttpMethod.Post, (Uri?)null)
        {
            Content = new StringContent(envelopeXml, Encoding.UTF8)
        };
        request.Content.Headers.ContentType = new MediaTypeHeaderValue("text/xml") { CharSet = "utf-8" };
        request.Headers.Add("SOAPAction", $"\"{BanguatSoapNamespaces.SoapActionBase}{operationName}\"");

        string body;
        HttpStatusCode statusCode;
        HttpResponseMessage? response = null;
        try
        {
            response = await httpClient.SendAsync(request, cancellationToken);
            statusCode = response.StatusCode;
            activity?.SetTag("http.response.status_code", (int)statusCode);
            body = await response.Content.ReadAsStringAsync(cancellationToken);
        }
        catch (TimeoutRejectedException ex)
        {
            return Fail(activity, operationName, BanguatErrors.Timeout(), ex.Message, ex);
        }
        catch (ExecutionRejectedException ex)
        {
            // Anything else the resilience pipeline rejects (an open circuit, say) means nothing was sent.
            return Fail(activity, operationName, BanguatErrors.Unavailable(), ex.Message, ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            return Fail(activity, operationName, BanguatErrors.Timeout(), ex.Message, ex);
        }
        catch (HttpRequestException ex)
        {
            return Fail(activity, operationName, BanguatErrors.TransportFailure(), ex.Message, ex);
        }
        catch (InvalidOperationException ex) when (response is not null)
        {
            // ReadAsStringAsync throws this on a charset it can't decode. With no response yet it's a bad request
            // setup, a host-side bug and not an upstream state.
            return Fail(activity, operationName, BanguatErrors.TransportFailure(), ex.Message, ex);
        }
        finally
        {
            response?.Dispose();
        }

        activity?.SetTag("banguat.soap.response.bytes", Encoding.UTF8.GetByteCount(body));

        XDocument document;
        try
        {
            document = XDocument.Parse(body);
        }
        catch (XmlException ex)
        {
            return Fail(activity, operationName, BanguatErrors.TransportFailure(),
                $"HTTP {(int)statusCode}: response body was not valid XML: {ex.Message}", ex);
        }

        // SOAP 1.1 faults usually come with HTTP 500, so check for the fault before the status.
        XElement? fault = document.Descendants(BanguatSoapNamespaces.Soap + "Fault").FirstOrDefault();
        if (fault is not null)
        {
            string faultCode = fault.Element("faultcode")?.Value ?? "Unknown";
            string faultString = fault.Element("faultstring")?.Value
                                 ?? "The service returned an unspecified SOAP fault.";
            activity?.SetTag("banguat.soap.fault_code", faultCode);
            return Fail(activity, operationName, BanguatErrors.SoapFault(), $"{faultCode}: {faultString}");
        }

        if ((int)statusCode is < 200 or > 299)
        {
            return Fail(activity, operationName, BanguatErrors.TransportFailure(),
                $"HTTP {(int)statusCode} without a SOAP fault");
        }

        return Result.Success(document);
    }

    private Result<XDocument> Fail(
        Activity? activity, string operationName, Error error, string reason, Exception? exception = null)
    {
        activity?.SetStatus(ActivityStatusCode.Error, reason);
        if (exception is not null)
        {
            activity?.AddException(exception);
        }

        logger.LogWarning(exception, "Banguat {Operation} failed: {Reason}", operationName, reason);
        return Result.Failure<XDocument>(error);
    }

    private static XDocument CreateEnvelope(XElement operation)
    {
        return new XDocument(
            new XDeclaration("1.0", "UTF-8", null),
            new XElement(
                BanguatSoapNamespaces.Soap + "Envelope",
                new XAttribute(
                    XNamespace.Xmlns + "soap",
                    BanguatSoapNamespaces.Soap.NamespaceName),
                new XElement(
                    BanguatSoapNamespaces.Soap + "Body",
                    operation)
            ));
    }
}