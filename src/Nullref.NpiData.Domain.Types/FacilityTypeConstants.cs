namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// The kind of facility a clinician is affiliated with (CMS Facility Affiliation file, <c>facility_type</c>) and the kind of a
/// <c>facility</c> row. Stored in <c>provider_facility_affiliation.facility_type</c> and <c>facility.facility_type</c>.
/// </summary>
public enum FacilityTypeConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>A hospital.</summary>
    [Display(Name = "Hospital")]
    [Description("A hospital.")]
    Hospital = 1,

    /// <summary>An inpatient rehabilitation facility.</summary>
    [Display(Name = "Inpatient rehabilitation facility")]
    [Description("An inpatient rehabilitation facility.")]
    InpatientRehab = 2,

    /// <summary>A long-term care hospital.</summary>
    [Display(Name = "Long-term care hospital")]
    [Description("A long-term care hospital.")]
    LongTermCare = 3,

    /// <summary>A hospice.</summary>
    [Display(Name = "Hospice")]
    [Description("A hospice.")]
    Hospice = 4,

    /// <summary>A home health agency.</summary>
    [Display(Name = "Home health agency")]
    [Description("A home health agency.")]
    HomeHealth = 5,

    /// <summary>A dialysis facility.</summary>
    [Display(Name = "Dialysis facility")]
    [Description("A dialysis facility.")]
    Dialysis = 6,

    /// <summary>A skilled nursing facility.</summary>
    [Display(Name = "Skilled nursing facility")]
    [Description("A skilled nursing facility.")]
    SkilledNursing = 7,

    /// <summary>Any other type CMS lists.</summary>
    [Display(Name = "Other")]
    [Description("Any other type CMS lists.")]
    Other = 8,

    /// <summary>A federally qualified health center (CMS facility enrollment file).</summary>
    [Display(Name = "Federally qualified health center")]
    [Description("A federally qualified health center.")]
    FederallyQualifiedHealthCenter = 9,

    /// <summary>A rural health clinic (CMS facility enrollment file).</summary>
    [Display(Name = "Rural health clinic")]
    [Description("A rural health clinic.")]
    RuralHealthClinic = 10,
}
