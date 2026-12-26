using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>One facility with the number of clinicians CMS lists as affiliated with it.</summary>
[ReadOnly(true)]
public class FacilityModel : FacilityListModel
{
    /// <summary>How many providers are affiliated with this CCN (<c>GET api/v1/provider?facilityCcnFilter=...</c> lists them).</summary>
    [Required]
    public int AffiliatedProviderCount { get; internal set; }

    /// <summary>The 340B Drug Pricing Program entity that lists this facility's CCN (plan W8.1); <c>null</c> when none does, which is not a statement that the facility is outside the program.</summary>
    public Facility340BModel? Program340B { get; internal set; }

    /// <summary>The Medicare enrollment and ownership CMS lists for this CCN (plan X6.2); <c>null</c> when none does or the enrollment files are not loaded.</summary>
    public FacilityEnrollmentModel? Enrollment { get; internal set; }

    /// <summary>The hospital cost report CMS lists for this CCN (plan executive phase 1, G6); <c>null</c> when none does or the cost report file is not loaded.</summary>
    public FacilityCostReportModel? CostReport { get; internal set; }

    /// <summary>The nursing home information and nurse staffing CMS lists for this CCN (plan executive phase 1, G6); <c>null</c> when none does or neither file is loaded.</summary>
    public FacilityNursingHomeModel? NursingHome { get; internal set; }
}

/// <summary>A 340B covered entity as HRSA's OPAIS lists it. Participation in the program says nothing about the quality of care.</summary>
[ReadOnly(true)]
public class Facility340BModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Facility340BEntity.MaxLengthValues.Entity340BId)]
    public string Entity340BId { get; internal set; } = string.Empty;

    /// <summary>The entity type as HRSA writes it, for example <c>Disproportionate Share Hospital</c>.</summary>
    [Required]
    [MaxLength(DbEntity.Facility340BEntity.MaxLengthValues.EntityType)]
    public string EntityType { get; internal set; } = string.Empty;

    [LocalDateRange]
    public LocalDate? ParticipatingSince { get; internal set; }

    /// <summary>The date the entity left the program; <c>null</c> while it participates.</summary>
    [LocalDateRange]
    public LocalDate? TerminatedDate { get; internal set; }

    /// <summary>True when there is no termination date or it is still ahead.</summary>
    [Required]
    public bool IsActive { get; internal set; }

    /// <summary>The number of contract pharmacies the entity lists (a count only); <c>null</c> when the export has none.</summary>
    public int? ContractPharmacyCount { get; internal set; }
}
