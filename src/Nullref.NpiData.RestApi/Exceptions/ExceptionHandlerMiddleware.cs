using System.Diagnostics;
using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Nullref.Common.Logging;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.Infrastructure.Geolocation;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Exceptions;

/// <summary>
/// Custom exception handling middleware that is responsible for catching specific exceptions and handling
/// them by transforming the HTTP response. Exception types not caught here will be picked up by the default
/// exception handler and converted to an HTTP 500 internal server error.
/// </summary>
public sealed class ExceptionHandlerMiddleware : LoggerContainer
{
    private readonly RequestDelegate _next;
    private readonly IDictionary<int, ClientErrorData> _clientErrorMapping;

    public ExceptionHandlerMiddleware(RequestDelegate next, ILoggerFactory loggerFactory, IOptions<ApiBehaviorOptions> options)
        : base(loggerFactory)
    {
        _next = next;
        ArgumentNullException.ThrowIfNull(options.Value.ClientErrorMapping);
        _clientErrorMapping = options.Value.ClientErrorMapping;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (EntityNotFoundException e)
        {
            await ProcessException(context, e);
        }
        catch (EntityInUseException e)
        {
            await ProcessException(context, e);
        }
        catch (EntityExistsException e)
        {
            await ProcessException(context, new EntityInUseException(e.Message));
        }
        catch (RequestValidationException e)
        {
            await ProcessException(context, e);
        }
        catch (GeolocationUnavailableException e)
        {
            await ProcessException(context, e);
        }
        catch (Exception e) when (e is ArgumentException or SystemException)
        {
            await ProcessException(context, e, HttpStatusCode.InternalServerError);
        }
        catch (Exception e)
        {
            _logger.LogError(e, "Unhandled {ExceptionType}", e.GetType().Name);
            throw;
        }
    }

    private Task ProcessException(HttpContext context, EntityNotFoundException exception)
        => ProcessException(context, exception, HttpStatusCode.NotFound);

    private Task ProcessException(HttpContext context, EntityInUseException exception)
    {
        _logger.LogDebug(exception, "Handled {ExceptionType}", exception.GetType().Name);
        context.Response.StatusCode = (int)HttpStatusCode.Conflict;
        return WriteJsonResponse(context, new ErrorMessageResponseModel
        {
            Title = _clientErrorMapping[context.Response.StatusCode]?.Title,
            Type = _clientErrorMapping[context.Response.StatusCode]?.Link,
            Status = context.Response.StatusCode,
            TraceId = Activity.Current?.Id ?? context.TraceIdentifier,
            ErrorMessage = exception.Message
        });
    }

    private Task ProcessException(HttpContext context, GeolocationUnavailableException exception)
    {
        _logger.LogWarning(exception, "Handled {ExceptionType}", exception.GetType().Name);
        context.Response.StatusCode = (int)HttpStatusCode.ServiceUnavailable;
        context.Response.Headers.RetryAfter = "60";
        return WriteJsonResponse(context, new ErrorMessageResponseModel
        {
            Title = "Service Unavailable",
            Type = "https://tools.ietf.org/html/rfc9110#section-15.6.4",
            Status = context.Response.StatusCode,
            TraceId = Activity.Current?.Id ?? context.TraceIdentifier,
            ErrorMessage = exception.Message,
        });
    }

    private Task ProcessException(HttpContext context, RequestValidationException exception)
    {
        _logger.LogDebug(exception, "Handled {ExceptionType}", exception.GetType().Name);
        context.Response.StatusCode = (int)HttpStatusCode.UnprocessableEntity;
        return WriteJsonResponse(context, new UnprocessableEntityResponseModel
        {
            Title = _clientErrorMapping[context.Response.StatusCode]?.Title,
            Type = _clientErrorMapping[context.Response.StatusCode]?.Link,
            Status = context.Response.StatusCode,
            TraceId = Activity.Current?.Id ?? context.TraceIdentifier,
            Errors = exception.Errors,
        });
    }

    private Task ProcessException(HttpContext context, Exception exception, HttpStatusCode statusCode)
    {
        if (statusCode == HttpStatusCode.InternalServerError)
            _logger.LogError(exception, "Unhandled {ExceptionType}", exception.GetType().Name);
        else
            _logger.LogDebug(exception, "Handled {ExceptionType}", exception.GetType().Name);
        if (!context.Response.HasStarted)
        {
            context.Response.StatusCode = (int)statusCode;
        }
        return WriteJsonResponse(context, new ValidationResponseModel
        {
            Title = _clientErrorMapping[context.Response.StatusCode]?.Title,
            Type = _clientErrorMapping[context.Response.StatusCode]?.Link,
            Status = context.Response.StatusCode,
            TraceId = Activity.Current?.Id ?? context.TraceIdentifier,
        });
    }

    // Error bodies use the same camelCase as every success body (and as the published OpenAPI schemas),
    // so the generated clients can deserialise them. Field names in `errors` are camelCased too.
    private static readonly JsonSerializerOptions ResponseJsonOptions = new(JsonSerializerDefaults.Web)
    {
        DictionaryKeyPolicy = JsonNamingPolicy.CamelCase,
    };

    private static Task WriteJsonResponse<TResponseBody>(HttpContext context, TResponseBody body)
    {
        var json = JsonSerializer.Serialize(body, ResponseJsonOptions);
        context.Response.ContentType = MediaTypeNames.Application.Json;
        if (!context.Response.HasStarted)
        {
            return context.Response.WriteAsync(json);
        }
        else
        {
            context.Response.Body = new MemoryStream(Encoding.UTF8.GetBytes(json));
            return Task.CompletedTask;
        }
    }
}

public static class ExceptionHandlerMiddlewareExtensions
{
    public static void ConfigureExceptionHandler(this IApplicationBuilder app) => app.UseMiddleware<ExceptionHandlerMiddleware>();
}
