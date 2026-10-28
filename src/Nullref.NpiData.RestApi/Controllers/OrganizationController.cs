using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Queries;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>
/// Organization pages (executive phase 1, G4): the clinicians who bill Medicare through an organization, from the CMS PPEF reassignments. <b>Billing is not
/// employment</b>, and clinicians who do not bill Medicare are not counted. The website's organization page and the billing-organization leaderboard use it.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class OrganizationController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "organization";

    /// <summary>The organization's NPI: exactly ten digits.</summary>
    internal const string NpiPath = "{npi:regex(^\\d{{10}}$)}";

    internal const string CliniciansPath = NpiPath + "/clinicians";

    internal const string LeaderboardPath = "leaderboard";

    [SwaggerOperation(Summary = "Ranks organizations by the clinicians who bill Medicare through them, optionally for one specialty (a taxonomy code or a field) and one practice state")]
    [HttpGet(LeaderboardPath)]
    public async Task<ActionResult<PaginatedResponseModel<OrganizationListModel>>> GetLeaderboard([Required, FromQuery] OrganizationLeaderboardQueryModel query)
        => Ok(await _mediator.Send(new LeaderboardOrganizationQuery(query)));

    [SwaggerOperation(Summary = "Gets one organization by NPI: the clinicians who bill Medicare through it by specialty, credential, state and ZIP, and the hospitals they are affiliated with. 404 for an individual NPI or an organization nobody bills through")]
    [HttpGet(NpiPath)]
    public async Task<ActionResult<OrganizationModel>> GetOrganization([Required, FromRoute] string npi)
        => Ok(await _mediator.Send(new FindOrganizationQuery(npi)));

    [SwaggerOperation(Summary = "Lists the clinicians who bill Medicare through the organization, optionally for one primary specialty and one practice state")]
    [HttpGet(CliniciansPath)]
    public async Task<ActionResult<PaginatedResponseModel<ProviderListModel>>> GetClinicians([Required, FromRoute] string npi, [Required, FromQuery] OrganizationCliniciansQueryModel query)
        => Ok(await _mediator.Send(new CliniciansOrganizationQuery(npi, query)));
}
