using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Market.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Market.Queries;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>
/// The market brief (executive release, V2): for one specialty (the landing slug) nationally, in a state, a metro area or a county, the supply, the age of the
/// workforce, new registrations, demand, pay, Medicare activity and the organizations the clinicians bill Medicare through. <b>Billing is not employment</b>, and
/// area facts describe areas, never a clinician.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class MarketController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "market";

    /// <summary>A specialty slug: lowercase words joined by hyphens.</summary>
    internal const string SlugPath = "{slug:regex(^[[a-z0-9-]]{{1,80}}$)}";

    internal const string SpecialtiesPath = "specialties";

    internal const string MetricPath = "metric";

    internal const string EmployersPath = SlugPath + "/employers";

    [SwaggerOperation(Summary = "Lists the specialties the market picker offers, with national counts. Cached a day.")]
    [HttpGet(SpecialtiesPath)]
    public async Task<ActionResult<ListItemsModel<MarketSpecialtyModel>>> GetSpecialties()
        => Ok(await _mediator.Send(new SpecialtiesMarketQuery()));

    [SwaggerOperation(Summary = "One county metric across the country for the opportunity map, for exactly one of a specialty slug or a field (taxonomy group). 404 for an unknown specialty or field, or for a metric that is switched off; 422 for neither or both. Cached an hour.")]
    [HttpGet(MetricPath)]
    public async Task<ActionResult<MarketMetricModel>> GetMetric([Required, FromQuery] MarketMetricQueryModel query)
        => Ok(await _mediator.Send(new CountyMetricMarketQuery(query)));

    [SwaggerOperation(Summary = "The market brief of a specialty nationally or in one state, metro area (CBSA) or county. At most one area. 404 for an unknown slug or area, 422 for more than one area. Cached an hour.")]
    [HttpGet(SlugPath)]
    public async Task<ActionResult<MarketBriefModel>> GetBrief([Required, FromRoute] string slug, [Required, FromQuery] MarketAreaQueryModel query)
        => Ok(await _mediator.Send(new BriefMarketQuery(slug, query)));

    [SwaggerOperation(Summary = "Ranks the organizations the specialty's clinicians in the area bill Medicare through, by clinicians. Billing is not employment. The same ranking as the organization leaderboard.")]
    [HttpGet(EmployersPath)]
    public async Task<ActionResult<PaginatedResponseModel<OrganizationListModel>>> GetEmployers([Required, FromRoute] string slug, [Required, FromQuery] MarketEmployersQueryModel query)
        => Ok(await _mediator.Send(new EmployersMarketQuery(slug, query)));
}
