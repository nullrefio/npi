namespace Nullref.NpiData.Import.Sources;

/// <summary>
/// Collects the stage rows one record produces and hands them to the real sink only when the mapper returns normally, so a
/// record that is rejected half way (a good group row, then a bad date) leaves nothing behind.
/// </summary>
internal sealed class RowScope(BufferedStageSink target) : IStageSink
{
    private readonly List<(string Table, object?[] Values)> _pending = [];

    public void Add(string table, params object?[] values) => _pending.Add((table, values));

    public void Commit()
    {
        foreach (var (table, values) in _pending)
        {
            target.Add(table, values);
        }

        _pending.Clear();
    }
}
