namespace Nullref.NpiData.DataStorage.Configuration;

internal class MedicalEquipmentSupplierCategoryConfiguration : IEntityTypeConfiguration<MedicalEquipmentSupplierCategory>
{
    public void Configure(EntityTypeBuilder<MedicalEquipmentSupplierCategory> builder)
    {
        // Owned child: intended Cascade. ContextBase forces Restrict on every foreign key, so the importer deletes the
        // category rows before the suppliers when it replaces the snapshot (see Import/AGENTS.md).
        builder.HasOne(x => x.Supplier)
            .WithMany(x => x.CategoryList)
            .HasForeignKey(x => x.SupplierId)
            .HasPrincipalKey(x => x.Id)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
