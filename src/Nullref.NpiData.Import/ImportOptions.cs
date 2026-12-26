namespace Nullref.NpiData.Import;

/// <summary>Settings of one <c>import</c> run (all given on the command line, see <c>AGENTS.md</c>).</summary>
public sealed record ImportOptions
{
    public required string File { get; init; }

    /// <summary>Stop after this many data rows have been read. For a quick trial on a big file.</summary>
    public long? Limit { get; init; }

    /// <summary>Parse, map and hash every row but do not touch the database.</summary>
    public bool DryRun { get; init; }

    /// <summary>Resume at this byte offset (the <c>NEXT_OFFSET</c> a previous slice printed). 0 = from the start.</summary>
    public long StartOffset { get; init; }

    /// <summary>Data rows before <see cref="StartOffset"/> (the <c>NEXT_ROW</c> a previous slice printed), so row numbers stay absolute.</summary>
    public long StartRow { get; init; }

    /// <summary>
    /// Skip this many data records after the start position (<c>--Skip=N</c>) without mapping or loading them, for continuing a
    /// load that stopped part way when the byte offset is not known. Row numbers stay absolute. The skipped records are still parsed.
    /// </summary>
    public long Skip { get; init; }

    /// <summary>Finish the current batch and stop once this many seconds have passed. For environments with a time limit per command.</summary>
    public int? MaxSeconds { get; init; }

    public int BatchSize { get; init; } = 50_000;

    /// <summary>
    /// Ask the database which rows of a batch are already stored with the same hash and send only the others
    /// (<see cref="BatchMerger.FilterUnchanged"/>). On by default; <c>--SkipUnchanged=false</c> sends every row as before.
    /// </summary>
    public bool SkipUnchangedBeforeSending { get; init; } = true;

    /// <summary>Skip the mass-change guard (<see cref="NppesMassChangeGuard"/>) for this run: <c>--AcceptMassChange=true</c>.</summary>
    public bool AcceptMassChange { get; init; }

    /// <summary>How many sampled providers must already be stored before the guard judges a full file (tests lower it).</summary>
    public int MassChangeFloor { get; init; } = NppesMassChangeGuard.MinSampleExisting;

    /// <summary>What the <c>import_run</c> row records this file as: the monthly full file (default) or a weekly incremental file.</summary>
    public ImportFileKindConstants FileKind { get; init; } = ImportFileKindConstants.NppesFull;
}

/// <summary>The outcome of an import run, including where to resume if it stopped early.</summary>
public sealed record ImportResult
{
    public long RowsRead { get; init; }
    public int Inserted { get; init; }
    public int Updated { get; init; }
    public int Unchanged { get; init; }
    public int Rejected { get; init; }
    public bool Finished { get; init; }
    public long NextOffset { get; init; }
    public long NextRow { get; init; }
    public IReadOnlyDictionary<string, int> Truncations { get; init; } = new Dictionary<string, int>();
}
