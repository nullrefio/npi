using System.Reflection;
using MediatR;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.RestApi.ServiceInstallers;

/// <summary>
/// Registers MediatR and every <c>IRequestHandler</c> in the discovered assemblies — in practice
/// the handlers <c>Nullref.Analyzers.CommandQueryGenerator</c> emits into Services.Core for each
/// <c>[QueryMethod]</c>/<c>[CommandMethod]</c>. A handler in an assembly nobody
/// <c>.Include&lt;&gt;</c>s in <c>Startup</c> is silently missing.
/// </summary>
public class MediatRInstaller : ServiceInstallerBase
{
    public override void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
        => services.AddMediatR(assemblies);
}
