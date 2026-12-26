using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import.Tests.Sources;

public class SourceFrameworkTests
{
    private static readonly StubSource Stub = new();

    private static string SamplePath(string name) => Path.Combine(AppContext.BaseDirectory, "Samples", name);

    private static SourceRow Row(string headerLine, string dataLine)
    {
        var header = SourceHeader.Resolve(Stub.Columns, headerLine.Split(','));
        return new SourceRow(1, dataLine.Split(','), header, new SourceStats());
    }

    private const string FullHeader = "NPI,LABEL,DOB,PHONE,ZIP,SINCE";

    // ---- header contract ----

    [Fact]
    public void Header_ExactColumns_Resolves()
    {
        var header = SourceHeader.Resolve(Stub.Columns, FullHeader.Split(','));

        Assert.Equal(6, header.ColumnCount);
        Assert.Equal(0, header[StubSource.Npi]);
    }

    [Fact]
    public void Header_OrderAndCaseDiffer_Resolves()
    {
        var header = SourceHeader.Resolve(Stub.Columns, "since,Zip,phone,dob,label,npi".Split(','));

        Assert.Equal(5, header[StubSource.Npi]);
        Assert.Equal(0, header[StubSource.Since]);
    }

    [Fact]
    public void Header_Alias_IsAcceptedAsTheCurrentName()
    {
        var header = SourceHeader.Resolve(Stub.Columns, "National Provider ID,LABEL,DOB,PHONE,ZIP,SINCE".Split(','));

        Assert.Equal(0, header[StubSource.Npi]);
    }

    [Fact]
    public void Header_ByteOrderMarkOnFirstColumn_IsIgnored()
    {
        var header = SourceHeader.Resolve(Stub.Columns, ("﻿" + FullHeader).Split(','));

        Assert.Equal(0, header[StubSource.Npi]);
    }

    [Fact]
    public void Header_MissingRequiredColumn_Throws()
    {
        var ex = Assert.Throws<SourceFormatException>(() => SourceHeader.Resolve(Stub.Columns, "NPI,DOB,PHONE,ZIP,SINCE".Split(',')));

        Assert.Contains("missing 1 column(s): 'LABEL'", ex.Message);
    }

    [Fact]
    public void Header_MissingOptionalColumn_Resolves()
    {
        var header = SourceHeader.Resolve(Stub.Columns, "NPI,LABEL,DOB,PHONE,SINCE".Split(','));

        Assert.False(header.Contains(StubSource.Zip));
    }

    [Fact]
    public void Header_UnknownColumn_Throws()
    {
        var ex = Assert.Throws<SourceFormatException>(() => SourceHeader.Resolve(Stub.Columns, (FullHeader + ",SSN").Split(',')));

        Assert.Contains("1 unknown column(s): 'SSN'", ex.Message);
    }

    [Fact]
    public void Header_UnknownColumn_AllowedWhenTheSourceSaysSo()
    {
        var columns = new SourceColumns(["NPI", "A"], mapped: ["NPI"], allowUnknown: true);

        var header = SourceHeader.Resolve(columns, "NPI,A,NEWCOLUMN".Split(','));

        Assert.False(header.Contains("NEWCOLUMN"));
    }

    [Fact]
    public void Header_DuplicateColumn_Throws()
    {
        var ex = Assert.Throws<SourceFormatException>(() => SourceHeader.Resolve(Stub.Columns, (FullHeader + ",LABEL").Split(',')));

        Assert.Contains("duplicate column(s): 'LABEL'", ex.Message);
    }

    [Fact]
    public void Columns_MappedColumnNotInExpected_Throws()
    {
        Assert.Throws<ArgumentException>(() => new SourceColumns(["NPI"], mapped: ["NPI", "OTHER"]));
    }

    [Fact]
    public void Columns_Ignored_AreTheExpectedColumnsThatAreNotMapped()
    {
        Assert.Equal(["DOB"], Stub.Columns.Ignored);
    }

    // ---- whitelist: ignored columns cannot be read ----

    [Fact]
    public void Row_IgnoredColumn_CannotBeRead()
    {
        var row = Row(FullHeader, "1000000001,Alpha,01/02/1960,,,");

        var ex = Assert.Throws<InvalidOperationException>(() => row.Raw(StubSource.Dob));

        Assert.Contains("not mapped", ex.Message);
    }

    [Fact]
    public void Row_ColumnThatIsNotInTheFile_ReadsAsNull()
    {
        var row = Row("NPI,LABEL,DOB,PHONE,SINCE", "1000000001,Alpha,,,");

        Assert.Null(row.Code(StubSource.Zip));
    }

    // ---- SSN guard ----

