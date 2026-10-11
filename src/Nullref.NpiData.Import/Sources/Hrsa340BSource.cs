using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// HRSA 340B OPAIS covered entity export (plan W8.1): one row per entity (a child site repeats its parent's 340B ID; the first row of an ID wins).
/// Not keyed by NPI (<see cref="MatchTable"/> is null) and never linked to a person; it links to <c>facility</c> only through the Medicare provider
/// number when the entity lists one that is a six character CCN. Contract pharmacies are not imported, only their count when the export has one.
/// <para>
/// <b>The header was written from the OPAIS report layout and never checked against a real file</b>: OPAIS offers its downloads only through an
/// interactive page (a Blazor Server session), which this importer does not drive. Several likely header spellings are accepted as aliases. Run
/// <c>profile --Source=Hrsa340B</c> on the real export first and fix the names here if they differ.
/// </para>
/// </summary>
public sealed class Hrsa340BSource : ISnapshotImportSource
{
    public const string EntityId = "340B ID";
    public const string EntityType = "Entity Type";
    public const string EntityName = "Entity Name";
    public const string Address = "Address";
    public const string City = "City";
    public const string State = "State";
    public const string Zip = "Zip";
    public const string MedicareNumber = "Medicare Provider Number";
    public const string StartDate = "Participating Start Date";
    public const string EndDate = "Termination Date";
    public const string PharmacyCount = "Contract Pharmacy Count";

    private static readonly string[] Mapped = [EntityId, EntityType, EntityName, Address, City, State, Zip, MedicareNumber, StartDate, EndDate, PharmacyCount];

    public static readonly Hrsa340BSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.Hrsa340B;

    public string Name => nameof(ImportFileKindConstants.Hrsa340B);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://340bopais.hrsa.gov/Reports";

    public SourceColumns Columns { get; } = new(
        Mapped,
        mapped: Mapped,
        optional: Mapped.Where(x => x is not (EntityId or EntityName)).ToList(),
        aliases: new Dictionary<string, string>
        {
            ["340B Id"] = EntityId,
            ["340B_ID"] = EntityId,
            ["Covered Entity ID"] = EntityId,
            ["Entity ID"] = EntityId,
            ["Type"] = EntityType,
            ["Covered Entity Type"] = EntityType,
            ["Name"] = EntityName,
            ["Covered Entity Name"] = EntityName,
            ["Entity"] = EntityName,
            ["Street Address"] = Address,
            ["Address 1"] = Address,
            ["Zip Code"] = Zip,
            ["Postal Code"] = Zip,
            ["Medicare Provider Number (CCN)"] = MedicareNumber,
            ["Medicare Provider No"] = MedicareNumber,
            ["CCN"] = MedicareNumber,
            ["Participation Start Date"] = StartDate,
            ["Start Date"] = StartDate,
            ["Termination Date "] = EndDate,
            ["Participation End Date"] = EndDate,
            ["Number of Contract Pharmacies"] = PharmacyCount,
            ["Contract Pharmacies"] = PharmacyCount,
        },
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("facility340b_entity",
        [
            new StageField("entity340b_id", NpgsqlDbType.Varchar, 20, NotNull: true),
            new StageField("entity_type", NpgsqlDbType.Varchar, 50, NotNull: true),
            new StageField("name", NpgsqlDbType.Varchar, 200, NotNull: true),
            new StageField("address_line1", NpgsqlDbType.Varchar, 100),
            new StageField("city", NpgsqlDbType.Varchar, 40),
            new StageField("state", NpgsqlDbType.Varchar, 2),
            new StageField("zip5", NpgsqlDbType.Varchar, 5),
            new StageField("ccn", NpgsqlDbType.Varchar, 6),
            new StageField("participating_since", NpgsqlDbType.TimestampTz),
            new StageField("terminated_date", NpgsqlDbType.TimestampTz),
            new StageField("contract_pharmacy_count", NpgsqlDbType.Integer),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("hrsa-340b.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var id = row.Code(EntityId, 20)?.ToUpperInvariant() ?? throw new RowRejectedException("Row has no 340B ID.");
        var name = row.Text(EntityName, 200) ?? throw new RowRejectedException($"Entity {id} has no name.");

        var type = row.Text(EntityType, 50);
        if (type is null)
        {
            row.Stats.Count("no_entity_type");
            type = "Not stated";
        }

        var stateText = row.Code(State, 2);
        var state = stateText is { Length: 2 } ? stateText.ToUpperInvariant() : null;
        if (stateText is not null && state is null)
        {
            row.Stats.Count("state_invalid");
        }

        var zip = row.Digits(Zip, 9);
        var zip5 = zip is { Length: >= 5 } ? zip[..5] : null;
        if (zip is not null && zip5 is null)
        {
            row.Stats.Count("zip_invalid");
        }

        // The Medicare provider number is a CCN for hospitals only. A health center lists none, and some rows list a shorter number.
        var ccn = row.Code(MedicareNumber, 20)?.ToUpperInvariant();
        if (ccn is { Length: >= 4 and < 6 } && ccn.All(char.IsAsciiDigit))
        {
            ccn = ccn.PadLeft(6, '0');
        }

        if (ccn is not null && (ccn.Length != 6 || !ccn.All(char.IsAsciiLetterOrDigit)))
        {
            row.Stats.Count("ccn_unusable");
            ccn = null;
        }

        var start = row.Date(StartDate, "MM/dd/yyyy", "M/d/yyyy", "yyyy-MM-dd", "MM/dd/yyyy HH:mm:ss", "M/d/yyyy h:mm:ss tt");
        var end = row.Date(EndDate, "MM/dd/yyyy", "M/d/yyyy", "yyyy-MM-dd", "MM/dd/yyyy HH:mm:ss", "M/d/yyyy h:mm:ss tt");
        if (start is not null && end is not null && end < start)
        {
            row.Stats.Count("end_before_start");
        }

        // A count that is not a whole number leaves the count empty; it does not reject the entity.
        var pharmacies = CmsValues.LenientInt(row.Raw(PharmacyCount));
        if (pharmacies is null && !string.IsNullOrWhiteSpace(row.Raw(PharmacyCount)))
        {
            row.Stats.Count("pharmacy_count_unreadable");
        }

        sink.Add(
            "facility340b_entity",
            id,
            type,
            name,
            row.Text(Address, 100),
            row.Text(City, 40),
            state,
            zip5,
            ccn,
            start,
            end,
            pharmacies is >= 0 ? pharmacies : null);
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
