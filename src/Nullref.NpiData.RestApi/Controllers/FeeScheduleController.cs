using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Queries;
using Swashbuckle.AspNetCore.Annotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>What Medicare's Physician Fee Schedule pays for a code, by payment locality. Allowed amounts, not charges and not what a patient owes.</summary>
[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
public class FeeScheduleController(ILoggerFactory loggerFactory, IMediator mediator) : AppControllerBase(loggerFactory, mediator)
{
    internal const string ControllerMainPath = "fee-schedule";
    internal const string CodePath = "{code:regex(^[[a-z0-9]]{{5}}$)}";
    internal const string CountyAmountsPath = CodePath + "/county-amounts";

    [SwaggerOperation(Summary = "Gets what Medicare pays for one code in every payment locality for a year (the newest loaded by default), next to the previous year")]
    [HttpGet(CodePath)]
    public async Task<ActionResult<FeeScheduleCodeModel>> GetCode([Required, FromRoute] string code, [Required, FromQuery] FeeScheduleYearQueryModel query)
        => Ok(await _mediator.Send(new CodeFeeScheduleQuery(code, query.Year)));

    [SwaggerOperation(Summary = "Lists the amount of one code in the locality of every county, for coloring a price map")]
    [HttpGet(CountyAmountsPath)]
    public async Task<ActionResult<ListItemsModel<FeeScheduleCountyAmountModel>>> GetCountyAmounts([Required, FromRoute] string code, [Required, FromQuery] FeeScheduleYearQueryModel query)
        => Ok(await _mediator.Send(new CountyAmountsFeeScheduleQuery(code, query.Year)));
}
