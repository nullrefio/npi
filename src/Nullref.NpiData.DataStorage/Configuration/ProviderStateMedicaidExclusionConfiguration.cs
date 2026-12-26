namespace Nullref.NpiData.DataStorage.Configuration;

internal class ProviderStateMedicaidExclusionConfiguration : IEntityTypeConfiguration<ProviderStateMedicaidExclusion>
{
    public void Configure(EntityTypeBuilder<ProviderStateMedicaidExclusion> builder)
    {
        // Owned child: intended Cascade. ContextBase forces Restrict on every foreign key, so the importer deletes the
        // rows itself when it replaces the state's snapshot (see Import/AGENTS.md). Keep this line: it states the intent.
        builder.HasOne(x => x.Provider)
            .WithMany(x => x.StateMedicaidExclusionList)
            .HasForeignKey(x => x.ProviderId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
