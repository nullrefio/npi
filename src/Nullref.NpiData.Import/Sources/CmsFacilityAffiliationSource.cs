using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Facility Affiliation file (<c>Facility_Affiliation.csv</c>): one row per clinician x hospital or other facility, keyed by the
/// facility's six character CMS Certification Number. Replaces <c>provider_facility_affiliation</c> as a snapshot. Names in the file are never read.
/// </summary>
public sealed class CmsFacilityAffiliationSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string FacilityType = "facility_type";
    public const string FacilityCcn = "facility_affiliations_certification_number";
    public const string ParentCcn = "parent_ccn";

    public static readonly CmsFacilityAffiliationSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsFacilityAffiliation;

    public string Name => nameof(ImportFileKindConstants.CmsFacilityAffiliation);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-data/dataset/27ea-46a8";

    public SourceColumns Columns { get; } = new(
        [Npi, FacilityType, FacilityCcn, ParentCcn, "Ind_PAC_ID", "Ind_enrl_ID", "lst_nm", "frst_nm", "mid_nm", "suff"],
        mapped: [Npi, FacilityType, FacilityCcn, ParentCcn],
        optional: [ParentCcn, "Ind_PAC_ID", "Ind_enrl_ID", "lst_nm", "frst_nm", "mid_nm", "suff"],
        aliases: new Dictionary<string, string>
        {
            ["Facility Type"] = FacilityType,
            ["Facility Affiliations Certification Number"] = FacilityCcn,
            ["Parent CCN"] = ParentCcn,
        },
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("facility_affiliation",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("facility_type", NpgsqlDbType.Smallint, NotNull: true),
            new StageField("facility_ccn", NpgsqlDbType.Varchar, 6, NotNull: true),
            new StageField("parent_ccn", NpgsqlDbType.Varchar, 6),
        ]),
    ];

    public string? MatchTable => "facility_affiliation";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-facility-affiliation.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var ccn = Ccn(row, FacilityCcn, npi) ?? throw new RowRejectedException("The facility CCN is empty.", npi);
        var type = CmsValues.FacilityType(row.Text(FacilityType, 100));
        if (type == FacilityTypeConstants.Unknown)
        {
            row.Stats.Count("facility_type_empty");
        }

        sink.Add("facility_affiliation", npi, (short)type, ccn, Ccn(row, ParentCcn, npi));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }

    /// <summary>A CCN is exactly six alphanumeric characters; shorter all-digit values (leading zeros lost by a spreadsheet) are padded.</summary>
    internal static string? Ccn(SourceRow row, string column, string npi)
    {
        var value = row.Code(column, 20)?.ToUpperInvariant();
        if (value is null)
        {
            return null;
        }

        if (value.Length is >= 4 and < 6 && value.All(char.IsAsciiDigit))
        {
            value = value.PadLeft(6, '0');
        }

        return value.Length == 6 && value.All(char.IsAsciiLetterOrDigit)
            ? value
            : throw new RowRejectedException($"Column '{column}': '{(value.Length > 12 ? value[..12] + "..." : value)}' is not a 6 character CCN.", npi);
    }
}
