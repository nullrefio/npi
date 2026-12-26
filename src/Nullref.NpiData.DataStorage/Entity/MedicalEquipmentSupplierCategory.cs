namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>A kind of equipment or supply a supplier location carries (one entry of the file's supplies list).</summary>
public class MedicalEquipmentSupplierCategory : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Category = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "SupplierCategory", columnIndex: 0)]
    public Guid SupplierId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Category)]
    [Indexed(name: "SupplierCategory", columnIndex: 1)]
    public string Category { get; set; } = string.Empty;

    // Navigation properties
    public virtual MedicalEquipmentSupplier Supplier { get; set; }
}
