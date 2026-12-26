using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.VaFacility.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.VaFacility.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>The Department of Veterans Affairs health facility lookup, from the VA Lighthouse Facilities API. Never linked to a provider.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class VaFacilityController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "va-facility";

    /// <summary>VA's facility id, for example <c>vha_508</c>: letters, digits and underscores, at most 20. Lowercase on purpose (the regex constraint ignores case).</summary>
    internal const string IdPath = "{id:regex(^[[a-z0-9_]]{{1,20}}$)}";

    [SwaggerOperation(Summary = "Searches VA health facilities by name, city or id, optionally by state")]
    [HttpGet]
    public async Task<ActionResult<PaginatedResponseModel<VaFacilityModel>>> Get([Required, FromQuery] VaFacilityListQueryModel query)
        => Ok(await _mediator.Send(new GetVaFacilityQuery(query)));

    [SwaggerOperation(Summary = "Gets one VA health facility by its id")]
    [HttpGet(IdPath)]
    public async Task<ActionResult<VaFacilityModel>> GetVaFacility([Required, FromRoute] string id)
        => Ok(await _mediator.Send(new FindVaFacilityQuery(id)));
}
