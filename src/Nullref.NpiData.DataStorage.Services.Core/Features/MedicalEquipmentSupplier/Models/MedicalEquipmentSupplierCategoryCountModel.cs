using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Models;

/// <summary>A kind of equipment or supply and how many supplier locations carry it. The values of <c>CategoryFilter</c>.</summary>
[ReadOnly(true)]
public class MedicalEquipmentSupplierCategoryCountModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.MedicalEquipmentSupplierCategory.MaxLengthValues.Category)]
    public string Category { get; internal set; } = string.Empty;

    [Required]
    public int SupplierCount { get; internal set; }
}
