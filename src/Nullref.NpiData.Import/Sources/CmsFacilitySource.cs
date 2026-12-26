using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Hospital General Information: the facility lookup behind the affiliation CCNs. Not keyed by NPI (<see cref="MatchTable"/> is null);
/// replaces <c>facility</c> as a snapshot. Every row is a hospital. Other facility types (the Provider of Services file) are a follow-up that needs a profile.
/// </summary>
public sealed class CmsFacilitySource : ISnapshotImportSource
{
    public const string Ccn = "Facility ID";
    public const string FacilityName = "Facility Name";
    public const string Address = "Address";
    public const string City = "City/Town";
    public const string State = "State";
    public const string Zip = "ZIP Code";
    public const string Phone = "Telephone Number";
    public const string HospitalType = "Hospital Type";
    public const string Ownership = "Hospital Ownership";
    public const string Rating = "Hospital overall rating";

    private static readonly string[] Mapped = [Ccn, FacilityName, Address, City, State, Zip, Phone, HospitalType, Ownership, Rating];

    public static readonly CmsFacilitySource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsFacility;

    public string Name => nameof(ImportFileKindConstants.CmsFacility);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-data/dataset/xubh-q36u";

    public SourceColumns Columns { get; } = new(
        Mapped,
        mapped: Mapped,
        optional: Mapped.Where(x => x is not (Ccn or FacilityName)).ToList(),
        aliases: new Dictionary<string, string>
        {
            ["Provider ID"] = Ccn,
            ["Hospital Name"] = FacilityName,
            ["Hospital overall rating "] = Rating,
        },
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("facility",
        [
            new StageField("ccn", NpgsqlDbType.Varchar, 6, NotNull: true),
            new StageField("name", NpgsqlDbType.Varchar, 200, NotNull: true),
            new StageField("hospital_type", NpgsqlDbType.Varchar, 100),
            new StageField("ownership", NpgsqlDbType.Varchar, 100),
            new StageField("address_line1", NpgsqlDbType.Varchar, 55),
            new StageField("city", NpgsqlDbType.Varchar, 40),
            new StageField("state", NpgsqlDbType.Varchar, 40),
            new StageField("postal_code", NpgsqlDbType.Varchar, 20),
            new StageField("phone", NpgsqlDbType.Varchar, 20),
            new StageField("overall_star_rating", NpgsqlDbType.Integer),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-facility.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var ccn = row.Code(Ccn, 20)?.ToUpperInvariant();
        if (ccn is { Length: >= 4 and < 6 } && ccn.All(char.IsAsciiDigit))
        {
            ccn = ccn.PadLeft(6, '0');
        }

        if (ccn is null || ccn.Length != 6 || !ccn.All(char.IsAsciiLetterOrDigit))
        {
            throw new RowRejectedException($"'{(ccn is { Length: <= 12 } ? ccn : "(empty or too long)")}' is not a 6 character CCN.");
        }

        var name = row.Text(FacilityName, 200) ?? throw new RowRejectedException($"Facility {ccn} has no name.");

        int? rating = CmsValues.LenientInt(row.Raw(Rating));
        if (rating is < 1 or > 5)
        {
            rating = null;
        }

        sink.Add(
            "facility",
            ccn,
            name,
            row.Text(HospitalType, 100),
            row.Text(Ownership, 100),
            row.Text(Address, 55),
            row.Text(City, 40),
            row.Code(State, 40),
            row.Digits(Zip, 20),
            row.Digits(Phone, 20),
            rating);
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
