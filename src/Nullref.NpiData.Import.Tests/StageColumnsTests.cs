using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.Import.Tests;

public class StageColumnsTests
{
    private static IEntityType Entity<T>()
    {
        var options = new DbContextOptionsBuilder<DataContext>().UseNpiDataNpgsql("Host=localhost;Database=unused").Options;
        using var context = new DataContext(new ContextStartup("test"), options);
        return context.GetService<IDesignTimeModel>().Model.FindEntityType(typeof(T))!;
    }

    [Fact]
    public void Provider_Columns_MatchTheEfModelExactly()
    {
        var entity = Entity<Provider>();
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var modelColumns = entity.GetProperties().Select(x => x.GetColumnName(table)!).OrderBy(x => x, StringComparer.Ordinal).ToList();

        var stageColumns = StageColumns.Provider.Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal).ToList();

        Assert.Equal(modelColumns, stageColumns);
    }

    [Fact]
    public void Provider_Table_IsNamedProvider()
    {
        Assert.Equal("provider", Entity<Provider>().GetTableName());
        Assert.Equal("provider_taxonomy", Entity<ProviderTaxonomy>().GetTableName());
    }

    [Fact]
    public void ProviderTaxonomy_ColumnsUsedByTheMerge_ExistInTheModel()
    {
        var entity = Entity<ProviderTaxonomy>();
        var table = StoreObjectIdentifier.Table(entity.GetTableName()!, entity.GetSchema());
        var columns = entity.GetProperties().Select(x => x.GetColumnName(table)).ToHashSet();

        foreach (var name in new[] { "id", "provider_id", "slot", "taxonomy_code", "license_number", "license_state_code", "is_primary", "created_by", "created_timestamp", "modified_by", "modified_timestamp" })
        {
            Assert.Contains(name, columns);
        }
    }

    [Fact]
    public void Updatable_ExcludesIdentityAndCreationAudit()
    {
        var updatable = StageColumns.Updatable.ToList();

        Assert.DoesNotContain("id", updatable);
        Assert.DoesNotContain("npi", updatable);
        Assert.DoesNotContain("created_by", updatable);
        Assert.DoesNotContain("created_timestamp", updatable);
        Assert.Contains("source_hash", updatable);
        Assert.Contains("last_import_run_id", updatable);
    }
}
