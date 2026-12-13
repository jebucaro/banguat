using System.Diagnostics.Metrics;
using System.Net;
using System.Text;
using System.Xml.Linq;
using Banguat.ExchangeRates.Common;
using Banguat.ExchangeRates.Diagnostics;
using Banguat.ExchangeRates.Soap;
using Banguat.ExchangeRates.Tests.Diagnostics;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Banguat.ExchangeRates.Tests.Soap;

// The cache lookup counter is process-global, so these tests join the collection that runs sequentially.
[Collection(ActivityListenerCollection.Name)]
public class BanguatSoapClientCachingTests
{
    private static readonly Uri BaseAddress = new("https://banguat.example/TipoCambio.asmx");

    private const string OkBody =
        """<?xml version="1.0" encoding="utf-8"?><soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body><VariablesResponse xmlns="http://www.banguat.gob.gt/variables/ws/"><VariablesResult><TotalItems>0</TotalItems></VariablesResult></VariablesResponse></soap:Body></soap:Envelope>""";

    private const string FaultBody =
        """<?xml version="1.0" encoding="utf-8"?><soap:Envelope xmlns:soap="http://schemas.xmlsoap.org/soap/envelope/"><soap:Body><soap:Fault><faultcode>soap:Server</faultcode><faultstring>boom</faultstring></soap:Fault></soap:Body></soap:Envelope>""";

    private static readonly TimeSpan OneHour = TimeSpan.FromHours(1);

    private static readonly Func<XDocument, Result<XDocument>> Accept = Result.Success;

    private static readonly Func<XDocument, Result<XDocument>> Reject =
        _ => Result.Failure<XDocument>(BanguatErrors.UnexpectedResponseShape());

    private sealed class Harness : IDisposable
    {
        private readonly HttpClient _httpClient;
        private readonly StubHttpMessageHandler _handler;

        public Harness(
            IDistributedCache? cache = null,
            CachingOptions? options = null,
            ILogger<BanguatSoapClient>? logger = null,
            string body = OkBody,
            HttpStatusCode status = HttpStatusCode.OK,
            TimeProvider? timeProvider = null)
        {
            _handler = new StubHttpMessageHandler(_ =>
            {
                HttpCalls++;
                return new HttpResponseMessage(status) { Content = new StringContent(body) };
            });
            _httpClient = new HttpClient(_handler) { BaseAddress = BaseAddress };
            Cache = cache ?? new RecordingCache();
            Client = new BanguatSoapClient(
                _httpClient, Cache, Options.Create(options ?? new CachingOptions()),
                logger ?? NullLogger<BanguatSoapClient>.Instance, timeProvider ?? TimeProvider.System);
        }

        public int HttpCalls { get; private set; }

        public IDistributedCache Cache { get; }

        public BanguatSoapClient Client { get; }

        public void Dispose()
        {
            _httpClient.Dispose();
        }
    }

    private sealed class RecordingCache : IDistributedCache
    {
        private readonly MemoryDistributedCache _inner =
            new(Options.Create(new MemoryDistributedCacheOptions()));

        public int SetCallCount { get; private set; }

        public TimeSpan? LastExpiration { get; private set; }

        public string? LastKey { get; private set; }

