using System.Net;
using System.Net.Sockets;
using System.Threading.RateLimiting;

namespace SchoolPortal.Api.Shared.Security;

/// <summary>Slows down guessing. The limits are kept in memory, so they are per server.</summary>
public static class RateLimits
{
    public const string PerAddress = "PerAddress";

    public static void AddRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var perMinute = configuration.GetValue("RateLimits:RequestsPerMinutePerAddress", 30);
        var header = configuration["RateLimits:AddressHeader"];
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(PerAddress, http => RateLimitPartition.GetFixedWindowLimiter(
                CallerOf(http, header),
                _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) }));
        });
        services.AddSingleton<PhoneLimiter>();
    }

    /// <summary>
    /// Behind a proxy, every request seems to come from the proxy, so the real address is in a header. Only
    /// name a header that the proxy always sets itself. Anybody could write a new address in another one,
    /// such as X-Forwarded-For, and never reach the limit.
    /// </summary>
    private static string CallerOf(HttpContext http, string? header)
    {
        var address = !string.IsNullOrEmpty(header) && http.Request.Headers[header] is [{ } value]
            && IPAddress.TryParse(value, out var given) ? given : http.Connection.RemoteIpAddress;
        if (address is null)
            return "unknown";
        if (address.IsIPv4MappedToIPv6)
            address = address.MapToIPv4();
        // One home or phone gets a whole block of IPv6 addresses, so the block counts as one caller.
        return address.AddressFamily == AddressFamily.InterNetworkV6
            ? Convert.ToHexString(address.GetAddressBytes().AsSpan(0, 8))
            : address.ToString();
    }
}

/// <summary>Limits tries on one phone number, even when they come from many addresses.</summary>
public sealed class PhoneLimiter(IConfiguration configuration) : IDisposable
{
    private readonly PartitionedRateLimiter<string> limiter = PartitionedRateLimiter.Create<string, string>(phone =>
        RateLimitPartition.GetFixedWindowLimiter(phone, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = configuration.GetValue("RateLimits:TriesPerPhone", 10), Window = TimeSpan.FromMinutes(15)
        }));

    public bool IsBlocked(string phone)
    {
        using var lease = limiter.AttemptAcquire(phone);
        return !lease.IsAcquired;
    }

    public void Dispose() => limiter.Dispose();
}
