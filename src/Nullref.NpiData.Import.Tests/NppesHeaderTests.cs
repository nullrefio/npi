namespace Nullref.NpiData.Import.Tests;

public class NppesHeaderTests
{
    [Fact]
    public void Resolve_RealHeader_Succeeds()
    {
        var header = Sample.Header();

        Assert.Equal(NppesColumns.Count, header.ColumnCount);
        Assert.Equal(0, header[NppesColumns.Npi]);
        Assert.Equal(329, header[NppesColumns.CertificationDate]);
    }

    [Fact]
    public void Resolve_ColumnOrderDiffers_Succeeds()
    {
        var reversed = NppesColumns.Expected.Reverse().ToList();

        var header = NppesHeader.Resolve(reversed);

        Assert.Equal(329, header[NppesColumns.Npi]);
    }

    [Fact]
    public void Resolve_OldGenderColumnName_IsAcceptedAsSex()
    {
        var names = NppesColumns.Expected.Select(x => x == NppesColumns.Sex ? "Provider Gender Code" : x).ToList();

        var header = NppesHeader.Resolve(names);

        Assert.True(header.Contains(NppesColumns.Sex));
    }

    [Fact]
    public void Resolve_MissingColumn_ThrowsNamingIt()
    {
        var names = NppesColumns.Expected.Where(x => x != NppesColumns.Credential).ToList();

        var ex = Assert.Throws<NppesFormatException>(() => NppesHeader.Resolve(names));

        Assert.Contains(NppesColumns.Credential, ex.Message);
        Assert.Contains("missing", ex.Message);
    }

    [Fact]
    public void Resolve_UnknownColumn_Throws()
    {
        var names = NppesColumns.Expected.Append("Brand New Column").ToList();

        var ex = Assert.Throws<NppesFormatException>(() => NppesHeader.Resolve(names));

        Assert.Contains("Brand New Column", ex.Message);
    }

    [Fact]
    public void Resolve_DuplicateColumn_Throws()
    {
        var names = NppesColumns.Expected.Append(NppesColumns.Npi).ToList();

        var ex = Assert.Throws<NppesFormatException>(() => NppesHeader.Resolve(names));

        Assert.Contains("duplicate", ex.Message);
    }

    [Fact]
    public void Expected_Has330UniqueNames()
    {
        Assert.Equal(330, NppesColumns.Expected.Count);
        Assert.Equal(330, NppesColumns.Expected.Distinct().Count());
    }
}
