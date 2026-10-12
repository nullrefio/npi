using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// A state license board's public file (plan E8), one source per state, all filling <c>state_license</c> and each replacing only the rows of its
/// own state. Keyed by license, not NPI (<see cref="MatchTable"/> is null). Only the license number, type, status, dates, the board's public
/// discipline flag and its own discipline text are mapped: <b>no licensee name, address or date of birth can be read</b>. The license number is
/// stored as written and normalized with <see cref="NpiNormalization.LicenseNumberNormalized(string?, string?, int)"/>, the same call the provider service uses to link.
/// A repeated state, number and type keeps the row with the latest expiry. Header names are written from the boards' published layouts and are
/// <b>unverified against real files</b>.
/// </summary>
public abstract class StateBoardSource : ISnapshotImportSource
{
    private readonly string _number;
    private readonly string _type;
    private readonly string _status;
    private readonly string _issued;
    private readonly string _expires;
    private readonly string _boardColumn;
    private readonly string _disciplineFlag;
    private readonly string _disciplineText;

    protected StateBoardSource(
        string name, ImportFileKindConstants kind, string stateCode, string defaultBoard, string url,
        string number, string type, string status, string issued, string expires, string boardColumn, string disciplineFlag, string disciplineText)
    {
        Name = name;
        Kind = kind;
        StateCode = stateCode;
        DefaultBoard = defaultBoard;
        DefaultSourceUrl = url;
        (_number, _type, _status, _issued, _expires, _boardColumn, _disciplineFlag, _disciplineText) = (number, type, status, issued, expires, boardColumn, disciplineFlag, disciplineText);

        string[] mapped = [number, type, status, issued, expires, boardColumn, disciplineFlag, disciplineText];
        Columns = new SourceColumns(
            mapped,
            mapped: mapped,
            optional: [issued, expires, boardColumn, disciplineFlag, disciplineText],
            allowUnknown: true);
    }

    public string StateCode { get; }

    public string DefaultBoard { get; }

    public ImportFileKindConstants Kind { get; }

    public string Name { get; }

    public char Delimiter => ',';

    public string? DefaultSourceUrl { get; }

    public SourceColumns Columns { get; }

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("state_license_row",
        [
            new StageField("state_code", NpgsqlDbType.Varchar, 2, NotNull: true),
            new StageField("license_number", NpgsqlDbType.Varchar, 30, NotNull: true),
            new StageField("license_number_normalized", NpgsqlDbType.Varchar, 30, NotNull: true),
            new StageField("board", NpgsqlDbType.Varchar, 100, NotNull: true),
            new StageField("license_type", NpgsqlDbType.Varchar, 100),
            new StageField("status", NpgsqlDbType.Varchar, 50),
            new StageField("issue_date", NpgsqlDbType.TimestampTz),
            new StageField("expiration_date", NpgsqlDbType.TimestampTz),
            new StageField("has_public_discipline", NpgsqlDbType.Boolean),
            new StageField("discipline_summary", NpgsqlDbType.Varchar, 500),
        ]),
    ];

    public string? MatchTable => null;

    public IReadOnlyList<string> MergeStatements { get; } = EmbeddedSql.Statements("state-board.sql");

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var number = row.Code(_number, 30);
        var normalized = NpiNormalization.LicenseNumberNormalized(StateCode, number);
        if (number is null || normalized is null)
        {
            throw new RowRejectedException("The license number is empty.");
        }

        var board = row.Text(_boardColumn, 100) ?? DefaultBoard;
        var discipline = (row.Text(_disciplineFlag, 20) ?? string.Empty).ToUpperInvariant() switch
        {
            "Y" or "YES" or "TRUE" or "1" => true,
            "N" or "NO" or "FALSE" or "0" => false,
            "" => (bool?)null,
            _ => null,
        };
        if (discipline is null && row.Raw(_disciplineFlag) is { Length: > 0 })
        {
            row.Stats.Count("discipline_flag_unreadable");
        }

        sink.Add(
            "state_license_row",
            StateCode,
            number,
            normalized,
            board,
            row.Text(_type, 100),
            row.Text(_status, 50),
            row.Date(_issued),
            row.Date(_expires),
            discipline,
            row.Text(_disciplineText, 500));
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }
}

/// <summary>Texas Medical Board licensee file (data.texas.gov).</summary>
public sealed class StateBoardTxSource() : StateBoardSource(
    "StateBoardTx", ImportFileKindConstants.StateBoardTx, "TX", "Texas Medical Board", "https://data.texas.gov/",
    "License Number", "License Type", "License Status", "Original Issue Date", "Expiration Date", "Board", "Public Action", "Public Action Summary")
{
    public static readonly StateBoardTxSource Instance = new();
}

/// <summary>California Department of Consumer Affairs bulk license data (the Medical Board and other healing arts boards).</summary>
public sealed class StateBoardCaSource() : StateBoardSource(
    "StateBoardCa", ImportFileKindConstants.StateBoardCa, "CA", "California Department of Consumer Affairs", "https://www.dca.ca.gov/",
    "License Number", "License Type", "Primary Status", "Issue Date", "Expiration Date", "Board", "Discipline", "Discipline Summary")
{
    public static readonly StateBoardCaSource Instance = new();
}

/// <summary>
/// Washington State Department of Health "Health Care Provider Credential Data" (data.wa.gov, dataset <c>qxh8-f4bd</c>, public domain, updated daily;
/// plan X5). The file has no NPI and no board column (every row is the Department's) and no discipline text, only <c>ActionTaken</c> (Yes, No,
/// Pending; Pending is counted <c>discipline_flag_unreadable</c> and stored as null). <b>Never mapped, so unreadable:</b> last, first and middle
/// name, <c>BirthYear</c> (the Department says it was removed for privacy and 1,723 rows still carry one), <c>CEDueDate</c> and <c>LastIssueDate</c>.
/// The issue date is <c>FirstIssueDate</c>. Numbers are compared by profession code plus the 8 digits (see <see cref="NpiNormalization"/>).
/// </summary>
public sealed class StateBoardWaSource() : StateBoardSource(
    "StateBoardWa", ImportFileKindConstants.StateBoardWa, "WA", "Washington State Department of Health", "https://data.wa.gov/d/qxh8-f4bd",
    "CredentialNumber", "CredentialType", "Status", "FirstIssueDate", "ExpirationDate", "Board", "ActionTaken", "ActionSummary")
{
    public static readonly StateBoardWaSource Instance = new();
}
