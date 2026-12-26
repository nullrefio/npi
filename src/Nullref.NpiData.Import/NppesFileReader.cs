using System.Globalization;
using System.Text;
using CsvHelper;
using CsvHelper.Configuration;

namespace Nullref.NpiData.Import;

/// <summary>One data record: its 1-based row number, the file byte offset where the NEXT record starts, and the 330 fields.</summary>
internal readonly record struct RawRecord(long Row, long NextOffset, string[] Fields);

/// <summary>
/// Streams an NPPES CSV record by record, never holding the file in memory (the file is about 11 GB), and
/// reports the byte offset after every record so an import can stop and resume at a record boundary.
/// </summary>
internal static class NppesFileReader
{
    private static readonly UTF8Encoding Utf8 = new(false);

    /// <summary>Reads and validates the header record against <see cref="NppesColumns"/>.</summary>
    public static NppesHeader ReadHeader(string path)
    {
        using var stream = Open(path);
        stream.Position = BomLength(stream);
        using var reader = new StreamReader(stream, Utf8, detectEncodingFromByteOrderMarks: false, bufferSize: 1 << 16);
        using var parser = new CsvParser(reader, CreateConfiguration());
        if (!parser.Read() || parser.Record is null)
        {
            throw new NppesFormatException("The file is empty.");
        }

        return NppesHeader.Resolve(parser.Record);
    }

    /// <summary>
    /// The data records from <paramref name="startOffset"/> (0 = the start of the file, header skipped).
    /// <paramref name="startRow"/> is the number of data rows before that offset, so row numbers stay absolute.
    /// <paramref name="skip"/> records after the start are parsed (to find the record boundaries) but not returned.
    /// </summary>
    public static IEnumerable<RawRecord> Read(string path, long startOffset = 0, long startRow = 0, long skip = 0)
    {
        using var stream = Open(path);
        var begin = startOffset > 0 ? startOffset : BomLength(stream);
        stream.Position = begin;

        using var reader = new StreamReader(stream, Utf8, detectEncodingFromByteOrderMarks: false, bufferSize: 1 << 16);
        using var parser = new CsvParser(reader, CreateConfiguration());

        if (startOffset == 0 && !parser.Read())
        {
            yield break;
        }

        var row = startRow;
        long skipped = 0;
        while (parser.Read())
        {
            var record = parser.Record;
            if (record is null)
            {
                continue;
            }

            row++;
            if (skipped < skip)
            {
                skipped++;
                continue;
            }

            yield return new RawRecord(row, begin + parser.ByteCount, record);
        }
    }

    private static FileStream Open(string path) =>
        new(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);

    private static long BomLength(Stream stream)
    {
        Span<byte> bom = stackalloc byte[3];
        var read = stream.Read(bom);
        stream.Position = 0;
        return read == 3 && bom[0] == 0xEF && bom[1] == 0xBB && bom[2] == 0xBF ? 3 : 0;
    }

    private static CsvConfiguration CreateConfiguration() => new(CultureInfo.InvariantCulture)
    {
        HasHeaderRecord = false,
        CountBytes = true,
        Encoding = Utf8,
        BadDataFound = null,
        IgnoreBlankLines = true,
    };
}
