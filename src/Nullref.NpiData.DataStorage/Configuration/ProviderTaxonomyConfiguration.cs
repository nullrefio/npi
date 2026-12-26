namespace Nullref.NpiData.DataStorage.Configuration;

internal class ProviderTaxonomyConfiguration : IEntityTypeConfiguration<ProviderTaxonomy>
{
    public void Configure(EntityTypeBuilder<ProviderTaxonomy> builder)
    {
        // Owned child: intended Cascade. ContextBase.OnModelCreating runs last and forces Restrict, so
        // the generated migration says Restrict and the importer deletes a provider's taxonomy rows
        // itself before it re-inserts them (see Import/AGENTS.md). Keep this line: it states the intent.
        builder.HasOne(x => x.Provider)
            .WithMany(x => x.ProviderTaxonomyList)
            .HasForeignKey(x => x.ProviderId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
