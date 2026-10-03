using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;

namespace Nullref.NpiData.Import.Sources;

/// <summary>One data record: its 1-based row number and its fields.</summary>
internal readonly record struct SourceRecord(long Row, string[] Fields);

/// <summary>
/// Streams a delimited file record by record (comma or pipe), never holding it in memory. The header is read and
/// checked against the source's <see cref="SourceColumns"/> before any data row is returned.
/// </summary>
internal static class CsvSourceReader
{
    public static SourceHeader ReadHeader(string path, IImportSource source)
    {
        using var stream = Open(path);
        using var reader = new StreamReader(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true, bufferSize: 1 << 16);
        using var parser = new CsvParser(reader, CreateConfiguration(source.Delimiter));
        if (!parser.Read() || parser.Record is null)
        {
            throw new SourceFormatException("The file is empty.");
        }

        return SourceHeader.Resolve(source.Columns, parser.Record);
    }

    public static IEnumerable<SourceRecord> Read(string path, IImportSource source)
    {
        using var stream = Open(path);
        using var reader = new StreamReader(stream, new UTF8Encoding(false), detectEncodingFromByteOrderMarks: true, bufferSize: 1 << 16);
        using var parser = new CsvParser(reader, CreateConfiguration(source.Delimiter));

        if (!parser.Read())
        {
            yield break;
        }

        long row = 0;
        while (parser.Read())
        {
            var record = parser.Record;
            if (record is null)
            {
                continue;
            }

            row++;
            yield return new SourceRecord(row, record);
        }
    }

    private static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);

    private static CsvConfiguration CreateConfiguration(char delimiter) => new(CultureInfo.InvariantCulture)
    {
        HasHeaderRecord = false,
        Delimiter = delimiter.ToString(),
        BadDataFound = null,
        IgnoreBlankLines = true,
    };
}
