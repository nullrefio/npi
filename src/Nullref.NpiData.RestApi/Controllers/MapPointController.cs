using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>The optional marker layers of the shortage map: 340B covered entities and VA facilities. Loaded only when a visitor switches a layer on.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class MapPointController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "map-point";

    [SwaggerOperation(Summary = "Lists enrolled facilities with an organization owner CMS marked yes for the flag (private equity, holding company, REIT, for profit or non-profit), at the center of their ZIP code; counts what CMS published and says nothing about quality")]
    [HttpGet("ownership")]
    public async Task<ActionResult<ListItemsModel<MapPointModel>>> GetOwnership([Required, FromQuery] OwnershipMapPointQueryModel query)
        => Ok(await _mediator.Send(new OwnershipMapPointQuery(query)));

    [SwaggerOperation(Summary = "Lists the markers of one map layer: hrsa340b (entities that currently participate, at the center of their ZIP code) or vafacilities")]
    [HttpGet("{layer:regex(^[[a-z0-9]]{{1,30}}$)}")]
    public async Task<ActionResult<ListItemsModel<MapPointModel>>> GetLayer([Required, FromRoute] string layer)
        => Ok(await _mediator.Send(new LayerMapPointQuery(layer)));
}
