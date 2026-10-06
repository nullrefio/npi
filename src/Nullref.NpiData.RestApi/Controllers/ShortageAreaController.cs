using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>The data behind the shortage map: HRSA shortage and underserved designations per county.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class ShortageAreaController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "shortage-area";
    internal const string CountySummaryPath = "county-summary";
    internal const string CountyPath = "county/{fips:regex(^\\d{{5}}$)}";

    [SwaggerOperation(Summary = "Lists every county with a HRSA designation, one row per county and map layer, for colouring the shortage map")]
    [HttpGet(CountySummaryPath)]
    public async Task<ActionResult<ListItemsModel<ShortageCountySummaryModel>>> GetCountySummary()
        => Ok(await _mediator.Send(new CountySummaryShortageAreaQuery()));

    [SwaggerOperation(Summary = "Gets one county's designations, active provider count and most common specialties")]
    [HttpGet(CountyPath)]
    public async Task<ActionResult<ShortageCountyDetailModel>> GetCounty([Required, FromRoute] string fips)
        => Ok(await _mediator.Send(new CountyShortageAreaQuery(fips)));
}
