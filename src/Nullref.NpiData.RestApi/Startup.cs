using System.Reflection;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using Nullref.Common.Caching;
using Nullref.Common.DependencyInjection;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.Infrastructure;
using Nullref.NpiData.RestApi.Controllers;
using Nullref.NpiData.RestApi.Exceptions;
using Nullref.NpiData.RestApi.Middleware;
using Nullref.NpiData.RestApi.ServiceInstallers;
using Serilog;

[assembly: ApiConventionType(typeof(DefaultApiResponses))]

namespace Nullref.NpiData.RestApi;

/// <summary>
/// Host wiring for the open NPI API: no authentication (decision D1), a per-IP rate limiter, a CORS policy for the
/// website, and Swagger served in every environment because the API is public. The host never migrates or seeds.
/// </summary>
public sealed class Startup
{
    internal const string CorsPolicyName = "website";

    private readonly IWebHostEnvironment _environment;

    public Startup(IConfiguration configuration, IWebHostEnvironment environment)
    {
        Configuration = configuration;
        _environment = environment;
    }

    private IConfiguration Configuration { get; }

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(x =>
            {
                x.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                x.JsonSerializerOptions.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
            })
            .AddMvcOptions(x =>
            {
                // [FromQuery] LocalDate ranges (enumeration and last-update dates) are plain query strings.
                x.ModelBinderProviders.Insert(0, new NodaTimeModelBinderProvider());
            })
            .ConfigureApiBehaviorOptions(options =>
            {
                // An invalid request model is a 422 with the field errors (standard section 17), the same shape the
                // service layer's Validate() produces, so the website can show each error next to its field. Throwing
                // lets ExceptionHandlerMiddleware write it; the default would answer 400 with ProblemDetails.
                options.InvalidModelStateResponseFactory = context => throw new RequestValidationException(
                    context.ModelState
                        .Where(x => x.Value is { Errors.Count: > 0 })
                        .ToDictionary(
                            x => x.Key,
                            x => x.Value!.Errors
                                .Select(e => new FieldErrorModel { Message = string.IsNullOrWhiteSpace(e.ErrorMessage) ? "The value is invalid." : e.ErrorMessage })
                                .ToList()
                                .AsEnumerable()));
            });

        // The website origin(s). Nothing is allowed when none are configured: in production the site is served
        // from the same host, so /api is same-origin and no CORS is needed.
        var origins = Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        services.AddCors(options =>
        {
            options.AddPolicy(CorsPolicyName, policy =>
            {
                if (origins.Length > 0)
                    policy.WithOrigins(origins);
                policy.WithMethods("GET", "POST").AllowAnyHeader();
            });
        });

        // Honour X-Forwarded-For only when asked to: trusted blindly it would let a caller pick their own
        // rate-limit partition.
        if (Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
        {
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.KnownNetworks.Clear();
                options.KnownProxies.Clear();
            });
        }

        // The importer is the only writer; the API reads. A missing connection string fails at startup, by name.
        var connectionString = Configuration.GetRequiredValue("ConnectionStrings:Default");
        services.AddScoped<IContextStartup>(_ => new ContextStartup("api"));
        services.AddDbContext<DataContext>((sp, options) =>
            options.UseNpiDataNpgsql(connectionString, sp.GetRequiredService<ILoggerFactory>()));

        services.AddScoped<ICacheProvider, MemoryCacheProvider>();
        services.AddSingleton<IDateService, DateService>();

        // One context per request under both of its shapes (see the reference project for why it is registered this way).
        services.AddScoped<UserContextModel>();
        services.AddScoped<IUserContextService>(sp => sp.GetRequiredService<UserContextModel>());

        // Attribute discovery (services, installers, MediatR handlers) only sees the assemblies named here.
        services.InstallServicesAllAssemblies(Configuration, Assembly.GetExecutingAssembly()
            .ToAssemblies()
            .Include<ProviderService>()
            .Include<ServiceInstallerBase>());
    }

    public void Configure(WebApplication app)
    {
        if (Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
            app.UseForwardedHeaders();

        // The request log carries the client IP (abuse handling, 30-day retention); the query string is never logged, so a
        // pasted list of NPIs cannot reach a log through the URL.
        app.UseSerilogRequestLogging(options => options.EnrichDiagnosticContext = (diagnosticContext, httpContext) =>
            diagnosticContext.Set("ClientIp", httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"));

        // Registered before ConfigureExceptionHandler: the developer exception page must not swallow the
        // exceptions the handler maps to 404/422.
        if (_environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseHsts();
        }

        // The API is public, so its documentation is too, in every environment.
        app.UseSwagger(c => c.RouteTemplate = "api/swagger/{documentName}/swagger.json");
        app.UseSwaggerUI(c =>
        {
            c.RoutePrefix = "api/swagger";
            c.SwaggerEndpoint("v1/swagger.json", "NPI Registry Lookup API");
            // The same "Built by Nullref.io" link the website footer has, opening in a new tab.
            c.HeadContent = SwaggerPageBranding.HeadContent;
        });

        app.ConfigureExceptionHandler();

        app.UseSecurityHeaders();

        app.UseCors(CorsPolicyName);

        app.UseRateLimiter();

        app.UseRequestScope();

        app.MapControllers();
    }
}
