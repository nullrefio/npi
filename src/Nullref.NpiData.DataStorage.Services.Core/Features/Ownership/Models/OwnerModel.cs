using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Models;

/// <summary>
/// One organization owner and every facility enrollment CMS lists it on (plan executive phase 1, G5). <b>Neutral wording:</b> "CMS lists {name} as {role} of {n}
/// facilities". A role is not always an ownership stake: officers, directors, managers and others with control are listed too, and each row says which it is. There
/// is no page for an individual owner; the API answers 404 for the PAC ID of a person.
/// </summary>
[ReadOnly(true)]
public class OwnerModel : AbstractValidatableModel, IModel
{
    public const int MaxFacilities = 2000;
    public const int LabelMaxLength = 100;

    [Required]
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.OwnerPacId)]
    public string OwnerPacId { get; internal set; } = string.Empty;

    /// <summary>The organization's name as CMS publishes it; null when CMS publishes none.</summary>
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.OwnerName)]
    public string? Name { get; internal set; }

    /// <summary>Distinct enrollments CMS lists the owner on.</summary>
    [Required]
    public int FacilityCount { get; internal set; }

    /// <summary>True when <see cref="Facilities"/> holds only the first <see cref="MaxFacilities"/> rows.</summary>
    [Required]
    public bool FacilitiesTruncated { get; internal set; }

    // The flags as CMS published them across the owner's rows: true when any row says yes, false when CMS answered and none says yes, null when CMS left them empty.
    public bool? IsPrivateEquity { get; internal set; }

    public bool? IsHoldingCompany { get; internal set; }

    public bool? IsReit { get; internal set; }

    public bool? IsForProfit { get; internal set; }

    public bool? IsNonProfit { get; internal set; }

    [Required]
    public List<OwnershipTypeCountModel> Types { get; internal set; } = [];

    /// <summary>Enrollments by the state CMS lists on them, largest first; the label is the two-letter code.</summary>
    [Required]
    public List<OwnerCountModel> States { get; internal set; } = [];

    /// <summary>Rows by role as CMS words it.</summary>
    [Required]
    public List<OwnerCountModel> Roles { get; internal set; } = [];

    [Required]
    public List<OwnerFacilityModel> Facilities { get; internal set; } = [];

    /// <summary>The facilities that can be placed on a map: those in the facility lookup (which has a ZIP code), at the centre of their ZIP code. Enrollments the lookup does not carry are not on it.</summary>
    [Required]
    public List<OwnerPointModel> Points { get; internal set; } = [];
}

/// <summary>A facility of the owner at the centre of its ZIP code.</summary>
[ReadOnly(true)]
public class OwnerPointModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Ccn)]
    public string Ccn { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    public double Latitude { get; internal set; }

    [Required]
    public double Longitude { get; internal set; }
}

/// <summary>A label and a count (a state or a role).</summary>
[ReadOnly(true)]
public class OwnerCountModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(OwnerModel.LabelMaxLength)]
    public string Label { get; internal set; } = string.Empty;

    [Required]
    public int Count { get; internal set; }
}

/// <summary>One row CMS lists for the owner: a facility enrollment and the role the owner has on it.</summary>
[ReadOnly(true)]
public class OwnerFacilityModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentId)]
    public string EnrollmentId { get; internal set; } = string.Empty;

    /// <summary>The CCN on the enrollment, when there is one. <c>/facility/{ccn}</c> opens the facility page.</summary>
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.Ccn)]
    public string? Ccn { get; internal set; }

    [Required]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.Npi)]
    public string Npi { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.OrganizationName)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(FacilityTypeConstants))]
    public FacilityTypeConstants FacilityType { get; internal set; }

    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string? State { get; internal set; }

    [Required]
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.RoleCode)]
    public string RoleCode { get; internal set; } = string.Empty;

    /// <summary>The role as CMS words it.</summary>
    [Required]
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.Role)]
    public string Role { get; internal set; } = string.Empty;

    /// <summary>True for ownership, partnership, mortgage and security interests; false for officers, directors, managers and other control roles.</summary>
    [Required]
    public bool IsFinancialInterest { get; internal set; }

    public decimal? OwnershipPercent { get; internal set; }

    [LocalDateRange]
    public LocalDate? AssociationDate { get; internal set; }
}
