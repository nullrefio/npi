using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>Area data: Census figures, metro areas, provider supply per county and BLS wages. Describes places, never providers.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class AreaController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "area";
    internal const string CountySupplyPath = "county-supply";
    internal const string SupplyGroupPath = "supply-group";
    internal const string CountyPath = "{fips:regex(^\\d{{5}}$)}";

    [SwaggerOperation(Summary = "Gets one county as a place: population and household figures, metro area, active providers per field per 100,000 residents next to the state, and metro wages")]
    [HttpGet(CountyPath)]
    public async Task<ActionResult<AreaCountyModel>> GetCounty([Required, FromRoute] string fips)
        => Ok(await _mediator.Send(new CountyAreaQuery(fips)));

    [SwaggerOperation(Summary = "Lists every county's active provider count and rate per 100,000 residents in one field, for coloring the shortage map's supply layer")]
    [HttpGet(CountySupplyPath)]
    public async Task<ActionResult<ListItemsModel<AreaCountySupplyModel>>> GetCountySupply([Required, FromQuery, MaxLength(DbEntity.AreaProviderSupply.MaxLengthValues.TaxonomyGroup)] string taxonomyGroup)
        => Ok(await _mediator.Send(new CountySupplyAreaQuery(taxonomyGroup)));

    [SwaggerOperation(Summary = "Lists the fields the provider supply is counted for")]
    [HttpGet(SupplyGroupPath)]
    public async Task<ActionResult<ListItemsModel<AreaSupplyGroupModel>>> GetSupplyGroup()
        => Ok(await _mediator.Send(new SupplyGroupsAreaQuery()));
}
