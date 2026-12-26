namespace Nullref.NpiData.DataStorage.Configuration;

internal class ImportRunErrorConfiguration : IEntityTypeConfiguration<ImportRunError>
{
    public void Configure(EntityTypeBuilder<ImportRunError> builder)
    {
        // Owned child: intended Cascade (see ProviderTaxonomyConfiguration for why the migration still says Restrict).
        builder.HasOne(x => x.ImportRun)
            .WithMany(x => x.ImportRunErrorList)
            .HasForeignKey(x => x.ImportRunId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
