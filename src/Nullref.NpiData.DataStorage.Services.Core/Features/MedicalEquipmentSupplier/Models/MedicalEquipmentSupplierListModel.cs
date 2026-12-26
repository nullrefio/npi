using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Models;

/// <summary>
/// One supplier location from the CMS Medical Equipment Suppliers directory (DMEPOS suppliers accepting Medicare), keyed by CMS's own id. The directory has
/// no NPI, so a supplier is never linked to a provider.
/// </summary>
[ReadOnly(true)]
public class MedicalEquipmentSupplierListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true)]
    [MaxLength(DbEntity.MedicalEquipmentSupplier.MaxLengthValues.SupplierId)]
    public string SupplierId { get; internal set; } = string.Empty;

    [Required]
    [Sortable(IsDefault = true)]
    [MaxLength(DbEntity.MedicalEquipmentSupplier.MaxLengthValues.BusinessName)]
    public string BusinessName { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.MedicalEquipmentSupplier.MaxLengthValues.PracticeName)]
    public string? PracticeName { get; internal set; }

    [MaxLength(DbEntity.MedicalEquipmentSupplier.MaxLengthValues.AddressLine1)]
    public string? AddressLine1 { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.MedicalEquipmentSupplier.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.MedicalEquipmentSupplier.MaxLengthValues.State)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.MedicalEquipmentSupplier.MaxLengthValues.Zip5)]
    public string? Zip5 { get; internal set; }

    [MaxLength(DbEntity.MedicalEquipmentSupplier.MaxLengthValues.Phone)]
    public string? Phone { get; internal set; }

    /// <summary>What the file says about accepting Medicare assignment; null when it does not say.</summary>
    public bool? AcceptsAssignment { get; internal set; }

    [LocalDateRange]
    public LocalDate? ParticipationBeginDate { get; internal set; }

    /// <summary>The certified specialties, separated by "; ", as the file lists them.</summary>
    [MaxLength(DbEntity.MedicalEquipmentSupplier.MaxLengthValues.Specialties)]
    public string? Specialties { get; internal set; }

    /// <summary>Degrees north, from the file; null when the file has none.</summary>
    public double? Latitude { get; internal set; }

    /// <summary>Degrees east, from the file; null when the file has none.</summary>
    public double? Longitude { get; internal set; }
}
