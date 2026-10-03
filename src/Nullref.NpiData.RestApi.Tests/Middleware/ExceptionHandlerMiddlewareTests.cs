using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.RestApi.Exceptions;

namespace Nullref.NpiData.RestApi.Tests.Middleware;

/// <summary>
/// Unit tests for <see cref="ExceptionHandlerMiddleware"/>, the one place the service layer's exceptions become
/// status codes. This API has no 401/403/423: those mappings were removed with authentication, so a test pins that
/// the removed types are no longer special.
/// </summary>
public class ExceptionHandlerMiddlewareTests
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    private sealed record ErrorBody(string? Title, int Status, string? Type, string? TraceId, string? ErrorMessage);

    private static IOptions<ApiBehaviorOptions> MvcApiBehaviorOptions()
        => new ServiceCollection()
            .AddLogging()
            .AddControllers()
            .Services
            .BuildServiceProvider()
            .GetRequiredService<IOptions<ApiBehaviorOptions>>();

    private static async Task<(HttpContext Context, string Body)> Invoke(Exception exception)
    {
        var middleware = new ExceptionHandlerMiddleware(_ => throw exception, NullLoggerFactory.Instance, MvcApiBehaviorOptions());

        var context = new DefaultHttpContext();
        context.Response.Body = new MemoryStream();

        await middleware.InvokeAsync(context);

        context.Response.Body.Position = 0;
        var body = await new StreamReader(context.Response.Body).ReadToEndAsync();
        return (context, body);
    }

    public static TheoryData<Exception, HttpStatusCode> MappedExceptions => new()
    {
        { new EntityNotFoundException("Provider"), HttpStatusCode.NotFound },
        { new EntityInUseException("in use"), HttpStatusCode.Conflict },
        { new EntityExistsException("exists"), HttpStatusCode.Conflict },
        { new RequestValidationException("Field", "bad"), HttpStatusCode.UnprocessableEntity },
        { new ArgumentException("bad argument"), HttpStatusCode.InternalServerError },
        { new InvalidOperationException("broken"), HttpStatusCode.InternalServerError },
    };

    [Theory]
    [MemberData(nameof(MappedExceptions))]
    public async Task InvokeAsync_HandledException_WritesMappedStatusAsJson(Exception exception, HttpStatusCode expected)
    {
        var (context, body) = await Invoke(exception);

        Assert.Equal((int)expected, context.Response.StatusCode);
        Assert.StartsWith("application/json", context.Response.ContentType);
        var parsed = JsonSerializer.Deserialize<ErrorBody>(body, JsonOptions);
        Assert.NotNull(parsed);
        Assert.Equal((int)expected, parsed!.Status);
        Assert.False(string.IsNullOrEmpty(parsed.TraceId));
    }

    [Fact]
    public async Task InvokeAsync_EntityExistsException_SurfacesItsMessage()
    {
        var (_, body) = await Invoke(new EntityExistsException("It already exists."));

        var parsed = JsonSerializer.Deserialize<ErrorBody>(body, JsonOptions);
        Assert.Contains("It already exists.", parsed!.ErrorMessage);
    }

    [Fact]
    public async Task InvokeAsync_RequestValidationException_WritesFieldErrors()
    {
        var (_, body) = await Invoke(new RequestValidationException("Search", "Enter a name, NPI, location or specialty to search."));

        using var document = JsonDocument.Parse(body);
        var errors = document.RootElement.EnumerateObject().Single(x => string.Equals(x.Name, "errors", StringComparison.OrdinalIgnoreCase)).Value;
        Assert.Contains("Enter a name, NPI, location or specialty to search.", errors.GetRawText());
        Assert.Contains("Search", errors.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task InvokeAsync_UnauthorizedAccessException_IsNoLongerSpecialAndBecomesA500()
    {
        var (context, _) = await Invoke(new UnauthorizedAccessException("no"));

        Assert.Equal((int)HttpStatusCode.InternalServerError, context.Response.StatusCode);
    }

    [Fact]
    public async Task InvokeAsync_UnhandledException_IsRethrown()
    {
        var middleware = new ExceptionHandlerMiddleware(_ => throw new CustomUnmappedException(), NullLoggerFactory.Instance, MvcApiBehaviorOptions());

        await Assert.ThrowsAsync<CustomUnmappedException>(() => middleware.InvokeAsync(new DefaultHttpContext()));
    }

    [Fact]
    public async Task InvokeAsync_NoException_LeavesResponseUntouched()
    {
        var middleware = new ExceptionHandlerMiddleware(
            context => { context.Response.StatusCode = StatusCodes.Status204NoContent; return Task.CompletedTask; },
            NullLoggerFactory.Instance,
            MvcApiBehaviorOptions());
        var context = new DefaultHttpContext();

        await middleware.InvokeAsync(context);

        Assert.Equal(StatusCodes.Status204NoContent, context.Response.StatusCode);
        Assert.Null(context.Response.ContentType);
    }

    private sealed class CustomUnmappedException : Exception;
}
