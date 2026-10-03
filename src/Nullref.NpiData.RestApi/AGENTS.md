# AGENTS.md

## What this is

The versioned, **open** REST API (`/api/v1`): no authentication, per-IP rate limiting, capped page sizes. Every action is one `IMediator.Send`.

Master rules: [`../AGENTS.md`](../AGENTS.md). The coding standard is `C:\code\standards.md`.

## Layout

- `Controllers/`: `ProviderController` (`GET /provider`, `GET /provider/{npi}`, `GET /provider/batch`, `POST /provider/verify`), `TaxonomyController`, `ImportRunController` (`GET`, `latest`, `{id:guid}`), `AppControllerBase`, `DefaultApiResponses`, `ValidationResponseModels`, `HasPermissionSkipValidateAttribute`.
- `ServiceInstallers/`: `MediatRInstaller`, `RateLimiterInstaller` (per-IP fixed window, `RateLimiting:PermitPerMinute`, default 120, answers 429), `SwaggerInstaller` (public, `api/swagger`).
- `Exceptions/ExceptionHandlerMiddleware`: maps 404, 409, 422, 500 only.
- `Middleware/`: `SecurityHeadersMiddleware`, `RequestScopeMiddleware` (logs client IP and trace id).
- `Startup.cs`: named CORS policy `website` from `Cors:AllowedOrigins` (GET/POST only), optional forwarded headers (`ForwardedHeaders:Enabled`), required `ConnectionStrings:Default` (startup fails without it).

## Conventions

**Deliberate deviations, do not fix back:**

- Every action is `[HasPermissionSkipValidate]`. No Nullref package defines that attribute, so it is defined locally in `Controllers/`. There is no authentication and no `[Authorize]`; there are no 401/403 documented responses and no 401 tests (anonymous-access tests instead).
- Invalid models answer **422** (not MVC's default 400): `InvalidModelStateResponseFactory` throws `RequestValidationException`, so the middleware writes the same body as service validation.
- The NPI is the public route key (`{npi:regex(^\d{{10}}$)}`), not a GUID.
- `ProviderListQueryModel` has `[Required]` on its non-nullable value types (convention test). Swagger therefore lists `addressType`, `primaryTaxonomyOnly`, `status`, `includeOtherNames`, `pageNumber`, `pageSize` as required query parameters, so the website and ApiClient must always send them. The server itself falls back to the defaults if they are missing.
- Page size is clamped by the paging model; values below 1 become 1 (not an error).

## Tests

See `RestApi.Tests` and `RestApi.ValidatorTests`.

## Known gaps / verification status

- Query timings at full scale (9.55M rows) are not measured; see the Step 11 notes in `../AGENTS.md`.
