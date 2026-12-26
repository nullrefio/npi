using System.Reflection;
using Nullref.NpiData.Infrastructure;
using Nullref.NpiData.Infrastructure.Ops;
using Nullref.NpiData.RestApi.HostedServices;

namespace Nullref.NpiData.RestApi.ServiceInstallers;

/// <summary>The operator alert channel (<c>Ops:WebhookUrl</c>, log only when empty) and the stale-source check that uses it.</summary>
public class OpsInstaller : ServiceInstallerBase
{
    public override void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
    {
        services.AddSingleton<IOpsNotifier>(sp => OpsNotifier.Create(configuration, sp.GetRequiredService<ILoggerFactory>().CreateLogger("Ops")));
        services.AddHostedService<StaleSourceAlertService>();
    }
}
