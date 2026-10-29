using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>The CMS facility lookup (hospitals by CMS Certification Number). The website's facility picker and facility page use it.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class FacilityController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "facility";

    /// <summary>The CCN is exactly six letters or digits. Lowercase on purpose (route constants are lowercase; the regex constraint ignores case, so <c>110001</c> and <c>15A001</c> both match).</summary>
    internal const string CcnPath = "{ccn:regex(^[[0-9a-z]]{{6}}$)}";

    [SwaggerOperation(Summary = "Searches facilities by name, city or CCN, optionally by state and facility type")]
    [HttpGet]
    public async Task<ActionResult<PaginatedResponseModel<FacilityListModel>>> Get([Required, FromQuery] FacilityListQueryModel query)
        => Ok(await _mediator.Send(new GetFacilityQuery(query)));

    [SwaggerOperation(Summary = "The primary specialties of the clinicians affiliated with a facility, the largest twelve and the rest together")]
    [HttpGet($"{CcnPath}/clinician-specialties")]
    public async Task<ActionResult<FacilityClinicianSpecialtiesModel>> GetClinicianSpecialties([Required, FromRoute] string ccn)
        => Ok(await _mediator.Send(new ClinicianSpecialtiesFacilityQuery(ccn)));

    [SwaggerOperation(Summary = "Gets one facility by its CMS Certification Number, with the number of affiliated providers")]
    [HttpGet(CcnPath)]
    public async Task<ActionResult<FacilityModel>> GetFacility([Required, FromRoute] string ccn)
        => Ok(await _mediator.Send(new FindFacilityQuery(ccn)));
}
