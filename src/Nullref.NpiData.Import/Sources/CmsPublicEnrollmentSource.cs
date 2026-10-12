using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Medicare Fee-For-Service Public Provider Enrollment file: one row per NPI x enrollment. Replaces <c>provider_medicare_enrollment</c> as a
/// snapshot. Names in the file are never read. The header contract matches the real 2026-07-17 file's header (checked against the data.cms.gov API's column list, 2026-10-12; the file itself was not loaded); it is non-strict so a CMS rename degrades to empty values, not a failed run.
/// </summary>
public sealed class CmsPublicEnrollmentSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string EnrollmentId = "ENRLMT_ID";
    public const string TypeCode = "PROVIDER_TYPE_CD";
    public const string TypeDescription = "PROVIDER_TYPE_DESC";
    public const string State = "STATE_CD";

    public static readonly CmsPublicEnrollmentSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsPublicEnrollment;

    public string Name => nameof(ImportFileKindConstants.CmsPublicEnrollment);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment/medicare-fee-for-service-public-provider-enrollment";

    public SourceColumns Columns { get; } = new(
        [Npi, "MULTIPLE_NPI_FLAG", "PECOS_ASCT_CNTL_ID", EnrollmentId, TypeCode, TypeDescription, State, "FIRST_NAME", "MDL_NAME", "LAST_NAME", "ORG_NAME"],
        mapped: [Npi, EnrollmentId, TypeCode, TypeDescription, State],
        optional: ["MULTIPLE_NPI_FLAG", "PECOS_ASCT_CNTL_ID", TypeCode, TypeDescription, State, "FIRST_NAME", "MDL_NAME", "LAST_NAME", "ORG_NAME"],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("enrollment_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("enrollment_id", NpgsqlDbType.Varchar, 15, NotNull: true),
            new StageField("provider_type_code", NpgsqlDbType.Varchar, 10),
            new StageField("provider_type_description", NpgsqlDbType.Varchar, 100),
            new StageField("enrollment_state", NpgsqlDbType.Varchar, 2),
        ]),
    ];

    public string? MatchTable => "enrollment_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-public-enrollment.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var id = row.Code(EnrollmentId, 15)?.ToUpperInvariant() ?? throw new RowRejectedException("The enrollment ID is empty.", npi);

        var state = row.Code(State, 20)?.ToUpperInvariant();
        if (state is not null && (state.Length != 2 || !state.All(char.IsAsciiLetter)))
        {
            row.Stats.Count("state_invalid");
            state = null;
        }

        sink.Add("enrollment_row", npi, id, row.Code(TypeCode, 10), row.Text(TypeDescription, 100), state);
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
