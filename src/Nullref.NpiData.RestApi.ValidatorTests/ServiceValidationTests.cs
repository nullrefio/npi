using Microsoft.EntityFrameworkCore;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.RestApi.ServiceInstallers;

namespace Nullref.NpiData.RestApi.ValidatorTests;

/// <summary>
/// Service-layer and DI conventions (standards §8, §13).
/// </summary>
public class ServiceValidationTests : ValidationBase
{
    [Fact]
    public void Services_HaveScopedLifetime()
        => AssertNone(
            Services.Where(t => t.GetCustomAttribute<ScopedLifetimeAttribute>() is null).Select(t => t.Name),
            "Services need [ScopedLifetime]");

    [Fact]
    public void Services_DoNotReinjectWhatServiceConfigurationProvides()
    {
        var provided = typeof(IServiceConfiguration).GetProperties().Select(p => p.PropertyType).ToHashSet();
        AssertNone(
            Services.SelectMany(t => t.GetConstructors())
                .SelectMany(c => c.GetParameters().Select(p => (c, p)))
                .Where(x => provided.Contains(x.p.ParameterType))
                .Select(x => $"{x.c.DeclaringType!.Name}({x.p.ParameterType.Name})"),
            "IServiceConfiguration already provides these");
    }

    [Fact]
    public void Services_TakeServiceConfigurationFirst()
        => AssertNone(
            Services.SelectMany(t => t.GetConstructors())
                .Where(c => c.GetParameters().FirstOrDefault()?.ParameterType != typeof(IServiceConfiguration))
                .Select(c => c.DeclaringType!.Name),
            "IServiceConfiguration must be the first constructor argument");

    [Fact]
    public void Services_MethodNamesAreNotVerbose()
    {
        var errors = new List<string>();
        foreach (var type in AllTypes.Where(t => t.GetCustomAttribute<ScopedLifetimeAttribute>() is not null && t.Name.EndsWith("Service", StringComparison.Ordinal)))
        {
            var noun = type.Name[..^"Service".Length];
            foreach (var method in type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.DeclaredOnly).Where(m => !m.IsSpecialName))
            {
                if (method.Name.EndsWith("Async", StringComparison.Ordinal))
                    errors.Add($"{type.Name}.{method.Name}: no Async suffix");
                if (new[] { "Get", "Update", "Delete", "Create" }.Any(p => method.Name.Contains(p + noun, StringComparison.Ordinal)))
                    errors.Add($"{type.Name}.{method.Name}: remove '{noun}' from the name");
            }
        }
        AssertNone(errors, "Service method names");
    }

    [Fact]
    public void ServiceInstallers_HaveOnlyAParameterlessConstructor()
        => AssertNone(
            AllTypes.Where(t => typeof(IServiceInstaller).IsAssignableFrom(t) && !t.IsAbstract)
                .Where(t => t.GetConstructors().Any(c => c.GetParameters().Length > 0) || t.GetConstructor(Type.EmptyTypes) is null)
                .Select(t => t.Name),
            "Installers are created by reflection");

    [Fact]
    public void Installers_AreDiscoverable()
        => Assert.Contains(typeof(MediatRInstaller), AllTypes);

    [Fact]
    public void DataContext_ModelBuilds()
    {
        // ContextBase enforces [MaxLength]/[MaxLengthUnbounded] on every string and [Required] on
        // every non-nullable value type the first time a model is built, so building it is the test.
        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        using var context = new DataContext(new Nullref.EFCore.Extensions.ContextStartup(null), options);
        Assert.NotEmpty(context.Model.GetEntityTypes());
    }
}
