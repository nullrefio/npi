using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>One hospital or other facility from the CMS facility lookup, keyed by its six character CMS Certification Number (CCN).</summary>
[ReadOnly(true)]
public class FacilityListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true)]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Ccn)]
    public string Ccn { get; internal set; } = string.Empty;

    [Required]
    [Sortable(IsDefault = true)]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    [Sortable]
    [EnumDataType(typeof(FacilityTypeConstants))]
    public FacilityTypeConstants FacilityType { get; internal set; }

    /// <summary>For example <c>Acute Care Hospitals</c> or <c>Critical Access Hospitals</c>, as CMS writes it.</summary>
    [MaxLength(DbEntity.Facility.MaxLengthValues.HospitalType)]
    public string? HospitalType { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Ownership)]
    public string? Ownership { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.AddressLine1)]
    public string? AddressLine1 { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.Facility.MaxLengthValues.State)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.PostalCode)]
    public string? PostalCode { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Phone)]
    public string? Phone { get; internal set; }

    /// <summary>CMS overall hospital quality rating, 1 to 5 stars; null when CMS has not rated the hospital.</summary>
    public int? OverallStarRating { get; internal set; }
}
