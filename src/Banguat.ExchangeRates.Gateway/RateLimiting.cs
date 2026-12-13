using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Net.Http.Headers;

namespace Banguat.ExchangeRates.Gateway;

// The gateway is the only public service, so one limit here covers both the API and the MCP server. Counters live in
// memory, so each replica enforces its own limit.
internal static class RateLimiting
{
    internal const string Policy = "per-client";

    private const string PermitsSetting = "RateLimiting:PermitsPerMinute";
    private const int DefaultPermitsPerMinute = 120;
    private const int Ipv6NetworkBytes = 8;

    internal static IServiceCollection AddPerClientRateLimiting(this IServiceCollection services,
        IConfiguration configuration)
    {
        int permits = configuration.GetValue(PermitsSetting, DefaultPermitsPerMinute);

        // The limiter would only reject this on the first request, as a 500 on every one.
        if (permits < 1)
        {
            throw new InvalidOperationException($"{PermitsSetting} must be at least 1.");
        }

        return services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteRejectionAsync;
            options.AddPolicy(Policy, context => IsPreflight(context.Request)
                // The browser sends these on its own, and the backends answer them without calling Banguat.
                ? RateLimitPartition.GetNoLimiter("preflight")
                : RateLimitPartition.GetFixedWindowLimiter(
                    ClientKey(context.Connection.RemoteIpAddress),
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permits, Window = TimeSpan.FromMinutes(1), QueueLimit = 0
                    }));
        });
    }

    private static bool IsPreflight(HttpRequest request)
    {
        return HttpMethods.IsOptions(request.Method)
               && request.Headers.ContainsKey(HeaderNames.Origin)
               && request.Headers.ContainsKey(HeaderNames.AccessControlRequestMethod);
    }

    // One subscriber usually holds a whole IPv6 /64, so limiting single addresses would be no limit at all.
    private static string ClientKey(IPAddress? address)
    {
        if (address is null)
        {
            return "unknown";
        }

        if (address.IsIPv4MappedToIPv6)
        {
            return address.MapToIPv4().ToString();
        }

        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes(), 0, Ipv6NetworkBytes)
            : address.ToString();
    }

    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken cancellationToken)
    {
        IHeaderDictionary headers = context.HttpContext.Response.Headers;

        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
        {
            headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
        }

        // CORS headers normally come from the backends, which a rejected request never reaches. Any origin may read
        // this fixed message; it carries no data and the services take no credentials.
        if (context.HttpContext.Request.Headers.ContainsKey(HeaderNames.Origin))
        {
            headers.AccessControlAllowOrigin = "*";
            headers.AccessControlExposeHeaders = HeaderNames.RetryAfter;
        }

        await TypedResults.Problem(
                statusCode: StatusCodes.Status429TooManyRequests,
                title: "Too many requests.",
                extensions: new Dictionary<string, object?> { ["code"] = "rate-limited" })
            .ExecuteAsync(context.HttpContext);
    }
}