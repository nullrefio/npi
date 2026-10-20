using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Nullref.NpiData.Import;

/// <summary>
/// The one command timeout for everything the importer sends to the database: 10 minutes. It is written into the
/// connection string at startup (<see cref="WithCommandTimeout"/>), so Npgsql and EF Core commands that set no timeout
/// of their own get it too, and every explicit timeout in this project uses <see cref="CommandTimeoutSeconds"/>.
/// Before this, the connection string's default (30 seconds) applied to any command that did not set its own, which
/// cancelled the NPPES taxonomy insert of a changed batch ("Exception while reading from stream").
/// </summary>
internal static class ImportDb
{
    public const int CommandTimeoutSeconds = 600;

    /// <summary>The same configuration with <c>ConnectionStrings:Default</c> carrying <c>Command Timeout=600</c>.</summary>
    public static IConfiguration WithCommandTimeout(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return configuration;
        }

        var builder = new NpgsqlConnectionStringBuilder(connectionString) { CommandTimeout = CommandTimeoutSeconds };
        return new ConfigurationBuilder()
            .AddConfiguration(configuration)
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = builder.ConnectionString })
            .Build();
    }
}
