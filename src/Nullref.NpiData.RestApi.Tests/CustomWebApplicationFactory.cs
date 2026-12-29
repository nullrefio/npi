using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.Infrastructure.Geolocation;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.RestApi.Tests;

/// <summary>
/// Boots the real <see cref="Startup"/>/<see cref="Program"/> pipeline against an isolated in-memory
/// <see cref="DataContext"/> (unique per factory instance, so each IT class, one factory per class via
/// <c>IClassFixture</c>, gets its own seeded data). The seed is the 25 fixed providers of <see cref="MockDataSeeder"/>;
/// the host itself never seeds. Every request runs with <b>no credentials at all</b>: the API is open.
/// </summary>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = Guid.NewGuid().ToString();

    /// <summary>The geolocation gateway every request resolves ZIP codes through (a fake: no test calls the network). Tests set what it answers.</summary>
    public FakeZipGeolocation Geolocation { get; } = new();

    /// <summary>Very high by default (every TestServer request shares one remote IP); the rate-limit test lowers it.</summary>
    protected virtual int PermitPerMinute => 100_000;

    /// <summary>Very high by default; the bulk-bucket test lowers it.</summary>
    protected virtual int BulkPermitPerHour => 100_000;

    /// <summary>Off by default, as in production; the bulk verify tests turn it on.</summary>
    protected virtual bool BulkVerifyEnabled => false;

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);
        using (var scope = host.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<DataContext>();
            MockDataSeeder.Seed(context);
        }
        return host;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        // UseSetting values reach Main as command-line arguments, which StandardConfig reads, so they win over any
        // local appsettings.development.json and exist before Startup.ConfigureServices reads them.
        // Startup requires a connection string; the services below replace the Npgsql registration with in-memory.
        builder.UseSetting("ConnectionStrings:Default", "Host=unused;Database=unused");
        builder.UseSetting("RateLimiting:Enabled", "true");
        builder.UseSetting("RateLimiting:PermitPerMinute", PermitPerMinute.ToString());
        builder.UseSetting("RateLimiting:BulkPermitPerHour", BulkPermitPerHour.ToString());
        builder.UseSetting("Features:BulkVerify", BulkVerifyEnabled ? "true" : "false");
        builder.UseSetting("Ops:StaleCheckMinutes", "0");

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<DataContext>>();
            services.RemoveAll<DbContextOptions<DataContext>>();
            services.AddDbContext<DataContext>(options => options.UseInMemoryDatabase(_databaseName));
            services.RemoveAll<IZipGeolocationService>();
            services.AddSingleton<IZipGeolocationService>(Geolocation);
        });
    }
}

/// <summary>A host with a tiny <c>bulk</c> bucket and a normal browsing limit, to prove the two are limited apart.</summary>
public class BulkLimitedWebApplicationFactory : CustomWebApplicationFactory
{
    public const int BulkPermits = 2;

    protected override int BulkPermitPerHour => BulkPermits;

    protected override bool BulkVerifyEnabled => true;
}

/// <summary>A host with the bulk verify release switch on.</summary>
public class BulkVerifyWebApplicationFactory : CustomWebApplicationFactory
{
    protected override bool BulkVerifyEnabled => true;
}

/// <summary>A host that allows only a few requests a minute, to prove the limiter answers 429.</summary>
public class RateLimitedWebApplicationFactory : CustomWebApplicationFactory
{
    public const int Permits = 3;

    protected override int PermitPerMinute => Permits;
}

/// <summary>A gateway that answers from a dictionary (a ZIP it has no entry for is "not found") or reports itself down.</summary>
public sealed class FakeZipGeolocation : IZipGeolocationService
{
    public Dictionary<string, ZipLocation> Answers { get; } = new();

    public bool Down { get; set; }

    public Task<IReadOnlyList<ZipLocation>> Resolve(IReadOnlyCollection<string> zip5s, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<ZipLocation> result = zip5s.Select(z => Down
            ? new ZipLocation(z, ZipLookupOutcome.Unavailable, Error: "down")
            : Answers.TryGetValue(z, out var a) ? a : new ZipLocation(z, ZipLookupOutcome.NotFound)).ToList();
        return Task.FromResult(result);
    }
}
