namespace Nullref.NpiData.DataStorage.Services.Core.Features.Source.Utilities;

/// <summary>One source's description. The load state is not here: <c>SourceService</c> joins it from <c>import_run</c>.</summary>
public sealed record SourceEntry(
    ImportFileKindConstants Kind,
    string Name,
    string Publisher,
    string Group,
    SourceKeyConstants KeyedBy,
    string UpdateSchedule,
    string Coverage,
    string? OfficialUrl);

/// <summary>A family of sources and the value it adds, in plain words.</summary>
public sealed record SourceGroupEntry(string Title, string Value);

/// <summary>
/// What the platform says about every data source it loads. One entry per <see cref="ImportFileKindConstants"/> (a test keeps it complete, and another keeps the web addresses
/// equal to the ones the importer records on a run). It describes the source, never a provider. The website's About page still has its own copy of the texts
/// (<c>Website/src/lib/sources.ts</c>); this catalog is the one the API serves, so new wording starts here.
/// </summary>
public static class SourceCatalog
{
    public static class MaxLengthValues
    {
        public const int Name = 160;
        public const int Publisher = 160;
        public const int GroupTitle = 80;
        public const int GroupValue = 400;
        public const int UpdateSchedule = 120;
        public const int Coverage = 600;
        public const int OfficialUrl = 300;
    }

    private const string Identity = "Identity and practice";
    private const string Training = "Training and affiliations";
    private const string Exclusions = "Exclusions and licenses";
    private const string Medicare = "Medicare status and activity";
    private const string Shortage = "Distance and shortage areas";
    private const string Prices = "Medicare prices";
    private const string Facilities = "Facility enrollment and ownership";
    private const string Staffing = "Staffing and finances";
    private const string Programs = "340B and VA facilities";
    private const string Area = "Area context";
    private const string Equipment = "Equipment suppliers";
    private const string Payments = "Industry payments";

    private const string CmsHome = "https://data.cms.gov/provider-characteristics/medicare-provider-supplier-enrollment";
    private const string NppesPage = "https://download.cms.gov/nppes/NPI_Files.html";
    private const string MonthlyAndWeekly = "Monthly full file, weekly updates";

    /// <summary>The families, in the order the home page shows them.</summary>
    public static IReadOnlyList<SourceGroupEntry> Groups { get; } =
    [
        new(Identity, "The registry itself: name, credentials, specialties, practice and mailing address, phone and state license numbers for every NPI."),
        new(Training, "Where a clinician went to medical school and graduated, which group practices they belong to, and which hospitals they are affiliated with."),
        new(Exclusions, "A clear notice when a provider is on the federal exclusion lists (HHS-OIG and SAM.gov) or a state Medicaid list, plus the state board’s own license status and expiry for the boards loaded."),
        new(Medicare, "Whether a provider is enrolled in Medicare, has an application pending, can order and refer, opted out or was revoked, when revalidation is due, and what they bill most often."),
        new(Shortage, "Find providers within a radius of any ZIP code, and see whether a practice is in a county with a shortage or underserved designation. The shortage map shows them county by county."),
        new(Prices, "What Medicare allows for a service in every payment locality and county, for office and facility settings, next to the previous year."),
        new(Facilities, "Who CMS lists as owner, officer, director or manager of a facility, and the other facilities that list the same owner."),
        new(Staffing, "What hospitals report to CMS about their finances and what nursing homes report about their nurse staffing, ratings and turnover."),
        new(Programs, "Whether a hospital is listed as a 340B covered entity, and a lookup of VA medical centers and clinics."),
        new(Area, "The county around a practice: population, providers per 100,000 people, and the median wage for the occupation in the metro area. A fact about the place, not the provider."),
        new(Equipment, "Medicare equipment suppliers by location, state and the kinds of equipment they carry. A separate lookup: the CMS file has no NPI."),
        new(Payments, "Totals a provider was reported to receive from drug and device companies, by category. Neutral: a payment is not evidence of wrongdoing."),
    ];

