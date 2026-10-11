using System.Reflection;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.RestApi.ServiceInstallers;

/// <summary>Reads the <c>Site</c> section once at startup (the host the sitemap uses).</summary>
public class SiteInstaller : ServiceInstallerBase
{
    public override void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
    {
        services.AddSingleton(SiteSettings.From(configuration));
    }
}
