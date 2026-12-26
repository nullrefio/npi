namespace Nullref.NpiData.Import.Tests;

public class SourceHasherTests
{
    [Fact]
    public void Compute_SameRow_SameHash()
    {
        var a = Sample.Row("1000000001");
        var b = Sample.Row("1000000001");

        Assert.Equal(SourceHasher.Compute(a), SourceHasher.Compute(b));
        Assert.Equal(a.SourceHash, SourceHasher.Compute(a));
    }

    [Fact]
    public void Compute_ChangedField_ChangesHash()
    {
        var a = Sample.Row("1000000001");

        Assert.NotEqual(a.SourceHash, SourceHasher.Compute(a with { FirstName = "Janet" }));
        Assert.NotEqual(a.SourceHash, SourceHasher.Compute(a with { LastUpdateDate = a.LastUpdateDate!.Value.AddDays(1) }));
        Assert.NotEqual(a.SourceHash, SourceHasher.Compute(a with { Taxonomies = [] }));
    }

    [Fact]
    public void Compute_NullVersusMovedValue_DoesNotCollide()
    {
        var a = Sample.Row("1000000001") with { FirstName = "x", MiddleName = null };
        var b = a with { FirstName = null, MiddleName = "x" };

        Assert.NotEqual(SourceHasher.Compute(a), SourceHasher.Compute(b));
    }

    /// <summary>
    /// Pins the hash format. If this fails you changed the field list or order: every stored hash is now stale and
    /// the next import rewrites all 9.5 million rows. Do that on purpose, then update the expected value.
    /// </summary>
    [Fact]
    public void Compute_GoldenRow_MatchesPinnedValue()
    {
        Assert.Equal("e0TwteBmin9AmTfPp4dTxEJCLssD1eIhNskao0YGtps=", Sample.Row("1000000001").SourceHash);
    }
}
