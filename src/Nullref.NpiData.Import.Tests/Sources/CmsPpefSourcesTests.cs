using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The four PPEF sub-file importers (plan X2) against sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class CmsPpefSourcesTests
{
    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System)
            .Run(source, new SnapshotImportOptions { File = SamplePath(sample) });

    [Theory]
    [InlineData("cms-ppef-reassignment-sample.csv", typeof(CmsPpefReassignmentSource))]
    [InlineData("cms-ppef-practice-location-sample.csv", typeof(CmsPpefPracticeLocationSource))]
    [InlineData("cms-ppef-secondary-specialty-sample.csv", typeof(CmsPpefSecondarySpecialtySource))]
    [InlineData("cms-ppef-additional-npi-sample.csv", typeof(CmsPpefAdditionalNpiSource))]
    public void Header_OfTheSample_Resolves_AndTheSourceIsRegistered(string sample, Type sourceType)
    {
        var source = (ISnapshotImportSource)sourceType.GetField("Instance")!.GetValue(null)!;
        var columns = File.ReadLines(SamplePath(sample)).First().Split(',').ToList();

        Assert.Equal(columns.Count, SourceHeader.Resolve(source.Columns, columns).ColumnCount);
        Assert.Same(source, SourceRegistry.Find(source.Name));
    }

    [PostgresFact]
    public async Task Reassignment_KeepsEachPairOnce_AndRejectsABadId()
    {
        var result = await Import(CmsPpefReassignmentSource.Instance, "cms-ppef-reassignment-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.medicare_reassignment"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.medicare_reassignment WHERE left(receiving_enrollment_id, 1) = 'I'"));
    }

    [PostgresFact]
    public async Task PracticeLocation_CutsTheZipToFiveDigits_AndNullsABadStateOrZip()
    {
        var result = await Import(CmsPpefPracticeLocationSource.Instance, "cms-ppef-practice-location-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.medicare_enrollment_location"));   // the two SAN JUAN rows collapse to one
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.medicare_enrollment_location WHERE zip5 = '17050'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.medicare_enrollment_location WHERE zip5 = '00917'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.medicare_enrollment_location WHERE city = 'BOSTON' AND state IS NULL"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.medicare_enrollment_location WHERE zip5 IS NOT NULL AND length(zip5) <> 5"));
    }

    [PostgresFact]
    public async Task SecondarySpecialty_KeepsOneRowPerEnrollmentAndCode_AndRejectsAnEmptyCode()
    {
        var result = await Import(CmsPpefSecondarySpecialtySource.Instance, "cms-ppef-secondary-specialty-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.medicare_enrollment_specialty"));
    }

    [PostgresFact]
    public async Task AdditionalNpi_KeepsEachPairOnce_AndRejectsANonTenDigitNpi()
    {
        var result = await Import(CmsPpefAdditionalNpiSource.Instance, "cms-ppef-additional-npi-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.medicare_additional_npi"));
    }

    [PostgresFact]
    public async Task ASecondRun_ReplacesTheTable_NotAppendsToIt()
    {
        await Import(CmsPpefReassignmentSource.Instance, "cms-ppef-reassignment-sample.csv");
        await Import(CmsPpefReassignmentSource.Instance, "cms-ppef-reassignment-sample.csv");

        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.medicare_reassignment"));
    }
}
