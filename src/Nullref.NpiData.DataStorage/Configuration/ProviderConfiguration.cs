namespace Nullref.NpiData.DataStorage.Configuration;

internal class ProviderConfiguration : IEntityTypeConfiguration<Provider>
{
    public void Configure(EntityTypeBuilder<Provider> builder)
    {
        // Restrict: an import run is the history of what loaded a provider and is never deleted
        // while providers still point at it. (ContextBase forces Restrict on every foreign key anyway.)
        builder.HasOne(x => x.LastImportRun)
            .WithMany(x => x.ProviderList)
            .HasForeignKey(x => x.LastImportRunId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
