using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Opt-Out Affidavits file: practitioners who opted out of Medicare for a period. Replaces <c>provider_opt_out</c> as a snapshot.
/// Only the NPI, specialty and the two dates are mapped: names and the practice address columns cannot be read. A row without a
/// valid NPI is rejected (the file is keyed by it); a row without an effective date is rejected. Header contract unverified
/// against a real file.
/// </summary>
public sealed class CmsOptOutSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string Specialty = "Specialty";
    public const string EffectiveDate = "Optout Effective Date";
    public const string EndDate = "Optout End Date";

    public static readonly CmsOptOutSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsOptOut;

    public string Name => nameof(ImportFileKindConstants.CmsOptOut);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment/opt-out-affidavits";

    public SourceColumns Columns { get; } = new(
        ["First Name", "Last Name", Npi, Specialty, EffectiveDate, EndDate, "First Line Street Address", "Second Line Street Address", "City Name", "State Code", "Zip Code", "Eligible to Order and Refer"],
        mapped: [Npi, Specialty, EffectiveDate, EndDate],
        optional: ["First Name", "Last Name", Specialty, EndDate, "First Line Street Address", "Second Line Street Address", "City Name", "State Code", "Zip Code", "Eligible to Order and Refer"],
        aliases: new Dictionary<string, string>
        {
            ["Optout_Effective_Date"] = EffectiveDate,
            ["Optout_End_Date"] = EndDate,
        },
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("opt_out_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("effective_date", NpgsqlDbType.TimestampTz, NotNull: true),
            new StageField("end_date", NpgsqlDbType.TimestampTz),
            new StageField("specialty", NpgsqlDbType.Varchar, 100),
        ]),
    ];

    public string? MatchTable => "opt_out_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-opt-out.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var effective = row.Date(EffectiveDate) ?? throw new RowRejectedException("The opt-out effective date is empty.", npi);
        var end = row.Date(EndDate);
        if (end is not null && end < effective)
        {
            row.Stats.Count("end_before_effective");
        }

        sink.Add("opt_out_row", npi, effective, end, row.Text(Specialty, 100));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
