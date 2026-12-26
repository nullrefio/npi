namespace Nullref.NpiData.RestApi.Middleware;

/// <summary>
/// There is no caller identity, so this only gives every log line of a request the client IP and trace id
/// (the successor of the reference project's <c>UserContextMiddleware</c>, which also carried the user id).
/// </summary>
public sealed class RequestScopeMiddleware(RequestDelegate next, ILogger<RequestScopeMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        using (logger.BeginScope(new Dictionary<string, object>
        {
            ["ClientIp"] = context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            ["RequestTraceId"] = context.TraceIdentifier,
        }))
        {
            await next(context);
        }
    }
}

public static class RequestScopeMiddlewareExtensions
{
    public static IApplicationBuilder UseRequestScope(this IApplicationBuilder app) => app.UseMiddleware<RequestScopeMiddleware>();
}
