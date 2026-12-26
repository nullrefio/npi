using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Doctors and Clinicians national downloadable file (<c>DAC_NationalDownloadableFile.csv</c>): one row per clinician x group x
/// address. Every row is staged; the merge collapses them to one <c>provider_clinician_profile</c> per NPI and one
/// <c>provider_group_affiliation</c> per NPI x group x address. Name, gender and enrollment-ID columns are in the file and never read
/// (the NPPES row is the identity). The header contract is unverified against a real file until the E2.0 profile is run
/// (see Import/AGENTS.md, Known gaps): unknown columns are tolerated, missing optional ones read as empty.
/// </summary>
public sealed class CmsCliniciansSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string PacId = "Ind_PAC_ID";
    public const string MedicalSchool = "Med_sch";
    public const string GraduationYear = "Grd_yr";
    public const string PrimarySpecialty = "pri_spec";
    public const string Secondary1 = "sec_spec_1";
    public const string Secondary2 = "sec_spec_2";
    public const string Secondary3 = "sec_spec_3";
    public const string Secondary4 = "sec_spec_4";
    public const string SecondaryAll = "sec_spec_all";
    public const string Telehealth = "Telehlth";
    public const string GroupName = "org_nm";
    public const string GroupPacId = "org_pac_id";
    public const string GroupMembers = "num_org_mem";
    public const string Address1 = "adr_ln_1";
    public const string Address2 = "adr_ln_2";
    public const string City = "cty";
    public const string State = "st";
    public const string Zip = "zip";
    public const string Phone = "phn_numbr";
    public const string IndividualAssignment = "ind_assgn";
    public const string GroupAssignment = "grp_assgn";

    private static readonly string[] Mapped =
    [
        Npi, PacId, MedicalSchool, GraduationYear, PrimarySpecialty, Secondary1, Secondary2, Secondary3, Secondary4, SecondaryAll,
        Telehealth, GroupName, GroupPacId, GroupMembers, Address1, Address2, City, State, Zip, Phone, IndividualAssignment, GroupAssignment,
    ];

    /// <summary>Columns that are in the file and deliberately never read: names, gender, credentials, enrollment IDs, hospital slots (the affiliation file is the source for those).</summary>
    private static readonly string[] Ignored =
    [
        "Ind_enrl_ID", "lst_nm", "frst_nm", "mid_nm", "suff", "gndr", "Cred", "ln_2_sprs", "adrs_id",
    ];

    public static readonly CmsCliniciansSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsClinicians;

    public string Name => nameof(ImportFileKindConstants.CmsClinicians);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-data/dataset/mj5m-pzi6";

    public SourceColumns Columns { get; } = new(
        [.. Mapped, .. Ignored],
        mapped: Mapped,
        optional: [.. Mapped.Where(x => x is not (Npi or PacId)), .. Ignored],
        aliases: new Dictionary<string, string>
        {
            ["Facility Name"] = GroupName,
            ["Org_nm"] = GroupName,
            ["Provider Last Name"] = "lst_nm",
            ["Provider First Name"] = "frst_nm",
            ["Provider Middle Name"] = "mid_nm",
        },
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("clinician_row",
        [
            new StageField("row_no", NpgsqlDbType.Bigint, NotNull: true),
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("pac_id", NpgsqlDbType.Varchar, 10),
            new StageField("medical_school", NpgsqlDbType.Varchar, 100),
            new StageField("graduation_year", NpgsqlDbType.Integer),
            new StageField("primary_specialty", NpgsqlDbType.Varchar, 100),
            new StageField("secondary_specialties", NpgsqlDbType.Varchar, 400),
            new StageField("offers_telehealth", NpgsqlDbType.Boolean),
            new StageField("ind_assignment", NpgsqlDbType.Smallint, NotNull: true),
            new StageField("group_pac_id", NpgsqlDbType.Varchar, 10),
            new StageField("group_name", NpgsqlDbType.Varchar, 200),
            new StageField("group_member_count", NpgsqlDbType.Integer),
            new StageField("address_line1", NpgsqlDbType.Varchar, 55),
            new StageField("address_line2", NpgsqlDbType.Varchar, 55),
            new StageField("city", NpgsqlDbType.Varchar, 40),
            new StageField("state", NpgsqlDbType.Varchar, 40),
            new StageField("postal_code", NpgsqlDbType.Varchar, 20),
            new StageField("phone", NpgsqlDbType.Varchar, 20),
            new StageField("group_assignment", NpgsqlDbType.Smallint, NotNull: true),
        ]),
    ];

    public string? MatchTable => "clinician_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-clinicians.sql");

    public IReadOnlyDictionary<string, string> CounterQueries { get; } = new Dictionary<string, string>
    {
        // facts about the whole file that a row mapper cannot see: how often rows of one clinician disagree (the first non-empty value wins)
        ["conflicting_medical_school_npis"] = "SELECT count(*) FROM (SELECT npi FROM stage.clinician_row WHERE medical_school IS NOT NULL GROUP BY npi HAVING count(DISTINCT medical_school) > 1) x",
        ["conflicting_graduation_year_npis"] = "SELECT count(*) FROM (SELECT npi FROM stage.clinician_row WHERE graduation_year IS NOT NULL GROUP BY npi HAVING count(DISTINCT graduation_year) > 1) x",
        ["conflicting_primary_specialty_npis"] = "SELECT count(*) FROM (SELECT npi FROM stage.clinician_row WHERE primary_specialty IS NOT NULL GROUP BY npi HAVING count(DISTINCT primary_specialty) > 1) x",
        ["conflicting_pac_id_npis"] = "SELECT count(*) FROM (SELECT npi FROM stage.clinician_row WHERE pac_id IS NOT NULL GROUP BY npi HAVING count(DISTINCT pac_id) > 1) x",
    };

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var stats = row.Stats;

        var school = row.Text(MedicalSchool, 100);
        if (string.Equals(school, "OTHER", StringComparison.OrdinalIgnoreCase))
        {
            school = null;
        }

        int? year = null;
        var rawYear = row.Code(GraduationYear, 10);
        if (rawYear is not null)
        {
            year = CmsValues.LenientInt(rawYear);
            if (year is null or < 1900 or > 2100)
            {
                stats.Count("graduation_year_invalid");
                year = null;
            }
        }

        var secondary = row.Text(SecondaryAll, 400);
        if (secondary is null)
        {
            var parts = new[] { Secondary1, Secondary2, Secondary3, Secondary4 }
                .Select(x => row.Text(x, 100))
                .Where(x => x is not null)
                .Distinct(StringComparer.OrdinalIgnoreCase);
            secondary = string.Join("; ", parts);
            if (secondary.Length == 0)
            {
                secondary = null;
            }
            else if (secondary.Length > 400)
            {
                stats.Count("secondary_specialties_cut");
                secondary = secondary[..400];
            }
        }

        bool? telehealth = null;
        try
        {
            telehealth = row.Bool(Telehealth);
        }
        catch (RowRejectedException)
        {
            stats.Count("telehealth_other_value");
        }

        var groupPac = row.Code(GroupPacId, 10);
        var groupName = row.Text(GroupName, 200);
        var hasGroup = groupPac is not null || groupName is not null;

        sink.Add(
            "clinician_row",
            row.RowNumber,
            npi,
            row.Code(PacId, 10),
            school,
            year,
            row.Text(PrimarySpecialty, 100),
            secondary,
            telehealth,
            (short)CmsValues.Assignment(row.Raw(IndividualAssignment), stats, "ind_assgn"),
            groupPac,
            groupName,
            hasGroup ? CmsValues.LenientInt(row.Raw(GroupMembers)) : null,
            hasGroup ? row.Text(Address1, 55) : null,
            hasGroup ? row.Text(Address2, 55) : null,
            hasGroup ? row.Text(City, 40) : null,
            hasGroup ? row.Code(State, 40) : null,
            hasGroup ? row.Digits(Zip, 20) : null,
            hasGroup ? row.Digits(Phone, 20) : null,
            (short)CmsValues.Assignment(row.Raw(GroupAssignment), stats, "grp_assgn"));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
