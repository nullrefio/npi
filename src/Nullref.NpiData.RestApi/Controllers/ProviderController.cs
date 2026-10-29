using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

using Microsoft.AspNetCore.RateLimiting;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Queries;

using Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Models;

using Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Queries;

using Nullref.NpiData.RestApi.ServiceInstallers;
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

    internal const string ChangesPath = "changes";

    internal const string ChangesQueryPath = "changes/query";

    internal const string ChangesWeeklyPath = "changes/weekly";

    internal const string HistoryPath = NpiPath + "/history";
    internal const string VerifyBatchPath = "verify-batch";

    /// <summary>The file form of verify-batch: OpenAPI allows one operation per method and path, so the multipart upload has its own path beside the JSON one.</summary>
    internal const string VerifyBatchUploadPath = "verify-batch/upload";
    internal const string ExportPath = "export";

    /// <summary>The largest verify upload read: a little over the 5,000 rows the model allows.</summary>
    private const long MaxUploadBytes = 2_000_000;

    private const string CsvContentType = "text/csv";

    [SwaggerOperation(Summary = "Searches providers by name, NPI, location, specialty, license, status and dates. No criterion is required: with none, it lists every provider with the chosen status (active by default), by last name.")]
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

    [SwaggerOperation(Summary = "The change feed: every detected change to a provider's public record, oldest first. Page with nextAfterSequence, not with page numbers.")]
    [HttpGet(ChangesPath)]
    public async Task<ActionResult<ProviderChangeFeedModel>> GetChanges([Required, FromQuery] ProviderChangeFeedQueryModel query)
        => Ok(await _mediator.Send(new FeedProviderChangeQuery(query)));

    [SwaggerOperation(Summary = "Detected changes per week for the last 26 complete weeks, in three groups: registry, Medicare, and exclusions and licenses")]
    [HttpGet(ChangesWeeklyPath)]
    public async Task<ActionResult<ProviderChangeWeeklyModel>> GetChangesWeekly()
        => Ok(await _mediator.Send(new WeeklyProviderChangeQuery()));

    [SwaggerOperation(Summary = "The watch list: the changes for up to 5,000 NPIs, with the same cursor as the feed. Limited separately from normal browsing.")]
    [EnableRateLimiting(RateLimiterInstaller.BulkPolicy)]
    [HttpPost(ChangesQueryPath)]
    public async Task<ActionResult<ProviderChangeFeedModel>> ExecuteChangesQuery([Required, FromBody] ProviderChangeWatchQueryModel model)
        => Ok(await _mediator.Send(new WatchProviderChangeQuery(model)));

    [SwaggerOperation(Summary = "One provider's change history, newest first")]
    [HttpGet(HistoryPath)]
    public async Task<ActionResult<PaginatedResponseModel<ProviderChangeModel>>> GetHistory([Required, FromRoute] string npi, [Required, FromQuery] ProviderChangeHistoryQueryModel query)
        => Ok(await _mediator.Send(new HistoryProviderChangeQuery(npi, query)));

    [SwaggerOperation(Summary = "Bulk verify: up to 5,000 rows of NPI (with optional last name and license) as JSON, answered with one CSV row each. Off unless the operator has released it (404 until then). Nothing is stored. Limited separately from normal browsing.")]
    [EnableRateLimiting(RateLimiterInstaller.BulkPolicy)]
    [Consumes("application/json")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, CsvContentType)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [HttpPost(VerifyBatchPath)]
    public async Task<ActionResult<ProviderBulkCsvModel>> ExecuteVerifyBatch([Required, FromBody] ProviderVerifyBatchModel model)
        => CsvFile(await _mediator.Send(new VerifyBatchProviderBulkQuery(model)));

    [SwaggerOperation(Summary = "Bulk verify with an uploaded CSV file (an npi column, optionally last_name, license_state, license_number; or one NPI per line). Same answer and limits as the JSON form (POST verify-batch).")]
    [EnableRateLimiting(RateLimiterInstaller.BulkPolicy)]
    [RequestSizeLimit(MaxUploadBytes)]
    [Consumes("multipart/form-data")]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, CsvContentType)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [HttpPost(VerifyBatchUploadPath)]
    public async Task<ActionResult<ProviderBulkCsvModel>> UploadVerifyBatch([Required, FromForm] ProviderBulkUploadModel model)
    {
        using var reader = new StreamReader(model.File.OpenReadStream(), System.Text.Encoding.UTF8);
        var csv = await reader.ReadToEndAsync();
        return CsvFile(await _mediator.Send(new VerifyBatchCsvProviderBulkQuery(new ProviderVerifyBatchCsvModel { Csv = csv })));
    }

    [SwaggerOperation(Summary = "Exports the first 10,000 rows of a search (same query as the search) as CSV. The headers X-Export-Total and X-Export-Truncated say how many rows the search matched and whether the file is cut short. Limited separately from normal browsing.")]
    [EnableRateLimiting(RateLimiterInstaller.BulkPolicy)]
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK, CsvContentType)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(UnprocessableEntityResponseModel), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ValidationResponseModel), StatusCodes.Status429TooManyRequests)]
    [ProducesDefaultResponseType(typeof(ValidationResponseModel))]
    [HttpGet(ExportPath)]
    public async Task<ActionResult> GetFileExport([Required, FromQuery] ProviderListQueryModel query)
        => CsvFile(await _mediator.Send(new ExportProviderBulkQuery(query))).Result!;

    private ActionResult<ProviderBulkCsvModel> CsvFile(ProviderBulkCsvModel csv)
    {
        Response.Headers["X-Export-Total"] = csv.TotalMatches.ToString(System.Globalization.CultureInfo.InvariantCulture);
        Response.Headers["X-Export-Truncated"] = csv.Truncated ? "true" : "false";
        Response.Headers["Access-Control-Expose-Headers"] = "X-Export-Total, X-Export-Truncated, Content-Disposition";
        return File(csv.Content, CsvContentType, csv.FileName);
    }
}
