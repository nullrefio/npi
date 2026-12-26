using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>
/// The neutral ownership explorer (executive phase 1, G5), from CMS's enrollment and All Owners files. It counts what CMS published for facilities, makes no claim about
/// any ownership type, and treats "not published" as its own answer. Only organization owners are listed; there are no pages, lists or search for individual owners.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class OwnershipController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "ownership";

    internal const string SummaryPath = "summary";

    internal const string OwnersPath = "owners";

    /// <summary>The owner's PAC ID: ten digits (a shorter number is padded with zeros).</summary>
    internal const string OwnerPath = "owner/{pacid:regex(^[[0-9]]{{1,10}}$)}";

    [SwaggerOperation(Summary = "Counts enrolled facilities by type and, for each flag (private equity, holding company, REIT, for profit, non-profit), those CMS marks yes, no and not published; optionally for one state and one facility type")]
    [HttpGet(SummaryPath)]
    public async Task<ActionResult<OwnershipSummaryModel>> GetSummary([Required, FromQuery] OwnershipSummaryQueryModel query)
        => Ok(await _mediator.Send(new SummaryOwnershipQuery(query)));

    [SwaggerOperation(Summary = "Lists the organization owners of facilities with their facility counts, optionally for one flag, facility type and state. Individual owners are never listed")]
    [HttpGet(OwnersPath)]
    public async Task<ActionResult<PaginatedResponseModel<OwnerListModel>>> GetOwners([Required, FromQuery] OwnerListQueryModel query)
        => Ok(await _mediator.Send(new OwnersOwnershipQuery(query)));

    [SwaggerOperation(Summary = "Gets one organization owner by PAC ID with the facilities CMS lists it on and its role on each. 404 for an unknown PAC ID and for a person, which has no page")]
    [HttpGet(OwnerPath)]
    public async Task<ActionResult<OwnerModel>> GetOwner([Required, FromRoute] string pacId)
        => Ok(await _mediator.Send(new OwnerOwnershipQuery(pacId)));
}
