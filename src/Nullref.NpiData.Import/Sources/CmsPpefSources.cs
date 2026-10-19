using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// The four sub-files of the CMS Medicare FFS Public Provider Enrollment release (PPEF) besides the Enrollment file (<see cref="CmsPublicEnrollmentSource"/>): reassignments,
/// practice locations, secondary specialties and additional NPIs (plan X2; profile <c>docs/profile-cms-ppef.md</c>). Each is its own source and its own table, keyed by
/// the enrollment ID with no foreign key, and each run replaces the whole table. Load the Enrollment file first and from the same release: that is what
/// ties an enrollment ID to an NPI, and rows whose enrollment ID is not in it are counted (<c>enrollment_not_in_enrollment_file</c>) but kept.
/// The files are plain UTF-8 or Windows-1252 CSV with a header; none holds a name or a street address that is read.
/// </summary>
public abstract class CmsPpefSource : ISnapshotImportSource
{
    public const string EnrollmentId = "ENRLMT_ID";

    public abstract ImportFileKindConstants Kind { get; }

    public string Name => Kind.ToString();

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment/medicare-fee-for-service-public-provider-enrollment";

    public abstract SourceColumns Columns { get; }

    public abstract IReadOnlyList<StageTable> StageTables { get; }

    public string? MatchTable => null;

    public abstract IReadOnlyList<string> MergeStatements { get; }

    /// <summary>Counts staged rows whose enrollment ID is not in the loaded Enrollment file. Column is the stage column holding the ID(s).</summary>
    protected static IReadOnlyDictionary<string, string> UnresolvedCounter(string stageTable, string column) => new Dictionary<string, string>
    {
        ["enrollment_not_in_enrollment_file"] =
            $"SELECT count(*) FROM stage.{stageTable} s WHERE NOT EXISTS (SELECT 1 FROM public.provider_medicare_enrollment e WHERE e.enrollment_id COLLATE \"C\" = s.{column})",
    };

    public virtual IReadOnlyDictionary<string, string> CounterQueries => new Dictionary<string, string>();

    /// <summary>An enrollment ID is letters and digits, up to 15 (<c>I20031103000001</c>).</summary>
    protected static string Id(SourceRow row, string column)
    {
        var id = row.Code(column, 15)?.ToUpperInvariant();
        return id is not null && id.All(char.IsAsciiLetterOrDigit) ? id : throw new RowRejectedException($"The enrollment ID in {column} is empty or not letters and digits.");
    }

    public abstract void MapRow(SourceRow row, IStageSink sink);

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}

/// <summary>PPEF Reassignment file: <c>REASGN_BNFT_ENRLMT_ID</c> (the individual) reassigns benefits to <c>RCV_BNFT_ENRLMT_ID</c>. Duplicate pairs are kept once.</summary>
public sealed class CmsPpefReassignmentSource : CmsPpefSource
{
    public const string Individual = "REASGN_BNFT_ENRLMT_ID";
    public const string Receiving = "RCV_BNFT_ENRLMT_ID";

    public static readonly CmsPpefReassignmentSource Instance = new();

    public override ImportFileKindConstants Kind => ImportFileKindConstants.CmsPpefReassignment;

    public override SourceColumns Columns { get; } = new([Individual, Receiving], mapped: [Individual, Receiving], optional: [], allowUnknown: true);

    public override IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("ppef_reassignment_row",
        [
            new StageField("individual_enrollment_id", NpgsqlDbType.Varchar, 15, NotNull: true),
            new StageField("receiving_enrollment_id", NpgsqlDbType.Varchar, 15, NotNull: true),
        ]),
    ];

    public override IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-ppef-reassignment.sql");

    public override IReadOnlyDictionary<string, string> CounterQueries { get; } = new Dictionary<string, string>
    {
        ["individual_enrollment_not_in_enrollment_file"] =
            "SELECT count(*) FROM stage.ppef_reassignment_row s WHERE NOT EXISTS (SELECT 1 FROM public.provider_medicare_enrollment e WHERE e.enrollment_id COLLATE \"C\" = s.individual_enrollment_id)",
    };

    public override void MapRow(SourceRow row, IStageSink sink) =>
        sink.Add("ppef_reassignment_row", Id(row, Individual), Id(row, Receiving));
}

/// <summary>PPEF Practice Location ("Address Sub-File"): city, state and ZIP of an enrollment. The ZIP is cut to five digits.</summary>
public sealed class CmsPpefPracticeLocationSource : CmsPpefSource
{
    public const string City = "CITY_NAME";
    public const string State = "STATE_CD";
    public const string Zip = "ZIP_CD";

