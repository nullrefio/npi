using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Feature.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Feature.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>The release switches of features that are built but not yet released (the website reads them).</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class FeatureController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "feature";

    [SwaggerOperation(Summary = "Reports which unreleased features are switched on: the bulk verify upload and the public exclusion notice. Both are off unless the operator enables them")]
    [HttpGet]
    public async Task<ActionResult<FeatureFlagsModel>> Get()
        => Ok(await _mediator.Send(new GetFeatureQuery()));
}
