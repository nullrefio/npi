using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;
using Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Area.Models;

/// <summary>
/// Census population and household figures for a county (American Community Survey 5-year data profile). They describe a place and say nothing
/// about any provider. Each figure is <c>null</c> when Census could not estimate it.
/// </summary>
[ReadOnly(true)]
public class AreaDemographicsModel : AbstractValidatableModel, IModel
{
    /// <summary>The last year of the 5-year estimate (2023 means 2019 to 2023).</summary>
    [Required]
    public int SurveyYear { get; internal set; }

    public int? Population { get; internal set; }

    public decimal? MedianAge { get; internal set; }

    /// <summary>Percent of the population aged 65 and over (0 to 100).</summary>
    public decimal? Percent65Plus { get; internal set; }

    public int? MedianHouseholdIncome { get; internal set; }

    public decimal? PercentUninsured { get; internal set; }

    public decimal? PercentWithDisability { get; internal set; }

    /// <summary>Percent of people 5 and over who speak a language other than English at home.</summary>
    public decimal? PercentNonEnglishAtHome { get; internal set; }
}

/// <summary>The metropolitan or micropolitan statistical area a county belongs to.</summary>
[ReadOnly(true)]
public class AreaCbsaModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.CountyCbsa.MaxLengthValues.CbsaCode)]
    public string CbsaCode { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.CountyCbsa.MaxLengthValues.CbsaTitle)]
    public string CbsaTitle { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(CbsaMetroTypeConstants))]
    public CbsaMetroTypeConstants MetroType { get; internal set; }
}

/// <summary>
/// How many active individual providers a county has in one field, counted from NPPES practice addresses (the county of the practice ZIP, which is
/// approximate), and the same count per 100,000 residents next to the state's figure. It is a count of listings, not of people at work or of capacity.
/// </summary>
[ReadOnly(true)]
public class AreaSupplyLineModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.AreaProviderSupply.MaxLengthValues.TaxonomyGroup)]
    public string TaxonomyGroup { get; internal set; } = string.Empty;

    [Required]
    public int ProviderCount { get; internal set; }

    /// <summary>Providers per 100,000 residents; <c>null</c> when the county's population is not loaded.</summary>
    public decimal? Per100k { get; internal set; }

    /// <summary>The same figure for the county's state (counties with a population only); <c>null</c> when it cannot be computed.</summary>
    public decimal? StatePer100k { get; internal set; }
}

/// <summary>
/// A BLS Occupational Employment and Wage Statistics figure: what an occupation earns in a metropolitan area. It is a market figure for the
/// occupation and is <b>never a provider's pay</b>. A figure BLS suppresses is <c>null</c>.
/// </summary>
[ReadOnly(true)]
public class AreaWageModel : AbstractValidatableModel, IModel
{
    /// <summary>The standard occupational classification code, for example <c>29-1171</c>.</summary>
    [Required]
    [MaxLength(DbEntity.OccupationWage.MaxLengthValues.SocCode)]
    public string SocCode { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.OccupationWage.MaxLengthValues.OccupationTitle)]
    public string OccupationTitle { get; internal set; } = string.Empty;

    /// <summary>The BLS area the figure covers, for example "Atlanta-Sandy Springs-Roswell, GA".</summary>
    [MaxLength(DbEntity.OccupationWage.MaxLengthValues.AreaName)]
    public string? AreaName { get; internal set; }

    /// <summary>The May reference year of the survey.</summary>
    [Required]
    public int Year { get; internal set; }

    public int? Employment { get; internal set; }

    public decimal? HourlyMedian { get; internal set; }

    public decimal? AnnualP10 { get; internal set; }

    public decimal? AnnualP25 { get; internal set; }

    public decimal? AnnualMedian { get; internal set; }

    public decimal? AnnualP75 { get; internal set; }

    public decimal? AnnualP90 { get; internal set; }
}

/// <summary>Everything the project holds about one county as a place: population, metro area, provider supply by field and metro wages.</summary>
[ReadOnly(true)]
public class AreaCountyModel : AbstractValidatableModel, IModel
{
    /// <summary>State and county FIPS, five digits.</summary>
    [Required]
    [MaxLength(DbEntity.AreaDemographics.MaxLengthValues.GeographyCode)]
    public string CountyFips { get; internal set; } = string.Empty;

    /// <summary>The county's name when a ZIP code maps to it; <c>null</c> otherwise.</summary>
    [MaxLength(DbEntity.ZipCounty.MaxLengthValues.CountyName)]
    public string? CountyName { get; internal set; }

