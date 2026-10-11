using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Opioid Treatment Program Providers file: the programs enrolled in Medicare. Replaces <c>provider_otp_enrollment</c> as a snapshot.
/// Only the NPI and the Medicare ID effective date are mapped: the program name, address and phone columns cannot be read (NPPES has them).
/// <b>The NPI cell can hold several NPIs separated by spaces</b> (57 of 1,574 rows in the 2026-10-05 file, one with 18): each valid NPI becomes
/// its own stage row with the row's date, and a token that is not 10 digits is counted and skipped. A row with no valid NPI, or with no date,
/// is rejected. When an NPI appears on several rows the earliest date is kept.
/// </summary>
public sealed class CmsOtpProvidersSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string EffectiveDate = "MEDICARE ID EFFECTIVE DATE";

    public static readonly CmsOtpProvidersSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsOtpProviders;

    public string Name => nameof(ImportFileKindConstants.CmsOtpProviders);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment/opioid-treatment-program-providers";

    public SourceColumns Columns { get; } = new(
        [Npi, "PROVIDER NAME", "ADDRESS LINE 1", "ADDRESS LINE 2", "CITY", "STATE", "ZIP", EffectiveDate, "PHONE"],
        mapped: [Npi, EffectiveDate],
        optional: ["PROVIDER NAME", "ADDRESS LINE 1", "ADDRESS LINE 2", "CITY", "STATE", "ZIP", "PHONE"],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("otp_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("effective_date", NpgsqlDbType.TimestampTz, NotNull: true),
        ]),
    ];

    public string? MatchTable => "otp_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-otp-providers.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var cell = row.Raw(Npi) ?? string.Empty;
        var tokens = cell.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        var valid = tokens.Where(x => x.Length == 10 && x.All(char.IsAsciiDigit)).Distinct(StringComparer.Ordinal).ToList();
        if (valid.Count == 0)
        {
            throw new RowRejectedException("The NPI cell holds no 10 digit NPI.", null);
        }

        var effective = row.Date(EffectiveDate) ?? throw new RowRejectedException("The Medicare ID effective date is empty.", valid[0]);
        if (tokens.Length > 1)
        {
            row.Stats.Count("multi_npi_row");
        }

        foreach (var _ in tokens.Where(x => !(x.Length == 10 && x.All(char.IsAsciiDigit))))
        {
            row.Stats.Count("invalid_npi_token");
        }

        foreach (var npi in valid)
        {
            sink.Add("otp_row", npi, effective);
        }
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
