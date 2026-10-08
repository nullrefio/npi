using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Nullref.NpiData.DataStorage;
using DbEntity = Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.MockData;

/// <summary>
/// Seeds a small, deterministic, invented NPPES-shaped data set. The tests use it (in memory) and so can a
/// developer against a local database. It is idempotent by natural key (taxonomy code, NPI, import file name),
/// so running it twice adds nothing. The fixed providers are described by <see cref="MockNpis"/>; each one is
/// shaped to exercise one search or display rule. None of it is real data.
/// </summary>
public static class MockDataSeeder
{
    public const string FullFileName = "npidata_pfile_mock.csv";
    public const string TaxonomyFileName = "nucc_taxonomy_mock.csv";
    public const string FailedFileName = "npidata_weekly_mock_failed.csv";

    private static readonly DateTime RunStart = new(2026, 9, 1, 2, 0, 0, DateTimeKind.Utc);

    public static void Seed(DataContext context, int extraProviders = 0)
    {
        SeedTaxonomies(context);
        var fullRun = SeedImportRuns(context);
        SeedFixedProviders(context, fullRun);
        SeedEnrichment(context);
        if (extraProviders > 0)
        {
            SeedExtraProviders(context, fullRun, extraProviders);
        }

        SeedRunCounts(context, fullRun);
    }

    /// <summary>The importer stores the registry size on a finished run; do the same for the seeded run so the "latest import" figures are real.</summary>
    private static void SeedRunCounts(DataContext context, DbEntity.ImportRun run)
    {
        run.TotalProviders = context.Provider.Count();
        run.IndividualCount = context.Provider.Count(x => x.EntityType == NpiEntityTypeConstants.Individual);
        run.OrganizationCount = context.Provider.Count(x => x.EntityType == NpiEntityTypeConstants.Organization);
        context.SaveChanges();
    }

    private sealed record TaxonomySeed(string Code, string? Grouping, string Classification, string? Specialization, string Section)
    {
        public string DisplayName => Specialization is null ? $"{Grouping} - {Classification}" : $"{Grouping} - {Classification}, {Specialization}";
    }

    private static readonly TaxonomySeed[] Taxonomies =
    [
        new("207Q00000X", "Allopathic & Osteopathic Physicians", "Family Medicine", null, "Individual"),
        new("207R00000X", "Allopathic & Osteopathic Physicians", "Internal Medicine", null, "Individual"),
        new("207RC0000X", "Allopathic & Osteopathic Physicians", "Internal Medicine", "Cardiovascular Disease", "Individual"),
        new("208000000X", "Allopathic & Osteopathic Physicians", "Pediatrics", null, "Individual"),
        new("208D00000X", "Allopathic & Osteopathic Physicians", "General Practice", null, "Individual"),
        new("2084N0400X", "Allopathic & Osteopathic Physicians", "Psychiatry & Neurology", "Neurology", "Individual"),
        new("207X00000X", "Allopathic & Osteopathic Physicians", "Orthopaedic Surgery", null, "Individual"),
        new("363L00000X", "Physician Assistants & Advanced Practice Nursing Providers", "Nurse Practitioner", null, "Individual"),
        new("363LF0000X", "Physician Assistants & Advanced Practice Nursing Providers", "Nurse Practitioner", "Family", "Individual"),
        new("225100000X", "Respiratory, Developmental, Rehabilitative and Restorative Service Providers", "Physical Therapist", null, "Individual"),
        new("282N00000X", "Hospitals", "General Acute Care Hospital", null, "Non-Individual"),
        new("261QP2300X", "Ambulatory Health Care Facilities", "Clinic/Center", "Primary Care", "Non-Individual"),
        new("333600000X", "Suppliers", "Pharmacy", null, "Non-Individual"),
        new("174400000X", "Other Service Providers", "Specialist", null, "Individual"),
    ];

