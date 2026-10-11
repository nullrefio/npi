using System.Reflection;
using Nullref.NpiData.DataStorage.Ops;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.RestApi.ServiceInstallers;

/// <summary>Reads <c>SourceCadence</c> once at startup (a bad entry fails the host, by name) for the health check.</summary>
public class SourceCadenceInstaller : ServiceInstallerBase
{
    public override void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
    {
        services.AddSingleton(SourceCadenceSettings.From(configuration));
    }
}
