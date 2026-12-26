# Nullref.NpiData.ApiClient

Generated .NET client for the open NPI registry lookup API (`Nullref.NpiData.RestApi`). The API needs no token.

```csharp
var npi = new NpiDataClient("https://npi.example.com");          // host only; paths already include /api/v1
var provider = await npi.Provider.ProviderGetAsync("1508836339"); // by NPI
var ok = await npi.Provider.VerifyAsync(new ProviderVerifyModel { Npi = "1508836339", LastName = "Smith" });
var latest = await npi.ImportRun.LatestAsync();                   // data currency
```

`npi.Facility` has `FacilityGetAsync(ccn)` and the facility search. **Adding a search filter changes the parameter list (W5 added `medicareEnrollmentPending` after `medicareOptedOut`) of the generated `ProviderGetAsync(...)` search overload** (NSwag emits every query parameter positionally), so call it with named arguments; the method names themselves stay stable.

With dependency injection: `services.AddNpiDataClient(o => o.BaseUrl = "https://npi.example.com");`, then inject `NpiDataClient`.

## Errors

A non-success response throws `ApiException` (an unknown NPI is 404). A failed validation is 422, for example a license number without its state
and a page beyond 10,000 results. The API rate-limits per IP (default 120 requests per minute) and answers 429.

## Regenerating

`model.g.cs` is generated, never edited. Run `Nullref.NpiData.RestApi.Tests` in Debug (`ApiSpecTest`): it rewrites
`Nullref.NpiData.Website/openapi.json` and this project's `model.g.cs`. Commit both. Building this project packs it to
`C:\code\nullref-nuget` with a `yyyy.MMdd.HHmm` version.
