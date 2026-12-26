using System.Text.RegularExpressions;
using NpgsqlTypes;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// A state Medicaid agency's published exclusion, suspension or termination list (plan X4.2), one source per state, all filling
/// <c>provider_state_medicaid_exclusion</c> under kind <c>StateMedicaidExclusion</c> and each replacing only the rows of its own state.
/// <b>Exact NPI only</b>: a name is never compared. The NPI columns of these lists are untidy, so a cell is split into tokens and only a token of exactly ten
/// digits becomes an NPI; anything else (the word <c>SSN</c>, a nine digit number, a state provider ID such as <c>X123456789</c>) is counted and never stored or
/// logged. A row with no usable NPI is counted (<c>no_npi</c>) and not staged, so Unmatched means "an NPI NPPES does not have".
/// Only the NPI, the state's own action text, the effective date and an end date are mapped: <b>names, addresses, licence numbers, dates of birth and provider IDs
/// cannot be read</b>. The lists reach the importer as CSV (tab for New York): an XLSX list is saved as CSV from its first sheet first (plan X4.2 and
/// <c>docs/state-medicaid-survey.md</c>). Layouts were checked against the real files on 2026-10-12 (<c>docs/profile-state-medicaid.md</c>).
/// </summary>
public abstract partial class StateMedicaidSource : ISnapshotImportSource
{
    private static readonly string[] NoEnd = ["permanent", "indefinite", "federal authority", "n/a", "none", "na"];

    private readonly string _npi;
    private readonly string? _action;
    private readonly string _effective;
    private readonly string? _end;

