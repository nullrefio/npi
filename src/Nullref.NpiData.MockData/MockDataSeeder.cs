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
                Taxonomy = [("225100000X", "WA", "PT00174894", true)] },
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

        // Fixture health center sites (invented ids): one with its own coordinates, one without (its ZIP centre is used), one in Austin far from Atlanta.
        void Site(string id, string name, string city, string state, string zip, double? lat, double? lng) =>
            context.HealthCenterSite.Add(new DbEntity.HealthCenterSite { SiteId = id, Name = name, City = city, State = state, Zip5 = zip, Latitude = lat, Longitude = lng });

        Site("BPS-FIXTURE-1", "Fixture Community Health Center", "Atlanta", "GA", "30303", 33.7490, -84.3880);
        Site("BPS-FIXTURE-2", "Fixture Health Center South", "Atlanta", "GA", "30303", null, null);
        Site("BPS-FIXTURE-3", "Fixture Austin Clinic", "Austin", "TX", "78701", 30.2672, -97.7431);
        context.SaveChanges();
    }

    /// <summary>
    /// Fixture area data (plan W7): ACS figures for four counties (invented round numbers close to the real ones), Atlanta and Austin metro areas, BLS wages for
    /// Atlanta, and the supply per county computed from the fixture providers the same way the importer does (active individuals, primary taxonomy, county of
    /// the practice ZIP). Harris County has providers but no population; Cook County has a population but no provider in the fixture fields.
    /// </summary>
    private static void SeedAreaData(DataContext context)
    {
        void Demographics(string fips, string name, int population, decimal age, decimal over65, int income, decimal uninsured, decimal disability, decimal language) =>
            context.AreaDemographics.Add(new DbEntity.AreaDemographics
            {
                GeographyType = AreaGeographyConstants.County, GeographyCode = fips, SurveyYear = 2023, AreaName = name, Population = population, MedianAge = age,
                Percent65Plus = over65, MedianHouseholdIncome = income, PercentUninsured = uninsured, PercentWithDisability = disability, PercentNonEnglishAtHome = language,
            });

        Demographics("13121", "Fulton County, Georgia", 1_066_710, 35.9m, 12.4m, 87_000, 10.3m, 9.4m, 17.1m);
        Demographics("48453", "Travis County, Texas", 1_290_188, 34.8m, 10.9m, 92_700, 11.9m, 7.6m, 31.8m);
        Demographics("17031", "Cook County, Illinois", 5_275_541, 37.4m, 14.1m, 78_300, 7.2m, 9.9m, 33.5m);

        context.CountyCbsa.Add(new DbEntity.CountyCbsa { CountyFips = "13121", CbsaCode = "12060", CbsaTitle = "Atlanta-Sandy Springs-Roswell, GA", MetroType = CbsaMetroTypeConstants.Metro });
        context.CountyCbsa.Add(new DbEntity.CountyCbsa { CountyFips = "48453", CbsaCode = "12420", CbsaTitle = "Austin-Round Rock-Georgetown, TX", MetroType = CbsaMetroTypeConstants.Metro });

        void Wage(string soc, string title, int? employment, decimal? hourly, decimal? p10, decimal? median, decimal? p90) =>
            context.OccupationWage.Add(new DbEntity.OccupationWage
            {
                Year = 2024, AreaCode = "12060", AreaName = "Atlanta-Sandy Springs-Roswell, GA", SocCode = soc, OccupationTitle = title, Employment = employment,
                HourlyMedian = hourly, AnnualP10 = p10, AnnualMedian = median, AnnualP90 = p90,
            });

        Wage("29-1171", "Nurse Practitioners", 9_120, 58.74m, 98_200, 122_180, 163_400);
        Wage("29-1123", "Physical Therapists", 4_410, 44.20m, 68_800, 91_950, 121_900);
        Wage("29-1215", "Family Medicine Physicians", 1_850, null, null, null, null);

        context.SaveChanges();

        var now = DateTime.UtcNow;
        var group = context.Taxonomy.AsEnumerable().ToDictionary(x => x.Code, x => TaxonomyGroups.Find(x.Classification, x.Specialization), StringComparer.OrdinalIgnoreCase);
        var county = context.ZipCounty.ToDictionary(x => x.Zip5, x => x.CountyFips, StringComparer.OrdinalIgnoreCase);
        var population = context.AreaDemographics.ToDictionary(x => x.GeographyCode, x => x.Population, StringComparer.Ordinal);
        var counts = context.Provider
            .Where(x => x.EntityType == NpiEntityTypeConstants.Individual && (x.DeactivationDate == null || x.ReactivationDate > x.DeactivationDate))
            .Select(x => new { x.PracticePostalCode5, Code = x.ProviderTaxonomyList.Where(t => t.IsPrimary).Select(t => t.TaxonomyCode).FirstOrDefault() })
            .AsEnumerable()
            .Where(x => x.PracticePostalCode5 != null && x.Code != null && county.ContainsKey(x.PracticePostalCode5) && group.GetValueOrDefault(x.Code) != null)
            .GroupBy(x => (Fips: county[x.PracticePostalCode5!], Group: group[x.Code!]!))
            .ToList();
        foreach (var g in counts)
        {
            var people = population.GetValueOrDefault(g.Key.Fips);
            context.AreaProviderSupply.Add(new DbEntity.AreaProviderSupply
            {
                CountyFips = g.Key.Fips, TaxonomyGroup = g.Key.Group, ProviderCount = g.Count(),
                Per100k = people > 0 ? Math.Round(g.Count() * 100_000m / people.Value, 2) : null, ComputedTimestamp = now,
            });
        }

        context.SaveChanges();
    }

    /// <summary>
    /// Texas and California board rows (fixture data). Texas has the licenses of three fixture providers, one stored with a leading zero; the others
    /// listed in Texas by NPPES are not in the board data on purpose ("not found"). California has one row nobody lists. No other state has board data.
    /// </summary>
    /// <summary>
    /// Fixture Medicare fee schedule (plan W6), years 2025 and 2026: three localities (Atlanta holds Fulton, Rest of Texas holds Travis, Chicago holds Cook),
    /// 99213 in all three, 99214 in the first two (2025 values differ), 27447 with a facility amount only, and 71046 with the global row and the two
    /// component rows. G0439 has no rate, as a code the fee schedule does not price would not.
    /// </summary>
    private static void SeedFeeSchedule(DataContext context)
    {
        void Locality(int year, string carrier, string code, string name, string state, string fips)
        {
            context.FeeScheduleLocality.Add(new DbEntity.FeeScheduleLocality { Year = year, CarrierNumber = carrier, LocalityCode = code, Name = name, State = state });
            context.FeeScheduleLocalityCounty.Add(new DbEntity.FeeScheduleLocalityCounty { Year = year, CarrierNumber = carrier, LocalityCode = code, CountyFips = fips });
        }

        void Rate(int year, string hcpcs, string carrier, string code, decimal? nonFacility, decimal? facility, string? modifier = null) =>
            context.FeeScheduleRate.Add(new DbEntity.FeeScheduleRate
            {
                Year = year, HcpcsCode = hcpcs, Modifier = modifier, CarrierNumber = carrier, LocalityCode = code, NonFacilityAmount = nonFacility, FacilityAmount = facility, GlobalDays = "XXX",
            });

        foreach (var year in new[] { 2025, 2026 })
        {
            Locality(year, "10212", "01", "ATLANTA", "GA", "13121");
            Locality(year, "04412", "99", "REST OF TEXAS", "TX", "48453");
            Locality(year, "06102", "16", "CHICAGO", "IL", "17031");
        }

        Rate(2026, "99213", "10212", "01", 90.00m, 55.00m);
        Rate(2026, "99213", "04412", "99", 85.00m, 52.00m);
        Rate(2026, "99213", "06102", "16", 95.00m, 58.00m);
        Rate(2025, "99213", "10212", "01", 88.00m, 54.00m);
        Rate(2025, "99213", "04412", "99", 84.00m, 51.50m);
        Rate(2025, "99213", "06102", "16", 94.00m, 57.00m);
        Rate(2026, "99214", "10212", "01", 130.00m, 90.00m);
        Rate(2026, "99214", "04412", "99", 124.00m, 86.00m);
        Rate(2025, "99214", "10212", "01", 128.00m, 88.00m);
        Rate(2025, "99214", "04412", "99", 123.00m, 85.00m);
        Rate(2026, "27447", "10212", "01", null, 1100.00m);
        Rate(2026, "27447", "04412", "99", null, 1050.00m);
        Rate(2026, "71046", "10212", "01", 40.00m, null);
        Rate(2026, "71046", "10212", "01", 10.00m, 10.00m, "26");
        Rate(2026, "71046", "10212", "01", 30.00m, null, "TC");
    }

    private static void SeedStateLicenses(DataContext context)
    {
        void License(string state, string number, string board, string type, string status, DateTime? issued, DateTime? expires, bool? discipline, string? summary) =>
            context.StateLicense.Add(new DbEntity.StateLicense
            {
                StateCode = state, LicenseNumber = number, LicenseNumberNormalized = Nullref.NpiData.Infrastructure.NpiNormalization.LicenseNumberNormalized(state, number)!, Board = board,
                LicenseType = type, Status = status, IssueDate = issued, ExpirationDate = expires, HasPublicDiscipline = discipline, DisciplineSummary = summary,
            });

        const string tx = "Texas Medical Board";
        License("TX", "0050505", tx, "Physician and Surgeon", "Active", new DateTime(2001, 5, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2027, 6, 30, 0, 0, 0, DateTimeKind.Utc), false, null);
        License("TX", "70707", tx, "Physician and Surgeon", "Active", new DateTime(2010, 3, 15, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 1, 31, 0, 0, 0, DateTimeKind.Utc), true, "Board order: reprimand and fine");
        License("TX", "11111", tx, "Physician and Surgeon", "Inactive", new DateTime(1999, 1, 1, 0, 0, 0, DateTimeKind.Utc), null, false, null);
        License("CA", "A12345", "Medical Board of California", "Physician and Surgeon", "Current", new DateTime(2001, 5, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2026, 12, 31, 0, 0, 0, DateTimeKind.Utc), null, null);
        // Washington (X5): NPPES writes the older form PT00174894, the Department's file the new one PT.PT.00174894; both are the key PT00174894
        License("WA", "PT.PT.00174894", "Washington State Department of Health", "Physical Therapist License", "Active", new DateTime(2012, 4, 2, 0, 0, 0, DateTimeKind.Utc), new DateTime(2027, 1, 15, 0, 0, 0, DateTimeKind.Utc), false, null);
        context.SaveChanges();
    }

    /// <summary>
    /// 340B covered entities and VA facilities (plan W8). Peachtree General is an active participant (CCN link), Houston Rehab's entry ended, one clinic has no CCN.
    /// The Atlanta VA center is within 25 miles of ZIP 30342 and 30303, Dallas is far from both, and one VA facility has no coordinates.
    /// </summary>
    /// <summary>Medicare enrollment and owners for two of the three fixture facilities (plan X6.2); the rehabilitation institute has none.</summary>
    private static void SeedFacilityEnrollments(DataContext context)
    {
        DateTime D(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);
        void Enrollment(string id, FacilityTypeConstants type, string? providerType, string ccn, string npi, string pac, string name, string? dba, string structure, string state) =>
            context.FacilityEnrollment.Add(new DbEntity.FacilityEnrollment
            {
                EnrollmentId = id, FacilityType = type, ProviderType = providerType, Ccn = ccn, Npi = npi, PacId = pac, OrganizationName = name,
                DoingBusinessAs = dba, OrganizationStructure = structure, EnrollmentState = state,
            });
        void Owner(string enrollmentId, FacilityTypeConstants type, string pac, OwnerTypeConstants ownerType, string? name, string? title, string roleCode, string role,
            decimal? percent, DateTime? since, bool? holding = null, bool? privateEquity = null, bool? forProfit = null, bool? nonProfit = null) =>
            context.FacilityOwner.Add(new DbEntity.FacilityOwner
            {
                EnrollmentId = enrollmentId, FacilityType = type, OwnerPacId = pac, OwnerType = ownerType, OwnerName = name, OwnerTitle = title, RoleCode = roleCode, Role = role,
                OwnershipPercent = percent, AssociationDate = since, IsHoldingCompany = holding, IsPrivateEquity = privateEquity, IsReit = privateEquity is null ? null : false,
                IsForProfit = forProfit, IsNonProfit = nonProfit,
            });

        const string Direct = "5% OR GREATER DIRECT OWNERSHIP INTEREST";
        const string Indirect = "5% OR GREATER INDIRECT OWNERSHIP INTEREST";
        const string Hospital = "PART A PROVIDER - HOSPITAL";

        Enrollment("O20200101000001", FacilityTypeConstants.Hospital, Hospital, MockEnrichment.PeachtreeGeneralCcn, MockNpis.GeneralHospital, "5000000001", "PEACHTREE GENERAL HOSPITAL LLC", "PEACHTREE GENERAL HOSPITAL", "LLC", "GA");
        Owner("O20200101000001", FacilityTypeConstants.Hospital, MockEnrichment.SharedOwnerPacId, OwnerTypeConstants.Organization, "FIXTURE HEALTH HOLDINGS LLC", null, "34", Direct, 60m, D(2015, 6, 1), holding: true, privateEquity: false, forProfit: true, nonProfit: false);
        Owner("O20200101000001", FacilityTypeConstants.Hospital, MockEnrichment.PrivateEquityOwnerPacId, OwnerTypeConstants.Organization, "FIXTURE CAPITAL PARTNERS LP", null, "35", Indirect, 40m, D(2019, 2, 14), holding: false, privateEquity: true, forProfit: true, nonProfit: false);
        Owner("O20200101000001", FacilityTypeConstants.Hospital, "0100000010", OwnerTypeConstants.Individual, "JANE Q DOE", "CHAIR OF THE BOARD", "41", "CORPORATE DIRECTOR", null, D(2018, 9, 20));
        Owner("O20200101000001", FacilityTypeConstants.Hospital, "0100000011", OwnerTypeConstants.Individual, null, null, "43", "OPERATIONAL/MANAGERIAL CONTROL", null, D(2021, 1, 5));

        Enrollment("O20200101000002", FacilityTypeConstants.LongTermCare, "PART A PROVIDER - HOSPITAL", MockEnrichment.DecaturLtacCcn, MockEnrichment.DecaturEnrollmentNpi, "5000000002", "DECATUR LTAC LLC", null, "LLC", "GA");
        Owner("O20200101000002", FacilityTypeConstants.LongTermCare, MockEnrichment.SharedOwnerPacId, OwnerTypeConstants.Organization, "FIXTURE HEALTH HOLDINGS LLC", null, "34", Direct, 100m, D(2012, 3, 1), holding: true, privateEquity: false, forProfit: true, nonProfit: false);
    }

    private static void Seed340BAndVa(DataContext context)
    {
        DateTime D(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);
        void Entity(string id, string type, string name, string city, string state, string zip, string? ccn, DateTime since, DateTime? ended, int? pharmacies) =>
            context.Facility340BEntity.Add(new DbEntity.Facility340BEntity
            {
                Entity340BId = id, EntityType = type, Name = name, AddressLine1 = "1 Main St", City = city, State = state, Zip5 = zip, Ccn = ccn,
                ParticipatingSince = since, TerminatedDate = ended, ContractPharmacyCount = pharmacies,
            });
        Entity("DSH110001", "DSH", "PEACHTREE GENERAL HOSPITAL", "ATLANTA", "GA", "30342", MockEnrichment.PeachtreeGeneralCcn, D(2003, 7, 1), null, 12);
        Entity("DSH113004", "CAH", "HOUSTON REHAB HOSPITAL", "HOUSTON", "TX", "77030", MockEnrichment.HoustonRehabCcn, D(2010, 1, 1), D(2022, 6, 30), 0);
        Entity("FQHC30001", "CH", "AUSTIN COMMUNITY HEALTH CENTER", "AUSTIN", "TX", "78701", null, D(2015, 4, 1), null, 3);

        void Va(string id, string name, string classification, string city, string state, string zip, double? lat, double? lng) =>
            context.VaFacility.Add(new DbEntity.VaFacility
            {
                VaFacilityId = id, Name = name, Classification = classification, AddressLine1 = "1 Veterans Way", City = city, State = state, Zip5 = zip,
                Phone = "404-555-0100", Latitude = lat, Longitude = lng, Services = "Primary care; Mental health",
            });
        Va("vha_508", "Atlanta VA Medical Center", "VA Medical Center (VAMC)", "Decatur", "GA", "30033", 33.7945, -84.3169);
        Va("vha_549", "Dallas VA Medical Center", "VA Medical Center (VAMC)", "Dallas", "TX", "75216", 32.7390, -96.7740);
        Va("vha_508GA", "Atlanta VA Clinic (no location)", "Primary Care CBOC", "Atlanta", "GA", "30303", null, null);
        context.SaveChanges();
    }

    /// <summary>
    /// The landing page tables (plan W9) are computed from the whole registry by the importer, so the fixture holds fixed numbers, not counts of the 15 fixture providers.
    /// Georgia and Texas have indexable pages, Illinois is below the threshold, and Missouri has a city name split by county.
    /// </summary>
    private static void SeedLanding(DataContext context)
    {
        var now = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);
        void City(string state, string slug, string name, string fips, string county, bool split, int count) =>
            context.LandingCity.Add(new DbEntity.LandingCity
            {
                State = state, CitySlug = slug, CityName = name, CountyFips = fips, CountyName = county, SplitByCounty = split, ProviderCount = count, ComputedTimestamp = now,
            });
        void Area(string code, string state, string citySlug, int count) =>
            context.LandingSpecialtyArea.Add(new DbEntity.LandingSpecialtyArea { TaxonomyCode = code, State = state, CitySlug = citySlug, ProviderCount = count, ComputedTimestamp = now });

        City("GA", "atlanta", "ATLANTA", "13121", "Fulton County", false, 1200);
        City("GA", "decatur", "DECATUR", "13089", "DeKalb County", false, 80);
        City("TX", "austin", "AUSTIN", "48453", "Travis County", false, 600);
        City("TX", "houston", "HOUSTON", "48201", "Harris County", false, 900);
        City("MO", "springfield-greene-county", "SPRINGFIELD", "29077", "Greene County", true, 300);
        City("MO", "springfield-clay-county", "SPRINGFIELD", "29047", "Clay County", true, 60);

        // state totals (all specialties)
        Area(string.Empty, "GA", string.Empty, 4000);
        Area(string.Empty, "TX", string.Empty, 3500);
        Area(string.Empty, "IL", string.Empty, 3);
        Area(string.Empty, "MO", string.Empty, 400);

        Area("207Q00000X", "GA", string.Empty, 900);
        Area("207Q00000X", "GA", "atlanta", 300);
        Area("207Q00000X", "GA", "decatur", 40);
        Area("207Q00000X", "TX", string.Empty, 700);
        Area("207Q00000X", "TX", "austin", 150);
        Area("207Q00000X", "TX", "houston", 6);
        Area("207Q00000X", "IL", string.Empty, 3);
        Area("207Q00000X", "MO", string.Empty, 25);
        Area("207Q00000X", "MO", "springfield-greene-county", 20);
        Area("207RC0000X", "GA", string.Empty, 120);
        Area("207RC0000X", "GA", "atlanta", 60);
        Area("207RC0000X", "TX", string.Empty, 80);
        Area("363LF0000X", "TX", string.Empty, 4);
        context.SaveChanges();
    }

    /// <summary>The NPPES side files (plan X1): secondary practice locations, additional organization names and endpoints.</summary>
    private static void SeedNppesSideFiles(DataContext context, Dictionary<string, Guid> ids)
    {
        void Location(string npi, int ordinal, string line1, string city, string state, string postalCode) =>
            context.ProviderPracticeLocation.Add(new DbEntity.ProviderPracticeLocation
            {
                ProviderId = ids[npi], Ordinal = ordinal, AddressLine1 = line1, AddressLine2 = "SUITE 2", City = city, State = state, PostalCode = postalCode, PostalCode5 = postalCode[..5],
                CountryCode = "US", Phone = "5125550199",
            });

        // SMITH, Jane practices in Atlanta GA (30342) and also lists a clinic in Austin TX and one in Seattle WA.
        Location(MockNpis.SmithJane, 1, "200 CONGRESS AVE", "AUSTIN", "TX", "787010001");
        Location(MockNpis.SmithJane, 2, "300 PIKE ST", "SEATTLE", "WA", "981010002");

        context.ProviderOtherName.Add(new DbEntity.ProviderOtherName { ProviderId = ids[MockNpis.GeneralHospital], Name = "GRADY MEMORIAL CAMPUS", NameType = ProviderOtherNameTypeConstants.DoingBusinessAs });
        context.ProviderOtherName.Add(new DbEntity.ProviderOtherName { ProviderId = ids[MockNpis.GeneralHospital], Name = "ATLANTA CITY HOSPITAL", NameType = ProviderOtherNameTypeConstants.FormerLegalBusinessName });

        context.ProviderEndpoint.Add(new DbEntity.ProviderEndpoint
        {
            ProviderId = ids[MockNpis.GeneralHospital], EndpointType = "DIRECT", EndpointTypeDescription = "Direct Messaging Address", Endpoint = "records@direct.generalhospital.example",
            Description = "Medical records", UseCode = "OTHER", UseDescription = "Other", IsAffiliated = false,
        });
        context.ProviderEndpoint.Add(new DbEntity.ProviderEndpoint
        {
            ProviderId = ids[MockNpis.GeneralHospital], EndpointType = "FHIR", EndpointTypeDescription = "FHIR URL", Endpoint = "https://fhir.generalhospital.example/r4",
            UseCode = "OTHER", UseDescription = "Other", IsAffiliated = true, AffiliationName = "ATLANTA HEALTH ALLIANCE",
        });
        context.SaveChanges();
    }

    private static void SeedEnrichment(DataContext context)
    {
        SeedZipGeo(context);
        SeedStateLicenses(context);
        SeedShortageAreas(context);
        SeedAreaData(context);
        SeedFeeSchedule(context);
        Seed340BAndVa(context);
        SeedLanding(context);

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
        SeedFacilityEnrollments(context);
        context.SaveChanges();

        var ids = context.Provider.ToDictionary(x => x.Npi, x => x.Id);
        SeedNppesSideFiles(context, ids);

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
        // PPEF: SMITH Jane (individual) and PATEL Anil bill Medicare through the General Hospital organization (computed rows, no enrollment of the organization is needed);
        // Jane has a secondary specialty and a practice location per enrollment; the crosswalk knows Medicare specialty 08 (family practice) and 11 (internal medicine).
        context.ProviderBillingOrganization.Add(new DbEntity.ProviderBillingOrganization { ProviderId = ids[MockNpis.SmithJane], OrganizationProviderId = ids[MockNpis.GeneralHospital], IndividualEnrollmentId = "I20000000000001", OrganizationEnrollmentId = "O20000000000001", EnrollmentState = "GA", ComputedTimestamp = Utc(2026, 7, 21) });
        context.ProviderBillingOrganization.Add(new DbEntity.ProviderBillingOrganization { ProviderId = ids[MockNpis.PatelAnilMd], OrganizationProviderId = ids[MockNpis.GeneralHospital], IndividualEnrollmentId = "I20000000000003", OrganizationEnrollmentId = "O20000000000001", EnrollmentState = "GA", ComputedTimestamp = Utc(2026, 7, 21) });
        context.MedicareEnrollmentSpecialty.Add(new DbEntity.MedicareEnrollmentSpecialty { EnrollmentId = "I20000000000001", ProviderTypeCode = "14-11", ProviderTypeDescription = "PRACTITIONER - INTERNAL MEDICINE" });
        context.MedicareEnrollmentLocation.Add(new DbEntity.MedicareEnrollmentLocation { EnrollmentId = "I20000000000001", City = "ATLANTA", State = "GA", Zip5 = "30342" });
        context.MedicareEnrollmentLocation.Add(new DbEntity.MedicareEnrollmentLocation { EnrollmentId = "I20000000000002", City = "MIAMI", State = "FL", Zip5 = "33101" });
        context.MedicareSpecialtyTaxonomy.Add(new DbEntity.MedicareSpecialtyTaxonomy { MedicareSpecialtyCode = "08", ProviderSupplierTypeDescription = "Family Practice", TaxonomyCode = "207Q00000X", TaxonomyDescription = "Allopathic & Osteopathic Physicians; Family Medicine" });
        context.MedicareSpecialtyTaxonomy.Add(new DbEntity.MedicareSpecialtyTaxonomy { MedicareSpecialtyCode = "11", ProviderSupplierTypeDescription = "Internal Medicine", TaxonomyCode = "207R00000X", TaxonomyDescription = "Allopathic & Osteopathic Physicians; Internal Medicine" });
        context.ProviderOrderReferring.Add(new DbEntity.ProviderOrderReferring { ProviderId = ids[MockNpis.SmithJane], CanOrderPartB = true, CanOrderDme = true });
        context.ProviderOptOut.Add(new DbEntity.ProviderOptOut { ProviderId = ids[MockNpis.SmithJohn], OptOutEffectiveDate = Utc(2020, 1, 1), OptOutEndDate = Utc(2099, 12, 31), Specialty = "Psychiatry" });
        context.ProviderOptOut.Add(new DbEntity.ProviderOptOut { ProviderId = ids[MockNpis.JonesMaria], OptOutEffectiveDate = Utc(2015, 1, 1), OptOutEndDate = Utc(2017, 1, 1), Specialty = "Nurse Practitioner" });
        context.ProviderRevocation.Add(new DbEntity.ProviderRevocation { ProviderId = ids[MockNpis.PatelAnilMd], RevocationDate = Utc(2023, 3, 15), ReasonCode = "A", ReasonDescription = "Felony conviction", ReenrollmentBarEndDate = Utc(2026, 3, 15) });
        // Pending initial enrollment: TAYLOR Alex (physician file) and nobody else. Revalidation: SMITH Jane has one past and one far future date, SMITH John only a past one.
        context.ProviderMedicarePending.Add(new DbEntity.ProviderMedicarePending { ProviderId = ids[MockNpis.TaylorAlex], Category = PendingEnrollmentCategoryConstants.Physician });
        context.ProviderMipsScore.Add(new DbEntity.ProviderMipsScore { ProviderId = ids[MockNpis.SmithJane], PerformanceYear = 2024, ReportingSource = "individual", FinalScore = 87.2722m, QualityScore = 85.8708m, ImprovementActivitiesScore = 40m, CostScore = 76.4128m });
        context.ProviderMipsScore.Add(new DbEntity.ProviderMipsScore { ProviderId = ids[MockNpis.SmithJane], PerformanceYear = 2024, ReportingSource = "group", OrgPacId = "0042100513", FinalScore = 0m });
        context.ProviderOtpEnrollment.Add(new DbEntity.ProviderOtpEnrollment { ProviderId = ids[MockNpis.SmithJohn], EffectiveDate = Utc(2018, 1, 15) });
        context.ProviderRevalidationDue.Add(new DbEntity.ProviderRevalidationDue { ProviderId = ids[MockNpis.SmithJane], EnrollmentId = "I20000000000001", DueDate = Utc(2099, 6, 30) });
        context.ProviderRevalidationDue.Add(new DbEntity.ProviderRevalidationDue { ProviderId = ids[MockNpis.SmithJane], EnrollmentId = "I20000000000002", DueDate = Utc(2020, 5, 31) });
        context.ProviderRevalidationDue.Add(new DbEntity.ProviderRevalidationDue { ProviderId = ids[MockNpis.SmithJohn], EnrollmentId = "I20000000000009", DueDate = Utc(2021, 1, 31) });

        // CMS Medical Equipment Suppliers (no NPI): three locations. GA and TX, one without coordinates and assignment unknown.
        DbEntity.MedicalEquipmentSupplier Supplier(string id, string name, string city, string state, string zip, bool? assignment, double? lat, double? lng, params string[] categories)
        {
            var supplier = new DbEntity.MedicalEquipmentSupplier
            {
                SupplierId = id, BusinessName = name, City = city, State = state, Zip5 = zip, AddressLine1 = "1 TEST ST", Phone = "4045550100", AcceptsAssignment = assignment,
                ParticipationBeginDate = Utc(2024, 1, 15), Specialties = "Pharmacy", Latitude = lat, Longitude = lng,
            };
            context.MedicalEquipmentSupplier.Add(supplier);
            foreach (var category in categories)
            {
                context.MedicalEquipmentSupplierCategory.Add(new DbEntity.MedicalEquipmentSupplierCategory { SupplierId = supplier.Id, Category = category });
            }

            return supplier;
        }

        Supplier("34300001", "PEACHTREE MEDICAL SUPPLY", "ATLANTA", "GA", "30303", true, 33.749, -84.388, "Canes and/or Crutches", "Oxygen Equipment and/or Supplies");
        Supplier("34300002", "DECATUR ORTHOTICS", "DECATUR", "GA", "30030", false, null, null, "Orthoses: Custom Fabricated", "Canes and/or Crutches");
        Supplier("34300003", "HOUSTON HOME OXYGEN", "HOUSTON", "TX", "77002", null, 29.76, -95.37, "Oxygen Equipment and/or Supplies");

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

        void SamExclusion(string npi, string samNumber, string agency, DateTime active, DateTime? terminated) =>
            context.ProviderSamExclusion.Add(new DbEntity.ProviderSamExclusion
            {
                ProviderId = ids[npi], SamNumber = samNumber, Classification = "Individual", ExclusionProgram = "Reciprocal", ExclusionType = "Prohibition/Restriction", ExcludingAgency = agency,
                ActiveDate = active, TerminationDate = terminated, IsIndefinite = terminated is null, CreatedInSamDate = active.AddDays(1),
            });

        // State Medicaid lists: TAYLOR Alex is on the New York list only (IsExcluded comes from a state list alone); JONES Maria has an Arizona entry whose
        // term has ended (listed, not current); SMITHERS Alan is also on the Iowa list, so a provider can carry several lists
        context.ProviderStateMedicaidExclusion.Add(new DbEntity.ProviderStateMedicaidExclusion
        {
            ProviderId = ids[MockNpis.TaylorAlex], StateCode = "NY", ListName = "NYS Medicaid Exclusion List", EffectiveDate = new DateTime(2021, 5, 1, 0, 0, 0, DateTimeKind.Utc),
        });
        context.ProviderStateMedicaidExclusion.Add(new DbEntity.ProviderStateMedicaidExclusion
        {
            ProviderId = ids[MockNpis.JonesMaria], StateCode = "AZ", ListName = "AHCCCS State Exclusion List", EffectiveDate = new DateTime(2018, 1, 5, 0, 0, 0, DateTimeKind.Utc),
            EndDate = new DateTime(2023, 1, 5, 0, 0, 0, DateTimeKind.Utc),
        });
        context.ProviderStateMedicaidExclusion.Add(new DbEntity.ProviderStateMedicaidExclusion
        {
            ProviderId = ids[MockNpis.SmithersAlan], StateCode = "IA", ListName = "Iowa Medicaid Sanctions List", ActionText = "Termination",
            EffectiveDate = new DateTime(2024, 4, 2, 0, 0, 0, DateTimeKind.Utc),
        });

        // SAM.gov exclusions: SMITHERS Alan is on both lists (the same listing under two SAM numbers, shown once); LEE Sam is on SAM only (so IsExcluded
        // comes from SAM alone); BAKER Dana has an entry whose termination date has passed (listed, not current, no banner)
        SamExclusion(MockNpis.SmithersAlan, "00000000-0000-4000-8000-000000000101", "HHS", new DateTime(2024, 3, 12, 0, 0, 0, DateTimeKind.Utc), null);
        SamExclusion(MockNpis.SmithersAlan, "00000000-0000-4000-8000-000000000102", "HHS", new DateTime(2024, 3, 12, 0, 0, 0, DateTimeKind.Utc), null);
        SamExclusion(MockNpis.LeeSam, "00000000-0000-4000-8000-000000000103", "OPM", new DateTime(2022, 4, 1, 0, 0, 0, DateTimeKind.Utc), null);
        SamExclusion(MockNpis.BakerDanaReactivated, "00000000-0000-4000-8000-000000000104", "HHS", new DateTime(2019, 1, 1, 0, 0, 0, DateTimeKind.Utc), new DateTime(2023, 6, 1, 0, 0, 0, DateTimeKind.Utc));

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