    /// <summary>Every source, grouped in the order of <see cref="Groups"/>.</summary>
    public static IReadOnlyList<SourceEntry> Entries { get; } =
    [
        // Identity and practice
        new(ImportFileKindConstants.NppesFull, "NPPES registry", "CMS", Identity, SourceKeyConstants.Npi, MonthlyAndWeekly,
            "Every NPI issued. Self-reported by providers, so it can be out of date.", NppesPage),
        new(ImportFileKindConstants.NppesWeekly, "NPPES weekly updates", "CMS", Identity, SourceKeyConstants.Npi, "Weekly, plus a monthly report of deactivations",
            "New and changed registry entries between the monthly files, and the deactivation report. The registry’s “data current as of” date follows these loads.", NppesPage),
        new(ImportFileKindConstants.NppesPracticeLocation, "NPPES practice locations", "CMS", Identity, SourceKeyConstants.Npi, MonthlyAndWeekly,
            "Secondary practice locations a provider lists beyond the main address. Self-reported, and not every provider lists any.", NppesPage),
        new(ImportFileKindConstants.NppesOtherName, "NPPES other names", "CMS", Identity, SourceKeyConstants.Npi, MonthlyAndWeekly,
            "Additional names of organizations (doing business as, former legal business name). People’s former names are in the main NPPES file.", NppesPage),
        new(ImportFileKindConstants.NppesEndpoint, "NPPES endpoints", "CMS", Identity, SourceKeyConstants.Npi, MonthlyAndWeekly,
            "Electronic addresses (such as Direct messaging or FHIR) providers chose to publish. Shown as written, never tested.", NppesPage),
        new(ImportFileKindConstants.NuccTaxonomy, "NUCC Health Care Provider Taxonomy", "National Uniform Claim Committee (NUCC)", Identity, SourceKeyConstants.Standalone, "Twice a year (January and July)",
            "The code set behind every specialty name. A code in the registry that the loaded version does not list shows as the bare code.", "https://www.nucc.org/index.php/code-sets-mainmenu-41/provider-taxonomy-mainmenu-40"),
        new(ImportFileKindConstants.CmsTaxonomyCrosswalk, "Medicare specialty to taxonomy crosswalk", "CMS", Identity, SourceKeyConstants.Standalone, "Updated by CMS from time to time",
            "Which NUCC taxonomy codes belong to each Medicare specialty code. A Medicare specialty with no NUCC equivalent is not in the lookup.", CmsHome + "/medicare-provider-and-supplier-taxonomy-crosswalk"),

        // Training and affiliations
        new(ImportFileKindConstants.CmsClinicians, "Doctors and Clinicians", "CMS", Training, SourceKeyConstants.Npi, "Monthly",
            "Clinicians who bill Medicare. A provider the file does not list may still practice.", "https://data.cms.gov/provider-data/dataset/mj5m-pzi6"),
        new(ImportFileKindConstants.CmsFacilityAffiliation, "Facility Affiliation", "CMS", Training, SourceKeyConstants.Npi, "Monthly",
            "Hospital and facility links for the clinicians above only.", "https://data.cms.gov/provider-data/dataset/27ea-46a8"),
        new(ImportFileKindConstants.CmsFacility, "Hospital General Information", "CMS", Training, SourceKeyConstants.Facility, "Quarterly",
            "Hospitals only: the lookup behind the affiliation numbers.", "https://data.cms.gov/provider-data/dataset/xubh-q36u"),

        // Exclusions and licenses
        new(ImportFileKindConstants.OigLeie, "List of Excluded Individuals and Entities", "HHS Office of Inspector General", Exclusions, SourceKeyConstants.Npi, "Monthly",
            "Matched by exact NPI only. Entries without an NPI are not linked to anyone.", "https://oig.hhs.gov/exclusions/exclusions_list.asp"),
        new(ImportFileKindConstants.GsaSamExclusions, "SAM.gov Exclusions public extract", "General Services Administration (SAM.gov)", Exclusions, SourceKeyConstants.Npi, "Daily at SAM.gov, loaded monthly",
            "Matched by exact NPI only, and the extract carries an NPI on about one entry in nine, so not being shown does not mean not on SAM.gov.", "https://sam.gov/data-services/Exclusions/Public%20V2?privacy=Public"),
        new(ImportFileKindConstants.StateMedicaidExclusion, "State Medicaid exclusion lists", "State Medicaid agencies (a few states so far; the About page lists which)", Exclusions, SourceKeyConstants.Npi, "Monthly or as each state updates",
            "Only the states listed on the About page are loaded, matched by exact NPI only. Most lists carry an NPI for some entries only, so not being shown does not mean not on a state list.", "https://omig.ny.gov/medicaid-fraud/medicaid-exclusions"),
        new(ImportFileKindConstants.StateBoardTx, "Texas Medical Board license data", "Texas Medical Board", Exclusions, SourceKeyConstants.LicenseNumber, "Daily at the board, loaded monthly",
            "Matched by license number, not NPI. Texas licenses only.", "https://data.texas.gov/"),
        new(ImportFileKindConstants.StateBoardCa, "California Department of Consumer Affairs license data", "California Department of Consumer Affairs", Exclusions, SourceKeyConstants.LicenseNumber, "Monthly",
            "Matched by license number, not NPI. California licenses only.", "https://www.dca.ca.gov/"),
        new(ImportFileKindConstants.StateBoardWa, "Washington Health Care Provider Credential Data", "Washington State Department of Health", Exclusions, SourceKeyConstants.LicenseNumber, "Daily at the Department, loaded monthly",
            "Matched by license number, not NPI. Washington licenses only: nurses, therapists, counselors and other health professions. Names and birth years in the file are never loaded.", "https://data.wa.gov/d/qxh8-f4bd"),
        new(ImportFileKindConstants.StateBoardDe, "Delaware Professional and Occupational Licensing", "Delaware Division of Professional Regulation", Exclusions, SourceKeyConstants.LicenseNumber, "Daily at the Division, loaded monthly",
            "Matched by license number, not NPI. Delaware licenses only: physicians, nurses and other health professions. Names and addresses in the file are never loaded.", "https://data.delaware.gov/d/pjnv-eaih"),

        // Medicare status and activity
        new(ImportFileKindConstants.CmsPublicEnrollment, "Medicare Public Provider Enrollment", "CMS", Medicare, SourceKeyConstants.Npi, "Monthly",
            "Medicare enrollment by state. Not being listed does not mean not enrolled.", CmsHome + "/medicare-fee-for-service-public-provider-enrollment"),
        new(ImportFileKindConstants.CmsPpefReassignment, "Medicare reassignments of benefits (PPEF)", "CMS", Medicare, SourceKeyConstants.Npi, "Quarterly",
            "Which enrolled clinicians reassign their Medicare payments to which organization. It says where a clinician bills, not who employs them. Keyed by enrollment ID and tied to NPIs through the Medicare enrollment file.", CmsHome + "/medicare-fee-for-service-public-provider-enrollment"),
        new(ImportFileKindConstants.CmsPpefPracticeLocation, "Medicare enrollment practice locations (PPEF)", "CMS", Medicare, SourceKeyConstants.Npi, "Quarterly",
            "City, state and ZIP code of each Medicare enrollment's practice locations. No street address is published.", CmsHome + "/medicare-fee-for-service-public-provider-enrollment"),
        new(ImportFileKindConstants.CmsPpefSecondarySpecialty, "Medicare secondary specialties (PPEF)", "CMS", Medicare, SourceKeyConstants.Npi, "Quarterly",
            "Further Medicare provider types of each enrollment, beyond the primary one.", CmsHome + "/medicare-fee-for-service-public-provider-enrollment"),
        new(ImportFileKindConstants.CmsPpefAdditionalNpi, "Medicare additional NPIs (PPEF)", "CMS", Medicare, SourceKeyConstants.Npi, "Quarterly",
            "Further NPIs an enrollment bills under.", CmsHome + "/medicare-fee-for-service-public-provider-enrollment"),
        new(ImportFileKindConstants.CmsOrderReferring, "Medicare Order and Referring", "CMS", Medicare, SourceKeyConstants.Npi, "Monthly",
            "Who may order and refer Medicare services.", CmsHome + "/order-and-referring"),
        new(ImportFileKindConstants.CmsOptOut, "Medicare Opt Out Affidavits", "CMS", Medicare, SourceKeyConstants.Npi, "Monthly",
            "Providers who opted out of Medicare for a period.", CmsHome + "/opt-out-affidavits"),
        new(ImportFileKindConstants.CmsOtpProviders, "Opioid Treatment Program Providers", "CMS", Medicare, SourceKeyConstants.Npi, "Weekly",
            "Programs enrolled in Medicare, by NPI. A program not in the file has no data here, which is not a statement that it is not a program.", CmsHome + "/opioid-treatment-program-providers"),
        new(ImportFileKindConstants.CmsMipsClinician, "Clinician MIPS performance (public reporting)", "CMS", Medicare, SourceKeyConstants.Npi, "Yearly",
            "Final and category scores of the latest performance year, per reporting source. A clinician not in the file has no data here. A score is not a full measure of quality.", "https://data.cms.gov/provider-data/dataset/a174-a962"),
        new(ImportFileKindConstants.CmsRevoked, "Medicare Revoked Providers", "CMS", Medicare, SourceKeyConstants.Npi, "Monthly",
            "Revocations as the file states them.", CmsHome),
        new(ImportFileKindConstants.CmsPendingPhysician, "Pending Initial Logging and Tracking: Physicians", "CMS", Medicare, SourceKeyConstants.Npi, "Twice a week at CMS, loaded monthly",
            "Providers whose initial Medicare enrollment application is pending. The file gives no date or outcome, and a provider leaves it when the application is finished.", CmsHome + "/pending-initial-logging-and-tracking-physicians"),
        new(ImportFileKindConstants.CmsPendingNonPhysician, "Pending Initial Logging and Tracking: Non-Physicians", "CMS", Medicare, SourceKeyConstants.Npi, "Twice a week at CMS, loaded monthly",
            "Non-physician practitioners and suppliers whose initial Medicare enrollment application is pending. No date or outcome.", CmsHome + "/pending-initial-logging-and-tracking-non-physicians"),
        new(ImportFileKindConstants.CmsRevalidationDue, "Revalidation Due Date List", "CMS", Medicare, SourceKeyConstants.Npi, "Monthly",
            "CMS publishes a due date for only about one enrollment in ten, and dates already past are not shown: the file does not say whether the enrollment was revalidated since.", CmsHome + "/revalidation-due-date-list"),
        new(ImportFileKindConstants.CmsUtilizationByProvider, "Medicare Physician and Other Practitioners: by Provider", "CMS", Medicare, SourceKeyConstants.Npi, "Yearly",
            "Medicare fee-for-service only. Counts under 11 are hidden. Not a measure of quality.", "https://data.cms.gov/provider-summary-by-type-of-service/medicare-physician-other-practitioners/medicare-physician-other-practitioners-by-provider"),
        new(ImportFileKindConstants.CmsUtilizationByService, "Medicare Physician and Other Practitioners: by Provider and Service", "CMS", Medicare, SourceKeyConstants.Npi, "Yearly",
            "The ten most frequent services per provider.", "https://data.cms.gov/provider-summary-by-type-of-service/medicare-physician-other-practitioners/medicare-physician-other-practitioners-by-provider-and-service"),
        new(ImportFileKindConstants.CmsPartDByProvider, "Medicare Part D Prescribers: by Provider", "CMS", Medicare, SourceKeyConstants.Npi, "Yearly",
            "Totals only. Medicare Part D only.", "https://data.cms.gov/provider-summary-by-type-of-service/medicare-part-d-prescribers/medicare-part-d-prescribers-by-provider"),

        // Distance and shortage areas
        new(ImportFileKindConstants.NullrefGeolocation, "ZIP code locations", "Nullref Geolocation service", Shortage, SourceKeyConstants.Geography, "After each registry load, for new ZIP codes",
            "The center of a ZIP code, so distances are approximate.", null),
        new(ImportFileKindConstants.CensusZctaCounty, "ZCTA to county relationship file", "US Census Bureau", Shortage, SourceKeyConstants.Geography, "Each census vintage",
            "The county holding most of a ZIP code. A ZIP code can cross county lines.", "https://www.census.gov/geographies/reference-files/time-series/geo/relationship-files.html"),
        new(ImportFileKindConstants.HrsaHpsa, "Health Professional Shortage Areas", "HRSA", Shortage, SourceKeyConstants.Geography, "Weekly",
            "County level and approximate: many designations cover only part of a county.", "https://data.hrsa.gov/data/download"),
        new(ImportFileKindConstants.HrsaMuaP, "Medically Underserved Areas and Populations", "HRSA", Shortage, SourceKeyConstants.Geography, "Weekly at HRSA, loaded monthly",
            "County level and approximate: many designations cover only part of a county or one population group.", "https://data.hrsa.gov/DataDownload/DD_Files/MUA_DET.csv"),
        new(ImportFileKindConstants.HrsaHealthCenterSites, "Health Center Service Delivery and Look-Alike Sites", "HRSA", Shortage, SourceKeyConstants.Geography, "Weekly at HRSA, loaded monthly",
            "Where the sites are, not who works at them. Counted within 10 miles of the center of a practice ZIP code.", "https://data.hrsa.gov/DataDownload/DD_Files/Health_Center_Service_Delivery_and_LookAlike_Sites.csv"),

        // Medicare prices
        new(ImportFileKindConstants.CmsPhysicianFeeSchedule, "Medicare Physician Fee Schedule", "CMS", Prices, SourceKeyConstants.Geography, "Yearly, with quarterly updates from CMS",
            "What Medicare allows for a service in each payment locality, computed from CMS’s relative values and locality factors. Not what a provider charges and not what a patient owes. Procedure code descriptions belong to the American Medical Association and are not included.", "https://www.cms.gov/medicare/payment/fee-schedules/physician/pfs-relative-value-files"),

        // Facility enrollment and ownership
        new(ImportFileKindConstants.CmsFacilityEnrollment, "Medicare facility enrollments", "CMS", Facilities, SourceKeyConstants.Npi, "Quarterly or more often",
            "The organization, NPI, PAC ID and CCN of each Medicare-enrolled facility (hospital, nursing home, home health agency, hospice, rural health clinic, health center), one file per type. A facility not in the file has no data here.", "https://data.cms.gov/provider-characteristics/hospitals-and-other-facilities"),
        new(ImportFileKindConstants.CmsFacilityOwners, "Medicare facility owners (All Owners files)", "CMS", Facilities, SourceKeyConstants.Facility, "Quarterly or more often",
            "Owners, officers, directors and managers CMS lists for each enrollment, with the role and, for ownership interests, a percentage. A role is not always an ownership stake, owner addresses are not shown, and CMS publishes some owners without a name.", "https://data.cms.gov/provider-characteristics/hospitals-and-other-facilities"),

        // Staffing and finances
        new(ImportFileKindConstants.CmsHospitalCostReport, "Hospital cost reports", "CMS", Staffing, SourceKeyConstants.Facility, "Yearly",
            "One report per hospital from the latest fiscal year in the yearly file: beds, employees, salaries, contract labor, revenue, costs and net income as the hospital reported them. Self-reported, unaudited here, and the fiscal year differs between hospitals.", "https://data.cms.gov/provider-compliance/cost-report/hospital-provider-cost-report"),
        new(ImportFileKindConstants.CmsPbjNurseStaffing, "Nursing home nurse staffing (Payroll Based Journal)", "CMS", Staffing, SourceKeyConstants.Facility, "Quarterly",
            "Nurse hours each nursing home reported from payroll, summed per quarter (daily rows are not kept): average residents, registered nurse, practical nurse and aide hours, and how many came from contract staff. The latest four quarters are kept.", "https://data.cms.gov/quality-of-care/payroll-based-journal-daily-nurse-staffing"),
        new(ImportFileKindConstants.CmsNursingHomeProviderInfo, "Nursing home ratings and turnover (Care Compare)", "CMS", Staffing, SourceKeyConstants.Facility, "Monthly",
            "Ownership type, certified beds, chain, overall and staffing star ratings, reported nurse hours per resident per day and nursing turnover for each Medicare and Medicaid nursing home. Star ratings are CMS’s and partly self-reported.", "https://data.cms.gov/provider-data/dataset/4pq5-n9py"),

        // 340B and VA facilities
        new(ImportFileKindConstants.Hrsa340B, "340B Drug Pricing Program covered entities", "HRSA Office of Pharmacy Affairs", Programs, SourceKeyConstants.Facility, "Quarterly",
            "Which entities HRSA lists as covered entities. Listing says nothing about quality or about any provider. The export has no map coordinates, so the map places an entity at the center of its ZIP code.", "https://340bopais.hrsa.gov/Reports"),
        new(ImportFileKindConstants.VaFacilities, "VA health facilities", "US Department of Veterans Affairs (Lighthouse Facilities API)", Programs, SourceKeyConstants.Standalone, "Monthly",
            "VA medical centers and clinics with the address VA publishes. A separate lookup: VA facilities are not linked to providers in the NPI registry.", "https://api.va.gov/services/va_facilities/v1/facilities?type=health"),

        // Area context
        new(ImportFileKindConstants.CensusAcs, "American Community Survey, 5-year estimates", "US Census Bureau", Area, SourceKeyConstants.Geography, "Yearly",
            "County population, age, income, insurance, disability and language, as survey estimates with a margin of error. Describes the county, never a provider.", "https://www.census.gov/data/developers/data-sets/acs-5year.html"),
        new(ImportFileKindConstants.CensusCbsaDelineation, "Metropolitan and micropolitan area delineation", "US Census Bureau (OMB)", Area, SourceKeyConstants.Geography, "When OMB revises the areas",
            "Which metro or micro area a county belongs to. A rural county may belong to none.", "https://www.census.gov/geographies/reference-files/time-series/demo/metro-micro/delineation-files.html"),
        new(ImportFileKindConstants.BlsOews, "Occupational Employment and Wage Statistics", "US Bureau of Labor Statistics", Area, SourceKeyConstants.Geography, "Yearly",
            "Wages by occupation and metro area, for all workers in the occupation. It is not what any provider earns, and a figure BLS withholds is left blank.", "https://www.bls.gov/oes/tables.htm"),

        // Equipment suppliers
        new(ImportFileKindConstants.CmsDmeSuppliers, "Medical Equipment Suppliers", "CMS", Equipment, SourceKeyConstants.Standalone, "Loaded monthly; CMS states no schedule",
            "Equipment suppliers that accept Medicare, by location. The file has no NPI, so a supplier is never linked to a provider.", "https://data.cms.gov/provider-data/dataset/ct36-nrcq"),

        // Industry payments
        new(ImportFileKindConstants.CmsOpenPayments, "Open Payments", "CMS", Payments, SourceKeyConstants.Npi, "Yearly",
            "Totals only, by category. Reporting is required by law; a payment is not evidence of wrongdoing.", "https://openpaymentsdata.cms.gov/"),
    ];

    public static SourceEntry? Find(ImportFileKindConstants kind) => Entries.FirstOrDefault(x => x.Kind == kind);
}
