namespace Nullref.NpiData.Import.Tests;

public class NppesFileReaderTests
{
    [Fact]
    public void Read_Sample_ReturnsTwentyRowsWith330Columns()
    {
        var records = NppesFileReader.Read(Sample.Path).ToList();

        Assert.Equal(20, records.Count);
        Assert.Equal([1L, 2L, 3L], records.Take(3).Select(x => x.Row));
        Assert.Equal(329 + 1, records[0].Fields.Length);
        Assert.Equal(100, records[17].Fields.Length);
    }

    [Fact]
    public void Read_ResumeAtEveryRecordBoundary_ContinuesExactlyThere()
    {
        var all = NppesFileReader.Read(Sample.Path).ToList();

        foreach (var record in all)
        {
            var rest = NppesFileReader.Read(Sample.Path, record.NextOffset, record.Row).ToList();

            Assert.Equal(all.Skip((int)record.Row).Select(x => x.Row), rest.Select(x => x.Row));
            Assert.Equal(all.Skip((int)record.Row).Select(x => x.Fields[0]), rest.Select(x => x.Fields[0]));
            Assert.Equal(all.Skip((int)record.Row).Select(x => x.NextOffset), rest.Select(x => x.NextOffset));
        }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(20)]
    [InlineData(500)]
    public void Read_Skip_DropsTheFirstRecordsAndKeepsAbsoluteRowNumbers(int skip)
    {
        var all = NppesFileReader.Read(Sample.Path).ToList();

        var rest = NppesFileReader.Read(Sample.Path, skip: skip).ToList();

        Assert.Equal(all.Skip(skip).Select(x => x.Row), rest.Select(x => x.Row));
        Assert.Equal(all.Skip(skip).Select(x => x.NextOffset), rest.Select(x => x.NextOffset));
    }

    [Fact]
    public void Read_LastRecord_EndsAtFileLength()
    {
        var last = NppesFileReader.Read(Sample.Path).Last();

        Assert.Equal(new FileInfo(Sample.Path).Length, last.NextOffset);
    }

    [Fact]
    public void Read_FileWithBomAndCrlf_ResumesCorrectly()
    {
        var path = Path.Combine(Path.GetTempPath(), $"nppes-bom-{Guid.NewGuid():N}.csv");
        try
        {
            var text = File.ReadAllText(Sample.Path).Replace("\r\n", "\n").Replace("\n", "\r\n");
            File.WriteAllText(path, text, new System.Text.UTF8Encoding(true));

            var all = NppesFileReader.Read(path).ToList();
            var rest = NppesFileReader.Read(path, all[4].NextOffset, all[4].Row).ToList();

            Assert.Equal(20, all.Count);
            Assert.Equal(all.Skip(5).Select(x => x.Fields[0]), rest.Select(x => x.Fields[0]));
            Assert.Equal(new FileInfo(path).Length, all[^1].NextOffset);
            Assert.Equal(NppesColumns.Count, NppesFileReader.ReadHeader(path).ColumnCount);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
