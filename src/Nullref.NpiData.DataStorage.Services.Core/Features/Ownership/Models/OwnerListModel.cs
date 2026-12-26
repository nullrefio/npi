using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Models;

/// <summary>One organization owner CMS lists on facility enrollments, with how many enrollments it is listed on. A role is not always an ownership stake: officers, directors and managers count too.</summary>
[ReadOnly(true)]
public class OwnerListModel : AbstractValidatableModel, IModel
{
    /// <summary>The owner's PAC ID, ten digits.</summary>
    [Required]
    [Sortable(AppendLast = true)]
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.OwnerPacId)]
    public string OwnerPacId { get; internal set; } = string.Empty;

    /// <summary>The organization's name; null when CMS publishes none.</summary>
    [Sortable]
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.OwnerName)]
    public string? Name { get; internal set; }

    /// <summary>Enrollments CMS lists the owner on, within the type and state of the query when given.</summary>
    [Required]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    public int FacilityCount { get; internal set; }

    /// <summary>The flags CMS marked yes on any of the owner's rows. A flag that is false here may be "no" or "not published"; the owner page says which.</summary>
    [Required]
    public bool IsPrivateEquity { get; internal set; }

    [Required]
    public bool IsHoldingCompany { get; internal set; }

    [Required]
    public bool IsReit { get; internal set; }

    [Required]
    public bool IsForProfit { get; internal set; }

    [Required]
    public bool IsNonProfit { get; internal set; }

    /// <summary>The same enrollments by facility type, largest first.</summary>
    [Required]
    public List<OwnershipTypeCountModel> Types { get; internal set; } = [];
}
