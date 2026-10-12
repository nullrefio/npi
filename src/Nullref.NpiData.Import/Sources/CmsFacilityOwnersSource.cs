using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// One CMS facility All Owners file (plan X6.2): the owners, managers and officers of the enrollments in the matching <see cref="CmsFacilityEnrollmentSource"/> file.
/// One file per run. The facility type comes from the enrollment (an owner row has only the enrollment ID), so <b>load the enrollments first</b>: a row whose
/// enrollment is not loaded is counted (<c>owner_without_enrollment</c>) and skipped. The run replaces the owner rows of the facility types the file contains.
/// A row CMS publishes without a name (about 9% of the skilled nursing file) is kept with a null name and counted (<c>owner_without_name</c>).
/// <b>Owner addresses are never mapped</b> (X-D6), nor the owner's doing-business-as name: they are in the header contract but unreadable. Percentages are decimals (the plan
/// said whole numbers); the five yes/no flags are filled for organizations only and stay null for people. Profile: <c>docs/profile-cms-facility-enrollment.md</c>.
/// </summary>
public sealed class CmsFacilityOwnersSource : ISnapshotImportSource
{
    public const string EnrollmentId = "ENROLLMENT ID";
    public const string OwnerPac = "ASSOCIATE ID - OWNER";
    public const string OwnerType = "TYPE - OWNER";
    public const string RoleCode = "ROLE CODE - OWNER";
    public const string RoleText = "ROLE TEXT - OWNER";
    public const string AssociationDate = "ASSOCIATION DATE - OWNER";
    public const string FirstName = "FIRST NAME - OWNER";
    public const string MiddleName = "MIDDLE NAME - OWNER";
    public const string LastName = "LAST NAME - OWNER";
    public const string Title = "TITLE - OWNER";
    public const string OrganizationName = "ORGANIZATION NAME - OWNER";
    public const string Percentage = "PERCENTAGE OWNERSHIP";
    public const string HoldingCompany = "HOLDING COMPANY - OWNER";
    public const string PrivateEquity = "PRIVATE EQUITY COMPANY - OWNER";
    public const string Reit = "REIT - OWNER";
    public const string ForProfit = "FOR PROFIT - OWNER";
    public const string NonProfit = "NON PROFIT - OWNER";

    private static readonly string[] Mapped =
    [
        EnrollmentId, OwnerPac, OwnerType, RoleCode, RoleText, AssociationDate, FirstName, MiddleName, LastName, Title, OrganizationName, Percentage,
        HoldingCompany, PrivateEquity, Reit, ForProfit, NonProfit,
    ];

    /// <summary>
    /// In the file, never read: the owned organization's PAC ID and name, the owner's doing-business-as name and <b>address</b>, and the type flags that are not stored.
    /// </summary>
    private static readonly string[] Ignored =
    [
        "ASSOCIATE ID", "ORGANIZATION NAME", "DOING BUSINESS AS NAME - OWNER", "ADDRESS LINE 1 - OWNER", "ADDRESS LINE 2 - OWNER", "CITY - OWNER", "STATE - OWNER", "ZIP CODE - OWNER",
        "CREATED FOR ACQUISITION - OWNER", "CORPORATION - OWNER", "LLC - OWNER", "MEDICAL PROVIDER SUPPLIER - OWNER", "MANAGEMENT SERVICES COMPANY - OWNER",
        "MEDICAL STAFFING COMPANY - OWNER", "INVESTMENT FIRM - OWNER", "FINANCIAL INSTITUTION - OWNER", "CONSULTING FIRM - OWNER", "CHAIN HOME OFFICE - OWNER",
        "OTHER TYPE - OWNER", "OTHER TYPE TEXT - OWNER", "OWNED BY ANOTHER ORG OR IND - OWNER", "TRUST OR TRUSTEE - OWNER", "PARENT COMPANY - OWNER",
    ];

    public static readonly CmsFacilityOwnersSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsFacilityOwners;

    public string Name => nameof(ImportFileKindConstants.CmsFacilityOwners);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-characteristics/hospitals-and-other-facilities";

