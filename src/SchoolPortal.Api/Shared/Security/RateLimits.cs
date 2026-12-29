using System.Threading.RateLimiting;

namespace SchoolPortal.Api.Shared.Security;

/// <summary>Slows down guessing. The limits are kept in memory, so they are per server.</summary>
public static class RateLimits
{
    public const string PerAddress = "PerAddress";

    public static void AddRateLimits(this IServiceCollection services, IConfiguration configuration)
    {
        var perMinute = configuration.GetValue("RateLimits:RequestsPerMinutePerAddress", 30);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(PerAddress, http => RateLimitPartition.GetFixedWindowLimiter(
                http.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = perMinute, Window = TimeSpan.FromMinutes(1) }));
        });
        services.AddSingleton<PhoneLimiter>();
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
