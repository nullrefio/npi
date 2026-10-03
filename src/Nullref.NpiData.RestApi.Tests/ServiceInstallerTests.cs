using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nullref.Common.Caching;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;
using Nullref.NpiData.RestApi.ServiceInstallers;

namespace Nullref.NpiData.RestApi.Tests;

/// <summary>
/// Smoke test for <see cref="Startup.ConfigureServices"/>: catches a broken or missing DI registration without
/// spinning up an HTTP host (the controller ITs cover the end-to-end path).
/// </summary>
public class ServiceInstallerTests
{
    private static ServiceCollection Build(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(configuration);
        new Startup(configuration, Mock.Of<IWebHostEnvironment>()).ConfigureServices(services);
        return services;
    }

    [Fact]
    public void ConfigureServices_RegistersTheServicesAndMediator()
    {
        var services = Build(new() { ["ConnectionStrings:Default"] = "Host=unused;Database=unused" });

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var scoped = scope.ServiceProvider;

        Assert.NotNull(scoped.GetRequiredService<DataContext>());
        Assert.NotNull(scoped.GetRequiredService<IProviderService>());
        Assert.NotNull(scoped.GetRequiredService<ITaxonomyService>());
        Assert.NotNull(scoped.GetRequiredService<IImportRunService>());
        Assert.NotNull(scoped.GetRequiredService<ICacheProvider>());
        Assert.NotNull(scoped.GetRequiredService<MediatR.IMediator>());
    }

    [Fact]
    public void ConfigureServices_NoConnectionString_FailsAtStartupNamingTheKey()
    {
        var ex = Assert.ThrowsAny<Exception>(() => Build(new() { ["ConnectionStrings:Default"] = "" }));

        Assert.Contains("ConnectionStrings:Default", ex.Message);
    }

    [Fact]
    public async Task ConfigureServices_NoAuthenticationSchemeIsConfigured()
    {
        var services = Build(new() { ["ConnectionStrings:Default"] = "Host=unused;Database=unused" });

        using var provider = services.BuildServiceProvider();
        var schemes = provider.GetService<Microsoft.AspNetCore.Authentication.IAuthenticationSchemeProvider>();

        // MVC registers the authentication abstractions; the point is that no scheme (JWT, cookie, ...) is behind them.
        Assert.True(schemes is null || !(await schemes.GetAllSchemesAsync()).Any());
    }

    [Fact]
    public void RateLimiterSettings_NothingConfigured_Allows120ARequestsAMinute()
    {
        Assert.Equal(120, new RateLimiterSettings().PermitPerMinute);
    }
}
