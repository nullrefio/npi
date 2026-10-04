namespace Nullref.NpiData.DataStorage.Configuration;

internal class ProviderPartDSummaryConfiguration : IEntityTypeConfiguration<ProviderPartDSummary>
{
    public void Configure(EntityTypeBuilder<ProviderPartDSummary> builder)
    {
        // Owned child: intended Cascade. ContextBase forces Restrict on every foreign key, so the importer deletes the
        // rows itself when it replaces the source's snapshot (see Import/AGENTS.md). Keep this line: it states the intent.
        builder.HasOne(x => x.Provider)
            .WithOne(x => x.PartDSummary)
            .HasForeignKey<ProviderPartDSummary>(x => x.ProviderId)
            .HasPrincipalKey<Provider>(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
