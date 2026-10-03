using System.Net.Mime;
using Microsoft.AspNetCore.Mvc;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>
/// The base every controller derives from. It carries the shared attributes, the logger and the
/// mediator: an action builds the generated query or command for its service method and sends it
/// — one <c>_mediator.Send</c>, no service injected directly, no business logic, no try/catch.
/// </summary>
/// <remarks>
/// The API is open: there is no authentication and no caller identity. Every action carries
/// <see cref="HasPermissionSkipValidateAttribute"/>, the marker for a deliberately public endpoint, and the
/// abuse protection is the per-IP rate limiter plus the capped page sizes.
/// </remarks>
[ApiController]
[ApiVersion("1")]
[Consumes(MediaTypeNames.Application.Json)]
[Produces(MediaTypeNames.Application.Json)]
[ResponseCache(NoStore = true)]
public abstract class AppControllerBase(ILoggerFactory loggerFactory, IMediator mediator) : ControllerBase
{
    protected readonly ILogger _logger = loggerFactory.ThrowIfArgumentNull().CreateLogger(typeof(AppControllerBase).Name);
    protected readonly IMediator _mediator = mediator.ThrowIfArgumentNull();

    /// <summary>
    /// A 201 carrying the created resource, which is what the <c>Create</c> action-name convention
    /// in <see cref="DefaultApiResponses"/> documents.
    /// </summary>
    protected ObjectResult Created<T>(T value) => StatusCode(StatusCodes.Status201Created, value);
}
