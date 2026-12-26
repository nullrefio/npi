using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Services;
namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// Base class for every Services.Core test: a fresh in-memory <see cref="DataContext"/> per test, seeded by
/// <see cref="MockDataSeeder.Seed"/> (the 25 fixed providers described in <see cref="MockNpis"/>), and
/// <see cref="GetService{T}"/> to build a service on it. There is no <c>SignInAs</c>: the API is open, so there
/// is no caller. Caching is off (<see cref="NoCacheProvider"/>) so tests never see each other's counts.
/// </summary>
public abstract class TestBase : IDisposable
{
    protected readonly ITestOutputHelper _outputHelper;
    protected readonly DataContext context;
    protected readonly IServiceConfiguration serviceConfiguration;
    protected readonly UserContextModel userContext = new();
    protected readonly IDateService dateService = new DateService();

    private bool _disposed;

    protected TestBase(ITestOutputHelper outputHelper)
    {
        _outputHelper = outputHelper;

        var options = new DbContextOptionsBuilder<DataContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .EnableSensitiveDataLogging()
            .ConfigureWarnings(warnings => warnings.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            .Options;

        context = new DataContext(new ContextStartup("test-user"), options);
        context.Database.EnsureCreated();

        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        serviceConfiguration = new ServiceConfiguration(context, NullLoggerFactory.Instance, userContext, new NoCacheProvider(), dateService);
    }

    /// <summary>Builds the service under test with the shared configuration as the first constructor argument.</summary>
    protected T GetService<T>(params object[] ctorArgs) where T : ServiceBase
        => (T)Activator.CreateInstance(typeof(T), new object[] { serviceConfiguration }.Concat(ctorArgs).ToArray())!;

    /// <summary>The provider service with its real taxonomy service.</summary>
    protected ProviderService ProviderService() => GetService<ProviderService>(GetService<TaxonomyService>(), Geolocation, GetService<AreaService>(), GetService<FeeScheduleService>(), new FeatureSettings());

    /// <summary>The fake gateway the provider service resolves ZIP codes through; tests set what it answers.</summary>
    protected FakeZipGeolocation Geolocation { get; } = new();

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed) return;
        if (disposing)
        {
            context.Database.EnsureDeleted();
            context.Dispose();
        }
        _disposed = true;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }
}
