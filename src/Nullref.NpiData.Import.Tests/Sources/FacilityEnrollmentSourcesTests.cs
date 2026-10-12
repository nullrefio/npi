using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

/// <summary>The CMS facility enrollment and All Owners importers (plan X6.2) against the sample files and a real database.</summary>
[Collection(PostgresFactAttribute.CollectionName)]
public class FacilityEnrollmentSourcesTests
{
    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static async Task<long> Scalar(string sql)
    {
        await using var connection = new NpgsqlConnection(PostgresFactAttribute.ConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    private static Task Arrange() =>
        Scalar("WITH o AS (DELETE FROM public.facility_owner RETURNING 1), e AS (DELETE FROM public.facility_enrollment RETURNING 1) SELECT 0");

    private static Task<SnapshotImportResult> Import(ISnapshotImportSource source, string sample) =>
        new SnapshotImporter(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance, TimeProvider.System)
            .Run(source, new SnapshotImportOptions { File = SamplePath(sample) });

    // ---- headers, registry, mapping helpers ----

    [Theory]
    [InlineData("cms-facility-enrollment-sample.csv", typeof(CmsFacilityEnrollmentSource))]
    [InlineData("cms-facility-owners-sample.csv", typeof(CmsFacilityOwnersSource))]
    public void Header_OfTheSample_Resolves(string sample, Type sourceType)
    {
        var source = (ISnapshotImportSource)sourceType.GetField("Instance")!.GetValue(null)!;
        var columns = File.ReadLines(SamplePath(sample)).First().Split(',').ToList();

        Assert.Equal(columns.Count, SourceHeader.Resolve(source.Columns, columns).ColumnCount);
        Assert.True(source.AcceptsSeveralFiles);
    }

    [Fact]
    public void Header_OfALighterFile_Resolves_BecauseOnlyTheIdentifyingColumnsAreRequired()
    {
        // the FQHC enrollment file has no hospital columns; the hospital owner file has no TRUST OR TRUSTEE or PARENT COMPANY column
        var fqhc = "ENROLLMENT ID,ENROLLMENT STATE,PROVIDER TYPE CODE,PROVIDER TYPE TEXT,NPI,MULTIPLE NPI FLAG,CCN,ASSOCIATE ID,ORGANIZATION NAME,DOING BUSINESS AS NAME,INCORPORATION DATE,INCORPORATION STATE,ORGANIZATION TYPE STRUCTURE,ORGANIZATION OTHER TYPE TEXT,PROPRIETARY_NONPROFIT,ADDRESS LINE 1,ADDRESS LINE 2,CITY,STATE,ZIP CODE,TELEPHONE NUMBER".Split(',');
        Assert.Equal(fqhc.Length, SourceHeader.Resolve(CmsFacilityEnrollmentSource.Instance.Columns, fqhc).ColumnCount);

        var owners = File.ReadLines(SamplePath("cms-facility-owners-sample.csv")).First().Split(',').Where(x => x is not ("TRUST OR TRUSTEE - OWNER" or "PARENT COMPANY - OWNER")).ToList();
        Assert.Equal(owners.Count, SourceHeader.Resolve(CmsFacilityOwnersSource.Instance.Columns, owners).ColumnCount);
    }

    [Fact]
    public void Owners_AddressColumns_AreNeverReadable()
    {
        var header = SourceHeader.Resolve(CmsFacilityOwnersSource.Instance.Columns, File.ReadLines(SamplePath("cms-facility-owners-sample.csv")).First().Split(',').ToList());
        var row = new SourceRow(1, new string[header.FileColumnCount], header, new SourceStats());

        foreach (var column in new[] { "ADDRESS LINE 1 - OWNER", "ADDRESS LINE 2 - OWNER", "CITY - OWNER", "STATE - OWNER", "ZIP CODE - OWNER", "DOING BUSINESS AS NAME - OWNER" })
        {
            Assert.Throws<InvalidOperationException>(() => row.Raw(column));
        }
    }

    [Fact]
    public void Registry_KnowsTheFacilitySources()
    {
        Assert.Same(CmsFacilityEnrollmentSource.Instance, SourceRegistry.Find("CmsFacilityEnrollment"));
        Assert.Same(CmsFacilityOwnersSource.Instance, SourceRegistry.Find("cmsfacilityowners"));
    }

    [Theory]
    [InlineData("PART A PROVIDER - HOSPITAL", FacilityTypeConstants.Hospital)]
    [InlineData("PART A PROVIDER - CRITICAL ACCESS HOSPITAL", FacilityTypeConstants.Hospital)]
    [InlineData("PART A PROVIDER - RURAL EMERGENCY HOSPITAL (REH)", FacilityTypeConstants.Hospital)]
    [InlineData("PART A PROVIDER - SKILLED NURSING FACILITY", FacilityTypeConstants.SkilledNursing)]
    [InlineData("PART A PROVIDER - HOME HEALTH AGENCY", FacilityTypeConstants.HomeHealth)]
    [InlineData("PART A PROVIDER - HOSPICE", FacilityTypeConstants.Hospice)]
    [InlineData("PART A PROVIDER - RURAL HEALTH CLINIC", FacilityTypeConstants.RuralHealthClinic)]
    [InlineData("PART A PROVIDER - FEDERALLY QUALIFIED HEALTH CENTER (FQHC)", FacilityTypeConstants.FederallyQualifiedHealthCenter)]
    public void FacilityTypeOf_MapsTheSixProviderTypeTexts(string text, FacilityTypeConstants expected) =>
        Assert.Equal(expected, CmsFacilityEnrollmentSource.FacilityTypeOf(text));

    [Fact]
    public void FacilityTypeOf_AnUnknownTextIsNull() =>
        Assert.Null(CmsFacilityEnrollmentSource.FacilityTypeOf("PART A PROVIDER - AMBULATORY SURGICAL CENTER"));

    [Theory]
    [InlineData("42127045", "0042127045")]
    [InlineData("547500936", "0547500936")]
    [InlineData("0042127045", "0042127045")]
    [InlineData("6305753245", "6305753245")]
    [InlineData("", null)]
    [InlineData("ABC", null)]
    [InlineData("12345678901", null)]
    public void PacOf_PadsToTenDigits(string value, string? expected) =>
        Assert.Equal(expected, CmsFacilityEnrollmentSource.PacOf(value));

    // ---- enrollments ----

    [PostgresFact]
    public async Task Enrollment_StoresTheTypesIdsAndPaddedKeys_AndKeepsTheLowestNpiOfADuplicate()
    {
        await Arrange();

        var result = await Import(CmsFacilityEnrollmentSource.Instance, "cms-facility-enrollment-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(7, result.RowsRead);
        Assert.Equal(2, result.Rejected);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.facility_enrollment"));
        // a duplicate enrollment ID keeps the lowest NPI
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility_enrollment WHERE enrollment_id = 'O20020812000015' AND npi = '1467408781' AND ccn = '440058' AND facility_type = 1 AND pac_id = '5193632180' AND doing_business_as = 'SAMPLE HEALTH - WINCHESTER' AND organization_structure = 'LLC' AND enrollment_state = 'TN'"));
        // the critical access hospital: five digit CCN padded to six, eight digit PAC padded to ten, still a Hospital, the CMS provider type kept
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility_enrollment WHERE enrollment_id = 'O20020812000016' AND ccn = '040004' AND pac_id = '0042127045' AND facility_type = 1 AND provider_type = 'PART A PROVIDER - CRITICAL ACCESS HOSPITAL'"));
        // a CCN with a letter suffix is kept as published
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility_enrollment WHERE enrollment_id = 'O20020812000017' AND ccn = '24T019A'"));
        // no CCN is null, not an empty string
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility_enrollment WHERE enrollment_id = 'O20020812000020' AND ccn IS NULL"));
        Assert.Equal(1, result.Counters["ccn_padded"]);
    }

    [PostgresFact]
    public async Task Enrollment_RunTwice_IsIdempotent()
    {
        await Arrange();
        await Import(CmsFacilityEnrollmentSource.Instance, "cms-facility-enrollment-sample.csv");

        var second = await Import(CmsFacilityEnrollmentSource.Instance, "cms-facility-enrollment-sample.csv");

        Assert.True(second.Finished);
        Assert.Equal(4, await Scalar("SELECT count(*) FROM public.facility_enrollment"));
    }

    // ---- owners ----

    [PostgresFact]
    public async Task Owners_AreLoadedAgainstTheirEnrollments_WithPaddedPacsNullNamesAndFlagsForOrganizationsOnly()
    {
        await Arrange();
        await Import(CmsFacilityEnrollmentSource.Instance, "cms-facility-enrollment-sample.csv");

        var result = await Import(CmsFacilityOwnersSource.Instance, "cms-facility-owners-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(9, result.RowsRead);
        Assert.Equal(2, result.Rejected); // the owner type X and the SSN-like title
        Assert.Equal(1, result.Counters["owner_without_enrollment"]);
        Assert.Equal(1, result.Counters["percent_unreadable"]);
        Assert.Equal(1, result.Counters["owner_without_name"]);
        // 9 rows: 2 rejected, 1 enrollment not loaded, 1 duplicate key collapsed
        Assert.Equal(5, await Scalar("SELECT count(*) FROM public.facility_owner"));

        // an organization: percentage, date, flags, the type of its enrollment
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility_owner WHERE enrollment_id = 'O20020812000015' AND owner_pac_id = '0244144871' AND owner_type = 2 AND role_code = '35' AND ownership_percent = 80 AND association_date = '2025-03-01T00:00:00Z' AND is_holding_company AND NOT is_private_equity AND is_for_profit AND facility_type = 1 AND owner_name = 'SAMPLE HOLDINGS 2 LLC'"));
        // an individual: name joined, nine digit PAC padded, title kept, flags null (not applicable), no percentage
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility_owner WHERE owner_pac_id = '0547500936' AND owner_type = 1 AND owner_name = 'STEPHEN ELDER' AND owner_title = 'PRESIDENT' AND role = 'CORPORATE DIRECTOR' AND ownership_percent IS NULL AND is_holding_company IS NULL AND is_for_profit IS NULL AND association_date = '2018-09-20T00:00:00Z'"));
        // a row CMS publishes without a name is kept with a null name
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility_owner WHERE enrollment_id = 'O20020812000016' AND owner_pac_id = '0042127045' AND owner_name IS NULL AND role_code = '72'"));
        // a percentage above 100 is dropped, the row stays, and the same owner on two enrollments is two rows
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility_owner WHERE enrollment_id = 'O20020812000016' AND owner_pac_id = '0243000001' AND ownership_percent IS NULL AND is_private_equity"));
        Assert.Equal(2, await Scalar("SELECT count(*) FROM public.facility_owner WHERE owner_pac_id = '0243000001'"));
    }

    [PostgresFact]
    public async Task Owners_WithoutLoadedEnrollments_AreSkippedAndCounted()
    {
        await Arrange();

        var result = await Import(CmsFacilityOwnersSource.Instance, "cms-facility-owners-sample.csv");

        Assert.True(result.Finished);
        Assert.Equal(0, await Scalar("SELECT count(*) FROM public.facility_owner"));
        Assert.Equal(7, result.Counters["owner_without_enrollment"]);
    }

    [PostgresFact]
    public async Task Owners_ReplaceOnlyTheirOwnFacilityType()
    {
        await Arrange();
        await Import(CmsFacilityEnrollmentSource.Instance, "cms-facility-enrollment-sample.csv");
        await Import(CmsFacilityOwnersSource.Instance, "cms-facility-owners-sample.csv");
        // an owner of another facility type stays when a hospital file is loaded again
        await Scalar("WITH e AS (INSERT INTO public.facility_enrollment (id, enrollment_id, facility_type, npi, pac_id, organization_name, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), 'O20020813000099', 7, '1000000099', '0000000099', 'A SNF', now(), now()) RETURNING 1), o AS (INSERT INTO public.facility_owner (id, enrollment_id, facility_type, owner_pac_id, owner_type, role_code, role, created_timestamp, modified_timestamp) VALUES (gen_random_uuid(), 'O20020813000099', 7, '0000000042', 1, '40', 'CORPORATE OFFICER', now(), now()) RETURNING 1) SELECT 0");

        var again = await Import(CmsFacilityOwnersSource.Instance, "cms-facility-owners-sample.csv");

        Assert.True(again.Finished);
        Assert.Equal(6, await Scalar("SELECT count(*) FROM public.facility_owner"));
        Assert.Equal(1, await Scalar("SELECT count(*) FROM public.facility_owner WHERE facility_type = 7 AND owner_pac_id = '0000000042'"));
    }
}
