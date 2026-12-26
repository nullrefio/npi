using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The HRSA MUA/P and health center site sources (plan X7.1) against sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class HrsaUnderservedSourcesTests
{
    private static string Sample(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static Task<SnapshotImportResult> Import(IImportSource source, string file) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run((ISnapshotImportSource)source, new SnapshotImportOptions { File = Sample(file) });

    [Fact]
    public void Registry_KnowsBothSources()
    {
        Assert.Same(HrsaMuaPSource.Instance, SourceRegistry.Find("hrsamuap"));
        Assert.Same(HrsaHealthCenterSitesSource.Instance, SourceRegistry.Find("HrsaHealthCenterSites"));
        Assert.Equal(ImportFileKindConstants.HrsaMuaP, HrsaMuaPSource.Instance.Kind);
        Assert.Equal(ImportFileKindConstants.HrsaHealthCenterSites, HrsaHealthCenterSitesSource.Instance.Kind);
    }

    [Fact]
    public void HealthCenterSites_CannotReadTheMedicareNpiOrOperatorColumns()
    {
        Assert.DoesNotContain("FQHC Site NPI Number", HrsaHealthCenterSitesSource.Instance.Columns.Mapped);
        Assert.DoesNotContain("Health Center Operator Description", HrsaHealthCenterSitesSource.Instance.Columns.Mapped);
    }

    [PostgresFact]
    public async Task MuaP_StoresOneRowPerAreaAndCounty()
    {
        await Scalar("WITH a AS (DELETE FROM public.underserved_area RETURNING 1), b AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind = 32) RETURNING 1), c AS (DELETE FROM public.import_run WHERE file_kind = 32 RETURNING 1) SELECT 0");

        var result = await Import(HrsaMuaPSource.Instance, "hrsa-mua-p-sample.csv");

        // 10 rows: one withdrawn and one without county are skipped, one bad type is rejected, the tract row of 09001 and the two tracts of 09002 collapse
        Assert.True(result.Finished);
        Assert.Equal(10, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Counters["withdrawn"]);
        Assert.Equal(1, result.Counters["no_county"]);
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.underserved_area"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.underserved_area WHERE mua_id = '09001' AND county_fips = '13121' AND geography_level = 'county' AND designation_type = 1 AND status = 'Designated' AND score = 40.5 AND is_rural = false"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.underserved_area WHERE mua_id = '09002' AND geography_level = 'census tract' AND score = 55.2"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.underserved_area WHERE mua_id = '09003' AND designation_type = 2 AND is_rural"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.underserved_area WHERE mua_id = '09004' AND designation_type = 5 AND status = 'Proposed for withdrawal' AND geography_level = 'minor civil division'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.underserved_area WHERE mua_id = '09008' AND designation_type = 4 AND score IS NULL AND is_rural IS NULL"));
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.underserved_area WHERE mua_id IN ('09005', '09006', '09007')"));

        var second = await Import(HrsaMuaPSource.Instance, "hrsa-mua-p-sample.csv");
        Assert.Equal(5, second.Inserted);
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.underserved_area"));
    }

    [PostgresFact]
    public async Task HealthCenterSites_StoreServiceSitesAndSkipAdministrativeOnes()
    {
        await Scalar("WITH a AS (DELETE FROM public.health_center_site RETURNING 1), b AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind = 33) RETURNING 1), c AS (DELETE FROM public.import_run WHERE file_kind = 33 RETURNING 1) SELECT 0");

        var result = await Import(HrsaHealthCenterSitesSource.Instance, "hrsa-health-center-sites-sample.csv");

        // 6 rows: one administrative skipped, one without a name rejected, the repeat of site 900001 collapses
        Assert.True(result.Finished);
        Assert.Equal(6, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(1, result.Counters["administrative_only"]);
        Assert.Equal(1, result.Counters["no_coordinates"]);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.health_center_site"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.health_center_site WHERE site_id = 'BPS-H80-900001' AND zip5 = '73111' AND phone = '4055550100' AND state = 'OK' AND latitude > 35.48 AND longitude < -97.49"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.health_center_site WHERE site_id = 'BPS-H80-900002' AND latitude IS NULL AND longitude IS NULL AND site_type = 'Federally Qualified Health Center (FQHC) Look-Alike'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.health_center_site WHERE site_id = 'BPS-H80-900004' AND address_line1 IS NULL AND zip5 IS NULL AND city = 'Portland'"));

        var second = await Import(HrsaHealthCenterSitesSource.Instance, "hrsa-health-center-sites-sample.csv");
        Assert.Equal(3, second.Inserted);
    }
}
