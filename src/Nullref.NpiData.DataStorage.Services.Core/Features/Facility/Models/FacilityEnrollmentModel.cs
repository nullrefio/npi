using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>
/// What CMS's facility enrollment file says about the Medicare enrollment behind a facility (plan X6.2): the organization, its NPI and PAC ID, how it is organized
/// and who CMS lists as owner, officer or manager. It describes the enrollment, not the quality of care. <c>null</c> on <see cref="FacilityModel.Enrollment"/> when
/// no enrollment file is loaded or none lists the facility's CCN.
/// </summary>
[ReadOnly(true)]
public class FacilityEnrollmentModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentId)]
    public string EnrollmentId { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(FacilityTypeConstants))]
    public FacilityTypeConstants FacilityType { get; internal set; }

    /// <summary>The provider type as CMS writes it, for example <c>PART A PROVIDER - CRITICAL ACCESS HOSPITAL</c>.</summary>
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.ProviderType)]
    public string? ProviderType { get; internal set; }

    /// <summary>The NPI on the enrollment (the organization's NPI).</summary>
    [Required]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.Npi)]
    public string Npi { get; internal set; } = string.Empty;

    /// <summary>True when a provider with that NPI is loaded, so <c>/provider/{npi}</c> has a profile to show.</summary>
    [Required]
    public bool HasProviderProfile { get; internal set; }

    /// <summary>The organization's PAC ID, ten digits.</summary>
    [Required]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.PacId)]
    public string PacId { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.OrganizationName)]
    public string OrganizationName { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.DoingBusinessAs)]
    public string? DoingBusinessAs { get; internal set; }

    /// <summary>Corporation, LLC, partnership, government and so on, as CMS writes it.</summary>
    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.OrganizationStructure)]
    public string? OrganizationStructure { get; internal set; }

    [MaxLength(DbEntity.FacilityEnrollment.MaxLengthValues.EnrollmentState)]
    public string? EnrollmentState { get; internal set; }

    /// <summary>
    /// Everyone CMS lists for the enrollment, ownership interests first (largest percentage first), then officers, directors and managers. Empty when the owners file is
    /// not loaded. Addresses are never part of it.
    /// </summary>
    [Required]
    public List<FacilityOwnerModel> Owners { get; internal set; } = [];
}

/// <summary>
/// One person or organization CMS lists for a facility enrollment, with the role it lists them in. <b>A role is not always an ownership stake</b>: officers,
/// directors and managers are listed too, and only the roles worded "ownership interest" carry a percentage. Names are as CMS publishes them; an owner CMS lists without a name has
/// none here.
/// </summary>
[ReadOnly(true)]
public class FacilityOwnerModel : AbstractValidatableModel, IModel
{
    /// <summary>The owner's PAC ID, ten digits. The same PAC on other enrollments is the same owner (<c>GET api/v1/facility?ownerPacId=</c>).</summary>
    [Required]
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.OwnerPacId)]
    public string OwnerPacId { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(OwnerTypeConstants))]
    public OwnerTypeConstants OwnerType { get; internal set; }

    /// <summary>The organization's name or the person's name; <c>null</c> when CMS publishes none (about 9% of skilled nursing rows).</summary>
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.OwnerName)]
    public string? OwnerName { get; internal set; }

    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.OwnerTitle)]
    public string? OwnerTitle { get; internal set; }

    [Required]
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.RoleCode)]
    public string RoleCode { get; internal set; } = string.Empty;

    /// <summary>The role as CMS words it, for example <c>5% OR GREATER DIRECT OWNERSHIP INTEREST</c> or <c>CORPORATE DIRECTOR</c>.</summary>
    [Required]
    [MaxLength(DbEntity.FacilityOwner.MaxLengthValues.Role)]
    public string Role { get; internal set; } = string.Empty;

    /// <summary>0 to 100, when CMS states one.</summary>
    public decimal? OwnershipPercent { get; internal set; }

    [LocalDateRange]
    public LocalDate? AssociationDate { get; internal set; }

    // The flags CMS fills for organizations only; null for a person and when CMS leaves them empty.
    public bool? IsHoldingCompany { get; internal set; }

    public bool? IsPrivateEquity { get; internal set; }

    public bool? IsReit { get; internal set; }

    public bool? IsForProfit { get; internal set; }

    public bool? IsNonProfit { get; internal set; }

    /// <summary>On how many other enrollments (all six facility types) CMS lists this PAC ID as owner, officer or manager. Zero means this one only.</summary>
    [Required]
    public int OtherEnrollmentCount { get; internal set; }
}
