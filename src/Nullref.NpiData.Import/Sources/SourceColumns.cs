namespace Nullref.NpiData.Import.Sources;

/// <summary>The file does not have the layout the source was written for. Exit code 3.</summary>
public sealed class SourceFormatException(string message) : Exception(message);

/// <summary>
/// A source's header contract (<c>&lt;Source&gt;Columns.Expected</c> in the plan). <see cref="Expected"/> lists every column the
/// file is known to have; <see cref="Mapped"/> is the subset the mapper may read. Everything else is <b>ignored and
/// unreachable</b>: <see cref="SourceRow"/> refuses to hand out a column that is not mapped, so a field such as a date of
/// birth cannot be imported by accident (plan principle 4). Like NPPES, the check is strict: a missing or unknown column stops the
/// run before any data row is read, instead of silently skipping data. Order is not enforced; names are, compared case-insensitively.
/// </summary>
public sealed class SourceColumns
{
    public SourceColumns(
        IReadOnlyList<string> expected,
        IReadOnlyCollection<string> mapped,
        IReadOnlyCollection<string>? optional = null,
        IReadOnlyDictionary<string, string>? aliases = null,
        string? npiColumn = null,
        bool allowUnknown = false)
    {
        Expected = expected;
        Mapped = new HashSet<string>(mapped, StringComparer.OrdinalIgnoreCase);
        Optional = new HashSet<string>(optional ?? [], StringComparer.OrdinalIgnoreCase);
        Aliases = new Dictionary<string, string>(aliases ?? new Dictionary<string, string>(), StringComparer.OrdinalIgnoreCase);
        NpiColumn = npiColumn;
        AllowUnknown = allowUnknown;

        var known = new HashSet<string>(expected, StringComparer.OrdinalIgnoreCase);
        var notExpected = Mapped.Where(x => !known.Contains(x)).ToList();
        if (notExpected.Count > 0)
        {
            throw new ArgumentException($"Mapped columns must be in Expected: {string.Join(", ", notExpected)}.", nameof(mapped));
        }
    }

    /// <summary>Every column of the file (current names).</summary>
    public IReadOnlyList<string> Expected { get; }

    /// <summary>The columns a mapper may read.</summary>
    public IReadOnlySet<string> Mapped { get; }

    /// <summary>Expected columns that may be absent from a file (older vintages).</summary>
    public IReadOnlySet<string> Optional { get; }

    /// <summary>Old header name to current name.</summary>
    public IReadOnlyDictionary<string, string> Aliases { get; }

    /// <summary>The NPI column, when there is one; lets a rejected row name its NPI.</summary>
    public string? NpiColumn { get; }

    /// <summary>When true, columns not in <see cref="Expected"/> are ignored instead of stopping the run (CMS adds columns without notice).</summary>
    public bool AllowUnknown { get; }

    /// <summary>Columns that are in the file but never read.</summary>
    public IEnumerable<string> Ignored => Expected.Where(x => !Mapped.Contains(x));
}

/// <summary>The resolved header of one file: column name to position.</summary>
public sealed class SourceHeader
{
    private readonly Dictionary<string, int> _index;

    private SourceHeader(SourceColumns columns, Dictionary<string, int> index, int columnCount, int fileColumnCount)
    {
        FileColumnCount = fileColumnCount;
        Columns = columns;
        _index = index;
        ColumnCount = columnCount;
    }

    public SourceColumns Columns { get; }

    /// <summary>Columns up to the last named one. A header with trailing empty names (HRSA ends its header with a comma) is shorter here than in the file.</summary>
    public int ColumnCount { get; }

    /// <summary>Columns in the header record as written, trailing empty names included.</summary>
    public int FileColumnCount { get; }

    /// <summary>True when a data record has the named columns, or the full header width.</summary>
    public bool AcceptsRowLength(int fieldCount) => fieldCount == ColumnCount || fieldCount == FileColumnCount;

    public bool Contains(string column) => _index.ContainsKey(column);

    public int this[string column] => _index.TryGetValue(column, out var i)
        ? i
        : throw new KeyNotFoundException($"Column '{column}' is not in this file.");

    public static SourceHeader Resolve(SourceColumns columns, IReadOnlyList<string> headerRecord)
    {
        ArgumentNullException.ThrowIfNull(columns);
        ArgumentNullException.ThrowIfNull(headerRecord);

        var canonical = columns.Expected.ToDictionary(x => x, x => x, StringComparer.OrdinalIgnoreCase);
        var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var duplicates = new List<string>();
        var unknown = new List<string>();
        for (var i = 0; i < headerRecord.Count; i++)
        {
            var name = headerRecord[i].Trim().TrimStart('﻿');
            if (columns.Aliases.TryGetValue(name, out var current))
            {
                name = current;
            }

            if (!canonical.TryGetValue(name, out var known))
            {
                unknown.Add(name);
                continue;
            }

            if (!index.TryAdd(known, i))
            {
                duplicates.Add(known);
            }
        }

        var missing = columns.Expected.Where(x => !index.ContainsKey(x) && !columns.Optional.Contains(x)).ToList();
        if (columns.AllowUnknown)
        {
            unknown.Clear();
        }

        if (missing.Count > 0 || unknown.Count > 0 || duplicates.Count > 0)
        {
            var parts = new List<string>();
            if (missing.Count > 0) parts.Add($"missing {missing.Count} column(s): {Preview(missing)}");
            if (unknown.Count > 0) parts.Add($"{unknown.Count} unknown column(s): {Preview(unknown)}");
            if (duplicates.Count > 0) parts.Add($"duplicate column(s): {Preview(duplicates)}");
            throw new SourceFormatException($"The file header does not match the expected layout ({headerRecord.Count} columns, expected {columns.Expected.Count}): {string.Join("; ", parts)}.");
        }

        var named = headerRecord.Count;
        while (named > 0 && string.IsNullOrWhiteSpace(headerRecord[named - 1]))
        {
            named--;
        }

        return new SourceHeader(columns, index, named, headerRecord.Count);
    }

    private static string Preview(List<string> names)
        => string.Join(", ", names.Take(5).Select(x => $"'{x}'")) + (names.Count > 5 ? ", ..." : string.Empty);
}
