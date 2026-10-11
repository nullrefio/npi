using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.Import.Tests;

public class SuppressCommandTests
{
    private const string Npi = "1234567893";
    private static readonly DateTime Now = new(2026, 10, 11, 12, 0, 0, DateTimeKind.Utc);

    private static DataContext NewContext()
    {
        var options = new DbContextOptionsBuilder<DataContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;
        var context = new DataContext(new ContextStartup("test"), options);
        context.Provider.Add(new Provider { Npi = Npi, EntityType = NpiEntityTypeConstants.Individual, LastName = "SMITH", SourceHash = "hash", LastImportRunId = Guid.NewGuid() });
        context.SaveChanges();
        return context;
    }

    private static async Task<(int Code, string Out, string Err)> Run(DataContext context, SuppressOptions options)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        var code = await SuppressCommand.Run(context, options, Now, output, error);
        return (code, output.ToString(), error.ToString());
    }

    private static SuppressOptions Valid() => new() { Npi = Npi, Practice = true, Reason = "documented safety reason", ReviewedBy = "operator" };

    [Fact]
    public async Task Run_NewSuppression_IsStoredAndOutputNamesNoPersonalData()
    {
        using var context = NewContext();

        var (code, output, _) = await Run(context, Valid());

        Assert.Equal(SuppressCommand.Ok, code);
        var row = await context.ProviderDisplaySuppression.SingleAsync();
        Assert.True(row.SuppressPracticeAddress);
        Assert.False(row.SuppressMailingAddress);
        Assert.Equal(Now, row.RequestedDate);
        Assert.Contains("SUPPRESSION=added", output);
        Assert.DoesNotContain("safety reason", output);
        Assert.DoesNotContain("SMITH", output);
    }

    [Fact]
    public async Task Run_SecondRun_UpdatesTheSameRow()
    {
        using var context = NewContext();
        await Run(context, Valid());

        var (code, output, _) = await Run(context, Valid() with { Practice = false, Mailing = true });

        Assert.Equal(SuppressCommand.Ok, code);
        Assert.Contains("SUPPRESSION=updated", output);
        var row = await context.ProviderDisplaySuppression.SingleAsync();
        Assert.False(row.SuppressPracticeAddress);
        Assert.True(row.SuppressMailingAddress);
    }

    [Fact]
    public async Task Run_Remove_DeletesTheRowAndIsHarmlessWhenThereIsNone()
    {
        using var context = NewContext();
        await Run(context, Valid());

        var (_, removed, _) = await Run(context, new SuppressOptions { Npi = Npi, Remove = true });
        var (code, again, _) = await Run(context, new SuppressOptions { Npi = Npi, Remove = true });

        Assert.Contains("SUPPRESSION=removed", removed);
        Assert.Contains("nothing to remove", again);
        Assert.Equal(SuppressCommand.Ok, code);
        Assert.Empty(context.ProviderDisplaySuppression);
    }

    [Theory]
    [InlineData("1234567890")]
    [InlineData("abc")]
    [InlineData("")]
    public async Task Run_BadNpi_IsRejected(string npi)
    {
        using var context = NewContext();

        var (code, _, error) = await Run(context, Valid() with { Npi = npi });

        Assert.Equal(SuppressCommand.Invalid, code);
        Assert.Contains("--Npi", error);
        Assert.Empty(context.ProviderDisplaySuppression);
    }

    [Fact]
    public async Task Run_UnknownNpi_ReportsNotFound()
    {
        using var context = NewContext();

        var (code, _, error) = await Run(context, Valid() with { Npi = "1111111112" });

        Assert.Equal(SuppressCommand.NotFound, code);
        Assert.Contains("not in the provider table", error);
    }

    [Theory]
    [InlineData(false, false, "r", "w", "--Practice")]
    [InlineData(true, false, null, "w", "--Reason")]
    [InlineData(true, false, "  ", "w", "--Reason")]
    [InlineData(true, false, "r", null, "--ReviewedBy")]
    public async Task Run_MissingPieces_AreRejectedAndNothingIsStored(bool practice, bool mailing, string? reason, string? by, string expected)
    {
        using var context = NewContext();

        var (code, _, error) = await Run(context, new SuppressOptions { Npi = Npi, Practice = practice, Mailing = mailing, Reason = reason, ReviewedBy = by });

        Assert.Equal(SuppressCommand.Invalid, code);
        Assert.Contains(expected, error);
        Assert.Empty(context.ProviderDisplaySuppression);
    }

    [Fact]
    public async Task Run_TooLongReason_IsRejected()
    {
        using var context = NewContext();

        var (code, _, _) = await Run(context, Valid() with { Reason = new string('x', 501) });

        Assert.Equal(SuppressCommand.Invalid, code);
    }
}
