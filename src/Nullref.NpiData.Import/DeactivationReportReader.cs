using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace Nullref.NpiData.Import;

/// <summary>One data row of the deactivation report, as text. <see cref="Row"/> is the 1-based worksheet row.</summary>
internal readonly record struct DeactivationRow(long Row, string? Npi, string? Date);

/// <summary>
/// Reads the monthly NPI deactivation report. CMS publishes it as an Excel workbook (<c>.xlsx</c>) with a title row,
/// a header row (<c>NPI</c>, <c>NPPES Deactivation Date</c>) and one row per deactivated NPI, about 355,000 of them.
/// An .xlsx is a zip of XML parts, so this reads it with <see cref="XmlReader"/> and needs no spreadsheet package.
/// </summary>
internal static class DeactivationReportReader
{
    public const string NpiHeader = "NPI";
    public const string DateHeader = "NPPES Deactivation Date";

    public static IEnumerable<DeactivationRow> Read(string xlsxPath)
    {
        using var archive = ZipFile.OpenRead(xlsxPath);

        var sharedStrings = LoadSharedStrings(archive);
        var sheet = archive.Entries
            .Where(x => x.FullName.StartsWith("xl/worksheets/", StringComparison.OrdinalIgnoreCase) && x.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.FullName, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault()
            ?? throw new NppesFormatException("The deactivation report has no worksheet.");

        using var stream = sheet.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Prohibit });

        var headerSeen = false;
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "row")
            {
                continue;
            }

            var rowNumber = long.TryParse(reader.GetAttribute("r"), CultureInfo.InvariantCulture, out var r) ? r : 0;
            var cells = ReadRow(reader.ReadSubtree(), sharedStrings);

            if (!headerSeen)
            {
                if (string.Equals(cells.GetValueOrDefault('A'), NpiHeader, StringComparison.OrdinalIgnoreCase))
                {
                    var date = cells.GetValueOrDefault('B');
                    if (!string.Equals(date, DateHeader, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new NppesFormatException($"The deactivation report's second column is '{date}', expected '{DateHeader}'. CMS may have changed the report.");
                    }

                    headerSeen = true;
                }

                continue; // title row(s) above the header
            }

            if (cells.Count == 0)
            {
                continue;
            }

            yield return new DeactivationRow(rowNumber, cells.GetValueOrDefault('A'), cells.GetValueOrDefault('B'));
        }

        if (!headerSeen)
        {
            throw new NppesFormatException($"The deactivation report has no header row ('{NpiHeader}', '{DateHeader}'). CMS may have changed the report.");
        }
    }

    /// <summary>Cell text by column letter ('A', 'B', ...), resolved through the shared strings table.</summary>
    private static Dictionary<char, string> ReadRow(XmlReader row, IReadOnlyList<string> sharedStrings)
    {
        var cells = new Dictionary<char, string>();
        using (row)
        {
            row.Read(); // the <row> element itself
            while (row.Read())
            {
                if (row.NodeType != XmlNodeType.Element || row.LocalName != "c")
                {
                    continue;
                }

                var reference = row.GetAttribute("r") ?? string.Empty;
                var type = row.GetAttribute("t");
                var column = reference.Length > 0 ? char.ToUpperInvariant(reference[0]) : '?';
                var text = ReadCellText(row.ReadSubtree(), type, sharedStrings);
                if (!string.IsNullOrWhiteSpace(text))
                {
                    cells[column] = text.Trim();
                }
            }
        }

        return cells;
    }

    private static string? ReadCellText(XmlReader cell, string? type, IReadOnlyList<string> sharedStrings)
    {
        using (cell)
        {
            string? value = null;
            var inline = new StringBuilder();
            cell.Read(); // the <c> element itself
            cell.Read();
            while (!cell.EOF)
            {
                if (cell.NodeType == XmlNodeType.Element && cell.LocalName == "v")
                {
                    value = cell.ReadElementContentAsString();
                }
                else if (cell.NodeType == XmlNodeType.Element && cell.LocalName == "t")
                {
                    inline.Append(cell.ReadElementContentAsString()); // inline string: <is><t>..</t></is>
                }
                else
                {
                    cell.Read();
                }
            }

            switch (type)
            {
                case "s":
                    return int.TryParse(value, CultureInfo.InvariantCulture, out var index) && index >= 0 && index < sharedStrings.Count
                        ? sharedStrings[index]
                        : null;
                case "inlineStr":
                    return inline.ToString();
                case "str":
                    return value;
                default:
                    // A plain number. A date stored as an Excel serial becomes MM/dd/yyyy so it reads like the text dates.
                    if (value is not null && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && number is > 20000 and < 80000)
                    {
                        return DateTime.FromOADate(number).ToString("MM/dd/yyyy", CultureInfo.InvariantCulture);
                    }

                    return value;
            }
        }
    }

    private static List<string> LoadSharedStrings(ZipArchive archive)
    {
        var strings = new List<string>();
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry is null)
        {
            return strings;
        }

        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { IgnoreWhitespace = true, DtdProcessing = DtdProcessing.Prohibit });
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "si")
            {
                continue;
            }

            // An <si> is either <t>text</t> or rich text: several <r><t>..</t></r> runs. Phonetic runs (<rPh>) are not text.
            var text = new StringBuilder();
            using var item = reader.ReadSubtree();
            item.Read();
            item.Read();
            var phoneticDepth = -1;
            while (!item.EOF)
            {
                if (item.NodeType == XmlNodeType.Element && item.LocalName == "rPh" && !item.IsEmptyElement)
                {
                    phoneticDepth = item.Depth;
                    item.Read();
                }
                else if (item.NodeType == XmlNodeType.EndElement && item.LocalName == "rPh" && item.Depth == phoneticDepth)
                {
                    phoneticDepth = -1;
                    item.Read();
                }
                else if (item.NodeType == XmlNodeType.Element && item.LocalName == "t" && phoneticDepth < 0)
                {
                    text.Append(item.ReadElementContentAsString());
                }
                else
                {
                    item.Read();
                }
            }

            strings.Add(text.ToString());
        }

        return strings;
    }
}