    [Theory]
    [InlineData("123-45-6789")]
    [InlineData("123456789")]
    [InlineData(" 123-456789 ")]
    public void Text_SsnShapedValue_RejectsTheRowWithoutEchoingTheValue(string value)
    {
        var row = Row(FullHeader, $"1000000001,{value},,,,");

        var ex = Assert.Throws<RowRejectedException>(() => row.Text(StubSource.Label));

        Assert.DoesNotContain(value.Trim(), ex.Message);
        Assert.Contains("social security", ex.Message);
        Assert.Equal("1000000001", ex.Npi);
    }

    [Theory]
    [InlineData("12-3456789")]
    [InlineData("1234567890")]
    [InlineData("12345")]
    [InlineData("Suite 100")]
    public void Text_NotSsnShaped_IsAccepted(string value)
    {
        var row = Row(FullHeader, $"1000000001,{value},,,,");

        Assert.Equal(value, row.Text(StubSource.Label));
    }

    [Fact]
    public void Code_NineDigitZipPlusFour_IsNotGuarded()
    {
        var row = Row(FullHeader, "1000000001,x,,,303421234,");

        Assert.Equal("303421234", row.Code(StubSource.Zip));
    }

    [Fact]
    public void Int_SsnShapedGarbage_DoesNotEchoTheValue()
    {
        var header = SourceHeader.Resolve(new SourceColumns(["NPI", "N"], ["NPI", "N"], npiColumn: "NPI"), ["NPI", "N"]);
        var row = new SourceRow(1, ["1000000001", "123-45-6789"], header, new SourceStats());

        var ex = Assert.Throws<RowRejectedException>(() => row.Int("N"));

        Assert.DoesNotContain("6789", ex.Message);
    }

    // ---- value parsing ----

    [Fact]
    public void Date_BlankIsNull_ValidFormatsAreUtc_MalformedRejects()
    {
        Assert.Null(Row(FullHeader, "1000000001,x,,,,").Date(StubSource.Since));
        Assert.Equal(new DateTime(2020, 1, 15, 0, 0, 0, DateTimeKind.Utc), Row(FullHeader, "1000000001,x,,,,01/15/2020").Date(StubSource.Since));
        Assert.Equal(new DateTime(2021, 2, 3, 0, 0, 0, DateTimeKind.Utc), Row(FullHeader, "1000000001,x,,,,2021-02-03").Date(StubSource.Since));

        var ex = Assert.Throws<RowRejectedException>(() => Row(FullHeader, "1000000001,x,,,,13/45/2020").Date(StubSource.Since));
        Assert.Contains("not a valid date", ex.Message);
    }

    [Fact]
    public void Digits_KeepsOnlyDigitsAndCutsToLength()
    {
        var row = Row(FullHeader, "1000000001,x,,(404) 555-0100 x12,,");

        Assert.Equal("4045550100", row.Digits(StubSource.Phone, 10));
        Assert.Equal(1, row.Stats.Truncations["PHONE"]);
    }

    [Fact]
    public void Npi_NotTenDigits_Rejects()
    {
        Assert.Throws<RowRejectedException>(() => Row(FullHeader, "12345,x,,,,").Npi());
        Assert.Throws<RowRejectedException>(() => Row(FullHeader, "10000000AB,x,,,,").Npi());
        Assert.Equal("1000000001", Row(FullHeader, "1000000001,x,,,,").Npi());
    }

    [Fact]
    public void Text_TooLong_IsCutAndCounted()
    {
        var row = Row(FullHeader, "1000000001,ABCDEFGHIJ,,,,");

        Assert.Equal("ABCDE", row.Text(StubSource.Label, 5));
        Assert.Equal(1, row.Stats.Truncations["LABEL"]);
    }

    [Theory]
    [InlineData("1234", 1234L)]
    [InlineData("1,234.56", 1235L)]
    [InlineData("$1,234.49", 1234L)]
    [InlineData("", null)]
    public void Dollars_AreWholeDollars(string text, long? expected)
    {
        var header = SourceHeader.Resolve(new SourceColumns(["NPI", "AMT"], ["NPI", "AMT"], npiColumn: "NPI"), ["NPI", "AMT"]);
        var row = new SourceRow(1, ["1000000001", text], header, new SourceStats());

        Assert.Equal(expected, row.Dollars("AMT"));
    }

    [Theory]
    [InlineData("Y", true)]
    [InlineData("no", false)]
    [InlineData("1", true)]
    [InlineData("", null)]
    public void Bool_ReadsYesNo(string text, bool? expected)
    {
        var header = SourceHeader.Resolve(new SourceColumns(["NPI", "FLAG"], ["NPI", "FLAG"], npiColumn: "NPI"), ["NPI", "FLAG"]);
        var row = new SourceRow(1, ["1000000001", text], header, new SourceStats());

        Assert.Equal(expected, row.Bool("FLAG"));
    }

