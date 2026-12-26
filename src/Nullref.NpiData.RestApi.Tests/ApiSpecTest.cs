using System.Diagnostics;
using Nullref.Common.SwaggerGeneration;

namespace Nullref.NpiData.RestApi.Tests;

/// <summary>
/// Keeps <c>Nullref.NpiData.Website/openapi.json</c>, the committed API contract the website's
/// <c>api-schema.d.ts</c> (and the ApiClient) are built from, equal to what the API actually serves.
/// <list type="bullet">
/// <item><b>Debug</b>: a changed contract is written over <c>openapi.json</c> and <c>npm run generate:test</c>
/// regenerates <c>src/lib/api-schema.d.ts</c> and <c>Nullref.NpiData.ApiClient/model.g.cs</c> (when the website project has a <c>package.json</c>). Commit both.</item>
/// <item><b>Release</b> (CI): a changed contract fails the test, because the committed file is stale.</item>
/// </list>
/// </summary>
public class ApiSpecTest : IClassFixture<CustomWebApplicationFactory>
{
    private const string WebsiteProjectFolder = "Nullref.NpiData.Website";
    private const string SwaggerFileName = "openapi.json";

    private readonly HttpClient _client;
    private readonly ITestOutputHelper _outputHelper;

    public ApiSpecTest(CustomWebApplicationFactory factory, ITestOutputHelper outputHelper)
    {
        _client = factory.CreateClient();
        _outputHelper = outputHelper;
    }

    [Fact]
    public async Task OutputApi_CommittedContract_MatchesTheRunningApi()
    {
        // Arrange
        var websiteFolder = Path.Combine(GetSolutionDirectory(), WebsiteProjectFolder);
        Directory.CreateDirectory(websiteFolder);
        var config = new JsonGeneratorConfiguration
        {
            Client = _client,
            SwaggerFile = Path.Combine(websiteFolder, SwaggerFileName),
            SwaggerUrl = "api/swagger/v1/swagger.json",
        };

        // Act
        var result = await new JsonGenerator().Generate(config);

        // The C# client (Nullref.NpiData.ApiClient) is generated from the same committed contract.
        var clientFile = Path.Combine(GetSolutionDirectory(), "Nullref.NpiData.ApiClient", "model.g.cs");
        await new ClientGenerator().Generate(new ClientConfig
        {
            DefaultNamespace = "Nullref.NpiData.ApiClient",
            SwaggerFile = config.SwaggerFile,
            GeneratedFile = clientFile,
        });
        Assert.True(File.Exists(clientFile));

        // Assert
#if DEBUG
        if (result.WasOverwrite)
        {
            _outputHelper.WriteLine($"{SwaggerFileName} was out of date and has been regenerated.");
            GenerateTypescriptApi(websiteFolder);
        }
#else
        Assert.False(result.WasOverwrite, $"{SwaggerFileName} is not up to date. Run the tests in Debug and commit the regenerated contract.");
#endif
    }

    [Fact]
    public async Task Swagger_Document_IsServedAndDocumentsRateLimiting()
    {
        // Act
        var response = await _client.GetAsync("api/swagger/v1/swagger.json");
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/api/v1/provider", body);
        Assert.Contains("\"429\"", body);
    }

    [Fact]
    public async Task SwaggerUi_LinksToNullrefInNewTab()
    {
        // Act
        var response = await _client.GetAsync("api/swagger/index.html");
        var body = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("https://nullref.io", body);
        Assert.Contains("link.target = '_blank'", body);
        Assert.Contains("link.rel = 'noopener noreferrer'", body);
    }

    private void GenerateTypescriptApi(string websiteFolder)
    {
        if (!File.Exists(Path.Combine(websiteFolder, "package.json")))
        {
            _outputHelper.WriteLine("The website has no package.json yet, so api-schema.d.ts was not generated.");
            return;
        }

        var info = OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", "/c npm run generate:test")
            : new ProcessStartInfo("npm", "run generate:test");
        info.WorkingDirectory = websiteFolder;
        info.UseShellExecute = false;
        try
        {
            using var process = Process.Start(info);
            if (process is null || !process.WaitForExit(60_000))
                _outputHelper.WriteLine("npm run generate:test did not finish; run it by hand.");
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            _outputHelper.WriteLine($"npm is not available ({ex.Message}); run 'npm run generate:test' in {websiteFolder} by hand.");
        }
    }

    /// <summary>Walks up from the test output folder to <c>src</c>.</summary>
    private static string GetSolutionDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !string.Equals(directory.Name, "src", StringComparison.Ordinal))
        {
            directory = directory.Parent;
        }

        // Linux builds put their output outside the repo (ArtifactsPath); fall back to the source tree via an env var.
        if (directory is null && Environment.GetEnvironmentVariable("NPI_SRC_DIR") is { Length: > 0 } fromEnv)
            return fromEnv;

        Assert.NotNull(directory);
        return directory!.FullName;
    }
}
