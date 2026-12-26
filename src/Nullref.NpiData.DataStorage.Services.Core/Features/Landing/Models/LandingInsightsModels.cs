using NodaTime;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Models;

/// <summary>
/// One county's clinicians per 100,000 residents, for a county choropleth. The rate is null when Census has no population for the county; a populated county with no
/// clinician in the field is a rate of zero. Counts are active individual providers by the county of their NPPES practice ZIP, not people at work.
/// </summary>
[ReadOnly(true)]
public class InsightCountyRateModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.MarketSupply.MaxLengthValues.CountyFips)]
    public string CountyFips { get; internal set; } = string.Empty;

    [Required]
    public int ProviderCount { get; internal set; }

    public decimal? Per100k { get; internal set; }
}

/// <summary>A labeled value for a bar list: a state, a county, a specialty or a billing organization. <see cref="Code"/> is what the label links by (a state code, a county FIPS, a specialty slug or an organization NPI).</summary>
[ReadOnly(true)]
public class InsightBarModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.DisplayName)]
    public string Label { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.DisplayName)]
    public string? Code { get; internal set; }

    [Required]
    public int Value { get; internal set; }
}

/// <summary>One month of NPI registrations.</summary>
[ReadOnly(true)]
public class InsightMonthModel : AbstractValidatableModel, IModel
{
    /// <summary>The first day of the month.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate Month { get; internal set; }

    [Required]
    public int Individuals { get; internal set; }

    [Required]
    public int Organizations { get; internal set; }
}

/// <summary>
/// The years-since-graduation bands of a field in an area. The graduation year comes from CMS Doctors and Clinicians, so only clinicians who bill Medicare have one:
/// <see cref="KnownGraduationYearCount"/> of <see cref="ProviderCount"/>. Counts only: no retirement or age judgment is made.
/// </summary>
[ReadOnly(true)]
public class InsightGraduationBandsModel : AbstractValidatableModel, IModel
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
}

/// <summary>
/// The charts of a specialty landing page (national, or one state). Read from the computed tables <c>market_supply</c>, <c>registration_month</c> and
/// <c>provider_billing_organization</c>. Every list is empty when its table has no rows for the field, and the page then draws nothing for it. Registrations include NPIs
/// deactivated since, and the months are complete months (the month of the compute date is left out).
/// </summary>
[ReadOnly(true)]
public class LandingSpecialtyInsightsModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(Slugs.MaxLength)]
    public string Slug { get; internal set; } = string.Empty;

    /// <summary>The state the insights are for, or null for the whole country.</summary>
    [MaxLength(DbEntity.LandingCity.MaxLengthValues.State)]
    public string? State { get; internal set; }

    public List<InsightCountyRateModel> Counties { get; internal set; } = [];

    public InsightGraduationBandsModel? GraduationBands { get; internal set; }

    /// <summary>New NPI registrations per month for the field (individuals only), the last 36 complete months.</summary>
    public List<InsightMonthModel> Registrations { get; internal set; } = [];

    /// <summary>The ten organizations the most clinicians in the field bill Medicare through. <b>Billing is not employment.</b></summary>
    public List<InsightBarModel> BillingOrganizations { get; internal set; } = [];

    /// <summary>The states with the most clinicians (national) or the counties (one state).</summary>
    public List<InsightBarModel> TopAreas { get; internal set; } = [];

    /// <summary>When the supply table was computed; null when it has no rows.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? SupplyComputed { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? RegistrationsComputed { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? BillingComputed { get; internal set; }

    /// <summary>When the population behind the rates was published (the ACS survey year), or null.</summary>
    public int? PopulationYear { get; internal set; }
}

/// <summary>The charts of a location landing page (a state or a city) and of the home page (the whole country, with <see cref="Scope"/> empty).</summary>
[ReadOnly(true)]
public class LandingLocationInsightsModel : AbstractValidatableModel, IModel
{
    /// <summary>"Country", "State" or "City". Registrations and county rates are never narrower than a state.</summary>
    [Required]
    [MaxLength(10)]
    public string Scope { get; internal set; } = string.Empty;

    /// <summary>The largest specialties of the place: fifteen for a state or city, ten for the country.</summary>
    public List<InsightBarModel> TopSpecialties { get; internal set; } = [];

    /// <summary>Registrations per month, individuals and organizations; for a city page the state's series.</summary>
    public List<InsightMonthModel> Registrations { get; internal set; } = [];

    /// <summary>All clinicians per 100,000 residents by county; empty on a city page.</summary>
    public List<InsightCountyRateModel> Counties { get; internal set; } = [];

    [LocalDateTimeRange]
    public LocalDateTime? SupplyComputed { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? RegistrationsComputed { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? SpecialtiesComputed { get; internal set; }

    public int? PopulationYear { get; internal set; }
}

/// <summary>The ten largest fields in one county (the shortage map's county panel), from <c>market_supply</c>.</summary>
[ReadOnly(true)]
public class LandingCountyInsightsModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.MarketSupply.MaxLengthValues.CountyFips)]
    public string CountyFips { get; internal set; } = string.Empty;

    public List<InsightBarModel> TopSpecialties { get; internal set; } = [];

    [LocalDateTimeRange]
    public LocalDateTime? SupplyComputed { get; internal set; }
}
