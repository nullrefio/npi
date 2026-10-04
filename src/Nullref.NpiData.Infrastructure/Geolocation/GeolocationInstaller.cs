using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nullref.Geolocation.ApiGateway.ApiClient;

namespace Nullref.NpiData.Infrastructure.Geolocation;

/// <summary>Registers the geolocation client and <see cref="IZipGeolocationService"/>. The client package has no DI helper.</summary>
public static class GeolocationRegistration
{
    public static IServiceCollection AddZipGeolocation(this IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("Geolocation").Get<GeolocationSettings>() ?? new GeolocationSettings();
        services.AddSingleton(settings);
        services.AddHttpClient(nameof(ZipGeolocationService), c => c.Timeout = TimeSpan.FromSeconds(Math.Max(1, settings.TimeoutSeconds)));
        services.AddScoped<IZipGeolocationService>(sp =>
        {
            ILocationClient? client = string.IsNullOrWhiteSpace(settings.BaseUrl)
                ? null
                : new LocationClient(settings.BaseUrl, sp.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(ZipGeolocationService)));
            return new ZipGeolocationService(client, settings, sp.GetRequiredService<ILogger<ZipGeolocationService>>());
        });
        return services;
    }
}

public class GeolocationInstaller : ServiceInstallerBase
{
    public override void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
        => services.AddZipGeolocation(configuration);
}
