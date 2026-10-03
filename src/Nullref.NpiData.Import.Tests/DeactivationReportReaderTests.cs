using System.IO.Compression;
using System.Text;

namespace Nullref.NpiData.Import.Tests;

/// <summary>The .xlsx deactivation report reader, on small workbooks built here in the same shape CMS publishes.</summary>
public class DeactivationReportReaderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "npi-deact-" + Guid.NewGuid().ToString("N"));

    public DeactivationReportReaderTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Workbook(string sharedStrings, string sheetRows)
    {
        var path = Path.Combine(_folder, "report.xlsx");
        using var stream = File.Create(path);
        using var zip = new ZipArchive(stream, ZipArchiveMode.Create);
        Add(zip, "xl/sharedStrings.xml", $"""<?xml version="1.0" encoding="UTF-8"?><sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">{sharedStrings}</sst>""");
        Add(zip, "xl/worksheets/sheet1.xml", $"""<?xml version="1.0" encoding="UTF-8"?><worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><sheetData>{sheetRows}</sheetData></worksheet>""");
        return path;
    }

    private static void Add(ZipArchive zip, string name, string content)
    {
        using var writer = new StreamWriter(zip.CreateEntry(name).Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    [Fact]
    public void Read_CmsLayout_SkipsTitleAndHeaderAndReturnsNpiAndDate()
    {
        // Same shape as the real file: shared strings, a title row, a header row, then NPI + date text cells.
        var path = Workbook(
            "<si><t>NPPES Deactivated Records as of Sep 14 2026</t></si><si><t>NPI</t></si><si><t>NPPES Deactivation Date</t></si>"
            + "<si><t>1730979303</t></si><si><t>09/14/2026</t></si><si><t>1386161024</t></si><si><t>09/13/2026</t></si>",
            """
            <row r="1"><c r="A1" t="s"><v>0</v></c></row>
            <row r="2"><c r="A2" t="s"><v>1</v></c><c r="B2" t="s"><v>2</v></c></row>
            <row r="3"><c r="A3" t="s"><v>3</v></c><c r="B3" t="s"><v>4</v></c></row>
            <row r="4"><c r="A4" t="s"><v>5</v></c><c r="B4" t="s"><v>6</v></c></row>
            """);

        var rows = DeactivationReportReader.Read(path).ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal(new DeactivationRow(3, "1730979303", "09/14/2026"), rows[0]);
        Assert.Equal(new DeactivationRow(4, "1386161024", "09/13/2026"), rows[1]);
    }

    [Fact]
    public void Read_InlineStringsRichTextAndNumbers_AreAllUnderstood()
    {
        var path = Workbook(
            "<si><t>Title</t></si><si><t>NPI</t></si><si><t>NPPES Deactivation Date</t></si>"
            + "<si><r><t>17309</t></r><r><t>79303</t></r><rPh sb=\"0\" eb=\"1\"><t>IGNORED</t></rPh></si>",
            """
            <row r="1"><c r="A1" t="s"><v>0</v></c></row>
            <row r="2"><c r="A2" t="s"><v>1</v></c><c r="B2" t="s"><v>2</v></c></row>
            <row r="3"><c r="A3" t="s"><v>3</v></c><c r="B3" t="inlineStr"><is><t>09/14/2026</t></is></c></row>
            <row r="4"><c r="A4"><v>1386161024</v></c><c r="B4"><v>46278</v></c></row>
            """);

        var rows = DeactivationReportReader.Read(path).ToList();

        Assert.Equal(2, rows.Count);
        Assert.Equal("1730979303", rows[0].Npi);
        Assert.Equal("09/14/2026", rows[0].Date);
        Assert.Equal("1386161024", rows[1].Npi);
        Assert.Equal("09/13/2026", rows[1].Date); // Excel serial 46278 = 2026-09-13
    }

    [Fact]
    public void Read_NoHeaderRow_ThrowsFormatException()
    {
        var path = Workbook("<si><t>Something</t></si>", """<row r="1"><c r="A1" t="s"><v>0</v></c></row>""");

        var ex = Assert.Throws<NppesFormatException>(() => DeactivationReportReader.Read(path).ToList());
        Assert.Contains("header", ex.Message);
    }

    [Fact]
    public void Read_RenamedDateColumn_ThrowsFormatException()
    {
        var path = Workbook(
            "<si><t>NPI</t></si><si><t>Date of change</t></si>",
            """<row r="1"><c r="A1" t="s"><v>0</v></c><c r="B1" t="s"><v>1</v></c></row>""");

        Assert.Throws<NppesFormatException>(() => DeactivationReportReader.Read(path).ToList());
    }
}
