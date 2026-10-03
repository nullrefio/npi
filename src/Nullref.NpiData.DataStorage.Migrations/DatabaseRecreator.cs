using Npgsql;
using Serilog;

namespace Nullref.NpiData.DataStorage.Migrations;

/// <summary>
/// Drops and recreates the target database, for <c>rebuild-db.bat</c> (<c>--Recreate=true</c>).
/// DESTRUCTIVE, so it refuses any host other than the local machine unless <c>--AllowRemote=true</c> is also given.
/// </summary>
public static class DatabaseRecreator
{
    public static bool IsLocalHost(string? host)
        => string.IsNullOrWhiteSpace(host)
           || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
           || host == "127.0.0.1"
           || host == "::1"
           || host.StartsWith('/');   // a unix socket directory

    public static async Task Recreate(string connectionString, bool allowRemote)
    {
        var builder = new NpgsqlConnectionStringBuilder(connectionString);
        var database = builder.Database;
        if (string.IsNullOrWhiteSpace(database))
        {
            throw new InvalidOperationException("The connection string has no Database to recreate.");
        }

        if (!allowRemote && !IsLocalHost(builder.Host))
        {
            throw new InvalidOperationException($"Refusing to drop database '{database}' on non-local host '{builder.Host}'. Pass --AllowRemote=true to override.");
        }

        builder.Database = "postgres";
        await using var connection = new NpgsqlConnection(builder.ConnectionString);
        await connection.OpenAsync();

        var quoted = "\"" + database.Replace("\"", "\"\"") + "\"";
        Log.Warning("Dropping and recreating database {Database} on {Host}", database, builder.Host);
        await using (var drop = new NpgsqlCommand($"DROP DATABASE IF EXISTS {quoted} WITH (FORCE)", connection))
        {
            await drop.ExecuteNonQueryAsync();
        }

        await using (var create = new NpgsqlCommand($"CREATE DATABASE {quoted}", connection))
        {
            await create.ExecuteNonQueryAsync();
        }
    }
}
