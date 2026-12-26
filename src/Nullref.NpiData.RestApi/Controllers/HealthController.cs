using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Health.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Health.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>
/// The platform's health, for an external uptime check. Not versioned, and exempt from rate limiting so a monitor can
/// poll it. Answers 200 for Healthy and Degraded (a stale source is for the operator's alert, not a page) and 503 when
/// the database cannot be reached.
/// </summary>
[ApiVersionNeutral]
[Route($"api/{ControllerMainPath}")]
public class HealthController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "health";

    [SwaggerOperation(Summary = "Reports whether the database answers and whether every monitored source has loaded within its cadence: Healthy, Degraded (a source is stale or missing) or Unhealthy (database down, answered with 503)")]
    [ProducesResponseType(typeof(HealthModel), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(HealthModel), StatusCodes.Status503ServiceUnavailable)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [HttpGet]
    public async Task<ActionResult<HealthModel>> Get()
    {
        var model = await _mediator.Send(new GetHealthQuery());
        return model.DatabaseReachable ? Ok(model) : StatusCode(StatusCodes.Status503ServiceUnavailable, model);
    }
}
