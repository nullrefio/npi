using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Landing.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>The search-engine landing pages (plan W9): specialty by state and city, and places. Counts are precomputed by the importer.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class LandingController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "landing";

    /// <summary>A specialty slug: lowercase words joined by hyphens. Lowercase on purpose (the regex constraint ignores case).</summary>
    private const string SlugPath = "{slug:regex(^[[a-z0-9-]]{{1,80}}$)}";

    /// <summary>A two-letter state or territory code.</summary>
    private const string StatePath = "{state:regex(^[[a-z]]{{2}}$)}";

    /// <summary>A city slug within a state.</summary>
    private const string CityPath = "{city:regex(^[[a-z0-9-]]{{1,80}}$)}";

    /// <summary>A five digit county FIPS code.</summary>
    private const string FipsPath = "{fips:regex(^[[0-9]]{{5}}$)}";

    [SwaggerOperation(Summary = "The charts of a specialty page: county rates, years since graduation, registrations per month, billing organizations and top areas, nationwide or for one state. Cached a day.")]
    [HttpGet($"specialty/{SlugPath}/insights")]
    public async Task<ActionResult<LandingSpecialtyInsightsModel>> GetSpecialtyInsights([Required, FromRoute] string slug, [Required, FromQuery] LandingStateFilterQueryModel query)
        => Ok(await _mediator.Send(new SpecialtyInsightsLandingQuery(slug, query.State ?? string.Empty)));

    [SwaggerOperation(Summary = "The charts of a location page: the largest specialties, registrations per month and, for a state, county rates. Cached a day.")]
    [HttpGet($"location/{StatePath}/area-insights")]
    public async Task<ActionResult<LandingLocationInsightsModel>> GetLocationInsights([Required, FromRoute] string state, [Required, FromQuery] LandingCityFilterQueryModel query)
        => Ok(await _mediator.Send(new LocationInsightsLandingQuery(state, query.City ?? string.Empty)));

    [SwaggerOperation(Summary = "The charts of the home page: registrations per month, county rates and the largest specialties for the whole registry. Cached a day.")]
    [HttpGet("insights")]
    public async Task<ActionResult<LandingLocationInsightsModel>> GetRegistryInsights()
        => Ok(await _mediator.Send(new RegistryInsightsLandingQuery()));

    [SwaggerOperation(Summary = "The ten largest specialties of one county, for the shortage map's county panel. Cached a day.")]
    [HttpGet($"county/{FipsPath}/county-insights")]
    public async Task<ActionResult<LandingCountyInsightsModel>> GetCountyInsights([Required, FromRoute] string fips)
        => Ok(await _mediator.Send(new CountyInsightsLandingQuery(fips)));

    [SwaggerOperation(Summary = "Lists every specialty that has providers, with the national count")]
    [HttpGet("specialty")]
    public async Task<ActionResult<ListItemsModel<LandingSpecialtyCountModel>>> GetSpecialties()
        => Ok(await _mediator.Send(new SpecialtiesLandingQuery()));

    [SwaggerOperation(Summary = "Gets a specialty nationwide: the count and the states with the most providers")]
    [HttpGet($"specialty/{SlugPath}")]
    public async Task<ActionResult<LandingSpecialtyPageModel>> GetSpecialty([Required, FromRoute] string slug)
        => Ok(await _mediator.Send(new SpecialtyLandingQuery(slug)));

    [SwaggerOperation(Summary = "Gets a specialty in one state: the count, the top cities and the supply rate")]
    [HttpGet($"specialty/{SlugPath}/{StatePath}")]
    public async Task<ActionResult<LandingSpecialtyStatePageModel>> GetSpecialtyState([Required, FromRoute] string slug, [Required, FromRoute] string state)
        => Ok(await _mediator.Send(new SpecialtyStateLandingQuery(slug, state)));

    [SwaggerOperation(Summary = "Gets a specialty in one city")]
    [HttpGet($"specialty/{SlugPath}/{StatePath}/{CityPath}")]
    public async Task<ActionResult<LandingSpecialtyCityPageModel>> GetSpecialtyCity([Required, FromRoute] string slug, [Required, FromRoute] string state, [Required, FromRoute] string city)
        => Ok(await _mediator.Send(new SpecialtyCityLandingQuery(slug, state, city)));

    [SwaggerOperation(Summary = "Lists every state and territory that has providers")]
    [HttpGet("location")]
    public async Task<ActionResult<ListItemsModel<LandingStateCountModel>>> GetStates()
        => Ok(await _mediator.Send(new StatesLandingQuery()));

    [SwaggerOperation(Summary = "Gets one state: its count, top cities and top specialties")]
    [HttpGet($"location/{StatePath}")]
    public async Task<ActionResult<LandingLocationStatePageModel>> GetLocationState([Required, FromRoute] string state)
        => Ok(await _mediator.Send(new LocationStateLandingQuery(state)));

    [SwaggerOperation(Summary = "Gets one city: every specialty with at least five providers")]
    [HttpGet($"location/{StatePath}/{CityPath}")]
    public async Task<ActionResult<LandingLocationCityPageModel>> GetLocationCity([Required, FromRoute] string state, [Required, FromRoute] string city)
        => Ok(await _mediator.Send(new LocationCityLandingQuery(state, city)));
}
