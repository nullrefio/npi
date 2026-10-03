using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;

namespace Nullref.NpiData.Import.Tests;

[Collection(PostgresFactAttribute.CollectionName)]
public class NuccTaxonomyImporterTests
{
    private static readonly string SamplePath = Path.Combine(AppContext.BaseDirectory, "Samples", "nucc_taxonomy_sample_250.csv");

    private static DataContext NewContext(string? name = null)
    {
        var options = new DbContextOptionsBuilder<DataContext>().UseInMemoryDatabase(name ?? Guid.NewGuid().ToString()).Options;
        return new DataContext(new ContextStartup("test"), options);
    }

    [Fact]
    public void Parse_Sample_ReadsRowsAndRejectsBadOnes()
    {
        var (rows, rejections) = NuccTaxonomyImporter.Parse(SamplePath);

        Assert.Equal(["207Q00000X", "207RC0000X", "363L00000X", "261QP2300X", "208D00000X", "174400000X"], rows.Select(x => x.Code));
        Assert.Equal([6, 7], rejections.Select(x => x.RowNumber));
        Assert.Contains("Code", rejections[0].Message);
        Assert.Contains("more than once", rejections[1].Message);
    }

    [Fact]
    public void Parse_Row_HasNamesAndSection()
    {
        var (rows, _) = NuccTaxonomyImporter.Parse(SamplePath);

        var cardio = rows.Single(x => x.Code == "207RC0000X");
        Assert.Equal("Internal Medicine", cardio.Classification);
        Assert.Equal("Cardiovascular Disease", cardio.Specialization);
        Assert.Equal("Cardiovascular Disease Physician", cardio.DisplayName);
        Assert.Equal("Individual", cardio.Section);
        Assert.Null(rows.Single(x => x.Code == "207Q00000X").Specialization);
        Assert.Equal("Non-Individual", rows.Single(x => x.Code == "261QP2300X").Section);
    }

    [Fact]
    public void Parse_MissingDisplayName_IsBuiltFromClassification()
    {
        var (rows, _) = NuccTaxonomyImporter.Parse(SamplePath);

        Assert.Equal("Specialist", rows.Single(x => x.Code == "174400000X").DisplayName);
    }

    [Fact]
    public void Parse_NotATaxonomyFile_Throws()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nucc-bad-{Guid.NewGuid():N}.csv");
        File.WriteAllText(path, "Foo,Bar\n1,2\n");
        try
        {
            var ex = Assert.Throws<NppesFormatException>(() => NuccTaxonomyImporter.Parse(path));
            Assert.Contains("Classification", ex.Message);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData("nucc_taxonomy_250.csv", "250")]
    [InlineData("nucc_taxonomy_26_1.csv", "26_1")]
    [InlineData("taxonomy.csv", null)]
    public void VersionFromFileName_Name_ReturnsTrailingNumber(string name, string? expected)
    {
        Assert.Equal(expected, NuccTaxonomyImporter.VersionFromFileName(name));
    }

    [Fact]
    public async Task Upsert_TwiceThenChanged_InsertsThenSkipsThenUpdates()
    {
        var name = Guid.NewGuid().ToString();
        var (rows, rejections) = NuccTaxonomyImporter.Parse(SamplePath);

        using (var context = NewContext(name))
        {
            var first = await NuccTaxonomyImporter.Upsert(context, rows, rejections.Count, CancellationToken.None);
            Assert.Equal(6, first.Inserted);
        }

        using (var context = NewContext(name))
        {
            var second = await NuccTaxonomyImporter.Upsert(context, rows, rejections.Count, CancellationToken.None);
            Assert.Equal(0, second.Inserted);
            Assert.Equal(6, second.Unchanged);
        }

        using (var context = NewContext(name))
        {
            var changed = rows.Select(x => x.Code == "208D00000X" ? x with { DisplayName = "General Practitioner" } : x).ToList();
            var third = await NuccTaxonomyImporter.Upsert(context, changed, 0, CancellationToken.None);
            Assert.Equal(1, third.Updated);
            Assert.Equal(5, third.Unchanged);
            Assert.Equal("General Practitioner", context.Taxonomy.Single(x => x.Code == "208D00000X").DisplayName);
        }
    }

    [Fact]
    public async Task Upsert_CodeMissingFromNewFile_IsKept()
    {
        var name = Guid.NewGuid().ToString();
        var (rows, _) = NuccTaxonomyImporter.Parse(SamplePath);
        using (var context = NewContext(name))
        {
            await NuccTaxonomyImporter.Upsert(context, rows, 0, CancellationToken.None);
        }

        using (var context = NewContext(name))
        {
            await NuccTaxonomyImporter.Upsert(context, rows.Take(2).ToList(), 0, CancellationToken.None);
            Assert.Equal(6, context.Taxonomy.Count());
        }
    }

    [PostgresFact]
    public async Task Run_Sample_LoadsIntoPostgresAndRecordsVersion()
    {
        var connection = PostgresFactAttribute.ConnectionString!;
        await using (var c = new Npgsql.NpgsqlConnection(connection))
        {
            await c.OpenAsync();
            await using var cmd = new Npgsql.NpgsqlCommand("DELETE FROM public.taxonomy; DELETE FROM public.import_run_error; DELETE FROM public.provider_taxonomy; DELETE FROM public.provider; DELETE FROM public.import_run", c);
            await cmd.ExecuteNonQueryAsync();
        }

        var temp = Path.Combine(Path.GetTempPath(), "nucc_taxonomy_250.csv");
        File.Copy(SamplePath, temp, overwrite: true);
        try
        {
            var result = await new NuccTaxonomyImporter(connection, Microsoft.Extensions.Logging.Abstractions.NullLoggerFactory.Instance, TimeProvider.System).Run(temp);

            Assert.Equal("250", result.Version);
            Assert.Equal(6, result.Inserted);
            Assert.Equal(2, result.Rejected);

            var options = new DbContextOptionsBuilder<DataContext>().UseNpiDataNpgsql(connection).Options;
            using var context = new DataContext(new ContextStartup("test"), options);
            var run = context.ImportRun.Single();
            Assert.Equal(ImportFileKindConstants.NuccTaxonomy, run.FileKind);
            Assert.Equal(ImportRunStatusConstants.Succeeded, run.Status);
            Assert.Equal("NUCC taxonomy version 250.", run.Message);
            Assert.Equal(6, context.Taxonomy.Count());
            Assert.Equal(2, context.ImportRunError.Count());
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
