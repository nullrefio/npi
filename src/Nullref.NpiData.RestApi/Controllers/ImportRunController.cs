using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>The history of data loads, so a client can say how current the data is.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class ImportRunController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "import-run";
    internal const string LatestPath = "latest";
    internal const string IdPath = "{id:guid}";

    [SwaggerOperation(Summary = "Lists the data loads, newest first")]
    [HasPermissionSkipValidate]
    [HttpGet]
    public async Task<ActionResult<PaginatedResponseModel<ImportRunListModel>>> Get([Required, FromQuery] ImportRunListQueryModel query)
        => Ok(await _mediator.Send(new GetImportRunQuery(query)));

    [SwaggerOperation(Summary = "Gets the last successful provider load, for \"data current as of\"")]
    [HasPermissionSkipValidate]
    [HttpGet(LatestPath)]
    public async Task<ActionResult<ImportRunModel>> GetLatest()
        => Ok(await _mediator.Send(new LatestImportRunQuery()));

    [SwaggerOperation(Summary = "Gets one data load with its rejected-row errors")]
    [HasPermissionSkipValidate]
    [HttpGet(IdPath)]
    public async Task<ActionResult<ImportRunModel>> GetImportRun([Required, FromRoute] Guid id)
        => Ok(await _mediator.Send(new FindImportRunQuery(id)));
}
