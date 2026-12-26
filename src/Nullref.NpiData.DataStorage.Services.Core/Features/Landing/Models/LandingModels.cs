using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Models;

/// <summary>A specialty (a NUCC taxonomy, named by its classification and specialization) with how many active individual providers list it as their primary one.</summary>
[ReadOnly(true)]
public class LandingSpecialtyCountModel : AbstractValidatableModel, IModel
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

/// <summary>A state with a provider count.</summary>
[ReadOnly(true)]
public class LandingStateCountModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.LandingCity.MaxLengthValues.State)]
    public string State { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string StateName { get; internal set; } = string.Empty;

    [Required]
    public int ProviderCount { get; internal set; }
}

/// <summary>A city page with a provider count.</summary>
[ReadOnly(true)]
public class LandingCityCountModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.LandingCity.MaxLengthValues.CitySlug)]
    public string CitySlug { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.LandingCity.MaxLengthValues.CityName)]
    public string CityName { get; internal set; } = string.Empty;

    [Required]
    public int ProviderCount { get; internal set; }
}

/// <summary>
/// A field's providers per 100,000 residents in a state and in the whole country, over the counties whose population is loaded. The field is a supply group,
/// broader than one specialty, and the figure counts registry entries by practice address, not people at work.
/// </summary>
[ReadOnly(true)]
public class LandingSupplyModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.AreaProviderSupply.MaxLengthValues.TaxonomyGroup)]
    public string TaxonomyGroup { get; internal set; } = string.Empty;

    public decimal? StatePer100k { get; internal set; }

    public decimal? NationalPer100k { get; internal set; }
}

/// <summary>The identity of a specialty page: what the search filters on.</summary>
[ReadOnly(true)]
public class LandingSpecialtyModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(Slugs.MaxLength)]
    public string Slug { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.DisplayName)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Code)]
    public string TaxonomyCode { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Classification)]
    public string Classification { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Specialization)]
    public string? Specialization { get; internal set; }
}

/// <summary><c>/specialty/{slug}</c>: a specialty nationwide.</summary>
[ReadOnly(true)]
public class LandingSpecialtyPageModel : AbstractValidatableModel, IModel
{
    [Required]
    public LandingSpecialtyModel Specialty { get; internal set; } = new();

    [Required]
    public int ProviderCount { get; internal set; }

    /// <summary>The states with the most providers, biggest first.</summary>
    [Required]
    public List<LandingStateCountModel> TopStates { get; internal set; } = [];

    /// <summary>True when the page has at least five providers; below that it is shown but kept out of search engines.</summary>
    [Required]
    public bool IsIndexable { get; internal set; }
}

/// <summary><c>/specialty/{slug}/{state}</c>: a specialty in one state.</summary>
[ReadOnly(true)]
public class LandingSpecialtyStatePageModel : AbstractValidatableModel, IModel
{
    [Required]
    public LandingSpecialtyModel Specialty { get; internal set; } = new();

    [Required]
    [MaxLength(DbEntity.LandingCity.MaxLengthValues.State)]
    public string State { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string StateName { get; internal set; } = string.Empty;

    [Required]
    public int ProviderCount { get; internal set; }

    /// <summary>The cities with the most providers (at least five each), biggest first.</summary>
    [Required]
    public List<LandingCityCountModel> TopCities { get; internal set; } = [];

    /// <summary>The field's rate per 100,000 residents in the state and the country; <c>null</c> when the specialty is in no supply group or no population is loaded.</summary>
    public LandingSupplyModel? Supply { get; internal set; }

    [Required]
    public bool IsIndexable { get; internal set; }
}

/// <summary>The place of a city page: the city as NPPES names it, and its county.</summary>
[ReadOnly(true)]
public class LandingCityModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.LandingCity.MaxLengthValues.State)]
    public string State { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string StateName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.LandingCity.MaxLengthValues.CitySlug)]
    public string CitySlug { get; internal set; } = string.Empty;

    /// <summary>The city as NPPES writes it, upper case: the value the search filters on.</summary>
    [Required]
    [MaxLength(DbEntity.LandingCity.MaxLengthValues.CityName)]
    public string CityName { get; internal set; } = string.Empty;

    /// <summary>The county most of the city's providers practice in (by practice ZIP code), or the county of a split page.</summary>
    [MaxLength(DbEntity.LandingCity.MaxLengthValues.CountyFips)]
    public string? CountyFips { get; internal set; }

    [MaxLength(DbEntity.LandingCity.MaxLengthValues.CountyName)]
    public string? CountyName { get; internal set; }

    /// <summary>True when this page is one county's share of a city name; the search then filters by the county too.</summary>
    [Required]
    public bool SplitByCounty { get; internal set; }

    /// <summary>All active individual providers in the city.</summary>
    [Required]
    public int ProviderCount { get; internal set; }
}

/// <summary><c>/specialty/{slug}/{state}/{city}</c>: a specialty in one city.</summary>
[ReadOnly(true)]
public class LandingSpecialtyCityPageModel : AbstractValidatableModel, IModel
{
    [Required]
    public LandingSpecialtyModel Specialty { get; internal set; } = new();

    [Required]
    public LandingCityModel City { get; internal set; } = new();

    /// <summary>The providers of the specialty in the city; <c>null</c> when there are fewer than five (the count is then read from the search).</summary>
    public int? ProviderCount { get; internal set; }

    [Required]
    public bool IsIndexable { get; internal set; }
}

/// <summary><c>/location/{state}</c>: every specialty in a state.</summary>
[ReadOnly(true)]
public class LandingLocationStatePageModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.LandingCity.MaxLengthValues.State)]
    public string State { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(100)]
    public string StateName { get; internal set; } = string.Empty;

    [Required]
    public int ProviderCount { get; internal set; }

    [Required]
    public List<LandingCityCountModel> TopCities { get; internal set; } = [];

    /// <summary>The specialties with the most providers in the state, biggest first.</summary>
    [Required]
    public List<LandingSpecialtyCountModel> TopSpecialties { get; internal set; } = [];

    [Required]
    public bool IsIndexable { get; internal set; }
}

/// <summary><c>/location/{state}/{city}</c>: every specialty with at least five providers in a city.</summary>
[ReadOnly(true)]
public class LandingLocationCityPageModel : AbstractValidatableModel, IModel
{
    [Required]
    public LandingCityModel City { get; internal set; } = new();

    [Required]
    public List<LandingSpecialtyCountModel> Specialties { get; internal set; } = [];

    [Required]
    public bool IsIndexable { get; internal set; }
}
