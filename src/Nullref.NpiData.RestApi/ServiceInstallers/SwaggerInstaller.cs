using System.Reflection;
using Nullref.Common.SwaggerConfiguration;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.RestApi.ServiceInstallers;

public class SwaggerInstaller : ServiceInstallerBase
{
    public override void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
    {
        services.AddApiVersioning();
        services.AddVersionedApiExplorer(
            options =>
            {
                // add the versioned api explorer, which also adds IApiVersionDescriptionProvider service
                // note: the specified format code will format the version as "'v'major[.minor][-status]"
                options.GroupNameFormat = "'v'VVV";

                // note: this option is only necessary when versioning by url segment.
                options.SubstituteApiVersionInUrl = true;
            });

        services.Configure(new SwaggerInfo
        {
            Company = "Nullref",
            Title = "NPI Registry Lookup API",
            Description = "Open REST API over the public CMS NPPES provider registry: look up an NPI or search providers by name, location, specialty and licence. No authentication; requests are rate limited per IP.",
            AllowAuthorization = false,
            ApiVersion = "v1",
            AppVersion = AppVersionInfo.AssemblyInfoVersion,
            EnableAnnotationsForInheritance = true,
            EnableAnnotationsForPolymorphism = true,
            ForceDateTimeOffsetToUtc = true,
        });
    }

    internal static class AppVersionInfo
    {
        public static string AssemblyInfoVersion =>
            GetAssemblyAttribute<AssemblyInformationalVersionAttribute>()
            .InformationalVersion?.Split('+').First() ?? "0";

        private static T GetAssemblyAttribute<T>() where T : Attribute =>
            typeof(AppVersionInfo).Assembly.GetCustomAttribute<T>().ThrowIfArgumentNull();
    }
}