    public static readonly CmsPpefPracticeLocationSource Instance = new();

    public override ImportFileKindConstants Kind => ImportFileKindConstants.CmsPpefPracticeLocation;

    public override SourceColumns Columns { get; } = new(
        [EnrollmentId, City, State, Zip], mapped: [EnrollmentId, City, State, Zip], optional: [City, State, Zip], allowUnknown: true);

    public override IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("ppef_location_row",
        [
            new StageField("enrollment_id", NpgsqlDbType.Varchar, 15, NotNull: true),
            new StageField("city", NpgsqlDbType.Varchar, 40),
            new StageField("state", NpgsqlDbType.Varchar, 2),
            new StageField("zip5", NpgsqlDbType.Varchar, 5),
        ]),
    ];

    public override IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-ppef-practice-location.sql");

    public override IReadOnlyDictionary<string, string> CounterQueries { get; } = UnresolvedCounter("ppef_location_row", "enrollment_id");

    public override void MapRow(SourceRow row, IStageSink sink)
    {
        var id = Id(row, EnrollmentId);

        var state = row.Code(State, 20)?.ToUpperInvariant();
        if (state is not null && (state.Length != 2 || !state.All(char.IsAsciiLetter)))
        {
            row.Stats.Count("state_invalid");
            state = null;
        }

        var zip = row.Digits(Zip, 9);
        string? zip5 = null;
        if (zip is { Length: >= 5 })
        {
            zip5 = zip[..5];
        }
        else if (zip is not null)
        {
            row.Stats.Count("zip_invalid");
        }

        sink.Add("ppef_location_row", id, row.Text(City, 40), state, zip5);
    }
}

/// <summary>PPEF Secondary Specialty file: further Medicare provider types of an enrollment. Duplicate (enrollment, code) pairs are kept once.</summary>
public sealed class CmsPpefSecondarySpecialtySource : CmsPpefSource
{
    public const string TypeCode = "PROVIDER_TYPE_CD";
    public const string TypeDescription = "PROVIDER_TYPE_DESC";

    public static readonly CmsPpefSecondarySpecialtySource Instance = new();

    public override ImportFileKindConstants Kind => ImportFileKindConstants.CmsPpefSecondarySpecialty;

    public override SourceColumns Columns { get; } = new(
        [EnrollmentId, TypeCode, TypeDescription], mapped: [EnrollmentId, TypeCode, TypeDescription], optional: [TypeDescription], allowUnknown: true);

    public override IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("ppef_specialty_row",
        [
            new StageField("enrollment_id", NpgsqlDbType.Varchar, 15, NotNull: true),
            new StageField("provider_type_code", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("provider_type_description", NpgsqlDbType.Varchar, 100),
        ]),
    ];

    public override IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-ppef-secondary-specialty.sql");

    public override IReadOnlyDictionary<string, string> CounterQueries { get; } = UnresolvedCounter("ppef_specialty_row", "enrollment_id");

    public override void MapRow(SourceRow row, IStageSink sink)
    {
        var id = Id(row, EnrollmentId);
        var code = row.Code(TypeCode, 10) ?? throw new RowRejectedException($"Enrollment {id}: the provider type code is empty.");
        sink.Add("ppef_specialty_row", id, code, row.Text(TypeDescription, 100));
    }
}

/// <summary>PPEF Additional NPIs file: further NPIs an enrollment bills under. A value that is not ten digits is rejected; duplicate pairs are kept once.</summary>
public sealed class CmsPpefAdditionalNpiSource : CmsPpefSource
{
    public const string Npi = "NPI";

    public static readonly CmsPpefAdditionalNpiSource Instance = new();

    public override ImportFileKindConstants Kind => ImportFileKindConstants.CmsPpefAdditionalNpi;

    public override SourceColumns Columns { get; } = new([EnrollmentId, Npi], mapped: [EnrollmentId, Npi], optional: [], allowUnknown: true);

    public override IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("ppef_additional_npi_row",
        [
            new StageField("enrollment_id", NpgsqlDbType.Varchar, 15, NotNull: true),
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
        ]),
    ];

    public override IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-ppef-additional-npi.sql");

    public override IReadOnlyDictionary<string, string> CounterQueries { get; } = UnresolvedCounter("ppef_additional_npi_row", "enrollment_id");

    public override void MapRow(SourceRow row, IStageSink sink)
    {
        var id = Id(row, EnrollmentId);
        var npi = row.Digits(Npi, 10);
        if (npi is not { Length: 10 })
        {
            throw new RowRejectedException($"Enrollment {id}: the NPI is not ten digits.");
        }

        sink.Add("ppef_additional_npi_row", id, npi);
    }
}
