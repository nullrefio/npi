using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Models;

/// <summary>One supplier with every kind of equipment or supply the file lists for the location.</summary>
[ReadOnly(true)]
public class MedicalEquipmentSupplierModel : MedicalEquipmentSupplierListModel
{
    /// <summary>The kinds of equipment and supplies, sorted by name.</summary>
    [Required]
    public List<string> Categories { get; internal set; } = [];
}
