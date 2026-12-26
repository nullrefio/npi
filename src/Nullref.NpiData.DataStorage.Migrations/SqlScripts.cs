using System.Reflection;
using Npgsql;
using Serilog;

namespace Nullref.NpiData.DataStorage.Migrations;

/// <summary>
/// Runs the embedded <c>Scripts/Always/*.sql</c> files, in file-name order, after the EF migrations.
/// These hold what the model cannot express: the <c>pg_trgm</c> extension, trigram GIN indexes and the
/// importer's staging tables. Every script is idempotent, so the runner can run them on every deploy.
/// </summary>
public static class SqlScripts
{
    private const string AlwaysMarker = ".Scripts.Always.";

    /// <summary>PostgreSQL SqlState "duplicate object": a CREATE that found its object already there.</summary>
    private const string DuplicateObject = "42710";

    public static IReadOnlyList<string> AlwaysScriptNames(Assembly? assembly = null)
        => (assembly ?? typeof(SqlScripts).Assembly)
            .GetManifestResourceNames()
            .Where(x => x.Contains(AlwaysMarker, StringComparison.Ordinal) && x.EndsWith(".sql", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x, StringComparer.Ordinal)
            .ToList();

    public static async Task RunAlways(string connectionString)
    {
        var assembly = typeof(SqlScripts).Assembly;
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync();

        foreach (var name in AlwaysScriptNames(assembly))
        {
            await using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            var sql = await reader.ReadToEndAsync();

            await using var transaction = await connection.BeginTransactionAsync();
            try
            {
                await using var command = new NpgsqlCommand(sql, connection, transaction) { CommandTimeout = 0 }; // a script may build an index on millions of rows
                await command.ExecuteNonQueryAsync();
                await transaction.CommitAsync();
                Log.Information("Ran script {Script}", name[(name.IndexOf(AlwaysMarker, StringComparison.Ordinal) + AlwaysMarker.Length)..]);
            }
            catch (PostgresException ex) when (ex.SqlState == DuplicateObject)
            {
                await transaction.RollbackAsync();
                Log.Information("Script {Script} found its objects already in place", name);
            }
        }
    }
}
