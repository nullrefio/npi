using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>The NUCC taxonomy code set (code to specialty name). Used by the website's specialty picker.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class TaxonomyController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "taxonomy";

    [SwaggerOperation(Summary = "Searches the NUCC taxonomy codes by code, classification or specialization")]
    [HasPermissionSkipValidate]
    [HttpGet]
    public async Task<ActionResult<PaginatedResponseModel<TaxonomyListModel>>> Get([Required, FromQuery] TaxonomyListQueryModel query)
        => Ok(await _mediator.Send(new GetTaxonomyQuery(query)));
}
