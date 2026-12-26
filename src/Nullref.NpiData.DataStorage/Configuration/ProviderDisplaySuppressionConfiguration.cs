namespace Nullref.NpiData.DataStorage.Configuration;

internal class ProviderDisplaySuppressionConfiguration : IEntityTypeConfiguration<ProviderDisplaySuppression>
{
    public void Configure(EntityTypeBuilder<ProviderDisplaySuppression> builder)
    {
        // Owned child: intended Cascade. ContextBase forces Restrict on every foreign key, so the importer deletes the
        // rows itself when it replaces the source's snapshot (see Import/AGENTS.md). Keep this line: it states the intent.
        builder.HasOne(x => x.Provider)
            .WithOne(x => x.DisplaySuppression)
            .HasForeignKey<ProviderDisplaySuppression>(x => x.ProviderId)
            .HasPrincipalKey<Provider>(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
