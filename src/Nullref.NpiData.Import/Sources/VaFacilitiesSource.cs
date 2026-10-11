using System.Globalization;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// Department of Veterans Affairs health facilities (plan W8.2), read from the CSV that <c>fetch-va</c> writes from the VA Lighthouse Facilities API
/// (<c>type=health</c>). Not keyed by NPI and never linked to a person. Coordinates are the API's own; a facility without usable ones has none.
/// A row without an id or a name is rejected. Several rows with one id keep the first.
/// </summary>
public sealed class VaFacilitiesSource : ISnapshotImportSource
{
    public const string FacilityId = "va_facility_id";
    public const string FacilityName = "name";
    public const string Classification = "classification";
    public const string Address = "address";
    public const string City = "city";
    public const string State = "state";
    public const string Zip = "zip";
    public const string Latitude = "latitude";
    public const string Longitude = "longitude";
    public const string Phone = "phone";
    public const string Services = "services";

    /// <summary>The header <c>fetch-va</c> writes.</summary>
    public static readonly string[] Header = [FacilityId, FacilityName, Classification, Address, City, State, Zip, Latitude, Longitude, Phone, Services];

    public static readonly VaFacilitiesSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.VaFacilities;

    public string Name => nameof(ImportFileKindConstants.VaFacilities);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://api.va.gov/services/va_facilities/v1/facilities?type=health";

    public SourceColumns Columns { get; } = new(
        Header,
        mapped: Header,
        optional: Header.Where(x => x is not (FacilityId or FacilityName)).ToList(),
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("va_facility",
        [
            new StageField("va_facility_id", NpgsqlDbType.Varchar, 20, NotNull: true),
            new StageField("name", NpgsqlDbType.Varchar, 200, NotNull: true),
            new StageField("classification", NpgsqlDbType.Varchar, 100),
            new StageField("address_line1", NpgsqlDbType.Varchar, 100),
            new StageField("city", NpgsqlDbType.Varchar, 40),
            new StageField("state", NpgsqlDbType.Varchar, 2),
            new StageField("zip5", NpgsqlDbType.Varchar, 5),
            new StageField("phone", NpgsqlDbType.Varchar, 20),
            new StageField("latitude", NpgsqlDbType.Double),
            new StageField("longitude", NpgsqlDbType.Double),
            new StageField("services", NpgsqlDbType.Varchar, 1000),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("va-facilities.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var id = row.Code(FacilityId, 20) ?? throw new RowRejectedException("Row has no facility id.");
        var name = row.Text(FacilityName, 200) ?? throw new RowRejectedException($"Facility {id} has no name.");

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

        var latitude = Coordinate(row, Latitude, 90);
        var longitude = Coordinate(row, Longitude, 180);
        if (latitude is null || longitude is null)
        {
            latitude = null;
            longitude = null;
            row.Stats.Count("no_coordinates");
        }

        sink.Add(
            "va_facility",
            id,
            name,
            row.Text(Classification, 100),
            row.Text(Address, 100),
            row.Text(City, 40),
            state,
            zip5,
            row.Digits(Phone, 20),
            latitude,
            longitude,
            row.Text(Services, Nullref.NpiData.DataStorage.Entity.VaFacility.MaxLengthValues.Services));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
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