    private static void SeedTaxonomies(DataContext context)
    {
        var existing = context.Taxonomy.Select(x => x.Code).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var t in Taxonomies.Where(x => !existing.Contains(x.Code)))
        {
            context.Taxonomy.Add(new DbEntity.Taxonomy
            {
                Code = t.Code,
                Grouping = t.Grouping,
                Classification = t.Classification,
                Specialization = t.Specialization,
                DisplayName = t.DisplayName,
                Section = t.Section,
            });
        }
        context.SaveChanges();
    }

    private static DbEntity.ImportRun SeedImportRuns(DataContext context)
    {
        var full = context.ImportRun.FirstOrDefault(x => x.FileName == FullFileName);
        if (full is null)
        {
            full = new DbEntity.ImportRun
            {
                FileName = FullFileName,
                FileKind = ImportFileKindConstants.NppesFull,
                FileSizeBytes = 42_000,
                StartedTimestamp = RunStart,
                FinishedTimestamp = RunStart.AddMinutes(40),
                Status = ImportRunStatusConstants.Succeeded,
                RowsRead = MockNpis.FixedProviderCount,
                Inserted = MockNpis.FixedProviderCount,
            };
            context.ImportRun.Add(full);
        }

        if (!context.ImportRun.Any(x => x.FileName == TaxonomyFileName))
        {
            context.ImportRun.Add(new DbEntity.ImportRun
            {
                FileName = TaxonomyFileName,
                FileKind = ImportFileKindConstants.NuccTaxonomy,
                FileSizeBytes = 900,
                StartedTimestamp = RunStart.AddDays(-1),
                FinishedTimestamp = RunStart.AddDays(-1).AddSeconds(3),
                Status = ImportRunStatusConstants.Succeeded,
                RowsRead = Taxonomies.Length,
                Inserted = Taxonomies.Length,
            });
        }

        if (!context.ImportRun.Any(x => x.FileName == FailedFileName))
        {
            var failed = new DbEntity.ImportRun
            {
                FileName = FailedFileName,
                FileKind = ImportFileKindConstants.NppesWeekly,
                FileSizeBytes = 1_200,
                StartedTimestamp = RunStart.AddDays(7),
                FinishedTimestamp = RunStart.AddDays(7).AddMinutes(1),
                Status = ImportRunStatusConstants.Failed,
                RowsRead = 10,
                Rejected = 2,
                Message = "Stopped after 2 rejected rows.",
            };
            failed.ImportRunErrorList.Add(new DbEntity.ImportRunError { RowNumber = 4, Npi = "1234567890", Message = "The NPI check digit is wrong." });
            failed.ImportRunErrorList.Add(new DbEntity.ImportRunError { RowNumber = 9, Message = "The row has 12 fields, expected 330." });
            context.ImportRun.Add(failed);
        }

        context.SaveChanges();
        return full;
    }

    private sealed class Spec
    {
        public required string Npi { get; init; }
        public NpiEntityTypeConstants EntityType { get; init; } = NpiEntityTypeConstants.Individual;
        public string? Last { get; init; }
        public string? First { get; init; }
        public string? Middle { get; init; }
        public string? Suffix { get; init; }
        public string? Org { get; init; }
        public string? Credential { get; init; }
        public ProviderSexConstants Sex { get; init; } = ProviderSexConstants.Unknown;
        public string? OtherLast { get; init; }
        public string? OtherFirst { get; init; }
        public ProviderOtherNameTypeConstants? OtherNameType { get; init; }
        public string? City { get; init; }
        public string? State { get; init; }
        public string? Zip { get; init; }
        public string? Country { get; init; } = "US";
        public string? Phone { get; init; }
        public string? MailCity { get; init; }
        public string? MailState { get; init; }
        public string? MailZip { get; init; }
        public string? OfficialFirst { get; init; }
        public string? OfficialLast { get; init; }
        public string? OfficialTitle { get; init; }
        public string? OfficialPhone { get; init; }
        public (string Code, string? LicState, string? LicNumber, bool Primary)[] Taxonomy { get; init; } = [];
        public DateTime? Enumerated { get; init; }
        public DateTime? Updated { get; init; }
        public DateTime? Deactivated { get; init; }
        public DateTime? Reactivated { get; init; }
    }

    private static DateTime D(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    private static List<Spec> FixedSpecs() =>
    [
        new() { Npi = MockNpis.SmithJane, Last = "SMITH", First = "JANE", Middle = "A", Credential = "MD", Sex = ProviderSexConstants.Female, City = "ATLANTA", State = "GA", Zip = "30342", Phone = "4045550101",
                Taxonomy = [("207Q00000X", "GA", "12345", true)] },
        new() { Npi = MockNpis.SmithJohn, Last = "SMITH", First = "JOHN", Credential = "D.O.", Sex = ProviderSexConstants.Male, City = "ATLANTA", State = "GA", Zip = "30303", Phone = "4045550102",
                Taxonomy = [("207RC0000X", "GA", "22222", true), ("207R00000X", "FL", "33333", false)] },
        new() { Npi = MockNpis.JonesMaria, Last = "JONES", First = "MARIA", Credential = "N.P.", Sex = ProviderSexConstants.Female, City = "AUSTIN", State = "TX", Zip = "78701", Phone = "5125550103",
                Taxonomy = [("363LF0000X", "TX", "44444", true)] },
        new() { Npi = MockNpis.WilliamsBrownAnn, Last = "WILLIAMS-BROWN", First = "ANN", Credential = "MD", Sex = ProviderSexConstants.Female, OtherLast = "WILLIS", OtherNameType = ProviderOtherNameTypeConstants.FormerName, City = "CHICAGO", State = "IL", Zip = "60601", Phone = "3125550104",
                Taxonomy = [("207R00000X", "IL", "55555", true)] },
        new() { Npi = MockNpis.TaylorAlex, Last = "TAYLOR", First = "ALEX", Credential = "P.T.", Sex = ProviderSexConstants.NotSpecified, City = "SEATTLE", State = "WA", Zip = "98101", Phone = "2065550105",
                Taxonomy = [("225100000X", "WA", "66666", true)] },
        new() { Npi = MockNpis.LeeSam, Last = "LEE", First = "SAM", City = "SEATTLE", State = "WA", Zip = "98109", Phone = "2065550106",
                Taxonomy = [("208D00000X", null, null, true)] },
        new() { Npi = MockNpis.AcmePrimaryCare, EntityType = NpiEntityTypeConstants.Organization, Org = "ACME PRIMARY CARE LLC", City = "AUSTIN", State = "TX", Zip = "78701", Phone = "5125550107",
                OfficialFirst = "BOB", OfficialLast = "JONES", OfficialTitle = "MANAGER", OfficialPhone = "5125550199",
                Taxonomy = [("261QP2300X", "TX", "77777", true)] },
        new() { Npi = MockNpis.GeneralHospital, EntityType = NpiEntityTypeConstants.Organization, Org = "GENERAL HOSPITAL OF ATLANTA", City = "ATLANTA", State = "GA", Zip = "30303", Phone = "4045550108",
                MailCity = "MARIETTA", MailState = "GA", MailZip = "30060", Taxonomy = [("282N00000X", null, null, true)] },
        new() { Npi = MockNpis.MainStreetPharmacy, EntityType = NpiEntityTypeConstants.Organization, Org = "MAIN STREET PHARMACY", City = "MIAMI", State = "FL", Zip = "33101", Phone = "3055550109",
                Taxonomy = [("333600000X", "FL", "88888", true)] },
        new() { Npi = MockNpis.AdamsCarlDeactivated, Last = "ADAMS", First = "CARL", Credential = "MD", Sex = ProviderSexConstants.Male, City = "PHOENIX", State = "AZ", Zip = "85001", Phone = "6025550110",
                Taxonomy = [("207X00000X", "AZ", "10101", true)], Deactivated = D(2020, 6, 30) },
        new() { Npi = MockNpis.BakerDanaReactivated, Last = "BAKER", First = "DANA", Credential = "MD", Sex = ProviderSexConstants.Female, City = "PORTLAND", State = "OR", Zip = "97201", Phone = "5035550111",
                Taxonomy = [("207Q00000X", "OR", "20202", true)], Deactivated = D(2019, 1, 1), Reactivated = D(2020, 2, 2) },
        new() { Npi = MockNpis.DeactivatedNpiOnly, EntityType = NpiEntityTypeConstants.Unknown, Country = null, Deactivated = D(2018, 5, 1) },
        new() { Npi = MockNpis.MullerHansForeign, Last = "MULLER", First = "HANS", Credential = "MD", Sex = ProviderSexConstants.Male, City = "TORONTO", State = "ON", Zip = "M5V2T6", Country = "CA", Phone = "4165550113",
                Taxonomy = [("207Q00000X", null, null, true)] },
        new() { Npi = MockNpis.DavisPriyaTwoAddresses, Last = "DAVIS", First = "PRIYA", Credential = "MD", Sex = ProviderSexConstants.Female, City = "DENVER", State = "CO", Zip = "80202", Phone = "3035550114",
                MailCity = "BOULDER", MailState = "CO", MailZip = "80301", Taxonomy = [("207Q00000X", "CO", "30303", true)] },
        new() { Npi = MockNpis.GarciaLuisThreeTaxonomies, Last = "GARCIA", First = "LUIS", Credential = "MD", Sex = ProviderSexConstants.Male, City = "MIAMI", State = "FL", Zip = "33130", Phone = "3055550115",
                Taxonomy = [("207Q00000X", "FL", "40404", false), ("208000000X", "FL", "40404", true), ("208D00000X", null, null, false)] },
        new() { Npi = MockNpis.SmithRobertDallas, Last = "SMITH", First = "ROBERT", Credential = "MD", Sex = ProviderSexConstants.Male, City = "DALLAS", State = "TX", Zip = "75201", Phone = "2145550116",
                Taxonomy = [("207Q00000X", "TX", "50505", true)] },
        new() { Npi = MockNpis.PatelAnilMd, Last = "PATEL", First = "ANIL", Credential = "MD", Sex = ProviderSexConstants.Male, City = "ATLANTA", State = "GA", Zip = "30342", Phone = "4045550117",
                Taxonomy = [("207R00000X", "GA", "60606", true)] },
        new() { Npi = MockNpis.NguyenLinhMdDots, Last = "NGUYEN", First = "LINH", Credential = "M.D.", Sex = ProviderSexConstants.Female, City = "HOUSTON", State = "TX", Zip = "77002", Phone = "7135550118",
                Taxonomy = [("207Q00000X", "TX", "70707", true)] },
        new() { Npi = MockNpis.OConnorSmithPatrick, Last = "O'CONNOR-SMITH", First = "PATRICK", Middle = "MICHAEL", Suffix = "III", Credential = "MD", Sex = ProviderSexConstants.Male, City = "BOSTON", State = "MA", Zip = "02101", Phone = "6175550119",
                Taxonomy = [("207X00000X", "MA", "80808", true)] },
        new() { Npi = MockNpis.WrightEveNoTaxonomy, Last = "WRIGHT", First = "EVE", Credential = "MD", Sex = ProviderSexConstants.Female, City = "ATLANTA", State = "GA", Zip = "30303", Phone = "4045550120" },
        new() { Npi = MockNpis.SmithersAlan, Last = "SMITHERS", First = "ALAN", Credential = "MD", Sex = ProviderSexConstants.Male, City = "ATLANTA", State = "GA", Zip = "30303", Phone = "4045550121",
                Taxonomy = [("207Q00000X", "GA", "90909", true)] },
        new() { Npi = MockNpis.KimGraceCardio, Last = "KIM", First = "GRACE", Credential = "MD", Sex = ProviderSexConstants.Female, City = "HOUSTON", State = "TX", Zip = "77002", Phone = "7135550122",
                Taxonomy = [("207RC0000X", "TX", "11111", true)] },
        new() { Npi = MockNpis.KimDanielPeds, Last = "KIM", First = "DANIEL", Credential = "MD", Sex = ProviderSexConstants.Male, City = "HOUSTON", State = "TX", Zip = "77030", Phone = "7135550123",
                Taxonomy = [("208000000X", "TX", "12121", true)] },
        new() { Npi = MockNpis.OkaforChidiRecent, Last = "OKAFOR", First = "CHIDI", Credential = "MD", Sex = ProviderSexConstants.Male, City = "HOUSTON", State = "TX", Zip = "77002", Phone = "7135550124",
                Taxonomy = [("207Q00000X", "TX", "13131", true)], Enumerated = D(2024, 3, 15), Updated = D(2026, 4, 1) },
        new() { Npi = MockNpis.RossiMarcoNeurology, Last = "ROSSI", First = "MARCO", Credential = "MD", Sex = ProviderSexConstants.Male, City = "BOSTON", State = "MA", Zip = "02101", Phone = "6175550125",
                Taxonomy = [("2084N0400X", "GA", "99001", true)] },
    ];

    /// <summary>
    /// ZIP centers for the distance search (approximate public ZIP centroids). Marietta 30060 (a mailing ZIP) and Toronto have no row, and Miami 33130
    /// is stored as unresolved, so tests see providers whose ZIP has no coordinates. 98109 (LEE Sam) is absent on purpose too.
    /// </summary>
    private static void SeedZipGeo(DataContext context)
    {
        var now = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);
        (string Zip, double? Lat, double? Lng, string State)[] zips =
        [
            ("30342", 33.8800, -84.3770, "GA"), ("30303", 33.7510, -84.3920, "GA"), ("78701", 30.2700, -97.7420, "TX"), ("60601", 41.8860, -87.6220, "IL"),
            ("98101", 47.6100, -122.3330, "WA"), ("33101", 25.7750, -80.1940, "FL"), ("85001", 33.4480, -112.0740, "AZ"), ("97201", 45.4980, -122.6890, "OR"),
            ("80202", 39.7520, -104.9990, "CO"), ("75201", 32.7880, -96.8000, "TX"), ("77002", 29.7570, -95.3660, "TX"), ("77030", 29.7070, -95.3980, "TX"),
            ("02101", 42.3600, -71.0590, "MA"), ("33130", null, null, ""),
        ];
        foreach (var (zip, lat, lng, state) in zips)
        {
            if (context.ZipGeo.Any(x => x.Zip5 == zip))
            {
                continue;
            }

            context.ZipGeo.Add(new DbEntity.ZipGeo
            {
                Zip5 = zip, Latitude = lat, Longitude = lng, StateCode = state.Length == 0 ? null : state, IsResolved = lat is not null, ResolvedTimestamp = now,
            });
        }

        context.SaveChanges();
    }

    /// <summary>County per fixture ZIP and a few HRSA designations (fixture ids, not real HPSAs). Travis County (78701) has none; the Dallas one is a facility designation, which is never linked to providers.</summary>
    private static void SeedShortageAreas(DataContext context)
    {
        foreach (var (zip, fips, name) in new[]
        {
            ("30342", "13121", "Fulton County"), ("30303", "13121", "Fulton County"), ("78701", "48453", "Travis County"), ("75201", "48113", "Dallas County"),
            ("77002", "48201", "Harris County"), ("77030", "48201", "Harris County"), ("60601", "17031", "Cook County"),
        })
        {
            if (!context.ZipCounty.Any(x => x.Zip5 == zip))
            {
                context.ZipCounty.Add(new DbEntity.ZipCounty { Zip5 = zip, CountyFips = fips, CountyName = name, AreaShare = 1 });
            }
        }

        void Area(string id, string fips, HpsaDisciplineConstants discipline, HpsaDesignationTypeConstants type, HpsaStatusConstants status, int? score, bool? rural, string name) =>
            context.ShortageArea.Add(new DbEntity.ShortageArea
            {
                HpsaId = id, CountyFips = fips, Discipline = discipline, DesignationType = type, Status = status, Score = score, IsRural = rural, Name = name,
            });

        Area("1139999991", "13121", HpsaDisciplineConstants.PrimaryCare, HpsaDesignationTypeConstants.Geographic, HpsaStatusConstants.Designated, 17, false, "Fulton County");
        Area("1139999992", "13121", HpsaDisciplineConstants.MentalHealth, HpsaDesignationTypeConstants.Population, HpsaStatusConstants.ProposedForWithdrawal, 12, false, "Low Income - Fulton");
        Area("1489999993", "48113", HpsaDisciplineConstants.PrimaryCare, HpsaDesignationTypeConstants.Facility, HpsaStatusConstants.Designated, 9, null, "Dallas Clinic");
        Area("1489999994", "48201", HpsaDisciplineConstants.Dental, HpsaDesignationTypeConstants.Geographic, HpsaStatusConstants.Designated, 14, null, "Harris County");
        void Mua(string id, string fips, MuaDesignationConstants type, decimal? score, string name) =>
            context.UnderservedArea.Add(new DbEntity.UnderservedArea
            {
                MuaId = id, CountyFips = fips, DesignationType = type, Status = "Designated", Score = score, IsRural = false, GeographyLevel = "County", Name = name,
            });

        Mua("00871", "13121", MuaDesignationConstants.Mua, 55.2m, "Fulton County MUA");
        Mua("00872", "13121", MuaDesignationConstants.Mup, 48.1m, "Low Income - Fulton");
        Mua("07401", "48453", MuaDesignationConstants.Mup, null, "Travis Population");
        context.SaveChanges();
    }

    /// <summary>
    /// Texas and California board rows (fixture data). Texas has the licenses of three fixture providers, one stored with a leading zero; the others
    /// listed in Texas by NPPES are not in the board data on purpose ("not found"). California has one row nobody lists. No other state has board data.
    /// </summary>
    private static void SeedStateLicenses(DataContext context)
    {
        void License(string state, string number, string board, string type, string status, DateTime? issued, DateTime? expires, bool? discipline, string? summary) =>
            context.StateLicense.Add(new DbEntity.StateLicense
            {
                StateCode = state, LicenseNumber = number, LicenseNumberNormalized = Nullref.NpiData.Infrastructure.NpiNormalization.LicenseNumberNormalized(number)!, Board = board,
                LicenseType = type, Status = status, IssueDate = issued, ExpirationDate = expires, HasPublicDiscipline = discipline, DisciplineSummary = summary,
            });

        const string tx = "Texas Medical Board";
        License("TX", "0050505", tx, "Physician and Surgeon", "Active", new DateTime(2001, 5, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2027, 6, 30, 0, 0, 0, DateTimeKind.Utc), false, null);
        License("TX", "70707", tx, "Physician and Surgeon", "Active", new DateTime(2010, 3, 15, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 1, 31, 0, 0, 0, DateTimeKind.Utc), true, "Board order: reprimand and fine");
        License("TX", "11111", tx, "Physician and Surgeon", "Inactive", new DateTime(1999, 1, 1, 0, 0, 0, DateTimeKind.Utc), null, false, null);
        License("CA", "A12345", "Medical Board of California", "Physician and Surgeon", "Current", new DateTime(2001, 5, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc), null, null);
        context.SaveChanges();
    }

    private static void SeedEnrichment(DataContext context)
    {
        SeedZipGeo(context);
        SeedStateLicenses(context);
        SeedShortageAreas(context);

        void Facility(string ccn, string name, FacilityTypeConstants type, string? hospitalType, string city, string state, int? stars) =>
            context.Facility.Add(new DbEntity.Facility
            {
                Ccn = ccn, Name = name, FacilityType = type, HospitalType = hospitalType, Ownership = "Voluntary non-profit - Private",
                AddressLine1 = "1 HOSPITAL WAY", City = city, State = state, PostalCode = "30342", Phone = "4045550200", OverallStarRating = stars,
            });

        Facility(MockEnrichment.PeachtreeGeneralCcn, "PEACHTREE GENERAL HOSPITAL", FacilityTypeConstants.Hospital, "Acute Care Hospitals", "ATLANTA", "GA", 4);
        Facility(MockEnrichment.DecaturLtacCcn, "DECATUR LONG TERM ACUTE CARE", FacilityTypeConstants.LongTermCare, null, "DECATUR", "GA", null);
        Facility(MockEnrichment.HoustonRehabCcn, "HOUSTON REHABILITATION INSTITUTE", FacilityTypeConstants.InpatientRehab, null, "HOUSTON", "TX", null);
        context.SaveChanges();

        var ids = context.Provider.ToDictionary(x => x.Npi, x => x.Id);

        void Profile(string npi, string pac, string? school, int? year, string? primary, string? secondary, bool? telehealth, MedicareAssignmentConstants assignment) =>
            context.ProviderClinicianProfile.Add(new DbEntity.ProviderClinicianProfile
            {
                ProviderId = ids[npi], PacId = pac, MedicalSchool = school, GraduationYear = year, PrimarySpecialty = primary, SecondarySpecialties = secondary,
                OffersTelehealth = telehealth, AcceptsMedicareAssignment = assignment,
            });

        void Group(string npi, string pac, string name, int members, string city, string state, MedicareAssignmentConstants assignment) =>
            context.ProviderGroupAffiliation.Add(new DbEntity.ProviderGroupAffiliation
            {
                ProviderId = ids[npi], GroupPacId = pac, GroupName = name, GroupMemberCount = members, AddressLine1 = "100 PEACHTREE ST", City = city, State = state,
                PostalCode = "303420001", Phone = "4045550100", AcceptsMedicareAssignment = assignment,
            });

        void Affiliation(string npi, string ccn, FacilityTypeConstants type, string? parent = null) =>
            context.ProviderFacilityAffiliation.Add(new DbEntity.ProviderFacilityAffiliation { ProviderId = ids[npi], FacilityCcn = ccn, FacilityType = type, ParentCcn = parent });

        // SMITH Jane: everything, two groups, two facilities
        Profile(MockNpis.SmithJane, "1111111101", MockEnrichment.EmorySchool, 2005, "FAMILY PRACTICE", "GERIATRIC MEDICINE; SPORTS MEDICINE", true, MedicareAssignmentConstants.Yes);
        Group(MockNpis.SmithJane, MockEnrichment.PeachtreeGroupPacId, "PEACHTREE FAMILY CARE", 12, "ATLANTA", "GA", MedicareAssignmentConstants.Yes);
        Group(MockNpis.SmithJane, MockEnrichment.DecaturGroupPacId, "DECATUR CLINIC", 4, "DECATUR", "GA", MedicareAssignmentConstants.Maybe);
        Affiliation(MockNpis.SmithJane, MockEnrichment.PeachtreeGeneralCcn, FacilityTypeConstants.Hospital);
        Affiliation(MockNpis.SmithJane, MockEnrichment.DecaturLtacCcn, FacilityTypeConstants.LongTermCare, MockEnrichment.PeachtreeGeneralCcn);

        // SMITH John: school, no telehealth value, assignment "maybe"
        Profile(MockNpis.SmithJohn, "1111111102", "UNIVERSITY OF MICHIGAN MEDICAL SCHOOL", 1990, "CARDIOVASCULAR DISEASE (CARDIOLOGY)", null, false, MedicareAssignmentConstants.Maybe);
        Group(MockNpis.SmithJohn, MockEnrichment.PeachtreeGroupPacId, "PEACHTREE FAMILY CARE", 12, "ATLANTA", "GA", MedicareAssignmentConstants.Maybe);
        Affiliation(MockNpis.SmithJohn, MockEnrichment.PeachtreeGeneralCcn, FacilityTypeConstants.Hospital);

        // JONES Maria: a profile with no school (CMS says OTHER) and nothing else; assignment not published
        Profile(MockNpis.JonesMaria, "1111111103", null, 2015, "NURSE PRACTITIONER", null, true, MedicareAssignmentConstants.Unknown);

        // PATEL Anil: same school as Jane, one group, a rehab facility
        Profile(MockNpis.PatelAnilMd, "1111111117", MockEnrichment.EmorySchool, 1998, "INTERNAL MEDICINE", null, null, MedicareAssignmentConstants.Yes);
        Group(MockNpis.PatelAnilMd, MockEnrichment.PeachtreeGroupPacId, "PEACHTREE FAMILY CARE", 12, "ATLANTA", "GA", MedicareAssignmentConstants.Yes);
        Affiliation(MockNpis.PatelAnilMd, MockEnrichment.PeachtreeGeneralCcn, FacilityTypeConstants.Hospital);
        Affiliation(MockNpis.PatelAnilMd, MockEnrichment.HoustonRehabCcn, FacilityTypeConstants.InpatientRehab);

        // OKAFOR Chidi: recent graduate, affiliated with a facility the lookup does not know
        Profile(MockNpis.OkaforChidiRecent, "1111111124", "BAYLOR COLLEGE OF MEDICINE", 2022, "FAMILY PRACTICE", null, true, MedicareAssignmentConstants.Unknown);
        Affiliation(MockNpis.OkaforChidiRecent, MockEnrichment.UnlistedCcn, FacilityTypeConstants.Hospital);
        Affiliation(MockNpis.OkaforChidiRecent, MockEnrichment.HoustonRehabCcn, FacilityTypeConstants.InpatientRehab);

        // CMS Medicare enrollment. SMITH Jane: two enrollments (GA, FL) and eligible to order Part B and DME. SMITH John: an opt-out in effect (no
        // enrollment). JONES Maria: an opt-out that ended in 2017. PATEL Anil: enrolled in TX and revoked. Every other fixed provider is in none of the four files.
        DateTime Utc(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);
        void Enrollment(string npi, string id, string typeCode, string type, string state) =>
            context.ProviderMedicareEnrollment.Add(new DbEntity.ProviderMedicareEnrollment { ProviderId = ids[npi], EnrollmentId = id, ProviderTypeCode = typeCode, ProviderTypeDescription = type, EnrollmentState = state });
        Enrollment(MockNpis.SmithJane, "I20000000000001", "14-08", "PRACTITIONER - FAMILY PRACTICE", "GA");
        Enrollment(MockNpis.SmithJane, "I20000000000002", "14-08", "PRACTITIONER - FAMILY PRACTICE", "FL");
        Enrollment(MockNpis.PatelAnilMd, "I20000000000003", "14-11", "PRACTITIONER - INTERNAL MEDICINE", "TX");
        context.ProviderOrderReferring.Add(new DbEntity.ProviderOrderReferring { ProviderId = ids[MockNpis.SmithJane], CanOrderPartB = true, CanOrderDme = true });
        context.ProviderOptOut.Add(new DbEntity.ProviderOptOut { ProviderId = ids[MockNpis.SmithJohn], OptOutEffectiveDate = Utc(2020, 1, 1), OptOutEndDate = Utc(2099, 12, 31), Specialty = "Psychiatry" });
        context.ProviderOptOut.Add(new DbEntity.ProviderOptOut { ProviderId = ids[MockNpis.JonesMaria], OptOutEffectiveDate = Utc(2015, 1, 1), OptOutEndDate = Utc(2017, 1, 1), Specialty = "Nurse Practitioner" });
        context.ProviderRevocation.Add(new DbEntity.ProviderRevocation { ProviderId = ids[MockNpis.PatelAnilMd], RevocationDate = Utc(2023, 3, 15), ReasonCode = "A", ReasonDescription = "Felony conviction", ReenrollmentBarEndDate = Utc(2026, 3, 15) });

        // CMS practice activity (data year 2023). SMITH Jane: totals, three top services (99213 and 99214 among them) and Part D. SMITH John: Part D only,
        // the beneficiary count suppressed. PATEL Anil: totals with a suppressed beneficiary count and a top service of 27447. Others: none.
        context.ProviderPracticeSummary.Add(new DbEntity.ProviderPracticeSummary { ProviderId = ids[MockNpis.SmithJane], DataYear = 2023, MedicareBeneficiaries = 412, MedicareServices = 1980, MedicarePaymentDollars = 123457 });
        context.ProviderPracticeSummary.Add(new DbEntity.ProviderPracticeSummary { ProviderId = ids[MockNpis.PatelAnilMd], DataYear = 2023, MedicareBeneficiaries = null, MedicareServices = 300, MedicarePaymentDollars = 5000 });
        void Top(string npi, int rank, string code, string description, long? services, int? beneficiaries) =>
            context.ProviderTopService.Add(new DbEntity.ProviderTopService { ProviderId = ids[npi], DataYear = 2023, Rank = rank, HcpcsCode = code, Description = description, Services = services, Beneficiaries = beneficiaries });
        Top(MockNpis.SmithJane, 1, "99213", "Established patient office or other outpatient visit, 20-29 minutes", 1200, 350);
        Top(MockNpis.SmithJane, 2, "99214", "Established patient office or other outpatient visit, 30-39 minutes", 600, null);
        Top(MockNpis.SmithJane, 3, "G0439", "Annual wellness visit, subsequent", 180, 170);
        Top(MockNpis.PatelAnilMd, 1, "27447", "Total knee arthroplasty", 50, 50);
        Top(MockNpis.PatelAnilMd, 2, "99214", "Established patient office or other outpatient visit, 30-39 minutes", 40, null);
        context.ProviderPartDSummary.Add(new DbEntity.ProviderPartDSummary { ProviderId = ids[MockNpis.SmithJane], DataYear = 2023, Claims = 2450, Beneficiaries = 310 });
        context.ProviderPartDSummary.Add(new DbEntity.ProviderPartDSummary { ProviderId = ids[MockNpis.SmithJohn], DataYear = 2023, Claims = 14, Beneficiaries = null });

        // CMS Open Payments (program year 2024): SMITH Jane has general and research totals, SMITH John an ownership total (no general: not in that file)
        void Payment(string npi, IndustryPaymentCategoryConstants category, long dollars, int count, string? nature) =>
            context.ProviderIndustryPayment.Add(new DbEntity.ProviderIndustryPayment
            {
                ProviderId = ids[npi], Category = category, ProgramYear = 2024, TotalDollars = dollars, PaymentCount = count, TopNatureOfPayment = nature,
            });

        Payment(MockNpis.SmithJane, IndustryPaymentCategoryConstants.General, 1121, 3, "Consulting Fee");
        Payment(MockNpis.SmithJane, IndustryPaymentCategoryConstants.Research, 3000, 2, null);
        Payment(MockNpis.SmithJohn, IndustryPaymentCategoryConstants.Ownership, 75000, 1, null);

        // HHS-OIG exclusion list: SMITHERS Alan is excluded now; BAKER Dana was excluded and reinstated, so no banner and no filter match
        context.ProviderExclusion.Add(new DbEntity.ProviderExclusion
        {
            ProviderId = ids[MockNpis.SmithersAlan], ExclusionTypeCode = "1128b4", ExclusionDate = new DateTime(2024, 3, 12, 0, 0, 0, DateTimeKind.Utc),
            ListedGeneral = "PHYSICIAN (MD)", ListedSpecialty = "FAMILY PRACTICE",
        });
        context.ProviderExclusion.Add(new DbEntity.ProviderExclusion
        {
            ProviderId = ids[MockNpis.BakerDanaReactivated], ExclusionTypeCode = "1128a1", ExclusionDate = new DateTime(2019, 1, 1, 0, 0, 0, DateTimeKind.Utc),
            ReinstatementDate = new DateTime(2023, 6, 1, 0, 0, 0, DateTimeKind.Utc), ListedGeneral = "NURSE/NURSES AIDE",
        });

        context.SaveChanges();
    }

    private static void SeedFixedProviders(DataContext context, DbEntity.ImportRun run)
    {
        AddMissing(context, run, FixedSpecs());
    }

    private static readonly string[] LastNames = ["ANDERSON", "BROWN", "CLARK", "DIAZ", "EVANS", "FOSTER", "GREEN", "HARRIS", "IRVING", "JOHNSON", "KELLY", "LOPEZ", "MILLER", "NELSON", "OWENS"];
    private static readonly string[] FirstNames = ["ALICE", "BEN", "CARA", "DEV", "ELLA", "FRED", "GINA", "HUGO", "IVY", "JACK"];
    private static readonly (string City, string State, string Zip)[] Places = [("ATLANTA", "GA", "30303"), ("AUSTIN", "TX", "78701"), ("DENVER", "CO", "80202"), ("SEATTLE", "WA", "98101"), ("BOSTON", "MA", "02101")];

    private static void SeedExtraProviders(DataContext context, DbEntity.ImportRun run, int count)
    {
        var rng = new Random(20260901);
        var specs = new List<Spec>(count);
        for (var i = 1; i <= count; i++)
        {
            var place = Places[rng.Next(Places.Length)];
            var tax = Taxonomies[rng.Next(Taxonomies.Length)];
            var org = tax.Section == "Non-Individual";
            specs.Add(new Spec
            {
                Npi = NpiValidator.Complete($"200{i:000000}"),
                EntityType = org ? NpiEntityTypeConstants.Organization : NpiEntityTypeConstants.Individual,
                Last = org ? null : LastNames[rng.Next(LastNames.Length)],
                First = org ? null : FirstNames[rng.Next(FirstNames.Length)],
                Org = org ? $"{LastNames[rng.Next(LastNames.Length)]} {tax.Classification}".ToUpperInvariant() : null,
                Credential = org ? null : "MD",
                Sex = org ? ProviderSexConstants.Unknown : (rng.Next(2) == 0 ? ProviderSexConstants.Male : ProviderSexConstants.Female),
                City = place.City,
                State = place.State,
                Zip = place.Zip,
                Phone = $"555{rng.Next(1_000_000, 9_999_999)}",
                Taxonomy = [(tax.Code, null, null, true)],
            });
        }
        AddMissing(context, run, specs);
    }

    private static void AddMissing(DataContext context, DbEntity.ImportRun run, List<Spec> specs)
    {
        var existing = context.Provider.Select(x => x.Npi).ToHashSet();
        foreach (var (s, index) in specs.Where(x => !existing.Contains(x.Npi)).Select((x, i) => (x, i)))
        {
            var primary = s.Taxonomy.FirstOrDefault(x => x.Primary).Code;
            var slot = 0;
            var provider = new DbEntity.Provider
            {
                Npi = s.Npi,
                EntityType = s.EntityType,
                LastName = s.Last,
                FirstName = s.First,
                MiddleName = s.Middle,
                NameSuffix = s.Suffix,
                OrganizationName = s.Org,
                Credential = s.Credential,
                CredentialNormalized = NpiNormalization.CredentialNormalized(s.Credential, DbEntity.Provider.MaxLengthValues.CredentialNormalized),
                Sex = s.Sex,
                OtherLastName = s.OtherLast,
                OtherFirstName = s.OtherFirst,
                OtherNameType = s.OtherNameType,
                PracticeAddressLine1 = s.City is null ? null : "100 MAIN ST",
                PracticeCity = s.City,
                PracticeState = s.State,
                PracticePostalCode = s.Zip is null ? null : s.Zip + "0001",
                PracticePostalCode5 = s.Zip is null ? null : s.Zip[..5],
                PracticeCountryCode = s.Country,
                PracticePhone = s.Phone,
                MailingAddressLine1 = s.MailCity is null ? null : "PO BOX 1",
                MailingCity = s.MailCity,
                MailingState = s.MailState,
                MailingPostalCode = s.MailZip is null ? null : s.MailZip + "0001",
                AuthorizedOfficialFirstName = s.OfficialFirst,
                AuthorizedOfficialLastName = s.OfficialLast,
                AuthorizedOfficialTitle = s.OfficialTitle,
                AuthorizedOfficialPhone = s.OfficialPhone,
                PrimaryTaxonomyCode = primary,
                EnumerationDate = s.Enumerated ?? D(2010, 1, 1).AddDays(index),
                LastUpdateDate = s.Updated ?? D(2024, 1, 1).AddDays(index),
                CertificationDate = s.EntityType == NpiEntityTypeConstants.Unknown ? null : D(2023, 1, 1).AddDays(index),
                DeactivationDate = s.Deactivated,
                ReactivationDate = s.Reactivated,
                SourceHash = Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(s.Npi))),
                LastImportRunId = run.Id,
                ProviderTaxonomyList = [.. s.Taxonomy.Select(t => new DbEntity.ProviderTaxonomy
                {
                    Slot = ++slot,
                    TaxonomyCode = t.Code,
                    LicenseStateCode = t.LicState,
                    LicenseNumber = t.LicNumber,
                    IsPrimary = t.Primary,
                })],
            };
            context.Provider.Add(provider);
        }
        context.SaveChanges();
    }
}
