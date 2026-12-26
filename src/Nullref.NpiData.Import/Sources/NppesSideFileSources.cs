using System.Text.RegularExpressions;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// What the three NPPES side files share (plan X1). They sit in the same zip as <c>npidata_pfile_*.csv</c>, are keyed by NPI and join to <c>provider</c>.
/// The monthly file (<c>_20050523-YYYYMMDD</c>) holds every NPI's rows and replaces the whole table. A weekly file (<c>_YYYYMMDD-YYYYMMDD</c> with any other
/// start) holds the full set of rows of each NPI that changed that week, so it replaces the rows of the NPIs it lists and leaves the others alone. A provider
/// whose last row was removed in a week does not appear in the weekly file, so only the next monthly file clears it (profile: <c>docs/profile-nppes-side-files.md</c>).
/// </summary>
public static partial class NppesSideFile
{
    /// <summary>The first day of the NPPES monthly (full) files.</summary>
    public const string FullFileStart = "20050523";

    [GeneratedRegex(@"_(?<s>\d{8})-(?<e>\d{8})(?:\.[A-Za-z]+)?$")]
    private static partial Regex DateRange();

    /// <summary>True for a weekly file: the name carries a date range that does not start on the first day of NPPES. A name with no range counts as a full file.</summary>
    public static bool IsWeekly(string fileName)
    {
        var match = DateRange().Match(Path.GetFileName(fileName));
        return match.Success && match.Groups["s"].Value != FullFileStart;
    }
}

/// <summary>NPPES Practice Location Reference File: the secondary practice locations of a provider. Fax is not read.</summary>
public sealed class NppesPracticeLocationSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string Line1 = "Provider Secondary Practice Location Address- Address Line 1";
    public const string Line2 = "Provider Secondary Practice Location Address-  Address Line 2";
    public const string City = "Provider Secondary Practice Location Address - City Name";
    public const string State = "Provider Secondary Practice Location Address - State Name";
    public const string Postal = "Provider Secondary Practice Location Address - Postal Code";
    public const string Country = "Provider Secondary Practice Location Address - Country Code (If outside U.S.)";
    public const string Phone = "Provider Secondary Practice Location Address - Telephone Number";
    public const string Extension = "Provider Secondary Practice Location Address - Telephone Extension";
    private const string Fax = "Provider Practice Location Address - Fax Number";

    public static readonly NppesPracticeLocationSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.NppesPracticeLocation;

    public string Name => nameof(ImportFileKindConstants.NppesPracticeLocation);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://download.cms.gov/nppes/NPI_Files.html";

    public bool ReplacesOnlyListedProviders(string fileName) => NppesSideFile.IsWeekly(fileName);

    public SourceColumns Columns { get; } = new(
        [Npi, Line1, Line2, City, State, Postal, Country, Phone, Extension, Fax],
        mapped: [Npi, Line1, Line2, City, State, Postal, Country, Phone, Extension],
        optional: [Line2, Phone, Extension, Fax],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("practice_location_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("file_row", NpgsqlDbType.Bigint, NotNull: true),
            new StageField("address_line1", NpgsqlDbType.Varchar, 55),
            new StageField("address_line2", NpgsqlDbType.Varchar, 55),
            new StageField("city", NpgsqlDbType.Varchar, 40),
            new StageField("state", NpgsqlDbType.Varchar, 40),
            new StageField("postal_code", NpgsqlDbType.Varchar, 20),
            new StageField("postal_code5", NpgsqlDbType.Varchar, 5),
            new StageField("country_code", NpgsqlDbType.Varchar, 2),
            new StageField("phone", NpgsqlDbType.Varchar, 20),
            new StageField("phone_extension", NpgsqlDbType.Varchar, 10),
        ]),
    ];

    public string? MatchTable => "practice_location_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("nppes-practice-location.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var line1 = row.Text(Line1, 55);
        var city = row.Text(City, 40);
        var state = row.Text(State, 40);
        var postal = row.Code(Postal, 20);
        if (line1 is null && city is null && state is null && postal is null)
        {
            throw new RowRejectedException("The location has no address.", npi);
        }

        var country = row.Code(Country, 2);
        sink.Add("practice_location_row", npi, row.RowNumber, line1, row.Text(Line2, 55), city, state, postal, Normalizer.PostalCode5(postal, country), country, row.Digits(Phone, 20), row.Digits(Extension, 10));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}

