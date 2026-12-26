namespace Nullref.NpiData.DataStorage.Configuration;

internal class ProviderEndpointConfiguration : IEntityTypeConfiguration<ProviderEndpoint>
{
    public void Configure(EntityTypeBuilder<ProviderEndpoint> builder)
    {
        // Owned child: intended Cascade. ContextBase forces Restrict on every foreign key, so the importer deletes the
        // rows itself when it replaces the snapshot (see Import/AGENTS.md). Keep this line: it states the intent.
        builder.HasOne(x => x.Provider)
            .WithMany(x => x.EndpointList)
            .HasForeignKey(x => x.ProviderId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
