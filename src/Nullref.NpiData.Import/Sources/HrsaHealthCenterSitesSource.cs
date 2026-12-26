using System.Globalization;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// HRSA health center service delivery and look-alike sites (plan X7.1), <c>Health_Center_Service_Delivery_and_LookAlike_Sites.csv</c>: one row per
/// site (19,350 on the profile of 2026-10-06). Not keyed by NPI and never linked to a person (<see cref="MatchTable"/> is null). Sites of type
/// "Administrative" (an office, not a place patients are seen) are skipped and counted. The site key is <c>BPHC Assigned Number</c> (unique in the
/// profiled file). Coordinates are the file's own (<c>Geocoding Artifact Address Primary X/Y Coordinate</c>, X is longitude); a site without them has
/// none and nothing geocodes it. Only site fields are mapped: the operator, congressional and Medicare billing columns (including
/// <c>FQHC Site NPI Number</c>) cannot be read. A hyphenated ZIP+4 is cut to five digits. The header ends with an empty column name, as the HRSA HPSA files do.
/// </summary>
public sealed class HrsaHealthCenterSitesSource : ISnapshotImportSource
{
    public const string SiteId = "BPHC Assigned Number";
    public const string SiteName = "Site Name";
    public const string GranteeName = "Health Center Name";
    public const string HealthCenterType = "Health Center Type";
    public const string SiteKind = "Health Center Type Description";
    public const string Address = "Site Address";
    public const string City = "Site City";
    public const string State = "Site State Abbreviation";
    public const string Zip = "Site Postal Code";
    public const string Phone = "Site Telephone Number";
    public const string Longitude = "Geocoding Artifact Address Primary X Coordinate";
    public const string Latitude = "Geocoding Artifact Address Primary Y Coordinate";

    private static readonly string[] Mapped = [SiteId, SiteName, GranteeName, HealthCenterType, SiteKind, Address, City, State, Zip, Phone, Longitude, Latitude];

    public static readonly HrsaHealthCenterSitesSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.HrsaHealthCenterSites;

    public string Name => nameof(ImportFileKindConstants.HrsaHealthCenterSites);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://data.hrsa.gov/DataDownload/DD_Files/Health_Center_Service_Delivery_and_LookAlike_Sites.csv";

    public SourceColumns Columns { get; } = new(
        Mapped,
        mapped: Mapped,
        optional: [GranteeName, HealthCenterType, Address, City, Zip, Phone, Longitude, Latitude],
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("health_center_site",
        [
            new StageField("site_id", NpgsqlDbType.Varchar, 30, NotNull: true),
            new StageField("name", NpgsqlDbType.Varchar, 200, NotNull: true),
            new StageField("grantee_name", NpgsqlDbType.Varchar, 200),
            new StageField("site_type", NpgsqlDbType.Varchar, 100),
            new StageField("address_line1", NpgsqlDbType.Varchar, 100),
            new StageField("city", NpgsqlDbType.Varchar, 40),
            new StageField("state", NpgsqlDbType.Varchar, 2),
            new StageField("zip5", NpgsqlDbType.Varchar, 5),
            new StageField("phone", NpgsqlDbType.Varchar, 20),
            new StageField("latitude", NpgsqlDbType.Double),
            new StageField("longitude", NpgsqlDbType.Double),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("hrsa-health-center-sites.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var id = row.Code(SiteId, 30) ?? throw new RowRejectedException("Row has no site number.");

        var kind = (row.Text(SiteKind, 100) ?? string.Empty).ToLowerInvariant();
        if (kind == "administrative")
        {
            row.Stats.Count("administrative_only");
            return;
        }

        var name = row.Text(SiteName, 200) ?? throw new RowRejectedException($"Site {id} has no name.");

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
            "health_center_site",
            id,
            name,
            row.Text(GranteeName, 200),
            row.Text(HealthCenterType, 100),
            row.Text(Address, 100),
            row.Text(City, 40),
            state,
            zip5,
            row.Digits(Phone, 20),
            latitude,
            longitude);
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
