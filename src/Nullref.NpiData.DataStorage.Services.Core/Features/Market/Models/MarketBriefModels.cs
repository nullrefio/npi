using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Market.Models;

/// <summary>The area a brief describes. <see cref="Level"/> is National, State, Metro or County.</summary>
[ReadOnly(true)]
public class MarketAreaModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(10)]
    public string Level { get; internal set; } = string.Empty;

    /// <summary>The state code, CBSA code or county FIPS; null for the country.</summary>
    [MaxLength(5)]
    public string? Code { get; internal set; }

    [Required]
    [MaxLength(DbEntity.CountyCbsa.MaxLengthValues.CbsaTitle)]
    public string Name { get; internal set; } = string.Empty;

    /// <summary>The state of a state or county area (the comparison rate is the state's); null for a country or a metro, which may span states.</summary>
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeState)]
    public string? State { get; internal set; }

    /// <summary>The counties of the area that have a population in the Census data (the denominator of the per-100,000 rate).</summary>
    [Required]
    public int CountyCount { get; internal set; }
}

/// <summary>
/// How many active individual clinicians with this primary specialty practice in the area (by the county of their NPPES practice ZIP) and how that compares per
/// 100,000 residents. Area facts describe areas, never a clinician. The comparison rates use the same specialty.
/// </summary>
[ReadOnly(true)]
public class MarketSupplySectionModel : AbstractValidatableModel, IModel
{
    [Required]
    public int ProviderCount { get; internal set; }

    public long? Population { get; internal set; }

    public decimal? Per100k { get; internal set; }

    public decimal? StatePer100k { get; internal set; }

    public decimal? NationalPer100k { get; internal set; }

    /// <summary>Counties of the area with at least one clinician in the specialty.</summary>
    [Required]
    public int CountiesWithSupply { get; internal set; }

    /// <summary>Counties of the area with a population (see <see cref="MarketAreaModel.CountyCount"/>).</summary>
    [Required]
    public int CountiesWithPopulation { get; internal set; }

    public int? PopulationYear { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? AsOf { get; internal set; }

    [Required]
    [MaxLength(100)]
    public string Source { get; internal set; } = string.Empty;
}

/// <summary>
/// The years since graduation of the clinicians. The year comes from CMS Doctors and Clinicians, so only clinicians who bill Medicare have one:
/// <see cref="KnownGraduationYearCount"/> of <see cref="ProviderCount"/>. The retirement-exposure share is the share of those with a known year who graduated 30 or more
/// years ago; it is a count by age band, not a forecast of anyone retiring.
/// </summary>
[ReadOnly(true)]
public class MarketAgeSectionModel : AbstractValidatableModel, IModel
{
    [Required]
    public int ProviderCount { get; internal set; }

    [Required]
    public int KnownGraduationYearCount { get; internal set; }

    [Required]
    public int Years0To9 { get; internal set; }

    [Required]
    public int Years10To19 { get; internal set; }

    [Required]
    public int Years20To29 { get; internal set; }

    [Required]
    public int Years30To39 { get; internal set; }

    [Required]
    public int Years40Plus { get; internal set; }

    /// <summary>Clinicians without a known graduation year.</summary>
    [Required]
    public int Unknown { get; internal set; }

    /// <summary>Share (0 to 1) of clinicians with a known year who graduated 30 or more years ago; null when no year is known.</summary>
    public decimal? RetirementExposure { get; internal set; }

    /// <summary>Share (0 to 1) of all clinicians with a known year; null when there are none.</summary>
    public decimal? KnownShare { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? AsOf { get; internal set; }

    [Required]
    [MaxLength(100)]
    public string Source { get; internal set; } = string.Empty;
}

/// <summary>New NPI registrations of clinicians in the specialty. A new NPI is a new registration, not proof of a new graduate.</summary>
[ReadOnly(true)]
public class MarketPipelineSectionModel : AbstractValidatableModel, IModel
{
    [Required]
    public int NewNpiLast90Days { get; internal set; }

    [Required]
    public int NewNpiLast12Months { get; internal set; }

    /// <summary>New registrations in the last 12 months as a share (0 to 1) of the current clinicians; null when there are none.</summary>
    public decimal? NewShare { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? AsOf { get; internal set; }

    [Required]
    [MaxLength(100)]
    public string Source { get; internal set; } = string.Empty;
}

/// <summary>
/// Census ACS figures and HRSA designations of the area. Percentages and the median income of a metro or a state are population-weighted averages of its counties'
/// values unless Census publishes the area itself (<see cref="MedianHouseholdIncomeIsAverage"/> says which). Designations are counted in counties, for the HRSA
/// discipline the specialty maps to (<see cref="DesignationDiscipline"/>, null when none).
/// </summary>
[ReadOnly(true)]
public class MarketDemandSectionModel : AbstractValidatableModel, IModel
{
    public long? Population { get; internal set; }

    public decimal? Percent65Plus { get; internal set; }

    public decimal? PercentUninsured { get; internal set; }

    public int? MedianHouseholdIncome { get; internal set; }

    [Required]
    public bool MedianHouseholdIncomeIsAverage { get; internal set; }

    public int? SurveyYear { get; internal set; }

    [MaxLength(30)]
    public string? DesignationDiscipline { get; internal set; }

    /// <summary>Counties with a designated geographic or population HPSA in the discipline; null when the specialty maps to no discipline.</summary>
    public int? HpsaCounties { get; internal set; }

    /// <summary>Counties with a designated medically underserved area or population.</summary>
    [Required]
    public int MuaCounties { get; internal set; }

