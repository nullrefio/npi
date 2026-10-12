using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The pending enrollment, revalidation due date and equipment supplier sources (plan W5) against sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class PendingRevalidationSupplierSourcesTests
{
    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static async Task Arrange()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Sample.Path });
    }

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(source, new SnapshotImportOptions { File = SamplePath(sample) });

    private static SourceHeader Header(ISnapshotImportSource source, string sample) =>
        SourceHeader.Resolve(source.Columns, File.ReadLines(SamplePath(sample)).First().Split(',').Select(x => x.Trim('"')).ToList());

    [Fact]
    public void Registry_KnowsTheSourcesAndTheirKinds()
    {
        Assert.Same(CmsPendingPhysicianSource.Instance, SourceRegistry.Find("CmsPendingPhysician"));
        Assert.Same(CmsPendingNonPhysicianSource.Instance, SourceRegistry.Find("cmspendingnonphysician"));
        Assert.Same(CmsRevalidationDueSource.Instance, SourceRegistry.Find("CmsRevalidationDue"));
        Assert.Same(CmsDmeSuppliersSource.Instance, SourceRegistry.Find("CmsDmeSuppliers"));
        Assert.Equal(41, (int)ImportFileKindConstants.CmsDmeSuppliers);
        Assert.Equal(42, (int)ImportFileKindConstants.CmsPendingPhysician);
        Assert.Equal(43, (int)ImportFileKindConstants.CmsRevalidationDue);
        Assert.Equal(44, (int)ImportFileKindConstants.CmsPendingNonPhysician);
        Assert.Null(CmsDmeSuppliersSource.Instance.MatchTable);
    }

    [Theory]
    [InlineData("LAST_NAME")]
    [InlineData("FIRST_NAME")]
    public void Pending_NamesAreNotReadable(string column)
    {
        Assert.DoesNotContain(column, CmsPendingPhysicianSource.Instance.Columns.Mapped);
        Assert.True(Header(CmsPendingPhysicianSource.Instance, "cms-pending-physician-sample.csv").Contains(column));
    }

    [Theory]
    [InlineData("First Name")]
    [InlineData("Last Name")]
    [InlineData("Organization Name")]
    [InlineData("Enrollment Specialty")]
    public void Revalidation_OnlyIdNpiAndDateAreMapped(string column)
    {
        Assert.DoesNotContain(column, CmsRevalidationDueSource.Instance.Columns.Mapped);
        Assert.Equal(3, CmsRevalidationDueSource.Instance.Columns.Mapped.Count);
    }

    [PostgresFact]
    public async Task Pending_EachFileReplacesOnlyItsOwnCategory()
    {
        await Arrange();

        var physicians = await Import(CmsPendingPhysicianSource.Instance, "cms-pending-physician-sample.csv");

        // 5 rows: ABC is rejected, 1999999999 has no provider, the repeat of 1000000001 collapses
        Assert.True(physicians.Finished);
        Assert.Equal(5, physicians.RowsRead);
        Assert.Equal(1, physicians.Rejected);
        Assert.Equal(1, physicians.Unmatched);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_medicare_pending WHERE category = 1"));

        var non = await Import(CmsPendingNonPhysicianSource.Instance, "cms-pending-non-physician-sample.csv");
        Assert.True(non.Finished);
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_medicare_pending WHERE category = 2"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_medicare_pending WHERE category = 1"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_medicare_pending m JOIN public.provider p ON p.id = m.provider_id WHERE p.npi = '1000000001'"));

        // a second load of the same file is a no-op, not a duplicate
        await Import(CmsPendingPhysicianSource.Instance, "cms-pending-physician-sample.csv");
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.provider_medicare_pending"));
    }

    [PostgresFact]
    public async Task Revalidation_KeepsDatedRowsOnly_OnePerProviderAndEnrollment()
    {
        await Arrange();

        var result = await Import(CmsRevalidationDueSource.Instance, "cms-revalidation-due-sample.csv");

        // 10 rows: one has no date (skipped), one has an impossible date and one has no enrollment id (rejected), one has no NPI (skipped), one NPI has no provider
        Assert.True(result.Finished);
        Assert.Equal(10, result.RowsRead);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(1, result.Counters["no_due_date"]);
        Assert.Equal(1, result.Counters["no_npi"]);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.provider_revalidation_due"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_revalidation_due d JOIN public.provider p ON p.id = d.provider_id WHERE p.npi = '1000000001' AND d.enrollment_id = 'I20000000000001' AND d.due_date = '2027-07-31'"));
        // the same enrollment id under another NPI is its own row; past dates are kept as published
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_revalidation_due d JOIN public.provider p ON p.id = d.provider_id WHERE p.npi = '1000000005' AND d.enrollment_id = 'I20000000000001' AND d.due_date = '2028-03-31'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_revalidation_due d JOIN public.provider p ON p.id = d.provider_id WHERE p.npi = '1000000005' AND d.due_date = '2023-11-30'"));
        // two dates for one enrollment: the earliest is kept
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_revalidation_due WHERE enrollment_id = 'I20000000000004' AND due_date = '2026-06-30'"));
    }

    [PostgresFact]
    public async Task Suppliers_AreALookupWithOneRowPerLocationAndOneRowPerSupplyKind()
    {
        await Scalar("WITH a AS (DELETE FROM public.medical_equipment_supplier_category RETURNING 1), b AS (DELETE FROM public.medical_equipment_supplier RETURNING 1), c AS (DELETE FROM public.import_run_error WHERE import_run_id IN (SELECT id FROM public.import_run WHERE file_kind = 41) RETURNING 1), d AS (DELETE FROM public.import_run WHERE file_kind = 41 RETURNING 1) SELECT 0");

        var result = await Import(CmsDmeSuppliersSource.Instance, "cms-dme-suppliers-sample.csv");

        // 5 rows: the one without a name is rejected, 34300001 appears twice and collapses
        Assert.True(result.Finished);
        Assert.Equal(5, result.RowsRead);
        Assert.Equal(1, result.Rejected);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.medical_equipment_supplier"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.medical_equipment_supplier WHERE supplier_id = '34300001' AND zip5 = '30303' AND phone = '4045550100' AND accepts_assignment AND participation_begin_date = '2026-02-04' AND specialties = 'Certified Other; Pharmacy' AND latitude > 33.7 AND longitude < -84.3"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.medical_equipment_supplier WHERE supplier_id = '34300002' AND accepts_assignment = false AND phone = '4045550101' AND latitude IS NULL AND specialties IS NULL"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.medical_equipment_supplier WHERE supplier_id = '34300003' AND state = 'GA' AND zip5 IS NULL AND accepts_assignment IS NULL"));
        // supply kinds: the repeated kind of 34300001 is stored once
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.medical_equipment_supplier_category c JOIN public.medical_equipment_supplier s ON s.id = c.supplier_id WHERE s.supplier_id = '34300001'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.medical_equipment_supplier_category c JOIN public.medical_equipment_supplier s ON s.id = c.supplier_id WHERE s.supplier_id = '34300002' AND c.category = 'Orthoses: Custom Fabricated'"));
        Assert.Equal(1, result.Counters["no_supplies"]);

        var second = await Import(CmsDmeSuppliersSource.Instance, "cms-dme-suppliers-sample.csv");
        Assert.Equal(3 + 3, second.Inserted);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.medical_equipment_supplier"));
    }
}
