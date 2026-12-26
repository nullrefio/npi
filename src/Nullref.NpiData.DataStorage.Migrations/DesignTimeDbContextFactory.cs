using Microsoft.EntityFrameworkCore.Design;

namespace Nullref.NpiData.DataStorage.Migrations;

/// <summary>
/// Design-time factory used by <c>dotnet ef</c> to build a DataContext against PostgreSQL. Set the
/// connection string through the POSTGRES_CONNECTION_STRING environment variable.
///
/// Usage from <c>src/</c>:
///   $env:POSTGRES_CONNECTION_STRING = "Host=localhost;Database=npidata;Username=postgres;Password=postgres"
///   dotnet ef migrations add InitialCreate --project Nullref.NpiData.DataStorage.Migrations
/// </summary>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<DataContext>
{
    public DataContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING")
            ?? "Host=localhost;Database=npidata;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<DataContext>()
            .UseNpiDataNpgsql(connectionString)
            .Options;

        return new DataContext(new ContextStartup(null), options);
    }
}
