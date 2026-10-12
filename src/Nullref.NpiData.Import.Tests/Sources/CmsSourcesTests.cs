using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The three CMS clinician sources (E2.2) against the sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class CmsSourcesTests
{
    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static SnapshotImporter NewImporter() => new(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    /// <summary>Empties the provider tables and loads the NPPES sample (providers 1000000001, 1000000005 and 1000000016 among them).</summary>
    private static async Task Arrange()
    {
        await Scalar("WITH apc AS (DELETE FROM public.provider_change RETURNING 1), a0 AS (DELETE FROM public.provider_clinician_profile RETURNING 1), a1 AS (DELETE FROM public.provider_group_affiliation RETURNING 1), a2 AS (DELETE FROM public.provider_facility_affiliation RETURNING 1), a3 AS (DELETE FROM public.provider_exclusion RETURNING 1), a4 AS (DELETE FROM public.provider_medicare_enrollment RETURNING 1), a5 AS (DELETE FROM public.provider_order_referring RETURNING 1), a6 AS (DELETE FROM public.provider_opt_out RETURNING 1), a7 AS (DELETE FROM public.provider_revocation RETURNING 1), a8 AS (DELETE FROM public.provider_practice_summary RETURNING 1), a9 AS (DELETE FROM public.provider_part_d_summary RETURNING 1), a10 AS (DELETE FROM public.provider_top_service RETURNING 1), aip AS (DELETE FROM public.provider_industry_payment RETURNING 1), a AS (DELETE FROM public.provider_taxonomy RETURNING 1), bpn AS (DELETE FROM public.provider_medicare_pending RETURNING 1), brv AS (DELETE FROM public.provider_revalidation_due RETURNING 1), samx AS (DELETE FROM public.provider_sam_exclusion RETURNING 1), stmx AS (DELETE FROM public.provider_state_medicaid_exclusion RETURNING 1), plx AS (DELETE FROM public.provider_practice_location RETURNING 1), onx AS (DELETE FROM public.provider_other_name RETURNING 1), epx AS (DELETE FROM public.provider_endpoint RETURNING 1), otpx AS (DELETE FROM public.provider_otp_enrollment RETURNING 1), mipsx AS (DELETE FROM public.provider_mips_score RETURNING 1), b AS (DELETE FROM public.provider RETURNING 1), c AS (DELETE FROM public.import_run_error RETURNING 1), d AS (DELETE FROM public.import_run RETURNING 1) SELECT 0");
        await Scalar("DELETE FROM public.facility; SELECT 0");
        await new NppesImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System).Run(new ImportOptions { File = Sample.Path });
    }

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample) =>
        NewImporter().Run(source, new SnapshotImportOptions { File = SamplePath(sample) });

    // ---- headers ----

    [Theory]
    [InlineData("cms-clinicians-sample.csv", typeof(CmsCliniciansSource))]
    [InlineData("cms-facility-affiliation-sample.csv", typeof(CmsFacilityAffiliationSource))]
    [InlineData("cms-facility-sample.csv", typeof(CmsFacilitySource))]
    public void Header_OfTheSample_Resolves(string sample, Type sourceType)
    {
        var source = (IImportSource)sourceType.GetField("Instance")!.GetValue(null)!;
        var header = File.ReadLines(SamplePath(sample)).First().Split(',').Select(x => x.Trim('"')).ToList();

        var resolved = SourceHeader.Resolve(source.Columns, header);

        Assert.Equal(header.Count, resolved.ColumnCount);
    }

    [Fact]
    public void Clinicians_NameColumns_AreNotReadable()
    {
        var header = SourceHeader.Resolve(CmsCliniciansSource.Instance.Columns, File.ReadLines(SamplePath("cms-clinicians-sample.csv")).First().Split(',').Select(x => x.Trim('"')).ToList());
        var row = new SourceRow(1, new string[header.ColumnCount], header, new SourceStats());

        Assert.Throws<InvalidOperationException>(() => row.Raw("lst_nm"));
    }

    [Fact]
    public void Clinicians_MissingRequiredColumn_StopsTheRun()
    {
        Assert.Throws<SourceFormatException>(() => SourceHeader.Resolve(CmsCliniciansSource.Instance.Columns, ["NPI", "Med_sch"]));
    }

    [Fact]
    public void Registry_KnowsTheCmsSources()
    {
        Assert.Same(CmsCliniciansSource.Instance, SourceRegistry.Find("CmsClinicians"));
        Assert.Same(CmsFacilityAffiliationSource.Instance, SourceRegistry.Find("cmsfacilityaffiliation"));
        Assert.Same(CmsFacilitySource.Instance, SourceRegistry.Find("CmsFacility"));
    }

    [Theory]
    [InlineData("Hospital", FacilityTypeConstants.Hospital)]
    [InlineData("Long-term care hospital", FacilityTypeConstants.LongTermCare)]
    [InlineData("Inpatient rehabilitation facility", FacilityTypeConstants.InpatientRehab)]
    [InlineData("Hospice", FacilityTypeConstants.Hospice)]
    [InlineData("Home health agency", FacilityTypeConstants.HomeHealth)]
    [InlineData("Dialysis facility", FacilityTypeConstants.Dialysis)]
    [InlineData("Skilled nursing facility", FacilityTypeConstants.SkilledNursing)]
    [InlineData("Something else", FacilityTypeConstants.Other)]
    [InlineData("", FacilityTypeConstants.Unknown)]
    public void FacilityType_FromCmsText(string text, FacilityTypeConstants expected) => Assert.Equal(expected, CmsValues.FacilityType(text));

    // ---- clinicians ----

    [PostgresFact]
    public async Task Clinicians_CollapsesRowsPerNpiAndKeepsGroups()
    {
        await Arrange();

        var result = await Import(CmsCliniciansSource.Instance, "cms-clinicians-sample.csv");

        // 9 rows: a bad NPI and an SSN-shaped specialty are rejected; 1999999999 is not a provider
        Assert.True(result.Finished);
        Assert.Equal(9, result.RowsRead);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(3 + 3, result.Inserted);
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_clinician_profile"));
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_group_affiliation"));

        // first clinician: three rows in the file, the first non-empty value wins, two distinct groups after the duplicate collapses
        Assert.Equal(1, await Scalar(
            "SELECT count(*) FROM public.provider_clinician_profile c JOIN public.provider p ON p.id = c.provider_id WHERE p.npi = '1000000001' "
            + "AND c.pac_id = '1111111111' AND c.medical_school = 'EMORY UNIVERSITY SCHOOL OF MEDICINE' AND c.graduation_year = 2005 AND c.primary_specialty = 'FAMILY PRACTICE' "
            + "AND c.secondary_specialties = 'GERIATRIC MEDICINE; SPORTS MEDICINE' AND c.offers_telehealth AND c.accepts_medicare_assignment = 1"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.provider_group_affiliation g JOIN public.provider p ON p.id = g.provider_id WHERE p.npi = '1000000001'"));
        Assert.Equal(1, await Scalar(
            "SELECT count(*) FROM public.provider_group_affiliation g JOIN public.provider p ON p.id = g.provider_id WHERE p.npi = '1000000001' "
            + "AND g.group_pac_id = '2222222222' AND g.group_name = 'PEACHTREE FAMILY CARE' AND g.group_member_count = 12 AND g.phone = '4045550100' AND g.postal_code = '303421234' AND g.accepts_medicare_assignment = 1"));

        // OTHER school and a malformed year are null, not stored; an unpublished assignment is Unknown, not "no"
        Assert.Equal(1, await Scalar(
            "SELECT count(*) FROM public.provider_clinician_profile c JOIN public.provider p ON p.id = c.provider_id WHERE p.npi = '1000000005' "
            + "AND c.medical_school IS NULL AND c.graduation_year IS NULL AND c.offers_telehealth IS NULL AND c.accepts_medicare_assignment = 0"));
        Assert.Equal(1, result.Counters["graduation_year_invalid"]);

        // a clinician whose rows disagree keeps the first value; the disagreement is counted
        Assert.Equal(1, await Scalar(
            "SELECT count(*) FROM public.provider_clinician_profile c JOIN public.provider p ON p.id = c.provider_id WHERE p.npi = '1000000016' "
            + "AND c.medical_school = 'STATE UNIVERSITY' AND c.graduation_year = 1998 AND c.secondary_specialties = 'NEPHROLOGY, HOSPICE' AND c.offers_telehealth = false"));
        Assert.Equal(1, result.Counters["conflicting_medical_school_npis"]);
        Assert.Equal(1, result.Counters["conflicting_graduation_year_npis"]);
        Assert.Equal(1, result.Counters["ind_assgn_other_value:Z"]);

        // the SSN-shaped value never reached a table
        Assert.Equal(0, await Scalar("SELECT count(*) FROM stage.clinician_row WHERE primary_specialty LIKE '123%'"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.import_run_error e JOIN public.import_run r ON r.id = e.import_run_id WHERE r.file_kind = 4"));
    }

    [PostgresFact]
    public async Task Clinicians_RunTwice_IsIdempotent()
    {
        await Arrange();

        await Import(CmsCliniciansSource.Instance, "cms-clinicians-sample.csv");
        await Import(CmsCliniciansSource.Instance, "cms-clinicians-sample.csv");

        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_clinician_profile"));
        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.provider_group_affiliation"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.import_run WHERE file_kind = 4 AND status = 2"));
    }

    // ---- facility affiliations ----

    [PostgresFact]
    public async Task FacilityAffiliations_DedupesPadsAndRejectsBadCcns()
    {
        await Arrange();

        var result = await Import(CmsFacilityAffiliationSource.Instance, "cms-facility-affiliation-sample.csv");

        // 8 rows: "ABC" and an empty CCN are rejected; 1999999999 is not a provider; the duplicate row collapses
        Assert.Equal(8, result.RowsRead);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(1, result.Unmatched);
        Assert.Equal(4, result.Inserted);
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_facility_affiliation a JOIN public.provider p ON p.id = a.provider_id WHERE p.npi = '1000000001' AND a.facility_ccn = '110001' AND a.facility_type = 1"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_facility_affiliation a JOIN public.provider p ON p.id = a.provider_id WHERE p.npi = '1000000001' AND a.facility_ccn = '112002' AND a.facility_type = 3 AND a.parent_ccn = '110001'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_facility_affiliation WHERE facility_ccn = '011003'"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.provider_facility_affiliation WHERE facility_ccn = '113004' AND facility_type = 2"));
    }

    [PostgresFact]
    public async Task FacilityAffiliations_RunTwice_ReplacesTheSnapshot()
    {
        await Arrange();
        await Import(CmsFacilityAffiliationSource.Instance, "cms-facility-affiliation-sample.csv");
        await Import(CmsFacilityAffiliationSource.Instance, "cms-facility-affiliation-sample.csv");

        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.provider_facility_affiliation"));
    }

    // ---- facility lookup ----

    [PostgresFact]
    public async Task Facility_LoadsTheLookupWithoutNpiMatching()
    {
        await Arrange();

        var result = await Import(CmsFacilitySource.Instance, "cms-facility-sample.csv");

        // 6 rows: no CCN and no name are rejected; a duplicate CCN keeps its first row (by name)
        Assert.Equal(6, result.RowsRead);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(0, result.Unmatched);
        Assert.Equal(3, result.Inserted);
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility WHERE ccn = '110001' AND name = 'PEACHTREE GENERAL' AND overall_star_rating = 4 AND phone = '4045550200' AND state = 'GA' AND facility_type = 1"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility WHERE ccn = '112002' AND overall_star_rating IS NULL"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility WHERE ccn = '011003' AND overall_star_rating IS NULL AND hospital_type = 'Critical Access Hospitals'"));
    }

    [PostgresFact]
    public async Task Facility_RunTwice_IsIdempotent()
    {
        await Arrange();
        await Import(CmsFacilitySource.Instance, "cms-facility-sample.csv");
        await Import(CmsFacilitySource.Instance, "cms-facility-sample.csv");

        Assert.Equal(3, await Scalar("SELECT count(*) FROM public.facility"));
    }
}
