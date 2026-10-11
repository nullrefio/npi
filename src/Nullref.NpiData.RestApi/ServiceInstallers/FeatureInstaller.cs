using System.Reflection;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.RestApi.ServiceInstallers;

/// <summary>Reads the <c>Features</c> section once at startup (every switch defaults to off).</summary>
public class FeatureInstaller : ServiceInstallerBase
{
    public override void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
    {
        services.AddSingleton(FeatureSettings.From(configuration));
    }
}
