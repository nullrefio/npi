namespace Nullref.NpiData.Import;

/// <summary>The file does not have the NPPES layout this importer was written for.</summary>
public sealed class NppesFormatException(string message) : Exception(message);

/// <summary>
/// The resolved header of one NPPES file: column name to position. Built once, before any data row is
/// read, and strict on purpose: a missing or unknown column stops the import with a clear message
/// instead of silently skipping data. Column <b>order</b> is not enforced; names are.
/// </summary>
public sealed class NppesHeader
{
    private readonly Dictionary<string, int> _index;

    private NppesHeader(Dictionary<string, int> index, int columnCount)
    {
        _index = index;
        ColumnCount = columnCount;
    }

    public int ColumnCount { get; }

    public int this[string column] => _index[column];

    public bool Contains(string column) => _index.ContainsKey(column);

    public static NppesHeader Resolve(IReadOnlyList<string> headerRecord)
    {
        ArgumentNullException.ThrowIfNull(headerRecord);

        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var duplicates = new List<string>();
        for (var i = 0; i < headerRecord.Count; i++)
        {
            var name = headerRecord[i].Trim();
            if (NppesColumns.Aliases.TryGetValue(name, out var current))
            {
                name = current;
            }

            if (!index.TryAdd(name, i))
            {
                duplicates.Add(name);
            }
        }

        var expected = new HashSet<string>(NppesColumns.Expected, StringComparer.Ordinal);
        var missing = NppesColumns.Expected.Where(x => !index.ContainsKey(x)).ToList();
        var unknown = index.Keys.Where(x => !expected.Contains(x)).ToList();

        if (missing.Count > 0 || unknown.Count > 0 || duplicates.Count > 0)
        {
            var parts = new List<string>();
            if (missing.Count > 0) parts.Add($"missing {missing.Count} column(s): {Preview(missing)}");
            if (unknown.Count > 0) parts.Add($"{unknown.Count} unknown column(s): {Preview(unknown)}");
            if (duplicates.Count > 0) parts.Add($"duplicate column(s): {Preview(duplicates)}");
            throw new NppesFormatException($"The file header does not match the NPPES layout ({headerRecord.Count} columns, expected {NppesColumns.Count}): {string.Join("; ", parts)}.");
        }

        return new NppesHeader(index, headerRecord.Count);
    }

    private static string Preview(List<string> names)
        => string.Join(", ", names.Take(5).Select(x => $"'{x}'")) + (names.Count > 5 ? ", ..." : string.Empty);
}
