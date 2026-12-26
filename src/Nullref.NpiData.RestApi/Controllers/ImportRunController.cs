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
    internal const string SourcesPath = "sources";
    internal const string StateExclusionCoveragePath = "state-exclusion-coverage";
    internal const string LatestBySourcePath = "by-source/{kind}";

    [SwaggerOperation(Summary = "Lists the data loads, newest first")]
    [HttpGet]
    public async Task<ActionResult<PaginatedResponseModel<ImportRunListModel>>> Get([Required, FromQuery] ImportRunListQueryModel query)
        => Ok(await _mediator.Send(new GetImportRunQuery(query)));

    [SwaggerOperation(Summary = "Gets the last successful provider load, for \"data current as of\"")]
    [HttpGet(LatestPath)]
    public async Task<ActionResult<ImportRunModel>> GetLatest()
        => Ok(await _mediator.Send(new LatestImportRunQuery()));

    [SwaggerOperation(Summary = "Gets the last successful load of every source, one per source, for the sources table and per-section dates")]
    [HttpGet(SourcesPath)]
    public async Task<ActionResult<ListItemsModel<ImportRunListModel>>> GetSources()
        => Ok(await _mediator.Send(new SourcesImportRunQuery()));

    [SwaggerOperation(Summary = "Lists the state Medicaid exclusion lists that are loaded (state, list name, listings, providers, last load), for the exclusion coverage table")]
    [HttpGet(StateExclusionCoveragePath)]
    public async Task<ActionResult<ListItemsModel<StateExclusionCoverageModel>>> GetStateExclusionCoverage()
        => Ok(await _mediator.Send(new StateExclusionCoverageImportRunQuery()));

    [SwaggerOperation(Summary = "Gets the last successful load of one source (for example OigLeie); Errors holds \"Not found.\" when the source has never loaded")]
    [HttpGet(LatestBySourcePath)]
    public async Task<ActionResult<ImportRunModel>> GetLatestBySource([Required, FromRoute] ImportFileKindConstants kind)
        => Ok(await _mediator.Send(new LatestBySourceImportRunQuery(kind)));

    [SwaggerOperation(Summary = "Gets one data load with its rejected-row errors")]
    [HttpGet(IdPath)]
    public async Task<ActionResult<ImportRunModel>> GetImportRun([Required, FromRoute] Guid id)
        => Ok(await _mediator.Send(new FindImportRunQuery(id)));
}
