using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// A HRSA Health Professional Shortage Area designation in the county of a provider's practice ZIP code. <b>Approximate:</b> many designations
/// cover only part of a county, and the county comes from the ZIP code (a ZIP can cross county lines), so this says the provider practices in a
/// county that has the designation, never that the practice is inside the shortage area. Geographic and population designations only; facility
/// designations are not linked to providers.
/// </summary>
[ReadOnly(true)]
public class ShortageAreaModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.ShortageArea.MaxLengthValues.HpsaId)]
    public string HpsaId { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(HpsaDisciplineConstants))]
    public HpsaDisciplineConstants Discipline { get; internal set; }

    [Required]
    [EnumDataType(typeof(HpsaDesignationTypeConstants))]
    public HpsaDesignationTypeConstants DesignationType { get; internal set; }

    [Required]
    [EnumDataType(typeof(HpsaStatusConstants))]
    public HpsaStatusConstants Status { get; internal set; }

    /// <summary>The HRSA priority score; null when not published.</summary>
    public int? Score { get; internal set; }

    /// <summary>HRSA's rural classification; null when not stated or partly rural.</summary>
    public bool? IsRural { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ShortageArea.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.ShortageArea.MaxLengthValues.CountyFips)]
    public string CountyFips { get; internal set; } = string.Empty;
}
