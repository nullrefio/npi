using Microsoft.Extensions.Configuration;

namespace Nullref.NpiData.RestApi.Tests;

/// <summary>
/// <c>deploy/docker-compose.yml</c> quiets the Console sink with <c>Serilog__WriteTo__0__Args__restrictedToMinimumLevel</c>, so request
/// logs (which carry the client IP) live only in the 30-day file sink. That override is by array position: this test fails if the order changes.
/// </summary>
public class LogSinkConfigTests
{
    private static IConfigurationRoot Read() => new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.json"), optional: false)
        .Build();

    [Fact]
    public void Sink0_IsTheConsoleAndSink1_IsTheThirtyDayFile()
    {
        var configuration = Read();

        Assert.Equal("Console", configuration["Serilog:WriteTo:0:Name"]);
        Assert.Equal("File", configuration["Serilog:WriteTo:1:Name"]);
        Assert.Equal("30", configuration["Serilog:WriteTo:1:Args:retainedFileCountLimit"]);
        Assert.Equal("Day", configuration["Serilog:WriteTo:1:Args:rollingInterval"]);
    }

    [Fact]
    public void ComposeFile_QuietsSinkZero()
    {
        var compose = File.ReadAllText(Path.Combine(FindRepoRoot(), "deploy", "docker-compose.yml"));

        Assert.Contains("Serilog__WriteTo__0__Args__restrictedToMinimumLevel: Warning", compose);
    }

    private static string FindRepoRoot()
    {
        var dir = Environment.GetEnvironmentVariable("NPI_SRC_DIR") is { Length: > 0 } src ? new DirectoryInfo(src) : new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "deploy", "docker-compose.yml")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("deploy/docker-compose.yml not found above the test output.");
    }
}
