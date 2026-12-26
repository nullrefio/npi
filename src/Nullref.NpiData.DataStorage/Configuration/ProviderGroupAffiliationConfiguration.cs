namespace Nullref.NpiData.DataStorage.Configuration;

internal class ProviderGroupAffiliationConfiguration : IEntityTypeConfiguration<ProviderGroupAffiliation>
{
    public void Configure(EntityTypeBuilder<ProviderGroupAffiliation> builder)
    {
        // Owned child: intended Cascade. ContextBase forces Restrict on every foreign key, so the importer deletes the
        // rows itself when it replaces the source's snapshot (see Import/AGENTS.md). Keep this line: it states the intent.
        builder.HasOne(x => x.Provider)
            .WithMany(x => x.GroupAffiliationList)
            .HasForeignKey(x => x.ProviderId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
