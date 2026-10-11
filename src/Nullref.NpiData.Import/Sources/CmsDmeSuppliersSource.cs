using System.Globalization;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// CMS Medical Equipment Suppliers directory (plan W5), <c>Medical-Equipment-Suppliers.csv</c> on the provider data catalog: one row per supplier
/// location (56,962 on the profile of 2026-10-11). <b>The file has no NPI</b>, so nothing here is linked to a provider (<see cref="MatchTable"/> is null):
/// the key is CMS's <c>provider_id</c>. Mapped: location, phone, assignment, participation start, certified specialties, the supplies list
/// (pipe separated, 85 distinct kinds, one child row per kind) and the file's own coordinates. The provider type list and the competitive bidding flag
/// are not read. A nine digit ZIP is cut to five. The header spells <c>acceptsassignement</c> as published. Header verified against the real file.
/// </summary>
public sealed class CmsDmeSuppliersSource : ISnapshotImportSource
{
    public const string SupplierId = "provider_id";
    public const string Assignment = "acceptsassignement";
    public const string ParticipationBegin = "participationbegindate";
    public const string BusinessName = "businessname";
    public const string PracticeName = "practicename";
    public const string Address1 = "practiceaddress1";
    public const string City = "practicecity";
    public const string State = "practicestate";
    public const string Zip9 = "practicezip9code";
    public const string Phone = "telephonenumber";
    public const string Specialties = "specialitieslist";
    public const string Supplies = "supplieslist";
    public const string Latitude = "latitude";
    public const string Longitude = "longitude";

    private static readonly string[] Mapped =
        [SupplierId, Assignment, ParticipationBegin, BusinessName, PracticeName, Address1, City, State, Zip9, Phone, Specialties, Supplies, Latitude, Longitude];

    private static readonly string[] Unread = ["practiceaddress2", "providertypelist", "is_contracted_for_cba"];

    public static readonly CmsDmeSuppliersSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.CmsDmeSuppliers;

    public string Name => nameof(ImportFileKindConstants.CmsDmeSuppliers);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.cms.gov/provider-data/dataset/ct36-nrcq";

    public SourceColumns Columns { get; } = new(
        [.. Mapped, .. Unread],
        mapped: Mapped,
        optional: [.. Mapped.Where(x => x is not (SupplierId or BusinessName)), .. Unread],
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("dme_supplier",
        [
            new StageField("supplier_id", NpgsqlDbType.Varchar, 12, NotNull: true),
            new StageField("business_name", NpgsqlDbType.Varchar, 100, NotNull: true),
            new StageField("practice_name", NpgsqlDbType.Varchar, 100),
            new StageField("address_line1", NpgsqlDbType.Varchar, 100),
            new StageField("city", NpgsqlDbType.Varchar, 40),
            new StageField("state", NpgsqlDbType.Varchar, 2),
            new StageField("zip5", NpgsqlDbType.Varchar, 5),
            new StageField("phone", NpgsqlDbType.Varchar, 20),
            new StageField("accepts_assignment", NpgsqlDbType.Boolean),
            new StageField("participation_begin_date", NpgsqlDbType.TimestampTz),
            new StageField("specialties", NpgsqlDbType.Varchar, 250),
            new StageField("latitude", NpgsqlDbType.Double),
            new StageField("longitude", NpgsqlDbType.Double),
        ]),
        new("dme_supplier_category",
        [
            new StageField("supplier_id", NpgsqlDbType.Varchar, 12, NotNull: true),
            new StageField("category", NpgsqlDbType.Varchar, 100, NotNull: true),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("cms-dme-suppliers.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var id = row.Code(SupplierId, 12) ?? throw new RowRejectedException("Row has no supplier id.");
        var name = row.Text(BusinessName, 100) ?? throw new RowRejectedException($"Supplier {id} has no business name.");

        var stateText = row.Code(State, 2);
        var state = stateText is { Length: 2 } ? stateText.ToUpperInvariant() : null;
        if (stateText is not null && state is null)
        {
            row.Stats.Count("state_invalid");
        }

        var zip = row.Digits(Zip9, 9);
        var zip5 = zip is { Length: >= 5 } ? zip[..5] : null;
        if (zip is not null && zip5 is null)
        {
            row.Stats.Count("zip_invalid");
        }

        var latitude = Coordinate(row, Latitude, 90);
        var longitude = Coordinate(row, Longitude, 180);
        if (latitude is null || longitude is null)
        {
            latitude = null;
            longitude = null;
            row.Stats.Count("no_coordinates");
        }

        bool? assignment = null;
        try
        {
            assignment = row.Bool(Assignment);
        }
        catch (RowRejectedException)
        {
            row.Stats.Count("assignment_unreadable");
        }

        var specialties = Pipe(row.Raw(Specialties), 250, "; ");
        sink.Add(
            "dme_supplier",
            id,
            name,
            row.Text(PracticeName, 100),
            row.Text(Address1, 100),
            row.Text(City, 40),
            state,
            zip5,
            row.Digits(Phone, 20),
            assignment,
            row.Date(ParticipationBegin, "yyyy-MM-dd", "MM/dd/yyyy"),
            specialties,
            latitude,
            longitude);

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in (row.Raw(Supplies) ?? string.Empty).Split('|'))
        {
            var category = Normalizer.Clean(part, 100, out var truncated);
            if (truncated)
            {
                row.Stats.Count("category_truncated");
            }

            if (category is not null && seen.Add(category))
            {
                sink.Add("dme_supplier_category", id, category);
            }
        }

        if (seen.Count == 0)
        {
            row.Stats.Count("no_supplies");
        }
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }

    private static string? Pipe(string? value, int max, string separator)
    {
        var parts = (value ?? string.Empty).Split('|').Select(x => Normalizer.Clean(x)).Where(x => x is not null).Select(x => x!).ToList();
        if (parts.Count == 0)
        {
            return null;
        }

        var joined = string.Join(separator, parts);
        return joined.Length > max ? joined[..max] : joined;
    }

    private static double? Coordinate(SourceRow row, string column, double limit)
    {
        var text = row.Code(column, 20);
        if (text is null)
        {
            return null;
        }

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && Math.Abs(value) <= limit && value != 0)
        {
            return value;
        }

        row.Stats.Count("coordinate_unreadable");
        return null;
    }
}
