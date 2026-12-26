using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// One CMS facility enrollment file (plan X6.2): <c>Hospital_Enrollments</c>, <c>SNF_Enrollments</c>, <c>HHA_Enrollments</c>, <c>Hospice_Enrollments</c>,
/// <c>RHC_Enrollments</c> or <c>FQHC_Enrollments</c>. One file per run; the facility type of every row comes from its <c>PROVIDER TYPE TEXT</c> (the hospital file mixes
/// hospitals, critical access hospitals and rural emergency hospitals, all stored as Hospital), and the run replaces the rows of the types the file contains,
/// so the six files load independently. Not keyed by NPI (<see cref="MatchTable"/> is null): the NPI is stored and joined at read time.
/// <b>Load the enrollments before their owners</b> (<see cref="CmsFacilityOwnersSource"/>). The header differs per type, so every column but the six that identify a row is
/// optional and unknown columns are ignored. The facility's address and telephone are never mapped (NPPES has them). Profile: <c>docs/profile-cms-facility-enrollment.md</c>.
/// </summary>
public sealed class CmsFacilityEnrollmentSource : ISnapshotImportSource
{
    public const string EnrollmentId = "ENROLLMENT ID";
    public const string EnrollmentState = "ENROLLMENT STATE";
    public const string ProviderTypeText = "PROVIDER TYPE TEXT";
    public const string Npi = "NPI";
    public const string Ccn = "CCN";
    public const string PacId = "ASSOCIATE ID";
    public const string OrganizationName = "ORGANIZATION NAME";
    public const string DoingBusinessAs = "DOING BUSINESS AS NAME";
    public const string OrganizationStructure = "ORGANIZATION TYPE STRUCTURE";

    private static readonly string[] Mapped =
        [EnrollmentId, EnrollmentState, ProviderTypeText, Npi, Ccn, PacId, OrganizationName, DoingBusinessAs, OrganizationStructure];

    /// <summary>Columns of the six files that are read by no mapper (listed so the header contract names the whole family).</summary>
    private static readonly string[] Ignored =
    [
        "PROVIDER TYPE CODE", "MULTIPLE NPI FLAG", "INCORPORATION DATE", "INCORPORATION STATE", "ORGANIZATION OTHER TYPE TEXT", "PROPRIETARY_NONPROFIT", "PROPRIETARY NONPROFIT",
        "ADDRESS LINE 1", "ADDRESS LINE 2", "CITY", "STATE", "ZIP CODE", "TELEPHONE NUMBER", "PRACTICE LOCATION TYPE", "LOCATION OTHER TYPE TEXT",
        "SUBGROUP - GENERAL", "SUBGROUP - ACUTE CARE", "SUBGROUP - ALCOHOL DRUG", "SUBGROUP - CHILDRENS", "SUBGROUP - LONG-TERM", "SUBGROUP - PSYCHIATRIC",
        "SUBGROUP - REHABILITATION", "SUBGROUP - SHORT-TERM", "SUBGROUP - SWING-BED APPROVED", "SUBGROUP - PSYCHIATRIC UNIT", "SUBGROUP - REHABILITATION UNIT",
        "SUBGROUP - SPECIALTY HOSPITAL", "SUBGROUP - OTHER", "SUBGROUP - OTHER TEXT", "REH CONVERSION FLAG", "REH CONVERSION DATE", "CAH OR HOSPITAL CCN",
        "NURSING HOME PROVIDER NAME", "AFFILIATION ENTITY NAME", "AFFILIATION ENTITY ID",
    ];

    public static readonly CmsFacilityEnrollmentSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsFacilityEnrollment;

    public string Name => nameof(ImportFileKindConstants.CmsFacilityEnrollment);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-characteristics/hospitals-and-other-facilities";

    public bool AcceptsSeveralFiles => true;