    public bool AcceptsSeveralFiles => true;

    public SourceColumns Columns { get; } = new(
        [.. Mapped, .. Ignored],
        mapped: Mapped,
        optional: [.. Mapped.Where(x => x is not (EnrollmentId or OwnerPac or OwnerType or RoleCode or RoleText)), .. Ignored],
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("facility_owner_row",
        [
            new StageField("enrollment_id", NpgsqlDbType.Varchar, 15, NotNull: true),
            new StageField("owner_pac_id", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("owner_type", NpgsqlDbType.Integer, NotNull: true),
            new StageField("owner_name", NpgsqlDbType.Varchar, 150),
            new StageField("owner_title", NpgsqlDbType.Varchar, 35),
            new StageField("role_code", NpgsqlDbType.Varchar, 2, NotNull: true),
            new StageField("role", NpgsqlDbType.Varchar, 60, NotNull: true),
            new StageField("ownership_percent", NpgsqlDbType.Numeric),
            new StageField("association_date", NpgsqlDbType.TimestampTz),
            new StageField("is_holding_company", NpgsqlDbType.Boolean),
            new StageField("is_private_equity", NpgsqlDbType.Boolean),
            new StageField("is_reit", NpgsqlDbType.Boolean),
            new StageField("is_for_profit", NpgsqlDbType.Boolean),
            new StageField("is_non_profit", NpgsqlDbType.Boolean),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-facility-owners.sql");

    public IReadOnlyDictionary<string, string> CounterQueries { get; } = new Dictionary<string, string>
    {
        ["owner_without_enrollment"] =
            "SELECT count(*) FROM stage.facility_owner_row s WHERE NOT EXISTS (SELECT 1 FROM public.facility_enrollment e WHERE e.enrollment_id COLLATE \"C\" = s.enrollment_id)",
    };

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var enrollmentId = row.Code(EnrollmentId, 15)?.ToUpperInvariant();
        if (enrollmentId is null || !enrollmentId.All(char.IsAsciiLetterOrDigit))
        {
            throw new RowRejectedException("The enrollment ID is empty or not letters and digits.");
        }

        var pac = CmsFacilityEnrollmentSource.PacOf(row.Code(OwnerPac, 20))
            ?? throw new RowRejectedException($"Enrollment {enrollmentId}: the owner PAC ID is empty or not up to ten digits.");

        var typeCode = row.Code(OwnerType, 1)?.ToUpperInvariant();
        var type = typeCode switch
        {
            "I" => OwnerTypeConstants.Individual,
            "O" => OwnerTypeConstants.Organization,
            _ => throw new RowRejectedException($"Enrollment {enrollmentId}: the owner type '{typeCode}' is neither I nor O."),
        };

        var person = string.Join(' ', new[] { row.Text(FirstName, 40), row.Text(MiddleName, 40), row.Text(LastName, 60) }.Where(x => x is not null));
        var organization = row.Text(OrganizationName, 150);
        var name = type == OwnerTypeConstants.Individual
            ? (person.Length > 0 ? person : organization)
            : (organization ?? (person.Length > 0 ? person : null));
        if (name is null)
        {
            row.Stats.Count("owner_without_name");
        }

        var roleCode = row.Code(RoleCode, 2) ?? throw new RowRejectedException($"Enrollment {enrollmentId}: the role code is empty.");
        var role = row.Text(RoleText, 60) ?? throw new RowRejectedException($"Enrollment {enrollmentId}: the role text is empty.");

        var percent = row.Decimal(Percentage);
        if (percent is < 0 or > 100)
        {
            row.Stats.Count("percent_unreadable");
            percent = null;
        }

        sink.Add(
            "facility_owner_row",
            enrollmentId,
            pac,
            (int)type,
            name,
            row.Text(Title, 35),
            roleCode,
            role,
            percent,
            row.Date(AssociationDate),
            row.Bool(HoldingCompany),
            row.Bool(PrivateEquity),
            row.Bool(Reit),
            row.Bool(ForProfit),
            row.Bool(NonProfit));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
