using System.Reflection;
using System.Threading.RateLimiting;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.RestApi.ServiceInstallers;

/// <summary>
/// The abuse protection that stands in for authentication: one fixed window per client IP, configured by
/// <c>RateLimiting:PermitPerMinute</c>. Over the limit the response is 429. <c>api/health</c> and the Swagger UI assets are exempt. Behind a reverse proxy, enable
/// <c>ForwardedHeaders:Enabled</c> so the partition is the real client and not the proxy.
/// </summary>
public class RateLimiterInstaller : ServiceInstallerBase
{
    /// <summary>The name of the bucket the expensive endpoints (watch list, bulk verify, export) are limited in, apart from normal browsing.</summary>
    public const string BulkPolicy = "bulk";

    public override void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
    {
        var settings = configuration.GetSection("RateLimiting").Get<RateLimiterSettings>() ?? new RateLimiterSettings();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            // The client IP is logged here and in the request log only (abuse handling, kept 30 days; see privacy page).
            options.OnRejected = (context, _) =>
            {
                context.HttpContext.RequestServices.GetService<ILoggerFactory>()?
                    .CreateLogger("RateLimiter")
                    .LogWarning("Rate limit exceeded for {ClientIp} on {Path}", context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown", context.HttpContext.Request.Path.Value);
                return ValueTask.CompletedTask;
            };

            // Its own budget per client IP and hour, so a bulk user cannot use up the per-minute budget meant for browsing.
            options.AddPolicy(BulkPolicy, httpContext => !settings.Enabled ? RateLimitPartition.GetNoLimiter("off") : RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.BulkPermitPerHour,
                    Window = TimeSpan.FromHours(1),
                    QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                    QueueLimit = 0,
                }));

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                !settings.Enabled || IsExempt(httpContext.Request.Path)
                    ? RateLimitPartition.GetNoLimiter("exempt")
                    : RateLimitPartition.GetFixedWindowLimiter(
                        partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        factory: _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = settings.PermitPerMinute,
                            Window = TimeSpan.FromMinutes(1),
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                            QueueLimit = 0,
                        }));
        });
    }

    /// <summary>
    /// Paths that are never limited: the health check (an uptime monitor polls it) and the Swagger UI's own assets. The
    /// generated <c>swagger.json</c> is still limited, because building it costs something.
    /// </summary>
    internal static bool IsExempt(PathString path)
    {
        var value = path.Value?.TrimEnd('/') ?? string.Empty;
        if (string.Equals(value, "/api/health", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return value.StartsWith("/api/swagger", StringComparison.OrdinalIgnoreCase) && !value.EndsWith(".json", StringComparison.OrdinalIgnoreCase);
    }
}

public class RateLimiterSettings
{
    /// <summary>
    /// Whether requests are limited at all. On in a Release build; off by default in a Debug build, so local tools
    /// that make thousands of calls are not refused. <c>RateLimiting:Enabled</c> overrides either.
    /// </summary>
#if DEBUG
    public bool Enabled { get; set; }
#else
    public bool Enabled { get; set; } = true;
#endif

    /// <summary>Requests allowed per client IP per minute.</summary>
    public int PermitPerMinute { get; set; } = 120;

    /// <summary>Requests allowed per client IP per hour in the <c>bulk</c> bucket (plan W-D5).</summary>
    public int BulkPermitPerHour { get; set; } = 10;
}
