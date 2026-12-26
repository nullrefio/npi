namespace Nullref.NpiData.DataStorage.Configuration;

internal class ProviderClinicianProfileConfiguration : IEntityTypeConfiguration<ProviderClinicianProfile>
{
    public void Configure(EntityTypeBuilder<ProviderClinicianProfile> builder)
    {
        // 1:1 owned child: intended Cascade (forced to Restrict by ContextBase; the importer replaces the table as a snapshot).
        builder.HasOne(x => x.Provider)
            .WithOne(x => x.ClinicianProfile)
            .HasForeignKey<ProviderClinicianProfile>(x => x.ProviderId)
            .HasPrincipalKey<Provider>(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
