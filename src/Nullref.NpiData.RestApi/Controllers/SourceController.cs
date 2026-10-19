using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Source.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Source.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>
/// The catalog of data sources: who publishes each, what it can and cannot say, how it is matched, how often it is refreshed, and when it last loaded.
/// It describes the data, never a provider.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class SourceController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "source";
    internal const string KindPath = "{kind}";

    [SwaggerOperation(Summary = "Lists every data source, grouped, with the state of its last load, its freshness against the monitored cadence and its match rate")]
    [HttpGet]
    public async Task<ActionResult<SourceCatalogModel>> Get()
        => Ok(await _mediator.Send(new GetSourceQuery()));

    [SwaggerOperation(Summary = "Gets one data source by name (for example OigLeie); a name that is not a source is rejected with 422")]
    [HttpGet(KindPath)]
    public async Task<ActionResult<SourceModel>> GetSource([Required, FromRoute] ImportFileKindConstants kind)
        => Ok(await _mediator.Send(new FindSourceQuery(kind)));
}