    /// <summary><c>null</c> when the American Community Survey file is not loaded or does not list the county.</summary>
    public AreaDemographicsModel? Demographics { get; internal set; }

    /// <summary><c>null</c> when the county is in no metropolitan or micropolitan area, or the delineation is not loaded.</summary>
    public AreaCbsaModel? Cbsa { get; internal set; }

    /// <summary>One line per field the county has providers in; empty when none or when the supply has not been computed.</summary>
    [Required]
    public List<AreaSupplyLineModel> Supply { get; internal set; } = [];

    /// <summary>Wages of the clinical occupations in the county's metropolitan area; empty for a county outside one, or when BLS wages are not loaded.</summary>
    [Required]
    public List<AreaWageModel> Wages { get; internal set; } = [];
}

/// <summary>One county's provider count in a field and its rate per 100,000 residents: what the shortage map's supply layer colors by.</summary>
[ReadOnly(true)]
public class AreaCountySupplyModel : AbstractValidatableModel, IModel
{
    /// <summary>State and county FIPS, five digits.</summary>
    [Required]
    [MaxLength(DbEntity.AreaProviderSupply.MaxLengthValues.CountyFips)]
    public string CountyFips { get; internal set; } = string.Empty;

    [Required]
    public int ProviderCount { get; internal set; }

    /// <summary>Providers per 100,000 residents; <c>null</c> when the county's population is not loaded.</summary>
    public decimal? Per100k { get; internal set; }
}

/// <summary>A field the supply is counted for (a group of NUCC taxonomies).</summary>
[ReadOnly(true)]
public class AreaSupplyGroupModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.AreaProviderSupply.MaxLengthValues.TaxonomyGroup)]
    public string Name { get; internal set; } = string.Empty;
}

/// <summary>
/// What the "Area context" section of a provider page says about the county of the practice ZIP code: the population, how many providers in the
/// provider's field the county has per 100,000 residents next to the state, and the metro wage of the occupation. It describes the place, not the provider,
/// and is approximate because a ZIP code is not a county.
/// </summary>
[ReadOnly(true)]
public class ProviderAreaContextModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.AreaDemographics.MaxLengthValues.GeographyCode)]
    public string CountyFips { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.ZipCounty.MaxLengthValues.CountyName)]
    public string? CountyName { get; internal set; }

    public int? Population { get; internal set; }

    /// <summary>The last year of the population's 5-year survey period.</summary>
    public int? PopulationYear { get; internal set; }

    /// <summary>The provider's field (the group of the primary taxonomy) when it is one the supply is counted for; <c>null</c> otherwise.</summary>
    [MaxLength(DbEntity.AreaProviderSupply.MaxLengthValues.TaxonomyGroup)]
    public string? SupplyGroup { get; internal set; }

    /// <summary>Active individual providers in <see cref="SupplyGroup"/> in the county; <c>null</c> when the supply has not been computed.</summary>
    public int? SupplyCount { get; internal set; }

    public decimal? SupplyPer100k { get; internal set; }

    public decimal? StateSupplyPer100k { get; internal set; }

    /// <summary>The metro wage of the occupation of the primary taxonomy; <c>null</c> when there is no occupation, no metro area or no figure.</summary>
    public AreaWageModel? Wage { get; internal set; }

    /// <summary>
    /// VA health facilities within 25 miles of the centre of the practice ZIP code (plan W8.2), a straight-line distance; <c>null</c> when the VA facilities
    /// are not loaded or the ZIP code has no known centre. Describes the place, never the provider.
    /// </summary>
    public int? VaFacilitiesWithin25Miles { get; internal set; }

    /// <summary>
    /// The medically underserved area and population designations (MUA/P) HRSA lists for the county of the practice ZIP code (plan X7.2). Many cover only part
    /// of a county, so read it as "practices in a county with a medically underserved area designation", never "in an underserved area". <c>null</c> when
    /// the county has none; an empty list is never returned. The HPSA lines stay on <c>ProviderModel.ShortageAreas</c>.
    /// </summary>
    public List<ShortageCountyDesignationModel>? UnderservedAreas { get; internal set; }

    /// <summary>
    /// HRSA health center service delivery and look-alike sites within 10 miles of the centre of the practice ZIP code (plan X7.2), a straight-line distance;
    /// <c>null</c> when the sites are not loaded or the ZIP code has no known centre. Counts places, never links the provider to a site.
    /// </summary>
    public int? HealthCenterSitesWithin10Miles { get; internal set; }
}
