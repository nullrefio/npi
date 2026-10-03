using Microsoft.Extensions.Logging;

namespace Nullref.NpiData.DataStorage.Services.Core;

public interface IServiceConfiguration
{
    DataContext Context { get; }
    ILoggerFactory LoggerFactory { get; }
    IUserContextService UserContextService { get; }
    ICacheProvider LocalCache { get; }
    IDateService DateService { get; }
}

[ScopedLifetime]
public class ServiceConfiguration : IServiceConfiguration
{
    private readonly DataContext _context;
    private readonly ILoggerFactory _loggerFactory;
    private readonly IUserContextService _userContextService;
    private readonly ICacheProvider _localCache;
    private readonly IDateService _dateService;

    public ServiceConfiguration(
        DataContext context,
        ILoggerFactory loggerFactory,
        IUserContextService userContextService,
        ICacheProvider localCache,
        IDateService dateService)
    {
        _context = context;
        _loggerFactory = loggerFactory;
        _userContextService = userContextService;
        _localCache = localCache;
        _dateService = dateService;
    }

    public DataContext Context => _context;
    public IUserContextService UserContextService => _userContextService;
    public ICacheProvider LocalCache => _localCache;
    public IDateService DateService => _dateService;
    public ILoggerFactory LoggerFactory => _loggerFactory;
}

/// <summary>
/// The base every feature service derives from.
/// </summary>
/// <remarks>
/// The API is open: there is no calling account. <see cref="UserContextService"/> is always anonymous and
/// exists only because it carries the request's <c>TrackingId</c> into the log scope, so a log line can be
/// tied back to one request. Nothing in this layer may make a decision from who the caller is.
/// </remarks>
public abstract class ServiceBase : DatabaseService
{
    protected readonly IServiceConfiguration _serviceConfiguration;
    protected ICacheProvider _localCache => _serviceConfiguration.LocalCache;

    /// <summary>The current time (UTC). Use this, never <see cref="DateTime.UtcNow"/>, so tests can pin it.</summary>
    protected IDateService _dateService => _serviceConfiguration.DateService;

    protected ServiceBase(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration.Context, serviceConfiguration.LoggerFactory, serviceConfiguration.UserContextService)
    {
        _serviceConfiguration = serviceConfiguration.ThrowIfArgumentNull();
    }
}

public abstract class DatabaseService : LoggerContainer
{
    protected readonly IUserContextService _userContextService;
    protected readonly DataContext _context;
    private readonly DisposableCollector _collector = new();

    protected DatabaseService(DataContext context, ILoggerFactory loggerFactory, IUserContextService userContextService)
        : base(loggerFactory)
    {
        _context = context.ThrowIfArgumentNull();
        _userContextService = userContextService.ThrowIfArgumentNull();
        _collector.Add(_logger.WithScope(new
        {
            userContextService.ScopeId,
            userContextService.TrackingId,
        }));
    }

    public IUserContextService UserContextService => _userContextService;

    protected override void Dispose(bool disposing)
    {
        (_collector as IDisposable).Dispose();
        base.Dispose(disposing);
    }
}

/// <summary>The request's tracking context. Always anonymous in this API (see <see cref="ServiceBase"/>).</summary>
[ScopedLifetime]
public class UserContextModel : BaseUserContextService
{
    public override bool HasUserValue => UserId != Guid.Empty;
}
