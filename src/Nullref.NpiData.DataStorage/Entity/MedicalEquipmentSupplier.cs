namespace Nullref.NpiData.DataStorage.Entity;

/// <summary>
/// A supplier from the CMS Medical Equipment Suppliers directory (DMEPOS suppliers accepting Medicare). <b>The file has no NPI</b>, so a supplier is
/// never linked to a provider: it is a lookup keyed by CMS's own id. Written only by the <c>CmsDmeSuppliers</c> importer, which replaces the whole
/// table (and <see cref="MedicalEquipmentSupplierCategory"/>).
/// </summary>
public class MedicalEquipmentSupplier : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int SupplierId = 12;
        public const int BusinessName = 100;
        public const int PracticeName = 100;
        public const int AddressLine1 = 100;
        public const int City = 40;
        public const int State = 2;
        public const int Zip5 = 5;
        public const int Phone = 20;
        public const int Specialties = 250;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>CMS's <c>provider_id</c> for the supplier location.</summary>
    [Required]
    [MaxLength(MaxLengthValues.SupplierId)]
    [Indexed(isUnique: true)]
    public string SupplierId { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.BusinessName)]
    public string BusinessName { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.PracticeName)]
    public string? PracticeName { get; set; }

    [MaxLength(MaxLengthValues.AddressLine1)]
    public string? AddressLine1 { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    [MaxLength(MaxLengthValues.State)]
    [Indexed]
    public string? State { get; set; }

    [MaxLength(MaxLengthValues.Zip5)]
    [Indexed]
    public string? Zip5 { get; set; }

    [MaxLength(MaxLengthValues.Phone)]
    public string? Phone { get; set; }

    /// <summary>Null when the file does not say. False is the file saying the supplier does not accept assignment.</summary>
    public bool? AcceptsAssignment { get; set; }

    public DateTime? ParticipationBeginDate { get; set; }

    /// <summary>The certified specialties, joined with "; ", as the file lists them.</summary>
    [MaxLength(MaxLengthValues.Specialties)]
    public string? Specialties { get; set; }

    /// <summary>Degrees north, from the file; null when not stated.</summary>
    public double? Latitude { get; set; }

    /// <summary>Degrees east, from the file; null when not stated.</summary>
    public double? Longitude { get; set; }

    // Navigation properties
    public virtual List<MedicalEquipmentSupplierCategory> CategoryList { get; set; } = [];
}
