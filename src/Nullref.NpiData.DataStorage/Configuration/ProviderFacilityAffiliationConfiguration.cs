namespace Nullref.NpiData.DataStorage.Configuration;

internal class ProviderFacilityAffiliationConfiguration : IEntityTypeConfiguration<ProviderFacilityAffiliation>
{
    public void Configure(EntityTypeBuilder<ProviderFacilityAffiliation> builder)
    {
        // Owned child: intended Cascade. ContextBase forces Restrict on every foreign key, so the importer deletes the
        // rows itself when it replaces the source's snapshot (see Import/AGENTS.md). Keep this line: it states the intent.
        builder.HasOne(x => x.Provider)
            .WithMany(x => x.FacilityAffiliationList)
            .HasForeignKey(x => x.ProviderId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
