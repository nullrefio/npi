namespace Nullref.NpiData.Import.Tests;

/// <summary>
/// A fact that needs a real PostgreSQL database, skipped unless <c>NPI_TEST_CONNECTION</c> is set to a connection
/// string for a database the migration runner has already built. The tests EMPTY the provider tables, so point
/// it at a scratch database, never a real one.
/// </summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public const string VariableName = "NPI_TEST_CONNECTION";

    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            Skip = $"Set {VariableName} to a migrated scratch PostgreSQL database to run this test.";
        }
    }

    public static string? ConnectionString => Environment.GetEnvironmentVariable(VariableName);
}
