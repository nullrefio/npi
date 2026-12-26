using Npgsql;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// One file format the importer understands. NPPES is the first (<see cref="NppesSource"/>); every enrichment
/// source (PLAN-provider-enrichment.md) is an <see cref="ISnapshotImportSource"/>: a header contract, a row
/// mapper, its staging tables and the SQL that replaces its tables as a whole snapshot.
/// </summary>
public interface IImportSource
{
    /// <summary>What <c>import_run.file_kind</c> records for this source.</summary>
    ImportFileKindConstants Kind { get; }

    /// <summary>The name used on the command line (<c>--Source=OigLeie</c>); equals the enum member name.</summary>
    string Name { get; }

    /// <summary>The field delimiter of the file: <c>,</c> or <c>|</c>.</summary>
    char Delimiter { get; }

    /// <summary>The header contract: which columns the file must have and which of them are read.</summary>
    SourceColumns Columns { get; }

    /// <summary>Where the file normally comes from; stored on the run so a section can link to its source. Overridden by <c>--SourceUrl</c>.</summary>
    string? DefaultSourceUrl { get; }
}

/// <summary>
/// An enrichment source. The importer stages the whole file (binary <c>COPY</c> into <c>stage.*</c>), resolves NPIs to
/// <c>provider.id</c> and runs <see cref="MergeStatements"/> in one transaction that replaces the source's tables.
/// </summary>
public interface ISnapshotImportSource : IImportSource
{
    /// <summary>The staging tables. Dropped and recreated at the start of every run, so their shape can never be stale.</summary>
    IReadOnlyList<StageTable> StageTables { get; }

    /// <summary>
    /// The staging table whose <c>npi</c> column is matched against <c>provider</c> (the importer builds the temp table
    /// <c>npi_map(npi, provider_id)</c> from it and counts the rows with no provider as Unmatched), or null for a source
    /// that is not keyed by NPI (state boards).
    /// </summary>
    string? MatchTable { get; }

    /// <summary>
    /// The SQL that replaces the source's tables, run in order inside one transaction after <c>npi_map</c> exists.
    /// Parameters: <c>@run_id</c>, <c>@now</c>, <c>@by</c>. Statements starting with <c>INSERT</c> count towards the run's Inserted.
    /// </summary>
    IReadOnlyList<string> MergeStatements { get; }

    /// <summary>
    /// Named <c>SELECT</c> statements, each returning one number, run after staging and before the merge (the stage tables are still
    /// there). The numbers are logged, returned in the result's <c>Counters</c> and written to the run's <c>Message</c>; <c>profile</c> cannot
    /// run them (no database). Used for facts about the whole file that a row mapper cannot see, such as how many clinicians
    /// list two different medical schools.
    /// </summary>
    IReadOnlyDictionary<string, string> CounterQueries => new Dictionary<string, string>();

    /// <summary>True for a yearly dataset whose file does not state its year: the run needs <c>--DataYear</c> (the merge reads it from the run).</summary>
    bool RequiresDataYear => false;

    /// <summary>
    /// True for a source whose data comes as several files of one family (the six facility types): <c>refresh-all</c> then loads every new file whose name starts
    /// with the source's name, in name order, instead of only the last one. Each file is its own run.</summary>
    bool AcceptsSeveralFiles => false;

    /// <summary>
    /// True when the named file holds only part of the source's data, so the merge must replace just the providers it lists (the SQL reads <c>@partial</c>). Only the
    /// NPPES weekly side files are partial; every other source replaces its whole snapshot.
    /// </summary>
    bool ReplacesOnlyListedProviders(string fileName) => false;

    /// <summary>Turns one record into stage rows. Throws <see cref="RowRejectedException"/> for a row that cannot be used.</summary>
    void MapRow(SourceRow row, IStageSink sink);

    /// <summary>Called once after the last record, for sources that collapse or aggregate across rows (top 10 per NPI, totals).</summary>
    void Complete(IStageSink sink, SourceStats stats);
}

/// <summary>Counters a source and the reader share during one run; printed by <c>profile</c> and logged by <c>import</c>.</summary>
public sealed class SourceStats
{
    private readonly Dictionary<string, long> _counters = new(StringComparer.Ordinal);
    private readonly Dictionary<string, int> _truncations = new(StringComparer.Ordinal);

    public IReadOnlyDictionary<string, long> Counters => _counters;

    /// <summary>How many values were cut to fit a column, by column name.</summary>
    public IReadOnlyDictionary<string, int> Truncations => _truncations;

    public void Count(string name, long by = 1) => _counters[name] = _counters.GetValueOrDefault(name) + by;

    private readonly Dictionary<string, object> _state = new(StringComparer.Ordinal);

    /// <summary>
    /// Per-run state of a source that aggregates across rows (the source objects are shared singletons, so they must not hold it themselves).
    /// </summary>
    public T State<T>(string key, Func<T> create) where T : class
    {
        if (!_state.TryGetValue(key, out var value))
        {
            value = create();
            _state[key] = value;
        }

        return (T)value;
    }

    internal void Truncated(string column) => _truncations[column] = _truncations.GetValueOrDefault(column) + 1;
}

/// <summary>Reads the embedded SQL resources of the sources (<c>Sources/Sql/*.sql</c>).</summary>
internal static class EmbeddedSql
{
    /// <summary>The statements of an embedded script, split on lines that contain only <c>--;</c>.</summary>
    public static IReadOnlyList<string> Statements(string resourceName)
    {
        var assembly = typeof(EmbeddedSql).Assembly;
        var name = assembly.GetManifestResourceNames().SingleOrDefault(x => x.EndsWith("." + resourceName, StringComparison.Ordinal) || x == resourceName)
            ?? throw new InvalidOperationException($"Embedded SQL resource '{resourceName}' not found.");
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return Split(reader.ReadToEnd());
    }

    public static IReadOnlyList<string> Split(string script) => script
        .Replace("\r\n", "\n", StringComparison.Ordinal)
        .Split("\n--;\n", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(x => x.Length > 0)
        .ToList();
}
