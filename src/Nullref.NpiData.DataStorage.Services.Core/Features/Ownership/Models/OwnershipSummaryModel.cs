using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Models;

/// <summary>
/// What CMS publishes about who owns the Medicare-enrolled facilities (plan executive phase 1, G5), counted per enrollment. For each flag an enrollment is
/// <b>yes</b> when an organization owner on it is marked yes, <b>no</b> when CMS answered for an organization owner and none says yes, and <b>not published</b> when
/// no organization owner on it has an answer (including enrollments whose owners are all people, and enrollments with no owner listed). "Not published" is not "no".
/// </summary>
[ReadOnly(true)]
public class OwnershipSummaryModel : AbstractValidatableModel, IModel
{
    /// <summary>Enrolled facilities matching the query.</summary>
    [Required]
    public int FacilityCount { get; internal set; }

    /// <summary>Enrolled facilities by type, largest first.</summary>
    [Required]
    public List<OwnershipTypeCountModel> Types { get; internal set; } = [];

    /// <summary>One row per flag (private equity, holding company, REIT, for profit, non-profit) and facility type.</summary>
    [Required]
    public List<OwnershipFlagCountModel> Flags { get; internal set; } = [];
}

[ReadOnly(true)]
public class OwnershipTypeCountModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(FacilityTypeConstants))]
    public FacilityTypeConstants FacilityType { get; internal set; }

    [Required]
    public int Count { get; internal set; }
}

/// <summary>For one flag and one facility type: enrollments where an organization owner is marked yes, where CMS answered but none says yes, and where CMS published no answer.</summary>
[ReadOnly(true)]
public class OwnershipFlagCountModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(OwnershipFlagConstants))]
    public OwnershipFlagConstants Flag { get; internal set; }

    [Required]
    [EnumDataType(typeof(FacilityTypeConstants))]
    public FacilityTypeConstants FacilityType { get; internal set; }

    [Required]
    public int Yes { get; internal set; }

    [Required]
    public int No { get; internal set; }

    [Required]
    public int NotPublished { get; internal set; }
}