    [Required]
    public int HealthCenterSites { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? AsOf { get; internal set; }

    [Required]
    [MaxLength(200)]
    public string Source { get; internal set; } = string.Empty;
}

/// <summary>BLS OEWS pay for the occupation the specialty maps to, in the metro area. Null outside a metro, or when BLS has no figure.</summary>
[ReadOnly(true)]
public class MarketPaySectionModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(10)]
    public string SocCode { get; internal set; } = string.Empty;

    [MaxLength(200)]
    public string? OccupationTitle { get; internal set; }

    [MaxLength(200)]
    public string? AreaName { get; internal set; }

    [Required]
    public int Year { get; internal set; }

    public int? Employment { get; internal set; }

    public decimal? HourlyMedian { get; internal set; }

    public decimal? AnnualP10 { get; internal set; }

    public decimal? AnnualP25 { get; internal set; }

    public decimal? AnnualMedian { get; internal set; }

    public decimal? AnnualP75 { get; internal set; }

    public decimal? AnnualP90 { get; internal set; }

    [Required]
    [MaxLength(100)]
    public string Source { get; internal set; } = string.Empty;
}

/// <summary>
/// Medicare activity of the area's clinicians in the specialty (CMS Provider Utilization). Services and beneficiaries are summed across clinicians; a beneficiary seen by
/// two clinicians counts twice, so it is a volume, not a count of people. CMS suppresses small counts, so clinicians without a figure are left out of the sums.
/// </summary>
[ReadOnly(true)]
public class MarketMedicareSectionModel : AbstractValidatableModel, IModel
{
    [Required]
    public int DataYear { get; internal set; }

    /// <summary>Clinicians in the area and specialty with a utilization row for the year.</summary>
    [Required]
    public int ProviderCount { get; internal set; }

    public long? Services { get; internal set; }

    public long? Beneficiaries { get; internal set; }

    [Required]
    [MaxLength(100)]
    public string Source { get; internal set; } = string.Empty;
}

/// <summary>The top billing organizations of the specialty in the area. <b>Billing is not employment.</b></summary>
[ReadOnly(true)]
public class MarketBillingSectionModel : AbstractValidatableModel, IModel
{
    public List<OrganizationListModel> Organizations { get; internal set; } = [];

    [LocalDateTimeRange]
    public LocalDateTime? AsOf { get; internal set; }

    [Required]
    [MaxLength(100)]
    public string Source { get; internal set; } = string.Empty;
}

/// <summary>
/// The market brief of one specialty in one area (executive release, V2). Every section carries its own as-of date and source. A section with nothing to show is
/// null (the page then says so). Not included in this release: the locum-ready pool and the facility ownership context (they depend on later phases).
/// </summary>
[ReadOnly(true)]
public class MarketBriefModel : AbstractValidatableModel, IModel
{
    [Required]
    public LandingSpecialtyModel Specialty { get; internal set; } = new();

    [Required]
    public MarketAreaModel Area { get; internal set; } = new();

    public MarketSupplySectionModel? Supply { get; internal set; }

    public MarketAgeSectionModel? Age { get; internal set; }

    public MarketPipelineSectionModel? Pipeline { get; internal set; }

    public MarketDemandSectionModel? Demand { get; internal set; }

    public MarketPaySectionModel? Pay { get; internal set; }

    public MarketMedicareSectionModel? Medicare { get; internal set; }

    public MarketBillingSectionModel? Billing { get; internal set; }
}

/// <summary>A specialty the market picker offers, with the national count of clinicians whose primary taxonomy it is.</summary>
[ReadOnly(true)]
public class MarketSpecialtyModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(Slugs.MaxLength)]
    public string Slug { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.DisplayName)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    public int ProviderCount { get; internal set; }
}

/// <summary>One county of a map metric. <see cref="Value"/> is null where the metric is not shown (too few people or clinicians to say anything).</summary>
[ReadOnly(true)]
public class MarketMetricCountyModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.MarketSupply.MaxLengthValues.CountyFips)]
    public string CountyFips { get; internal set; } = string.Empty;

    public decimal? Value { get; internal set; }

    /// <summary>The clinicians of the specialty or field in the county.</summary>
    [Required]
    public int ProviderCount { get; internal set; }

    public long? Population { get; internal set; }
}

/// <summary>
/// A county metric across the country. Values are rates or shares of the counties' own clinicians and residents, never a statement about one clinician. Supply gap
/// is the county rate as a percent of <see cref="NationalPer100k"/>. Counties under <see cref="PopulationFloor"/> residents have no rate, and shares need at
/// least <see cref="MinimumClinicians"/> clinicians.
/// </summary>
[ReadOnly(true)]
public class MarketMetricModel : AbstractValidatableModel, IModel
{
    [EnumDataType(typeof(MarketMetricConstants))]
    [Required]
    public MarketMetricConstants Metric { get; internal set; }

    /// <summary>The specialty slug, or null for a field.</summary>
    [MaxLength(80)]
    public string? Slug { get; internal set; }

    /// <summary>The field (taxonomy group) name, or null for a specialty.</summary>
    [MaxLength(80)]
    public string? Group { get; internal set; }

    /// <summary>Display name of the specialty or field.</summary>
    [Required]
    [MaxLength(200)]
    public string Name { get; internal set; } = string.Empty;

    public decimal? NationalPer100k { get; internal set; }

    [Required]
    public int PopulationFloor { get; internal set; }

    [Required]
    public int MinimumClinicians { get; internal set; }

    public List<MarketMetricCountyModel> Counties { get; internal set; } = [];

    [LocalDateTimeRange]
    public LocalDateTime? AsOf { get; internal set; }

    [Required]
    [MaxLength(200)]
    public string Source { get; internal set; } = string.Empty;
}
