using Npgsql;

namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// Buffers stage rows per table and writes them with binary <c>COPY</c> whenever <paramref name="flushAt"/> rows are waiting.
/// With no connection (dry run, profile) rows are only counted.
/// </summary>
internal sealed class BufferedStageSink : IStageSink, IAsyncDisposable
{
    private readonly Dictionary<string, StageTable> _tables;
    private readonly Dictionary<string, List<object?[]>> _buffers = new(StringComparer.Ordinal);
    private readonly NpgsqlConnection? _connection;
    private readonly int _flushAt;
    private int _waiting;

    public BufferedStageSink(IReadOnlyList<StageTable> tables, NpgsqlConnection? connection, int flushAt)
    {
        _tables = tables.ToDictionary(x => x.Name, StringComparer.Ordinal);
        _connection = connection;
        _flushAt = flushAt;
        foreach (var table in tables)
        {
            _buffers[table.Name] = [];
            Counts[table.Name] = 0;
        }
    }

    /// <summary>Rows added per stage table so far.</summary>
    public Dictionary<string, long> Counts { get; } = new(StringComparer.Ordinal);

    public bool NeedsFlush => _waiting >= _flushAt;

    public void Add(string table, params object?[] values)
    {
        if (!_tables.TryGetValue(table, out var definition))
        {
            throw new InvalidOperationException($"Unknown stage table '{table}'.");
        }

        if (values.Length != definition.Columns.Count)
        {
            throw new InvalidOperationException($"Stage table '{table}' has {definition.Columns.Count} columns, got {values.Length} values.");
        }

        Counts[table]++;
        if (_connection is null)
        {
            return;
        }

        _buffers[table].Add(values);
        _waiting++;
    }

    public async Task Flush(CancellationToken cancellationToken)
    {
        if (_connection is null || _waiting == 0)
        {
            return;
        }

        foreach (var (name, rows) in _buffers)
        {
            if (rows.Count == 0)
            {
                continue;
            }

            var table = _tables[name];
            await using var writer = await _connection.BeginBinaryImportAsync(table.CopySql, cancellationToken);
            foreach (var row in rows)
            {
                await writer.StartRowAsync(cancellationToken);
                for (var i = 0; i < table.Columns.Count; i++)
                {
                    if (row[i] is null)
                    {
                        await writer.WriteNullAsync(cancellationToken);
                    }
                    else
                    {
                        await writer.WriteAsync(row[i], table.Columns[i].Type, cancellationToken);
                    }
                }
            }

            await writer.CompleteAsync(cancellationToken);
            rows.Clear();
        }

        _waiting = 0;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
