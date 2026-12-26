using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Models;

/// <summary>
/// What Medicare's Physician Fee Schedule pays for one code across the payment localities (plan W6). The amounts are Medicare's allowed amounts,
/// not what a provider charges and not what a patient owes. Computed from the CMS relative value and locality files; no code descriptor from the
/// AMA's CPT is included.
/// </summary>
[ReadOnly(true)]
public class FeeScheduleCodeModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.FeeScheduleRate.MaxLengthValues.HcpcsCode)]
    public string HcpcsCode { get; internal set; } = string.Empty;

    /// <summary>The fee schedule year of <see cref="Localities"/>.</summary>
    [Required]
    public int Year { get; internal set; }

    /// <summary>The year before, when it is loaded and prices this code; the <c>Previous</c> amounts of each locality come from it.</summary>
    public int? PreviousYear { get; internal set; }

    /// <summary>How CMS describes the code in the utilization files (HCPCS Level II or the public Medicare service description); null when we have no description for it.</summary>
    [MaxLength(DbEntity.ProviderTopService.MaxLengthValues.Description)]
    public string? Description { get; internal set; }

    /// <summary>Every year loaded for this code, newest first, so a page can offer them.</summary>
    [Required]
    public List<int> Years { get; internal set; } = [];

    /// <summary>The localities in state then name order.</summary>
    [Required]
    public List<FeeScheduleLocalityRateModel> Localities { get; internal set; } = [];
}

/// <summary>The amount of one code in one payment locality.</summary>
[ReadOnly(true)]
public class FeeScheduleLocalityRateModel : AbstractValidatableModel, IModel
{
    /// <summary>The Medicare Administrative Contractor number; with <see cref="LocalityCode"/> it identifies the locality.</summary>
    [Required]
    [MaxLength(DbEntity.FeeScheduleLocality.MaxLengthValues.CarrierNumber)]
    public string CarrierNumber { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.FeeScheduleLocality.MaxLengthValues.LocalityCode)]
    public string LocalityCode { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.FeeScheduleLocality.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.FeeScheduleLocality.MaxLengthValues.State)]
    public string? State { get; internal set; }

    /// <summary>How many counties the locality covers, as resolved from the CMS county file.</summary>
    [Required]
    public int CountyCount { get; internal set; }

    /// <summary>The amount when the service is done in an office or other non-facility setting; null when Medicare does not pay the code there.</summary>
    public decimal? NonFacilityAmount { get; internal set; }

    /// <summary>The amount when the service is done in a hospital or other facility; null when Medicare does not pay the code there.</summary>
    public decimal? FacilityAmount { get; internal set; }

    public decimal? PreviousNonFacilityAmount { get; internal set; }

    public decimal? PreviousFacilityAmount { get; internal set; }
}

/// <summary>The amount of one code in the locality a county belongs to; what the price map colors by.</summary>
[ReadOnly(true)]
public class FeeScheduleCountyAmountModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.FeeScheduleLocalityCounty.MaxLengthValues.CountyFips)]
    public string CountyFips { get; internal set; } = string.Empty;

    /// <summary>The locality the county belongs to: with <see cref="LocalityCode"/> it matches a row of <see cref="FeeScheduleCodeModel.Localities"/>.</summary>
    [Required]
    [MaxLength(DbEntity.FeeScheduleLocalityCounty.MaxLengthValues.CarrierNumber)]
    public string CarrierNumber { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.FeeScheduleLocalityCounty.MaxLengthValues.LocalityCode)]
    public string LocalityCode { get; internal set; } = string.Empty;

    public decimal? NonFacilityAmount { get; internal set; }

    public decimal? FacilityAmount { get; internal set; }
}

/// <summary>The amount of a code where a provider practices: the locality of its practice ZIP code's county, in the newest loaded year.</summary>
[ReadOnly(true)]
public class FeeScheduleProviderRateModel : AbstractValidatableModel, IModel
{
    [Required]
    public int Year { get; internal set; }

    [Required]
    [MaxLength(DbEntity.FeeScheduleLocality.MaxLengthValues.Name)]
    public string LocalityName { get; internal set; } = string.Empty;

    public decimal? NonFacilityAmount { get; internal set; }

    public decimal? FacilityAmount { get; internal set; }
}

/// <summary>The optional year of a fee schedule request; the newest loaded year when it is not given.</summary>
public class FeeScheduleYearQueryModel : AbstractValidatableModel, IModel
{
    [Range(1990, 2100)]
    public int? Year { get; set; }
}
