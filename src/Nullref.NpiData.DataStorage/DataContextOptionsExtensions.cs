using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Nullref.NpiData.DataStorage;

/// <summary>
/// The single place the PostgreSQL provider is wired, so the API, the migration runner, the
/// design-time factory and the importer configure <see cref="DataContext"/> identically.
/// Snake-case naming and lazy-loading-off live in <see cref="DataContext.OnConfiguring"/>.
/// </summary>
public static class DataContextOptionsExtensions
{
    public const string MigrationsAssembly = "Nullref.NpiData.DataStorage.Migrations";

    public static DbContextOptionsBuilder UseNpiDataNpgsql(this DbContextOptionsBuilder builder, string connectionString, ILoggerFactory? loggerFactory = null)
    {
        builder.UseNpgsql(connectionString, x => x.MigrationsAssembly(MigrationsAssembly));
        if (loggerFactory is not null)
        {
            builder.AddInterceptors(new SlowQueryInterceptor(loggerFactory.CreateLogger<SlowQueryInterceptor>()));
        }
        return builder;
    }
}

/// <summary>
/// Logs any command that takes longer than <see cref="Threshold"/> at Warning, with its SQL.
/// </summary>
public sealed class SlowQueryInterceptor(ILogger<SlowQueryInterceptor> logger) : DbCommandInterceptor
{
    public static readonly TimeSpan Threshold = TimeSpan.FromSeconds(1);

    private readonly ILogger<SlowQueryInterceptor> _logger = logger;

    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        Check(command, eventData.Duration);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        Check(command, eventData.Duration);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override int NonQueryExecuted(DbCommand command, CommandExecutedEventData eventData, int result)
    {
        Check(command, eventData.Duration);
        return base.NonQueryExecuted(command, eventData, result);
    }

    public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        Check(command, eventData.Duration);
        return base.NonQueryExecutedAsync(command, eventData, result, cancellationToken);
    }

    public override object? ScalarExecuted(DbCommand command, CommandExecutedEventData eventData, object? result)
    {
        Check(command, eventData.Duration);
        return base.ScalarExecuted(command, eventData, result);
    }

    public override ValueTask<object?> ScalarExecutedAsync(DbCommand command, CommandExecutedEventData eventData, object? result, CancellationToken cancellationToken = default)
    {
        Check(command, eventData.Duration);
        return base.ScalarExecutedAsync(command, eventData, result, cancellationToken);
    }

    private void Check(DbCommand command, TimeSpan duration)
    {
        if (duration > Threshold)
        {
            _logger.LogWarning("Slow query ({ElapsedMilliseconds} ms): {CommandText}", (long)duration.TotalMilliseconds, command.CommandText);
        }
    }
}