        public byte[]? Get(string key)
        {
            return _inner.Get(key);
        }

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            return _inner.GetAsync(key, token);
        }

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
            SetCallCount++;
            LastKey = key;
            LastExpiration = options.AbsoluteExpirationRelativeToNow;
            _inner.Set(key, value, options);
        }

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options,
            CancellationToken token = default)
        {
            Set(key, value, options);
            return Task.CompletedTask;
        }

        public void Refresh(string key)
        {
            _inner.Refresh(key);
        }

        public Task RefreshAsync(string key, CancellationToken token = default)
        {
            return _inner.RefreshAsync(key, token);
        }

        public void Remove(string key)
        {
            _inner.Remove(key);
        }

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            return _inner.RemoveAsync(key, token);
        }
    }

    private sealed class ThrowingCache : IDistributedCache
    {
        public byte[]? Get(string key)
        {
            throw new InvalidOperationException("boom");
        }

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            throw new InvalidOperationException("boom");
        }

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
            throw new InvalidOperationException("boom");
        }

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options,
            CancellationToken token = default)
        {
            throw new InvalidOperationException("boom");
        }

        public void Refresh(string key)
        {
        }

        public Task RefreshAsync(string key, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        public void Remove(string key)
        {
        }

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingLogger : ILogger<BanguatSoapClient>
    {
        public List<LogLevel> Levels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter)
        {
            Levels.Add(logLevel);
        }
    }

    private sealed class CacheOutcomes : IDisposable
    {
        private readonly MeterListener _listener = new();
        private readonly List<string> _outcomes = [];

        public CacheOutcomes()
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == BanguatExchangeRatesDiagnostics.MeterName
                    && instrument.Name == "banguat.exchangerates.cache.lookups")
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _listener.SetMeasurementEventCallback<long>((_, _, tags, _) =>
            {
                foreach (KeyValuePair<string, object?> tag in tags)
                {
                    if (tag.Key == "outcome")
                    {
                        lock (_outcomes)
                        {
                            _outcomes.Add((string)tag.Value!);
                        }
                    }
                }
            });
            _listener.Start();
        }

        public int Count(string outcome)
        {
            lock (_outcomes)
            {
                return _outcomes.Count(o => o == outcome);
            }
        }

        public void Dispose()
        {
            _listener.Dispose();
        }
    }

    private static XElement Operation(string name = "Variables", string variable = "02")
    {
        return new XElement(BanguatSoapNamespaces.Service + name,
            new XElement(BanguatSoapNamespaces.Service + "variable", variable));
    }

    [Fact]
    public async Task InvokeAsync_Should_ReturnCachedDocument_WithoutSecondHttpCall()
    {
        using CacheOutcomes outcomes = new();
        using Harness harness = new();

        Result<XDocument> first = await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept);
        Result<XDocument> second = await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(1, harness.HttpCalls);
        Assert.Equal(first.Value.ToString(SaveOptions.DisableFormatting),
            second.Value.ToString(SaveOptions.DisableFormatting));
        Assert.True(outcomes.Count("miss") >= 1);
        Assert.True(outcomes.Count("hit") >= 1);
    }

    [Fact]
    public async Task InvokeAsync_Should_StoreWithCacheFor_AndKeyFromOperationAndRequestXml()
    {
        using Harness harness = new();

        await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept);

        RecordingCache cache = (RecordingCache)harness.Cache;
        Assert.Equal(1, cache.SetCallCount);
        Assert.Equal(OneHour, cache.LastExpiration);
        Assert.Equal($"banguat:Variables:{Operation().ToString(SaveOptions.DisableFormatting)}", cache.LastKey);
    }

    [Fact]
    public async Task InvokeAsync_Should_NotCache_WhenCacheForIsZero()
    {
        using Harness harness = new();

        await harness.Client.InvokeAsync("Variables", Operation(), TimeSpan.Zero, Accept);
        await harness.Client.InvokeAsync("Variables", Operation(), TimeSpan.Zero, Accept);

        Assert.Equal(2, harness.HttpCalls);
        Assert.Equal(0, ((RecordingCache)harness.Cache).SetCallCount);
    }

    [Fact]
    public async Task InvokeAsync_Should_NotCache_WhenResultIsFailure()
    {
        using Harness harness = new(body: FaultBody, status: HttpStatusCode.InternalServerError);

        Result<XDocument> first = await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept);
        await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept);

        Assert.True(first.IsFailure);
        Assert.Equal(2, harness.HttpCalls);
        Assert.Equal(0, ((RecordingCache)harness.Cache).SetCallCount);
    }

    [Fact]
    public async Task InvokeAsync_Should_UseDurationOverride_KeyedBySoapOperationName()
    {
        CachingOptions options = new()
        {
            DurationOverrides = new Dictionary<string, TimeSpan> { ["Variables"] = TimeSpan.FromMinutes(5) }
        };
        using Harness harness = new(options: options);

        await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept);

        RecordingCache cache = (RecordingCache)harness.Cache;
        Assert.Equal(TimeSpan.FromMinutes(5), cache.LastExpiration);
        Assert.NotEqual(OneHour, cache.LastExpiration);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task InvokeAsync_Should_SkipCache_WhenOverrideIsZeroOrNegative(int minutes)
    {
        RecordingLogger logger = new();
        CachingOptions options = new()
        {
            DurationOverrides = new Dictionary<string, TimeSpan> { ["Variables"] = TimeSpan.FromMinutes(minutes) }
        };
        using Harness harness = new(options: options, logger: logger);

        Result<XDocument> result = await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, ((RecordingCache)harness.Cache).SetCallCount);
        Assert.DoesNotContain(LogLevel.Warning, logger.Levels);
    }

    [Fact]
    public async Task InvokeAsync_Should_TreatUnparseableCachedText_AsMiss()
    {
        RecordingCache cache = new();
        string key = $"banguat:Variables:{Operation().ToString(SaveOptions.DisableFormatting)}";
        await cache.SetAsync(key, Encoding.UTF8.GetBytes("<not xml"), new DistributedCacheEntryOptions());
        using Harness harness = new(cache);

        Result<XDocument> result = await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, harness.HttpCalls);
    }

    [Fact]
    public async Task InvokeAsync_Should_FallThroughToHttp_WhenCacheThrows()
    {
        using CacheOutcomes outcomes = new();
        using Harness harness = new(new ThrowingCache());

        Result<XDocument> result = await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, harness.HttpCalls);
        Assert.True(outcomes.Count("error") >= 1);
    }

    [Fact]
    public async Task InvokeAsync_Should_SampleWarningLogs_ForRepeatedCacheReadFailures()
    {
        // Own operation name, since the warning sampler is process-wide and keyed by operation and kind.
        RecordingLogger logger = new();
        using Harness harness = new(new ReadThrowingCache(), logger: logger);

        await harness.Client.InvokeAsync("SamplingProbe", Operation("SamplingProbe"), OneHour, Accept);
        await harness.Client.InvokeAsync("SamplingProbe", Operation("SamplingProbe"), OneHour, Accept);

        Assert.Equal(1, logger.Levels.Count(level => level == LogLevel.Warning));
        Assert.Equal(1, logger.Levels.Count(level => level == LogLevel.Debug));
    }

    [Fact]
    public async Task InvokeAsync_Should_WarnAgain_OnceTheSamplingIntervalPasses()
    {
        RecordingLogger logger = new();
        FixedTimeProvider time = new(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        using Harness harness = new(new ReadThrowingCache(), logger: logger, timeProvider: time);

        await harness.Client.InvokeAsync("IntervalProbe", Operation("IntervalProbe"), OneHour, Accept);
        time.UtcNow += TimeSpan.FromSeconds(59);
        await harness.Client.InvokeAsync("IntervalProbe", Operation("IntervalProbe"), OneHour, Accept);
        time.UtcNow += TimeSpan.FromSeconds(1);
        await harness.Client.InvokeAsync("IntervalProbe", Operation("IntervalProbe"), OneHour, Accept);

        Assert.Equal([LogLevel.Warning, LogLevel.Debug, LogLevel.Warning], logger.Levels);
    }

    private sealed class ReadThrowingCache : IDistributedCache
    {
        public byte[]? Get(string key)
        {
            throw new InvalidOperationException("boom");
        }

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            throw new InvalidOperationException("boom");
        }

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
        }

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options,
            CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        public void Refresh(string key)
        {
        }

        public Task RefreshAsync(string key, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        public void Remove(string key)
        {
        }

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task InvokeAsync_Should_UseDifferentKeys_ForDifferentRequestXml()
    {
        using Harness harness = new();

        await harness.Client.InvokeAsync("Variables", Operation(variable: "02"), OneHour, Accept);
        await harness.Client.InvokeAsync("Variables", Operation(variable: "18"), OneHour, Accept);

        Assert.Equal(2, harness.HttpCalls);
        Assert.Equal(2, ((RecordingCache)harness.Cache).SetCallCount);
    }

    [Fact]
    public async Task InvokeAsync_Should_NotCache_WhenParserRejectsTheReply()
    {
        using Harness harness = new();

        Result<XDocument> first = await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Reject);
        Result<XDocument> second = await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Reject);

        Assert.True(first.IsFailure);
        Assert.Equal(BanguatErrors.UnexpectedResponseShape().Code, first.Error.Code);
        Assert.True(second.IsFailure);
        Assert.Equal(2, harness.HttpCalls);
        Assert.Equal(0, ((RecordingCache)harness.Cache).SetCallCount);
    }

    [Fact]
    public async Task InvokeAsync_Should_TreatCachedEntryRejectedByParser_AsMiss_AndReplaceIt()
    {
        RecordingCache cache = new();
        string key = $"banguat:Variables:{Operation().ToString(SaveOptions.DisableFormatting)}";
        await cache.SetAsync(key, Encoding.UTF8.GetBytes("<stale/>"), new DistributedCacheEntryOptions());
        using Harness harness = new(cache);

        // Accepts only a reply with the operation's result element, as the slices' parsers do.
        Result<XDocument> result = await harness.Client.InvokeAsync(
            "Variables", Operation(), OneHour,
            doc => doc.Descendants(BanguatSoapNamespaces.Service + "VariablesResult").Any()
                ? Result.Success(doc)
                : Result.Failure<XDocument>(BanguatErrors.UnexpectedResponseShape()));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, harness.HttpCalls);
        Assert.Equal(2, cache.SetCallCount);
        Assert.Contains("VariablesResult", Encoding.UTF8.GetString((await cache.GetAsync(key))!));
    }

    [Fact]
    public async Task InvokeAsync_Should_RecordFailureAndWarn_WhenParserRejectsTheReply()
    {
        // Own operation name, since the meter is process-wide.
        using CallMetrics metrics = new();
        RecordingLogger logger = new();
        using Harness harness = new(logger: logger);

        await harness.Client.InvokeAsync("ParseFailureProbe", Operation("ParseFailureProbe"), OneHour, Reject);

        Assert.True(metrics.Count("banguat.exchangerates.calls", "ParseFailureProbe", "failure") >= 1);
        Assert.Equal(0, metrics.Count("banguat.exchangerates.calls", "ParseFailureProbe", "success"));
        Assert.Contains(LogLevel.Warning, logger.Levels);
    }

    [Fact]
    public async Task InvokeAsync_Should_PropagateCallerCancellation_DuringCacheRead()
    {
        using CancellationTokenSource cts = new();
        ScriptedCache cache = new(get: token =>
        {
            cts.Cancel();
            token.ThrowIfCancellationRequested();
            return null;
        });
        using Harness harness = new(cache);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept, cts.Token));
        Assert.Equal(0, harness.HttpCalls);
    }

    [Fact]
    public async Task InvokeAsync_Should_FallThroughToHttp_WhenCacheReadTimesOutWithoutCallerCancellation()
    {
        ScriptedCache cache = new(get: _ => throw new TaskCanceledException("cache backend timeout"));
        using Harness harness = new(cache);

        Result<XDocument> result = await harness.Client.InvokeAsync("Variables", Operation(), OneHour, Accept);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, harness.HttpCalls);
    }

    [Theory]
    [InlineData("WriteFailureProbe", false)]
    [InlineData("WriteTimeoutProbe", true)]
    public async Task InvokeAsync_Should_ReturnResultAndWarn_WhenCacheWriteThrows(string operationName, bool timeout)
    {
        // Own operation names, since the warning sampler is process-wide and keyed by operation and kind.
        ScriptedCache cache = new(set: () => throw (timeout
            ? new TaskCanceledException("cache backend timeout")
            : new InvalidOperationException("boom")));
        RecordingLogger logger = new();
        using Harness harness = new(cache, logger: logger);

        Result<XDocument> result = await harness.Client.InvokeAsync(
            operationName, Operation(operationName), OneHour, Accept);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, cache.SetAttempts);
        Assert.Equal(1, logger.Levels.Count(level => level == LogLevel.Warning));
    }

    [Fact]
    public async Task InvokeAsync_Should_RecordCallCountAndDuration_ForEachHttpCall()
    {
        // Own operation names, since the meter is process-wide.
        using CallMetrics metrics = new();
        using Harness ok = new();
        using Harness fault = new(body: FaultBody, status: HttpStatusCode.InternalServerError);

        await ok.Client.InvokeAsync("MetricsSuccessProbe", Operation("MetricsSuccessProbe"), TimeSpan.Zero, Accept);
        await fault.Client.InvokeAsync("MetricsFailureProbe", Operation("MetricsFailureProbe"), TimeSpan.Zero, Accept);

        Assert.True(metrics.Count("banguat.exchangerates.calls", "MetricsSuccessProbe", "success") >= 1);
        Assert.True(metrics.Count("banguat.exchangerates.calls", "MetricsFailureProbe", "failure") >= 1);
        Assert.True(metrics.Count("banguat.exchangerates.call.duration", "MetricsSuccessProbe") >= 1);
        Assert.True(metrics.Count("banguat.exchangerates.call.duration", "MetricsFailureProbe") >= 1);
    }

    private sealed class ScriptedCache(
        Func<CancellationToken, byte[]?>? get = null,
        Action? set = null) : IDistributedCache
    {
        public int SetAttempts { get; private set; }

        public byte[]? Get(string key)
        {
            return get?.Invoke(CancellationToken.None);
        }

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            return Task.FromResult(get?.Invoke(token));
        }

        public void Set(string key, byte[] value, DistributedCacheEntryOptions options)
        {
            SetAttempts++;
            set?.Invoke();
        }

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options,
            CancellationToken token = default)
        {
            Set(key, value, options);
            return Task.CompletedTask;
        }

        public void Refresh(string key)
        {
        }

        public Task RefreshAsync(string key, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }

        public void Remove(string key)
        {
        }

        public Task RemoveAsync(string key, CancellationToken token = default)
        {
            return Task.CompletedTask;
        }
    }

    private sealed class CallMetrics : IDisposable
    {
        private readonly MeterListener _listener = new();
        private readonly List<(string Instrument, string? Operation, string? Outcome)> _measurements = [];

        public CallMetrics()
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == BanguatExchangeRatesDiagnostics.MeterName
                    && instrument.Name is "banguat.exchangerates.calls" or "banguat.exchangerates.call.duration")
                {
                    listener.EnableMeasurementEvents(instrument);
                }
            };
            _listener.SetMeasurementEventCallback<long>((instrument, _, tags, _) => Record(instrument, tags));
            _listener.SetMeasurementEventCallback<double>((instrument, _, tags, _) => Record(instrument, tags));
            _listener.Start();
        }

        public int Count(string instrument, string operation, string? outcome = null)
        {
            lock (_measurements)
            {
                return _measurements.Count(m => m.Instrument == instrument
                                                && m.Operation == operation
                                                && (outcome is null || m.Outcome == outcome));
            }
        }

        public void Dispose()
        {
            _listener.Dispose();
        }

        private void Record(Instrument instrument, ReadOnlySpan<KeyValuePair<string, object?>> tags)
        {
            string? operation = null;
            string? outcome = null;
            foreach (KeyValuePair<string, object?> tag in tags)
            {
                if (tag.Key == "operation")
                {
                    operation = (string?)tag.Value;
                }
                else if (tag.Key == "outcome")
                {
                    outcome = (string?)tag.Value;
                }
            }

            lock (_measurements)
            {
                _measurements.Add((instrument.Name, operation, outcome));
            }
        }
    }
}