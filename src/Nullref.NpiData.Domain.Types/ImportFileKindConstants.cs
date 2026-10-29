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

    /// <summary>The Washington State Department of Health Health Care Provider Credential Data (plan X5). 27 is kept for Florida, which is not loaded.</summary>
    [Display(Name = "Washington DOH credentials")]
    [Description("The Washington State Department of Health Health Care Provider Credential Data.")]
    StateBoardWa = 28,

    /// <summary>The US Census ZCTA-to-county relationship file.</summary>
    [Display(Name = "Census ZCTA to county")]
    [Description("The US Census ZCTA-to-county relationship file.")]
    CensusZctaCounty = 20,

    /// <summary>The NPPES Practice Location Reference File (secondary practice locations, plan X1).</summary>
    [Display(Name = "NPPES practice locations")]
    [Description("The NPPES Practice Location Reference File: secondary practice locations.")]
    NppesPracticeLocation = 21,

    /// <summary>The NPPES Other Name Reference File (additional organization names, plan X1).</summary>
    [Display(Name = "NPPES other names")]
    [Description("The NPPES Other Name Reference File: additional organization names.")]
    NppesOtherName = 22,

    /// <summary>The NPPES Endpoint Reference File (Direct, FHIR and other electronic endpoints, plan X1).</summary>
    [Display(Name = "NPPES endpoints")]
    [Description("The NPPES Endpoint Reference File: electronic endpoints.")]
    NppesEndpoint = 23,

    /// <summary>The SAM.gov Exclusions public extract (daily).</summary>
    [Display(Name = "SAM.gov exclusions")]
    [Description("The SAM.gov Exclusions public extract.")]
    GsaSamExclusions = 25,

    /// <summary>A state Medicaid exclusion, suspension or termination list. One source per state (<c>StateMedicaidNy</c>, ...), all recorded under this kind.</summary>
    [Display(Name = "State Medicaid exclusion lists")]
    [Description("A state Medicaid exclusion, suspension or termination list.")]
    StateMedicaidExclusion = 26,

    /// <summary>CMS Medicare Provider and Supplier Taxonomy Crosswalk.</summary>
    [Display(Name = "Medicare specialty crosswalk")]
    [Description("CMS Medicare Provider and Supplier Taxonomy Crosswalk.")]
    CmsTaxonomyCrosswalk = 24,

    /// <summary>CMS Opioid Treatment Program Providers (Medicare-enrolled OTPs).</summary>
    [Display(Name = "Medicare opioid treatment programs")]
    [Description("CMS Opioid Treatment Program Providers.")]
    CmsOtpProviders = 29,

    /// <summary>CMS facility enrollment files (hospital, SNF, home health, hospice, RHC, FQHC): one file per run.</summary>
    [Display(Name = "Medicare facility enrollment")]
    [Description("CMS facility enrollment files (PECOS).")]
    CmsFacilityEnrollment = 30,

    /// <summary>CMS facility All Owners files (same six facility types): one file per run.</summary>
    [Display(Name = "Medicare facility owners")]
    [Description("CMS facility All Owners files (PECOS).")]
    CmsFacilityOwners = 31,

    /// <summary>CMS Clinician Public Reporting: Overall MIPS Performance.</summary>
    [Display(Name = "Clinician MIPS performance")]
    [Description("CMS Clinician Public Reporting: Overall MIPS Performance.")]
    CmsMipsClinician = 34,

    /// <summary>HRSA Medically Underserved Areas and Populations.</summary>
    [Display(Name = "HRSA underserved areas")]
    [Description("HRSA Medically Underserved Areas and Populations.")]
    HrsaMuaP = 32,

    /// <summary>HRSA health center service delivery and look-alike sites.</summary>
    [Display(Name = "HRSA health center sites")]
    [Description("HRSA health center service delivery and look-alike sites.")]
    HrsaHealthCenterSites = 33,

    /// <summary>CMS Medical Equipment Suppliers directory (DMEPOS suppliers accepting Medicare).</summary>
    [Display(Name = "Medicare equipment suppliers")]
    [Description("CMS Medical Equipment Suppliers directory.")]
    CmsDmeSuppliers = 41,

    /// <summary>CMS pending initial logging and tracking file for physicians and other practitioners.</summary>
    [Display(Name = "Pending Medicare enrollment (physicians)")]
    [Description("CMS pending initial logging and tracking file for physicians.")]
    CmsPendingPhysician = 42,

    /// <summary>CMS Revalidation Due Date List.</summary>
    [Display(Name = "Medicare revalidation due dates")]
    [Description("CMS Revalidation Due Date List.")]
    CmsRevalidationDue = 43,

    /// <summary>CMS pending initial logging and tracking file for non-physicians.</summary>
    [Display(Name = "Pending Medicare enrollment (non-physicians)")]
    [Description("CMS pending initial logging and tracking file for non-physicians.")]
    CmsPendingNonPhysician = 44,

    /// <summary>US Census American Community Survey 5-year data profile, by county and ZCTA.</summary>
    [Display(Name = "Census ACS")]
    [Description("US Census American Community Survey 5-year data profile, by county and ZCTA.")]
    CensusAcs = 45,

    /// <summary>The Census / OMB core based statistical area delineation (county to metro area).</summary>
    [Display(Name = "Census CBSA delineation")]
    [Description("The Census / OMB core based statistical area delineation.")]
    CensusCbsaDelineation = 46,

    /// <summary>BLS Occupational Employment and Wage Statistics (May estimates by metropolitan and nonmetropolitan area).</summary>
    [Display(Name = "BLS wages")]
    [Description("BLS Occupational Employment and Wage Statistics by area.")]
    BlsOews = 47,

    /// <summary>The CMS Medicare Physician Fee Schedule relative value files (RVUs, GPCIs and the locality to county crosswalk). The plan numbers this 44, which W5 had already taken.</summary>
    [Display(Name = "Medicare Physician Fee Schedule")]
    [Description("The CMS Medicare Physician Fee Schedule: relative value units, geographic practice cost indices and the locality to county crosswalk.")]
    CmsPhysicianFeeSchedule = 53,

    /// <summary>HRSA OPAIS 340B covered entities (plan W8.1).</summary>
    [Display(Name = "340B covered entities")]
    [Description("HRSA 340B Office of Pharmacy Affairs Information System covered entity export.")]
    Hrsa340B = 48,

    /// <summary>Department of Veterans Affairs health facilities from the VA Lighthouse Facilities API (plan W8.2).</summary>
    [Display(Name = "VA facilities")]
    [Description("Department of Veterans Affairs health facilities from the VA Lighthouse Facilities API.")]
    VaFacilities = 49,

    /// <summary>The Delaware Division of Professional Regulation "Professional and Occupational Licensing" file (data.delaware.gov, public domain). 27 is still held for Florida.</summary>
    [Display(Name = "Delaware professional licenses")]
    [Description("The Delaware Division of Professional Regulation Professional and Occupational Licensing file.")]
    StateBoardDe = 54,

    /// <summary>The Medicare PPEF Reassignment file: which enrollments reassign their benefits to which (plan X2). Read together with <see cref="CmsPublicEnrollment"/>.</summary>
    [Display(Name = "Medicare PPEF reassignments")]
    [Description("The Medicare PPEF Reassignment file: individual enrollments and the organizations they reassign benefits to.")]
    CmsPpefReassignment = 55,

    /// <summary>The Medicare PPEF Practice Location (Address Sub-File) file: city, state and ZIP per enrollment.</summary>
    [Display(Name = "Medicare PPEF practice locations")]
    [Description("The Medicare PPEF Practice Location file: city, state and ZIP of each enrollment.")]
    CmsPpefPracticeLocation = 56,

    /// <summary>The Medicare PPEF Secondary Specialty file.</summary>
    [Display(Name = "Medicare PPEF secondary specialties")]
    [Description("The Medicare PPEF Secondary Specialty file: further provider types of each enrollment.")]
    CmsPpefSecondarySpecialty = 57,

    /// <summary>The Medicare PPEF Additional NPIs file.</summary>
    [Display(Name = "Medicare PPEF additional NPIs")]
    [Description("The Medicare PPEF Additional NPIs file: further NPIs an enrollment bills under.")]
    CmsPpefAdditionalNpi = 58,

    /// <summary>The CMS Hospital Provider Cost Report public use file (one yearly file; staffing and finances per hospital, self-reported).</summary>
    [Display(Name = "Hospital cost reports")]
    [Description("The CMS Hospital Provider Cost Report public use file: beds, payroll FTEs, resident FTEs, salaries, contract labor and finances per hospital, self-reported to CMS.")]
    CmsHospitalCostReport = 59,

    /// <summary>The CMS Payroll Based Journal daily nurse staffing file, aggregated to one row per nursing home and quarter.</summary>
    [Display(Name = "Nursing home staffing hours (PBJ)")]
    [Description("The CMS Payroll Based Journal daily nurse staffing file: employee and contract nursing hours per nursing home, summed to quarters.")]
    CmsPbjNurseStaffing = 60,

    /// <summary>The CMS Care Compare nursing home Provider Information file.</summary>
    [Display(Name = "Nursing home provider information")]
    [Description("The CMS Care Compare nursing home Provider Information file: chain, ratings, turnover and administrators who left.")]
    CmsNursingHomeProviderInfo = 61,
}
