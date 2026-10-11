namespace Nullref.NpiData.DataStorage.Configuration;

internal class ProviderChangeConfiguration : IEntityTypeConfiguration<ProviderChange>
{
    public void Configure(EntityTypeBuilder<ProviderChange> builder)
    {
        // The feed cursor. ALWAYS (not BY DEFAULT) so nothing can write a value by accident: the importers' SQL leaves it out.
        builder.Property(x => x.Sequence).ValueGeneratedOnAdd().UseIdentityAlwaysColumn();

        // Owned child: intended Cascade. ContextBase forces Restrict on every foreign key (see Import/AGENTS.md).
        builder.HasOne(x => x.Provider)
            .WithMany()
            .HasForeignKey(x => x.ProviderId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.ImportRun)
            .WithMany()
            .HasForeignKey(x => x.ImportRunId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
