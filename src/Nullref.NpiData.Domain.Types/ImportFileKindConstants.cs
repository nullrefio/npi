namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// The kind of file an import run read. Stored in <c>import_run.file_kind</c>.
/// </summary>
public enum ImportFileKindConstants
{
    /// <summary>Not stated.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated.")]
    Unknown = 0,

    /// <summary>The NPPES monthly full replacement file.</summary>
    [Display(Name = "NPPES full file")]
    [Description("The NPPES monthly full replacement file.")]
    NppesFull = 1,

    /// <summary>An NPPES weekly incremental file.</summary>
    [Display(Name = "NPPES weekly file")]
    [Description("An NPPES weekly incremental file.")]
    NppesWeekly = 2,

    /// <summary>The NUCC health care provider taxonomy code set.</summary>
    [Display(Name = "NUCC taxonomy")]
    [Description("The NUCC health care provider taxonomy code set.")]
    NuccTaxonomy = 3,

    /// <summary>The CMS Doctors and Clinicians national file (training, groups).</summary>
    [Display(Name = "CMS Doctors and Clinicians")]
    [Description("The CMS Doctors and Clinicians national file (training, groups).")]
    CmsClinicians = 4,

    /// <summary>The CMS facility affiliation file (clinician to hospital or facility).</summary>
    [Display(Name = "CMS facility affiliations")]
    [Description("The CMS facility affiliation file (clinician to hospital or facility).")]
    CmsFacilityAffiliation = 5,

    /// <summary>CMS hospital and provider-of-services facility details.</summary>
    [Display(Name = "CMS facilities")]
    [Description("CMS hospital and provider-of-services facility details.")]
    CmsFacility = 6,

    /// <summary>The HHS-OIG List of Excluded Individuals and Entities.</summary>
    [Display(Name = "OIG exclusions (LEIE)")]
    [Description("The HHS-OIG List of Excluded Individuals and Entities.")]
    OigLeie = 7,

    /// <summary>The Medicare fee-for-service public provider enrollment file.</summary>
    [Display(Name = "Medicare public enrollment")]
    [Description("The Medicare fee-for-service public provider enrollment file.")]
    CmsPublicEnrollment = 8,

    /// <summary>The Medicare Order and Referring file.</summary>
    [Display(Name = "Medicare order and referring")]
    [Description("The Medicare Order and Referring file.")]
    CmsOrderReferring = 9,

    /// <summary>The Medicare opt-out affidavit file.</summary>
    [Display(Name = "Medicare opt-out affidavits")]
    [Description("The Medicare opt-out affidavit file.")]
    CmsOptOut = 10,

    /// <summary>The Medicare revoked providers file.</summary>
    [Display(Name = "Medicare revoked providers")]
    [Description("The Medicare revoked providers file.")]
    CmsRevoked = 11,

    /// <summary>Medicare Physician and Other Practitioners: by Provider.</summary>
    [Display(Name = "Medicare utilization by provider")]
    [Description("Medicare Physician and Other Practitioners: by Provider.")]
    CmsUtilizationByProvider = 12,

    /// <summary>Medicare Physician and Other Practitioners: by Provider and Service.</summary>
    [Display(Name = "Medicare utilization by service")]
    [Description("Medicare Physician and Other Practitioners: by Provider and Service.")]
    CmsUtilizationByService = 13,

    /// <summary>Medicare Part D Prescribers: by Provider.</summary>
    [Display(Name = "Medicare Part D prescribers")]
    [Description("Medicare Part D Prescribers: by Provider.")]
    CmsPartDByProvider = 14,

    /// <summary>ZIP code coordinates resolved through the Nullref Geolocation API gateway.</summary>
    [Display(Name = "ZIP geolocation")]
    [Description("ZIP code coordinates resolved through the Nullref Geolocation API gateway.")]
    NullrefGeolocation = 15,

    /// <summary>HRSA health professional shortage area designations.</summary>
    [Display(Name = "HRSA shortage areas")]
    [Description("HRSA health professional shortage area designations.")]
    HrsaHpsa = 16,

    /// <summary>CMS Open Payments, aggregated per provider and category.</summary>
    [Display(Name = "Open Payments")]
    [Description("CMS Open Payments, aggregated per provider and category.")]
    CmsOpenPayments = 17,

    /// <summary>The Texas Medical Board license file.</summary>
    [Display(Name = "Texas Medical Board")]
    [Description("The Texas Medical Board license file.")]
    StateBoardTx = 18,

    /// <summary>California Department of Consumer Affairs license data.</summary>
    [Display(Name = "California DCA boards")]
    [Description("California Department of Consumer Affairs license data.")]
    StateBoardCa = 19,

    /// <summary>The US Census ZCTA-to-county relationship file.</summary>
    [Display(Name = "Census ZCTA to county")]
    [Description("The US Census ZCTA-to-county relationship file.")]
    CensusZctaCounty = 20,

    /// <summary>HRSA Medically Underserved Areas and Populations.</summary>
    [Display(Name = "HRSA underserved areas")]
    [Description("HRSA Medically Underserved Areas and Populations.")]
    HrsaMuaP = 32,

    /// <summary>HRSA health center service delivery and look-alike sites.</summary>
    [Display(Name = "HRSA health center sites")]
    [Description("HRSA health center service delivery and look-alike sites.")]
    HrsaHealthCenterSites = 33,
}