    // ---- reader ----

    [Fact]
    public void Reader_CommaFile_SkipsTheHeaderAndKeepsQuotedCommas()
    {
        var rows = CsvSourceReader.Read(SamplePath("stub-sample.csv"), Stub).ToList();

        Assert.Equal(8, rows.Count);
        Assert.Equal(1, rows[0].Row);
        Assert.Equal("Quoted, comma", rows[7].Fields[1]);
        Assert.All(rows, x => Assert.Equal(6, x.Fields.Length));
    }

    [Fact]
    public void Reader_PipeFile_UsesThePipeDelimiter()
    {
        var pipe = new StubSource { Delimiter = '|' };

        var header = CsvSourceReader.ReadHeader(SamplePath("stub-sample-pipe.csv"), pipe);
        var rows = CsvSourceReader.Read(SamplePath("stub-sample-pipe.csv"), pipe).ToList();

        Assert.Equal(6, header.ColumnCount);
        Assert.Equal(2, rows.Count);
        Assert.Equal("4045550100", rows[0].Fields[3]);
        Assert.Equal("30301", rows[1].Fields[4]);
    }

    [Fact]
    public void Reader_WrongHeader_FailsBeforeAnyRow()
    {
        var path = Path.Combine(Path.GetTempPath(), $"stub-{Guid.NewGuid():N}.csv");
        File.WriteAllText(path, "NPI,LABEL\n1000000001,x\n");
        try
        {
            Assert.Throws<SourceFormatException>(() => CsvSourceReader.ReadHeader(path, Stub));
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---- stub mapping, profile, embedded sql ----

    [Fact]
    public void Profile_StubSource_CountsRowsRejectsAndStageRows_AndNeverPrintsIgnoredColumns()
    {
        var output = new StringWriter();
        var stub = new StubSource();

        var report = SourceProfiler.Run(stub, SamplePath("stub-sample.csv"), null, output);

        // 8 rows: bad NPI (12345), SSN-shaped label, bad date => 3 rejected
        Assert.Equal(8, report.Rows);
        Assert.Equal(3, report.Rejected);
        Assert.Equal(5, report.StageCounts["stub_item"]);
        Assert.Equal(1, stub.Completed);
        var text = output.ToString();
        Assert.Contains("Columns in the file and never read (1): DOB", text);
        Assert.DoesNotContain("1960", text);
        Assert.DoesNotContain("1970", text);
        Assert.DoesNotContain("123-45-6789", text);
        Assert.Contains("social security", text);
    }

    [Fact]
    public void Profile_Limit_StopsEarly()
    {
        var report = SourceProfiler.Run(new StubSource(), SamplePath("stub-sample.csv"), 3, new StringWriter());

        Assert.Equal(3, report.Rows);
    }

    [Fact]
    public void EmbeddedSql_Split_SeparatesOnLinesWithOnlyTwoDashesAndSemicolon()
    {
        var statements = EmbeddedSql.Split("DELETE FROM a;\r\n--;\r\nINSERT INTO a SELECT 1;\n--;\n\n");

        Assert.Equal(["DELETE FROM a;", "INSERT INTO a SELECT 1;"], statements);
    }

    [Fact]
    public void Registry_KnowsNppesBothKinds_AndFindsByNameIgnoringCase()
    {
        Assert.Same(NppesSource.Full, SourceRegistry.Find("nppesfull"));
        Assert.Equal(ImportFileKindConstants.NppesWeekly, SourceRegistry.Find("NppesWeekly")!.Kind);
        Assert.Null(SourceRegistry.Find("Nope"));
    }

    [Fact]
    public void NppesSource_UsesTheExistingHeaderContract()
    {
        var header = SourceHeader.Resolve(NppesSource.Full.Columns, NppesColumns.Expected.ToList());

        Assert.Equal(NppesColumns.Count, header.ColumnCount);
        Assert.Equal(NppesColumns.Npi, NppesSource.Full.Columns.NpiColumn);
    }

    [Fact]
    public void Header_WithTrailingEmptyName_AcceptsRowsOfEitherWidth()
    {
        // HRSA's file ends its header line with a comma (66 header names, 65 values per row).
        var columns = new SourceColumns(["A", "B"], ["A"], allowUnknown: true);
        var header = SourceHeader.Resolve(columns, ["A", "B", ""]);

        Assert.Equal(2, header.ColumnCount);
        Assert.Equal(3, header.FileColumnCount);
        Assert.True(header.AcceptsRowLength(2));
        Assert.True(header.AcceptsRowLength(3));
        Assert.False(header.AcceptsRowLength(4));
        Assert.False(header.AcceptsRowLength(1));
    }
}
