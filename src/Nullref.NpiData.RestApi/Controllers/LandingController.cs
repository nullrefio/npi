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
