using System.Globalization;

namespace Nullref.NpiData.Import.Sources;

/// <summary>What <see cref="SourceProfiler"/> found.</summary>
public sealed record SourceProfileReport(long Rows, long Rejected, IReadOnlyDictionary<string, long> StageCounts);

/// <summary>
/// <c>profile --Source=...</c> for an enrichment source: reads the file without a database and prints what an import would
/// do. Per <b>mapped</b> column: how many rows have a value, the longest value, the number of distinct values and, for a column
/// with few distinct values (a code column), the values themselves. Ignored columns are listed by name only, never read, so a
/// profile that gets committed to <c>docs/</c> never contains a date of birth or an address. Then the mapper's own outcome:
/// rejects with reasons, stage rows per table, truncations and the source's counters.
/// </summary>
public static class SourceProfiler
{
    private const int DistinctCap = 200;
    private const int ShowValuesUpTo = 40;

    public static SourceProfileReport Run(ISnapshotImportSource source, string file, long? limit, TextWriter output)
    {
        var header = CsvSourceReader.ReadHeader(file, source);
        var stats = new SourceStats();
        var sink = new BufferedStageSink(source.StageTables, null, int.MaxValue);

        var mapped = source.Columns.Expected.Where(x => source.Columns.Mapped.Contains(x) && header.Contains(x)).ToList();
        var filled = mapped.ToDictionary(x => x, _ => 0L);
        var longest = mapped.ToDictionary(x => x, _ => 0);
        var distinct = mapped.ToDictionary(x => x, _ => new Dictionary<string, long>(StringComparer.Ordinal));
        var overflow = new HashSet<string>(StringComparer.Ordinal);
        var rejectReasons = new Dictionary<string, long>(StringComparer.Ordinal);
        long rows = 0, rejected = 0;

        foreach (var record in CsvSourceReader.Read(file, source))
        {
            rows++;
            if (header.AcceptsRowLength(record.Fields.Length))
            {
                foreach (var column in mapped)
                {
                    var value = Normalizer.Clean(record.Fields[header[column]]);
                    if (value is null)
                    {
                        continue;
                    }

                    filled[column]++;
                    longest[column] = Math.Max(longest[column], value.Length);
                    if (overflow.Contains(column) || SsnGuard.LooksLikeSsn(value))
                    {
                        continue;
                    }

                    var counts = distinct[column];
                    if (counts.Count >= DistinctCap && !counts.ContainsKey(value))
                    {
                        overflow.Add(column);
                        continue;
                    }

                    counts[value] = counts.GetValueOrDefault(value) + 1;
                }
            }

            try
            {
                if (!header.AcceptsRowLength(record.Fields.Length))
                {
                    throw new RowRejectedException($"The row has {record.Fields.Length} columns, expected {header.ColumnCount}.");
                }

                var scope = new RowScope(sink);
                source.MapRow(new SourceRow(record.Row, record.Fields, header, stats), scope);
                scope.Commit();
            }
            catch (RowRejectedException ex)
            {
                rejected++;
                var key = ex.Message.Length > 100 ? ex.Message[..100] : ex.Message;
                rejectReasons[key] = rejectReasons.GetValueOrDefault(key) + 1;
            }

            if (limit is { } max && rows >= max)
            {
                break;
            }
        }

        source.Complete(sink, stats);

        output.WriteLine($"Source:          {source.Name}");
        output.WriteLine($"Rows:            {rows:N0}");
        output.WriteLine($"Rejected:        {rejected:N0}");
        foreach (var (table, count) in sink.Counts)
        {
            output.WriteLine($"Stage rows:      {count,12:N0}  stage.{table}");
        }

        output.WriteLine("Columns read (rows with a value / longest / distinct):");
        foreach (var column in mapped)
        {
            var distinctText = overflow.Contains(column) ? $">{DistinctCap}" : distinct[column].Count.ToString(CultureInfo.InvariantCulture);
            var percent = rows == 0 ? 0 : 100.0 * filled[column] / rows;
            output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"  {column,-34} {filled[column],12:N0} {percent,6:0.0}%  longest {longest[column],4}  distinct {distinctText}"));
            if (!overflow.Contains(column) && distinct[column].Count is > 0 and <= ShowValuesUpTo)
            {
                foreach (var (value, count) in distinct[column].OrderByDescending(x => x.Value).ThenBy(x => x.Key, StringComparer.Ordinal))
                {
                    output.WriteLine(string.Create(CultureInfo.InvariantCulture, $"      {count,12:N0}  {value}"));
                }
            }
        }

        var ignored = source.Columns.Ignored.Where(header.Contains).ToList();
        if (ignored.Count > 0)
        {
            output.WriteLine($"Columns in the file and never read ({ignored.Count}): {string.Join(", ", ignored)}");
        }

        foreach (var (column, count) in stats.Truncations)
        {
            output.WriteLine($"Truncated:       {count:N0} value(s) of {column}");
        }

        foreach (var (name, count) in stats.Counters.OrderBy(x => x.Key, StringComparer.Ordinal))
        {
            output.WriteLine($"Counter:         {count:N0}  {name}");
        }

        foreach (var (reason, count) in rejectReasons.OrderByDescending(x => x.Value).Take(10))
        {
            output.WriteLine($"Reject: {count:N0} x {reason}");
        }

        return new SourceProfileReport(rows, rejected, new Dictionary<string, long>(sink.Counts));
    }
}
