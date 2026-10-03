using Nullref.NpiData.DataStorage;
using Nullref.NpiData.Domain.Types;
using Nullref.NpiData.Infrastructure;

namespace Nullref.NpiData.RestApi.ValidatorTests;

/// <summary>
/// The assemblies and types the convention tests scan: every production assembly of the platform.
/// </summary>
public abstract class ValidationBase
{
    protected static readonly Assembly[] Assemblies =
    [
        typeof(DatabaseConstantValues).Assembly,   // Domain.Types
        typeof(StandardConfigExtensions).Assembly, // Infrastructure
        typeof(DataContext).Assembly,              // DataStorage
        typeof(ServiceBase).Assembly,              // Services.Core
        typeof(Startup).Assembly,                  // WebsiteApi
    ];

    protected static IEnumerable<Type> AllTypes => Assemblies.SelectMany(x => x.GetTypes());

    protected static IEnumerable<Type> Controllers => AllTypes
        .Where(x => typeof(AppControllerBase).IsAssignableFrom(x) && !x.IsAbstract);

    protected static IEnumerable<MethodInfo> Actions => Controllers
        .SelectMany(x => x.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly))
        .Where(x => x.GetCustomAttributes<HttpMethodAttribute>().Any());

    /// <summary>Every API model: the types that implement <see cref="IModel"/>.</summary>
    protected static IEnumerable<Type> Models => AllTypes
        .Where(x => typeof(IModel).IsAssignableFrom(x) && !x.IsInterface && !x.IsAbstract && !x.IsGenericTypeDefinition)
        .Where(x => x.Assembly != typeof(IModel).Assembly);

    protected static IEnumerable<Type> Services => AllTypes
        .Where(x => typeof(ServiceBase).IsAssignableFrom(x) && !x.IsAbstract);

    protected static string Name(MethodInfo m) => $"{m.DeclaringType!.Name}.{m.Name}";

    protected static string Name(PropertyInfo p) => $"{p.DeclaringType!.Name}.{p.Name}";

    protected static void AssertNone(IEnumerable<string> errors, string because)
    {
        var list = errors.Distinct().OrderBy(x => x).ToList();
        if (list.Count > 0)
        {
            Assert.Fail($"{because} ({list.Count}):{Environment.NewLine}{string.Join(Environment.NewLine, list)}");
        }
    }
}