    public SourceColumns Columns { get; } = new(
        [.. Mapped, .. Ignored],
        mapped: Mapped,
        optional: [.. Mapped.Where(x => x is not (EnrollmentId or ProviderTypeText or Npi or PacId or OrganizationName)), .. Ignored],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("facility_enrollment_row",
        [
            new StageField("enrollment_id", NpgsqlDbType.Varchar, 15, NotNull: true),
            new StageField("facility_type", NpgsqlDbType.Integer, NotNull: true),
            new StageField("provider_type", NpgsqlDbType.Varchar, 60),
            new StageField("ccn", NpgsqlDbType.Varchar, 10),
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("pac_id", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("organization_name", NpgsqlDbType.Varchar, 70, NotNull: true),
            new StageField("doing_business_as", NpgsqlDbType.Varchar, 70),
            new StageField("organization_structure", NpgsqlDbType.Varchar, 15),
            new StageField("enrollment_state", NpgsqlDbType.Varchar, 2),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-facility-enrollment.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var enrollmentId = row.Code(EnrollmentId, 15)?.ToUpperInvariant();
        if (enrollmentId is null || !enrollmentId.All(char.IsAsciiLetterOrDigit))
        {
            throw new RowRejectedException("The enrollment ID is empty or not letters and digits.", npi);
        }

        var providerType = row.Text(ProviderTypeText, 60);
        var type = FacilityTypeOf(providerType)
            ?? throw new RowRejectedException($"Provider type '{(providerType is { Length: <= 60 } ? providerType : "(empty)")}' is not one of the six facility types.", npi);

        var ccn = row.Code(Ccn, 10)?.ToUpperInvariant();
        if (ccn is { Length: >= 4 and < 6 } && ccn.All(char.IsAsciiDigit))
        {
            ccn = ccn.PadLeft(6, '0');
            row.Stats.Count("ccn_padded");
        }

        var pac = PacOf(row.Code(PacId, 20));
        if (pac is null)
        {
            throw new RowRejectedException("The PAC ID (ASSOCIATE ID) is empty or not up to ten digits.", npi);
        }

        var name = row.Text(OrganizationName, 70) ?? throw new RowRejectedException("The enrollment has no organization name.", npi);

        sink.Add(
            "facility_enrollment_row",
            enrollmentId,
            (int)type,
            providerType,
            ccn,
            npi,
            pac,
            name,
            row.Text(DoingBusinessAs, 70),
            row.Text(OrganizationStructure, 15),
            row.Code(EnrollmentState, 2)?.ToUpperInvariant());
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }

    /// <summary>The facility type of a CMS provider type text (<c>PART A PROVIDER - CRITICAL ACCESS HOSPITAL</c>), or null when it is none of the six.</summary>
    internal static FacilityTypeConstants? FacilityTypeOf(string? providerType)
    {
        var text = providerType?.ToUpperInvariant() ?? string.Empty;
        return text switch
        {
            _ when text.Contains("FEDERALLY QUALIFIED", StringComparison.Ordinal) => FacilityTypeConstants.FederallyQualifiedHealthCenter,
            _ when text.Contains("RURAL HEALTH CLINIC", StringComparison.Ordinal) => FacilityTypeConstants.RuralHealthClinic,
            _ when text.Contains("SKILLED NURSING", StringComparison.Ordinal) => FacilityTypeConstants.SkilledNursing,
            _ when text.Contains("HOME HEALTH", StringComparison.Ordinal) => FacilityTypeConstants.HomeHealth,
            _ when text.Contains("HOSPICE", StringComparison.Ordinal) => FacilityTypeConstants.Hospice,
            _ when text.Contains("HOSPITAL", StringComparison.Ordinal) => FacilityTypeConstants.Hospital,
            _ => null,
        };
    }

    /// <summary>A PAC ID padded to ten digits (the files drop leading zeros, differently in each file); null when empty, not digits, or longer than ten.</summary>
    internal static string? PacOf(string? value) =>
        value is { Length: > 0 and <= 10 } && value.All(char.IsAsciiDigit) ? value.PadLeft(10, '0') : null;
}
