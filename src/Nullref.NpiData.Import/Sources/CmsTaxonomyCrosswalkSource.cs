using System.Text.RegularExpressions;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Medicare Provider and Supplier Taxonomy Crosswalk (plan X3): Medicare specialty code to NUCC taxonomy code, 566 rows in the August 2026 file.
/// Not keyed by NPI (<see cref="MatchTable"/> is null). Quirks of the real file, all handled: some specialty codes carry a footnote marker (<c>A0[7]</c>,
/// stripped); taxonomy codes can end in spaces and non-breaking spaces (trimmed); four rows have no taxonomy (skipped and counted, they say a specialty
/// has no NUCC equivalent); a code and taxonomy pair can repeat with different Medicare type descriptions (one kept, the first by description, counted).
/// </summary>
public sealed partial class CmsTaxonomyCrosswalkSource : ISnapshotImportSource
{
    public const string SpecialtyCode = "MEDICARE SPECIALTY CODE";
    public const string TypeDescription = "MEDICARE PROVIDER/SUPPLIER TYPE DESCRIPTION";
    public const string TaxonomyCode = "PROVIDER TAXONOMY CODE";
    public const string TaxonomyDescription = "PROVIDER TAXONOMY DESCRIPTION:  TYPE, CLASSIFICATION, SPECIALIZATION";

    private static readonly string[] Mapped = [SpecialtyCode, TypeDescription, TaxonomyCode, TaxonomyDescription];

    public static readonly CmsTaxonomyCrosswalkSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsTaxonomyCrosswalk;

    public string Name => nameof(ImportFileKindConstants.CmsTaxonomyCrosswalk);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment/medicare-provider-and-supplier-taxonomy-crosswalk";

    public SourceColumns Columns { get; } = new(Mapped, mapped: Mapped, optional: [], allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("taxonomy_crosswalk",
        [
            new StageField("medicare_specialty_code", NpgsqlDbType.Varchar, 4, NotNull: true),
            new StageField("provider_supplier_type_description", NpgsqlDbType.Varchar, 220, NotNull: true),
            new StageField("taxonomy_code", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("taxonomy_description", NpgsqlDbType.Varchar, 300, NotNull: true),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-taxonomy-crosswalk.sql");

    [GeneratedRegex(@"\[[^\]]*\]")]
    private static partial Regex Footnote();

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var rawCode = row.Code(SpecialtyCode, 20) ?? throw new RowRejectedException("Row has no Medicare specialty code.");
        var code = Footnote().Replace(rawCode, string.Empty).Trim().ToUpperInvariant();
        if (code.Length is < 1 or > 4)
        {
            throw new RowRejectedException($"'{rawCode}' is not a Medicare specialty code.");
        }

        if (!string.Equals(code, rawCode, StringComparison.Ordinal))
        {
            row.Stats.Count("footnote_stripped");
        }

        var taxonomy = row.Code(TaxonomyCode, 10)?.ToUpperInvariant();
        if (taxonomy is null)
        {
            row.Stats.Count("no_taxonomy");
            return;
        }

        if (taxonomy.Length != 10)
        {
            throw new RowRejectedException($"Specialty {code}: '{taxonomy}' is not a 10 character taxonomy code.");
        }

        sink.Add(
            "taxonomy_crosswalk",
            code,
            row.Text(TypeDescription, 220) ?? throw new RowRejectedException($"Specialty {code} has no type description."),
            taxonomy,
            row.Text(TaxonomyDescription, 300) ?? taxonomy);
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