    protected StateMedicaidSource(
        string name, string stateCode, string listName, string url, char delimiter,
        IReadOnlyList<string> header, string npi, string? action, string effective, string? end)
    {
        Name = name;
        StateCode = stateCode;
        ListName = listName;
        DefaultSourceUrl = url;
        Delimiter = delimiter;
        (_npi, _action, _effective, _end) = (npi, action, effective, end);

        var mapped = new List<string> { npi, effective };
        if (action is not null)
        {
            mapped.Add(action);
        }

        if (end is not null)
        {
            mapped.Add(end);
        }

        Columns = new SourceColumns(
            header,
            mapped: mapped,
            optional: header.Where(x => x != npi && x != effective).ToList(),
            npiColumn: npi,
            allowUnknown: true);

        // The state code and list name are constants of our own, never file data (quotes doubled all the same).
        MergeStatements = EmbeddedSql.Statements("state-medicaid.sql")
            .Select(x => x.Replace("{state}", $"'{stateCode.Replace("'", "''", StringComparison.Ordinal)}'", StringComparison.Ordinal)
                .Replace("{list}", $"'{listName.Replace("'", "''", StringComparison.Ordinal)}'", StringComparison.Ordinal))
            .ToList();
    }

    public string StateCode { get; }

    /// <summary>The list as the state titles it.</summary>
    public string ListName { get; }

    public ImportFileKindConstants Kind => ImportFileKindConstants.StateMedicaidExclusion;

    public string Name { get; }

    public char Delimiter { get; }

    public string? DefaultSourceUrl { get; }

    public SourceColumns Columns { get; }

    public IReadOnlyList<StageTable> StageTables { get; } =
    [
        new("state_medicaid_row",
        [
            new StageField("npi", NpgsqlDbType.Varchar, 10, NotNull: true),
            new StageField("action_text", NpgsqlDbType.Varchar, 200),
            new StageField("effective_date", NpgsqlDbType.TimestampTz),
            new StageField("end_date", NpgsqlDbType.TimestampTz),
        ]),
    ];

    public string? MatchTable => "state_medicaid_row";

    public IReadOnlyList<string> MergeStatements { get; }

    public void MapRow(SourceRow row, IStageSink sink)
    {
        var tokens = NpiTokens(row.Code(_npi, 200), row.Stats);
        if (tokens.Count == 0)
        {
            row.Stats.Count("no_npi");
            return;
        }

        var action = _action is null ? null : row.Text(_action, 200);
        var effective = row.Date(_effective);
        var end = EndDate(row);
        foreach (var npi in tokens)
        {
            sink.Add("state_medicaid_row", npi, action, effective, end);
        }
    }

    public void Complete(IStageSink sink, SourceStats stats)
    {
    }

    /// <summary>The distinct ten digit tokens of an NPI cell. Anything else is counted as <c>npi_token_unusable</c> and dropped without being kept or logged.</summary>
    internal static List<string> NpiTokens(string? cell, SourceStats stats)
    {
        var result = new List<string>(1);
        if (cell is null)
        {
            return result;
        }

        foreach (var token in Separators().Split(cell).Where(x => x.Length > 0))
        {
            if (token.Length == 10 && token.All(char.IsAsciiDigit) && !token.All(c => c == '0'))
            {
                if (!result.Contains(token, StringComparer.Ordinal))
                {
                    result.Add(token);
                }
            }
            else
            {
                stats.Count("npi_token_unusable");
            }
        }

        return result;
    }

    /// <summary>The end of a fixed term; the words Permanent, Indefinite and Federal Authority (and N/A) mean no end. Any other text must be a date.</summary>
    private DateTime? EndDate(SourceRow row)
    {
        if (_end is null)
        {
            return null;
        }

        var text = row.Code(_end, 60);
        return text is null || NoEnd.Contains(text.ToLowerInvariant()) ? null : row.Date(_end);
    }

    [GeneratedRegex(@"[;,/\s]+", RegexOptions.CultureInvariant)]
    private static partial Regex Separators();
}

/// <summary>New York OMIG "NYS Medicaid Exclusion List", the tab-delimited download (all rows, about 9,000).</summary>
public sealed class StateMedicaidNySource() : StateMedicaidSource(
    "StateMedicaidNy", "NY", "NYS Medicaid Exclusion List", "https://omig.ny.gov/medicaid-fraud/medicaid-exclusions", '\t',
    ["PROVIDER_NAME", "LICENSE_NUMBER", "NPI_Number", "PROVIDER_TYPE", "EXCLUSION_EFFECTIVE_DATE"],
    npi: "NPI_Number", action: null, effective: "EXCLUSION_EFFECTIVE_DATE", end: null)
{
    public static readonly StateMedicaidNySource Instance = new();
}

/// <summary>Arizona AHCCCS "State Exclusion List" (XLSX saved as CSV).</summary>
public sealed class StateMedicaidAzSource() : StateMedicaidSource(
    "StateMedicaidAz", "AZ", "AHCCCS State Exclusion List", "https://azahcccs.gov/Fraud/Providers/StateExclusionList.html", ',',
    ["NPI", "Provider Name", "Exclusion Effective Date", "Exclusion End Date"],
    npi: "NPI", action: null, effective: "Exclusion Effective Date", end: "Exclusion End Date")
{
    public static readonly StateMedicaidAzSource Instance = new();
}

/// <summary>Iowa HHS "Iowa Medicaid Sanctions List" (XLSX saved as CSV, first sheet).</summary>
public sealed class StateMedicaidIaSource() : StateMedicaidSource(
    "StateMedicaidIa", "IA", "Iowa Medicaid Sanctions List", "https://hhs.iowa.gov/programs/welcome-iowa-medicaid/provider-services/excluded-individuals-and-entities", ',',
    ["Enrollment Type", "Specialty", "NPI", "Affiliated NPI", "Last Name", "First Name", "Legal Business Name", "Type of Sanction", "Effective Date", "Sanction End Date",
     "Eligible to Reapply Date", "Authority", "State License Type", "State License Number"],
    npi: "NPI", action: "Type of Sanction", effective: "Effective Date", end: "Sanction End Date")
{
    public static readonly StateMedicaidIaSource Instance = new();
}

/// <summary>MassHealth "List of suspended or excluded MassHealth providers" (XLSX saved as CSV, sheet "Exclusions List").</summary>
public sealed class StateMedicaidMaSource() : StateMedicaidSource(
    "StateMedicaidMa", "MA", "MassHealth suspended or excluded providers", "https://www.mass.gov/info-details/learn-about-suspended-or-excluded-masshealth-providers", ',',
    ["Provider Name", "Provider Type", "National Provider Identifier (NPI)", "Unique ID", "Suspension/Exclusion Reason", "Suspension/Exclusion Effective Date"],
    npi: "National Provider Identifier (NPI)", action: "Suspension/Exclusion Reason", effective: "Suspension/Exclusion Effective Date", end: null)
{
    public static readonly StateMedicaidMaSource Instance = new();
}

/// <summary>Maryland MDH "Maryland Medicaid Sanctioned Provider List" (XLSX saved as CSV). The sanction type is a short code as the list writes it.</summary>
public sealed class StateMedicaidMdSource() : StateMedicaidSource(
    "StateMedicaidMd", "MD", "Maryland Medicaid Sanctioned Provider List", "https://health.maryland.gov/mmcp/provider/Pages/sanctioned_list.aspx", ',',
    ["LAST NAME/ORGANIZATION", "FIRST NAME", "TYPE OF ENTITY/PROFESSION", "SANCTION TYPE", "NPI", "LICENSE NO", "TERMINATION/SANCTION DATE", "ADDRESS", "CITY/STATE/ZIP"],
    npi: "NPI", action: "SANCTION TYPE", effective: "TERMINATION/SANCTION DATE", end: null)
{
    public static readonly StateMedicaidMdSource Instance = new();
}
