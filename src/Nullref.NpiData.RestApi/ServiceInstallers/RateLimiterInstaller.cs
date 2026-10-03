using System.Reflection;
using System.Threading.RateLimiting;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.RestApi.ServiceInstallers;

/// <summary>
/// The abuse protection that stands in for authentication: one fixed window per client IP, configured by
/// <c>RateLimiting:PermitPerMinute</c>. Over the limit the response is 429. Behind a reverse proxy, enable
/// <c>ForwardedHeaders:Enabled</c> so the partition is the real client and not the proxy.
/// </summary>
public class RateLimiterInstaller : ServiceInstallerBase
{
    public override void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
    {
        var settings = configuration.GetSection("RateLimiting").Get<RateLimiterSettings>() ?? new RateLimiterSettings();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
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
}

public class RateLimiterSettings
{
    /// <summary>Requests allowed per client IP per minute.</summary>
    public int PermitPerMinute { get; set; } = 120;
}
