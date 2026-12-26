using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Revalidation Due Date List (plan W5), <c>revalidation_base.csv</c>: one row per enrollment (2,961,444 rows on the profile of 2026-10-11).
/// <b>Most rows have no due date</b> (only 282,034, 9.5%, do), the adjusted due date column is empty in the profiled file, and an enrollment id
/// can appear for several NPIs, so the key is the NPI and the enrollment id. Only rows with a due date and a valid NPI are kept (the others are
/// skipped and counted: no date says nothing about the provider). Names, state, specialty and the reassignment columns are not read. Dates are
/// <c>MM/DD/YYYY</c> and are kept as published, including the 44,345 from 2023 and earlier years that are already past. Header verified against the real file.
/// </summary>
public sealed class CmsRevalidationDueSource : ISnapshotImportSource
{
    public const string EnrollmentId = "Enrollment ID";
    public const string Npi = "National Provider Identifier";
    public const string DueDate = "Revalidation Due Date";

    private static readonly string[] AllColumns =
    [
        EnrollmentId, Npi, "First Name", "Last Name", "Organization Name", "Enrollment State Code", "Enrollment Type", "Provider Type Text",
        "Enrollment Specialty", DueDate, "Adjusted Due Date", "Individual Total Reassign To", "Receiving Benefits Reassignment",
    ];

    public static readonly CmsRevalidationDueSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsRevalidationDue;

    public string Name => nameof(ImportFileKindConstants.CmsRevalidationDue);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment/revalidation-due-date-list";

    public SourceColumns Columns { get; } = new(
        AllColumns,
        mapped: [EnrollmentId, Npi, DueDate],
        optional: AllColumns.Where(x => x is not (EnrollmentId or Npi or DueDate)).ToArray(),
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("revalidation_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("enrollment_id", NpgsqlDbType.Varchar, 20, NotNull: true),
            new StageField("due_date", NpgsqlDbType.TimestampTz, NotNull: true),
        ]),
    ];

    public string? MatchTable => "revalidation_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-revalidation-due.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var due = row.Date(DueDate);
        if (due is null)
        {
            row.Stats.Count("no_due_date");
            return;
        }

        var npi = row.NpiOrNull();
        if (npi is null)
        {
            row.Stats.Count("no_npi");
            return;
        }

        var id = row.Code(EnrollmentId, 20) ?? throw new RowRejectedException("The enrollment id is empty.", npi);
        sink.Add("revalidation_row", npi, id, due.Value);
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
