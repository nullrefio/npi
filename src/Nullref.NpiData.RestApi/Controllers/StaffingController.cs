using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>
/// Staffing demand (executive release, V5.2): the contract labor share of hospital cost reports and the contract share of nursing home hours, from CMS files. The wording is CMS's;
/// a share is a fact about a file, not a judgment of any facility. Hospital cost reports are self-reported and unaudited.
/// </summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class StaffingController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "staffing";

    internal const string HospitalsPath = "hospitals";

    internal const string NursingHomesPath = "nursing-homes";

    internal const string SummaryPath = "summary";

    [SwaggerOperation(Summary = "Lists hospitals by the contract labor share of their latest cost report (contract labor over salaries plus contract labor), optionally for a state, CBSA or provider type. Reports above the outlier threshold are listed apart (outliers=true), unranked, with a note")]
    [HttpGet(HospitalsPath)]
    public async Task<ActionResult<PaginatedResponseModel<HospitalStaffingModel>>> GetHospitals([Required, FromQuery] HospitalStaffingQueryModel query)
        => Ok(await _mediator.Send(new HospitalsStaffingDemandQuery(query)));

    [SwaggerOperation(Summary = "Lists nursing homes by the contract share of nurse staffing hours in the latest Payroll Based Journal quarter, with the four-quarter trend, turnover, staffing rating, chain and owner flags")]
    [HttpGet(NursingHomesPath)]
    public async Task<ActionResult<PaginatedResponseModel<NursingHomeStaffingModel>>> GetNursingHomes([Required, FromQuery] NursingHomeStaffingQueryModel query)
        => Ok(await _mediator.Send(new NursingHomesStaffingDemandQuery(query)));

    [SwaggerOperation(Summary = "Gets the medians and counts of the staffing page for the country, with one row per state, or for one state")]
    [HttpGet(SummaryPath)]
    public async Task<ActionResult<StaffingSummaryModel>> GetSummary([Required, FromQuery] StaffingSummaryQueryModel query)
        => Ok(await _mediator.Send(new SummaryStaffingDemandQuery(query)));
}
