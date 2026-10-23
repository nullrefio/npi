using Microsoft.Extensions.Logging;
using Npgsql;

namespace Nullref.NpiData.Import;

/// <summary>
/// The btree prefix indexes on <c>provider</c> for the name searches (<c>lower(col COLLATE "C") LIKE 'term%'</c>).
/// They are not built by the migrations until a full NPPES load has finished (see
/// <c>Scripts/Always/025_provider_prefix_indexes.sql</c>, which holds the same DDL), because maintaining five
/// randomly written indexes slows every batch of the first load down as the table grows. The load creates them
/// once it has read the whole file. Idempotent: an existing index is left alone.
/// </summary>
internal static class ProviderIndexes
{
    private static readonly string[] CreateSql =
    [
        """CREATE INDEX IF NOT EXISTS ix_provider_last_name_prefix ON public.provider (lower(last_name COLLATE "C") text_pattern_ops)""",
        """CREATE INDEX IF NOT EXISTS ix_provider_last_name_lc_npi ON public.provider (lower(last_name COLLATE "C"), npi)""",
        """CREATE INDEX IF NOT EXISTS ix_provider_first_name_prefix ON public.provider (lower(first_name COLLATE "C") text_pattern_ops)""",
        """CREATE INDEX IF NOT EXISTS ix_provider_organization_name_prefix ON public.provider (lower(organization_name COLLATE "C") text_pattern_ops)""",
        """CREATE INDEX IF NOT EXISTS ix_provider_other_last_name_prefix ON public.provider (lower(other_last_name COLLATE "C") text_pattern_ops)""",
        """CREATE INDEX IF NOT EXISTS ix_provider_other_first_name_prefix ON public.provider (lower(other_first_name COLLATE "C") text_pattern_ops)""",
    ];

    public static async Task Ensure(NpgsqlConnection connection, ILogger logger, CancellationToken cancellationToken)
    {
        await Execute(connection, "SET maintenance_work_mem = '1GB'", cancellationToken);
        try
        {
            foreach (var sql in CreateSql)
            {
                await Execute(connection, sql, cancellationToken);
            }
        }
        finally
        {
            await Execute(connection, "RESET maintenance_work_mem", CancellationToken.None);
        }

        logger.LogInformation("Provider name prefix indexes are in place");
    }

    private static async Task Execute(NpgsqlConnection connection, string sql, CancellationToken cancellationToken)
    {
        await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = ImportDb.CommandTimeoutSeconds };
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}
