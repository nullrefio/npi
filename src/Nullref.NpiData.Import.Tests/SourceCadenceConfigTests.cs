using System.Runtime.CompilerServices;
using Microsoft.Extensions.Configuration;
using Nullref.NpiData.DataStorage.Ops;

namespace Nullref.NpiData.Import.Tests;

/// <summary>
/// The checked-in <c>SourceCadence</c> settings: every source has a cadence (or an explicit <c>off</c>), so a new source cannot be left unmonitored by forgetting
/// the setting, and the API host and the importer agree.
/// </summary>
public class SourceCadenceConfigTests
{
    private static string SrcFolder([CallerFilePath] string path = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ".."));

    private static Dictionary<string, string> Read(string project)
    {
        var configuration = new ConfigurationBuilder().AddJsonFile(Path.Combine(SrcFolder(), project, "appsettings.json")).Build();
        return configuration.GetSection(SourceCadenceSettings.SectionName).Get<Dictionary<string, string>>() ?? [];
    }

    [Theory]
    [InlineData("Nullref.NpiData.RestApi")]
    [InlineData("Nullref.NpiData.Import")]
    public void AppSettings_SourceCadence_ParsesAndNamesEverySource(string project)
    {
        var raw = Read(project);

        var settings = SourceCadenceSettings.Parse(raw);   // throws by name when a source name or a cadence cannot be read

        var missing = Enum.GetValues<ImportFileKindConstants>()
            .Where(x => x != ImportFileKindConstants.Unknown && !raw.Keys.Contains(x.ToString(), StringComparer.OrdinalIgnoreCase))
            .ToList();
        Assert.Empty(missing);
        Assert.NotEmpty(settings.Cadences);
    }

    [Fact]
    public void AppSettings_SourceCadence_ApiAndImporterAgree()
        => Assert.Equal(Read("Nullref.NpiData.RestApi").OrderBy(x => x.Key), Read("Nullref.NpiData.Import").OrderBy(x => x.Key));
}