/// <summary>NPPES Other Name Reference File: the additional names of an organization.</summary>
public sealed class NppesOtherNameSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string Name_ = "Provider Other Organization Name";
    public const string TypeCode = "Provider Other Organization Name Type Code";
    public const string Created = "Created Date";

    public static readonly NppesOtherNameSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.NppesOtherName;

    public string Name => nameof(ImportFileKindConstants.NppesOtherName);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://download.cms.gov/nppes/NPI_Files.html";

    public bool ReplacesOnlyListedProviders(string fileName) => NppesSideFile.IsWeekly(fileName);

    public SourceColumns Columns { get; } = new(
        [Npi, Name_, TypeCode, Created],
        mapped: [Npi, Name_, TypeCode, Created],
        optional: [Created],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("other_name_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("name", NpgsqlDbType.Varchar, 100, NotNull: true),
            new StageField("name_type", NpgsqlDbType.Integer, NotNull: true),
            new StageField("created_date", NpgsqlDbType.TimestampTz),
        ]),
    ];

    public string? MatchTable => "other_name_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("nppes-other-name.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var name = row.Text(Name_, 100) ?? throw new RowRejectedException("The other name is empty.", npi);
        var type = row.Code(TypeCode, 2) switch
        {
            "3" => ProviderOtherNameTypeConstants.DoingBusinessAs,
            "4" => ProviderOtherNameTypeConstants.FormerLegalBusinessName,
            "5" => ProviderOtherNameTypeConstants.Other,
            _ => ProviderOtherNameTypeConstants.Unknown,
        };
        if (type == ProviderOtherNameTypeConstants.Unknown)
        {
            row.Stats.Count("name_type_unknown");
        }

        sink.Add("other_name_row", npi, name, (int)type, row.Date(Created));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}

/// <summary>
/// NPPES Endpoint Reference File: Direct, HIE, FHIR and other electronic endpoints. The affiliated organization's name is read, <b>its address columns, the
/// content type columns and the free-text "other use" column are not</b>.
/// </summary>
public sealed class NppesEndpointSource : ISnapshotImportSource
{
    public const string Npi = "NPI";
    public const string EndpointType = "Endpoint Type";
    public const string EndpointTypeDescription = "Endpoint Type Description";
    public const string Endpoint = "Endpoint";
    public const string Affiliation = "Affiliation";
    public const string Description = "Endpoint Description";
    public const string AffiliationName = "Affiliation Legal Business Name";
    public const string UseCode = "Use Code";
    public const string UseDescription = "Use Description";

    private static readonly string[] Mapped = [Npi, EndpointType, EndpointTypeDescription, Endpoint, Affiliation, Description, AffiliationName, UseCode, UseDescription];

    private static readonly string[] Ignored =
    [
        "Other Use Description", "Content Type", "Content Description", "Other Content Description", "Affiliation Address Line One", "Affiliation Address Line Two",
        "Affiliation Address City", "Affiliation Address State", "Affiliation Address Country", "Affiliation Address Postal Code",
    ];

    public static readonly NppesEndpointSource Instance = new();

    public ImportFileKindConstants Kind => ImportFileKindConstants.NppesEndpoint;

    public string Name => nameof(ImportFileKindConstants.NppesEndpoint);

    public char Delimiter => ',';

    public string? DefaultSourceUrl => "https://download.cms.gov/nppes/NPI_Files.html";

    public bool ReplacesOnlyListedProviders(string fileName) => NppesSideFile.IsWeekly(fileName);

    public SourceColumns Columns { get; } = new(
        [.. Mapped, .. Ignored],
        mapped: Mapped,
        optional: [EndpointTypeDescription, Affiliation, Description, AffiliationName, UseCode, UseDescription, .. Ignored],
        npiColumn: Npi,
        allowUnknown: true);

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("endpoint_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("endpoint_type", NpgsqlDbType.Varchar, 20, NotNull: true),
            new StageField("endpoint_type_description", NpgsqlDbType.Varchar, 100),
            new StageField("endpoint", NpgsqlDbType.Varchar, 1000, NotNull: true),
            new StageField("description", NpgsqlDbType.Varchar, 1000),
            new StageField("use_code", NpgsqlDbType.Varchar, 30),
            new StageField("use_description", NpgsqlDbType.Varchar, 100),
            new StageField("is_affiliated", NpgsqlDbType.Boolean),
            new StageField("affiliation_name", NpgsqlDbType.Varchar, 100),
        ]),
    ];

    public string? MatchTable => "endpoint_row";

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("nppes-endpoint.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var npi = row.Npi();
        var type = row.Code(EndpointType, 20) ?? throw new RowRejectedException("The endpoint type is empty.", npi);
        var endpoint = row.Text(Endpoint, 1000) ?? throw new RowRejectedException("The endpoint is empty.", npi);
        bool? affiliated = (row.Code(Affiliation, 5) ?? string.Empty).ToUpperInvariant() switch
        {
            "Y" => true,
            "N" => false,
            _ => null,
        };
        if (affiliated is null && row.Code(Affiliation, 5) is not null)
        {
            row.Stats.Count("affiliation_flag_unreadable");
        }

        sink.Add("endpoint_row", npi, type, row.Text(EndpointTypeDescription, 100), endpoint, row.Text(Description, 1000), row.Code(UseCode, 30), row.Text(UseDescription, 100), affiliated, row.Text(AffiliationName, 100));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}
