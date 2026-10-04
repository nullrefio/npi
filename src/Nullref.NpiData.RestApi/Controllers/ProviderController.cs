using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>
/// Looks providers up in the public NPPES registry: one NPI, many NPIs, a multi-dimensional search, and the
/// name check Locumfy uses at sign-up. Open: no token, rate limited per IP.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class ProviderController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "provider";

    /// <summary>The NPI is the public key: exactly ten digits (the check digit is checked by the service).</summary>
    internal const string NpiPath = "{npi:regex(^\\d{{10}}$)}";

    internal const string BatchPath = "batch";
    internal const string VerifyPath = "verify";

    [SwaggerOperation(Summary = "Searches providers by name, NPI, location, specialty, licence, status and dates. No criterion is required: with none, it lists every provider with the chosen status (active by default), by last name.")]
    // Explicit because the default conventions (DefaultApiResponses.Get) have no 503; naming any response replaces them all, so they are repeated here.
    [ProducesResponseType(typeof(PaginatedResponseModel<ProviderListModel>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ErrorMessageResponseModel), StatusCodes.Status503ServiceUnavailable)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [HttpGet]
    public async Task<ActionResult<PaginatedResponseModel<ProviderListModel>>> Get([Required, FromQuery] ProviderListQueryModel query)
        => Ok(await _mediator.Send(new GetProviderQuery(query)));

    [SwaggerOperation(Summary = "Gets one provider by NPI, with every stored field")]
    [HttpGet(NpiPath)]
    public async Task<ActionResult<ProviderModel>> GetProvider([Required, FromRoute] string npi)
        => Ok(await _mediator.Send(new FindProviderQuery(npi)));

    [SwaggerOperation(Summary = "Gets up to 100 providers by NPI in one call; unknown NPIs are left out")]
    [HttpGet(BatchPath)]
    public async Task<ActionResult<ListItemsModel<ProviderModel>>> GetBatch([Required, FromQuery] ProviderBatchQueryModel query)
        => Ok(await _mediator.Send(new FindManyProviderQuery(query)));

    [SwaggerOperation(Summary = "Checks that an NPI belongs to an active provider with the given last name")]
    [HttpPost(VerifyPath)]
    public async Task<ActionResult<ProviderVerifyResultModel>> ExecuteVerify([Required, FromBody] ProviderVerifyModel model)
        => Ok(await _mediator.Send(new VerifyProviderQuery(model)));
}
