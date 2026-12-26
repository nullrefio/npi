using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Models;

/// <summary>Narrows the charts of a specialty page to one state (a two-letter code); empty means nationwide.</summary>
public class LandingStateFilterQueryModel : AbstractValidatableModel, IModel
{
    [AutoTrim]
    [MaxLength(2)]
    public string? State { get; set; }
}

/// <summary>Narrows the charts of a location page to one city (a city slug); empty means the whole state.</summary>
public class LandingCityFilterQueryModel : AbstractValidatableModel, IModel
{
    [AutoTrim]
    [MaxLength(80)]
    public string? City { get; set; }
}
