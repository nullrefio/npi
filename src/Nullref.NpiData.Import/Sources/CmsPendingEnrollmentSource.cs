using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS "Pending Initial Logging and Tracking" files (plan W5), one source per file: physicians and non-physicians. Each fills
/// <c>provider_medicare_pending</c>, replacing only the rows of its own category. The files list <b>NPI, last name and first name only</b>
/// (no date, no status, no state: profiled 2026-10-11, 4,679 physician and 7,592 non-physician rows), so only the NPI is mapped; the names cannot
/// be read. They have different kinds so that each has its own baseline and change events. A row without a valid NPI is rejected. Header verified against the real files.
/// </summary>
public abstract class CmsPendingEnrollmentSource : ISnapshotImportSource
{
    public const string Npi = "NPI";

    protected CmsPendingEnrollmentSource(string name, ImportFileKindConstants kind, PendingEnrollmentCategoryConstants category, string url)
    {
        Name = name;
        Kind = kind;
        Category = category;
        DefaultSourceUrl = url;
    }

    public PendingEnrollmentCategoryConstants Category { get; }

    public ImportFileKindConstants Kind { get; }

    public string Name { get; }

    public char Delimiter => ',';

    public string? DefaultSourceUrl { get; }

    public SourceColumns Columns { get; } = new(
        [Npi, "LAST_NAME", "FIRST_NAME"],
        mapped: [Npi],
        optional: ["LAST_NAME", "FIRST_NAME"],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("pending_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("category", NpgsqlDbType.Integer, NotNull: true),
        ]),
    ];

    public string? MatchTable => "pending_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-pending-enrollment.sql");

    public void MapRow(SourceRow row, IStageSink sink) => sink.Add("pending_row", row.Npi(), (int)Category);

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}

/// <summary>The physician file.</summary>
public sealed class CmsPendingPhysicianSource : CmsPendingEnrollmentSource
{
    public static readonly CmsPendingPhysicianSource Instance = new();

    private CmsPendingPhysicianSource()
        : base(nameof(ImportFileKindConstants.CmsPendingPhysician), ImportFileKindConstants.CmsPendingPhysician, PendingEnrollmentCategoryConstants.Physician,
            "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment/pending-initial-logging-and-tracking-physicians")
    {
    }
}

/// <summary>The non-physician file.</summary>
public sealed class CmsPendingNonPhysicianSource : CmsPendingEnrollmentSource
{
    public static readonly CmsPendingNonPhysicianSource Instance = new();

    private CmsPendingNonPhysicianSource()
        : base(nameof(ImportFileKindConstants.CmsPendingNonPhysician), ImportFileKindConstants.CmsPendingNonPhysician, PendingEnrollmentCategoryConstants.NonPhysician,
            "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment/pending-initial-logging-and-tracking-non-physicians")
    {
    }
}
