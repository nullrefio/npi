using System.Linq.Expressions;
using NodaTime;
using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Feature.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;
using Nullref.NpiData.Infrastructure;
using Nullref.NpiData.Infrastructure.Geolocation;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;

public interface IProviderService
{
    /// <summary>The multi-dimensional provider search.</summary>
    [QueryMethod]
    Task<PaginatedResponseModel<ProviderListModel>> Get(ProviderListQueryModel query);

    /// <summary>One provider by NPI, with every stored field.</summary>
    [QueryMethod("Find")]
    Task<ProviderModel> Get(string npi);

    /// <summary>Several providers by NPI in one query. NPIs that are not found are simply absent.</summary>
    [QueryMethod("FindMany")]
    Task<ListItemsModel<ProviderModel>> Get(ProviderBatchQueryModel query);

    /// <summary>True when the NPI belongs to an active provider with that last name.</summary>
    [QueryMethod("Verify")]
    Task<ProviderVerifyResultModel> Verify(ProviderVerifyModel model);

    /// <summary>
    /// The first <paramref name="maxRows"/> rows of a search in the search's own order, in one query (the export). Paging in the query is ignored.
    /// Not a request of its own: <see cref="IProviderBulkService"/> is the one caller.
    /// </summary>
    Task<ProviderExportRows> Export(ProviderListQueryModel query, int maxRows);
}

/// <summary>The rows of an export and how many providers the search matches in all (the row count when it matches no more than the cap).</summary>
public sealed record ProviderExportRows(IReadOnlyList<ProviderListModel> Items, long TotalMatches);

/// <summary>
/// Reads the provider registry. Everything is a query: the data only changes through the importer.
/// </summary>
/// <remarks>
/// <para>
/// <b>Search shape.</b> <see cref="ProviderBaseQuery"/> ANDs every supplied dimension into one SQL statement.
/// Child-table filters (taxonomy, license) are <c>EXISTS</c> subqueries, never joins, so a provider with 15
/// taxonomy slots is still one row. Text filters go through <see cref="DbExtensions.WhereContainsCi{T}"/> /
/// <see cref="DbExtensions.WhereStartsWithCi{T}"/>, which re-collate to <c>C</c> for <c>ILIKE</c> so the
/// trigram indexes apply (see <c>DataStorage/AGENTS.md</c>).
/// </para>
/// <para>
/// <b>Free text.</b> Exactly 10 digits is an NPI lookup. Anything else is split into words (at most
/// <see cref="ProviderListQueryModel.MaxSearchTokens"/>) and every word must appear in the first name, last name
/// or organization name (and the other names when asked), so "john smith" and "smith, john" both work.
/// </para>
/// </remarks>
[ScopedLifetime]
public class ProviderService : ServiceBase, IProviderService
{
    private readonly ITaxonomyService _taxonomyService;
    private readonly IZipGeolocationService _geolocation;
    private readonly IAreaService _areaService;
    private readonly IFeeScheduleService _feeScheduleService;
    private readonly FeatureSettings _features;

    public ProviderService(IServiceConfiguration serviceConfiguration, ITaxonomyService taxonomyService, IZipGeolocationService geolocation, IAreaService areaService, IFeeScheduleService feeScheduleService, FeatureSettings features)
        : base(serviceConfiguration)
    {
        _features = features.ThrowIfArgumentNull();
        _taxonomyService = taxonomyService;
        _geolocation = geolocation;
        _areaService = areaService;
        _feeScheduleService = feeScheduleService;
    }

    /// <summary>The largest exact total a search reports. A search with more matches reports <c>CountCap + 1</c>, meaning "more than <c>CountCap</c>".</summary>
    public const int CountCap = 10_000;

    public async Task<PaginatedResponseModel<ProviderListModel>> Get(ProviderListQueryModel query)
    {
        query.Validate();
        var near = string.IsNullOrWhiteSpace(query.NearPostalCode) ? null : await ResolveNear(query);
        var lambda = await ProviderBaseQuery(query);
        if (near is not null)
        {
            lambda = lambda.Where(NearPredicate(near.Zips.Keys.ToList(), query.IncludeSecondaryLocations));
        }

        // The total is capped: counting every match of a broad specialty or ZIP list over 9.5M providers timed out. The count stops at
        // CountCap + 1 rows, so a total above CountCap means "more than CountCap" (the screen shows "10,000+"). Deep paging is bounded to the same size.
        var cappedCount = await lambda.Take(CountCap + 1).CountAsync();
        var cacher = new CountCacheHandler { TryGetCount = _ => cappedCount, SetCount = (_, _) => { } };
        var names = await _taxonomyService.GetDisplayNames();

        var mapper = lambda
            .WithProviderListIncludes()
            .Mapper(query, x => x.ToListModel(names));
        if (near is not null && SortsByDistance(query.Order, out var ascending))
        {
            mapper.ApplyQuery(OrderByDistance(mapper.AsQueryable(), near, ascending, query.IncludeSecondaryLocations));
            mapper.HasAppliedSort = true;
            query.Order = "DistanceMiles," + (ascending ? "Asc" : "Desc");
        }
        else if (UsesLastNamePrefixOrder(query, near))
        {
            mapper.ApplyQuery(OrderByLastNamePrefix(mapper.AsQueryable()));
            mapper.HasAppliedSort = true;
            query.Order = "LastName,Asc";
        }
        else
        {
            mapper.ApplySort();
        }

        var page = await mapper.ToPagedModel(cacher);
        await FillLocations(page.Items, query, near);

        await MarkExcluded(page.Items);
        await FillBillingClinicianCounts(page.Items);
        await ApplySuppressions(page.Items, x => x.Npi, (x, flags) => x.ApplySuppression(flags));
        return page;
    }

    public async Task<ProviderExportRows> Export(ProviderListQueryModel query, int maxRows)
    {
        // Paging belongs to the screen, not to an export: validate the filters as a first page, then take the rows in one ordered query.
        query.PageNumber = 1;
        query.PageSize = ProviderListQueryModel.DefaultPageSize;
        query.Validate();
        var near = string.IsNullOrWhiteSpace(query.NearPostalCode) ? null : await ResolveNear(query);
        var lambda = await ProviderBaseQuery(query);
        if (near is not null)
        {
            lambda = lambda.Where(NearPredicate(near.Zips.Keys.ToList(), query.IncludeSecondaryLocations));
        }

        var names = await _taxonomyService.GetDisplayNames();
        var mapper = lambda.WithProviderListIncludes().Mapper(query, x => x.ToListModel(names));
        if (near is not null && SortsByDistance(query.Order, out var ascending))
        {
            mapper.ApplyQuery(OrderByDistance(mapper.AsQueryable(), near, ascending, query.IncludeSecondaryLocations));
        }
        else
        {
            mapper.ApplySort();
        }

        // One more row than the cap says whether the search has more; the count is only paid for when it does.
        var rows = await mapper.AsQueryable().Take(maxRows + 1).ToListAsync();
        var hasMore = rows.Count > maxRows;
        var items = rows.Take(maxRows).Select(x => x.ToListModel(names)).ToList();
        await FillLocations(items, query, near);

        await MarkExcluded(items);
        await ApplySuppressions(items, x => x.Npi, (x, flags) => x.ApplySuppression(flags));
        return new ProviderExportRows(items, hasMore ? await lambda.Take(CountCap + 1).CountAsync() : items.Count);
    }

    // ---- distance search (plan E6.2) ----

    /// <summary>The ZIP codes within the radius and their distance in miles, plus the center the sort orders by.</summary>
    private sealed record NearArea(double Latitude, double Longitude, Dictionary<string, double> Zips);

    /// <summary>Mean earth radius in miles.</summary>
    private const double EarthRadiusMiles = 3958.8;

    private const double MilesPerDegreeLatitude = 69.0;

    /// <summary>
    /// Resolves the center of a distance search, then finds the ZIP codes inside the radius: a bounding box on the btree indexes of
    /// <c>zip_geo(latitude)</c> and <c>(longitude)</c>, then the haversine distance on the few hundred rows it returns. The provider
    /// query is then an index lookup on the practice ZIP, never a distance calculation per provider.
    /// </summary>
    private async Task<NearArea> ResolveNear(ProviderListQueryModel query)
    {
        var centerZip = new string(query.NearPostalCode!.Where(char.IsAsciiDigit).ToArray())[..5];
        var radius = query.RadiusMiles ?? ProviderListQueryModel.DefaultRadiusMiles;
        var (lat, lng) = await ResolveCenter(centerZip);

        var dLat = radius / MilesPerDegreeLatitude;
        var cosLat = Math.Cos(lat * Math.PI / 180);
        var dLng = cosLat < 0.01 ? 180 : radius / (MilesPerDegreeLatitude * cosLat);
        double minLat = lat - dLat, maxLat = lat + dLat, minLng = lng - dLng, maxLng = lng + dLng;

        var candidates = await _context.ZipGeo.AsNoTracking()
            .Where(z => z.IsResolved && z.Latitude >= minLat && z.Latitude <= maxLat && z.Longitude >= minLng && z.Longitude <= maxLng)
            .Select(z => new { z.Zip5, z.Latitude, z.Longitude })
            .ToListAsync();

        var zips = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var c in candidates)
        {
            var miles = HaversineMiles(lat, lng, c.Latitude!.Value, c.Longitude!.Value);
            if (miles <= radius)
            {
                zips[c.Zip5] = miles;
            }
        }

        zips[centerZip] = 0;
        return new NearArea(lat, lng, zips);
    }

    /// <summary>
    /// The coordinates of the ZIP the search starts from. A ZIP the importer has not seen is resolved through the gateway once and cached (an
    /// unknown one too, so it is not asked again for 90 days). 422 for a ZIP the gateway does not know; 503 when it cannot answer.
    /// </summary>
    private async Task<(double Latitude, double Longitude)> ResolveCenter(string zip5)
    {
        var cached = await _context.ZipGeo.AsNoTracking().FirstOrDefaultAsync(z => z.Zip5 == zip5);
        if (cached is { IsResolved: true, Latitude: { } cLat, Longitude: { } cLng })
        {
            return (cLat, cLng);
        }

        const string unknown = "The ZIP code is not known to the location service, so a distance search cannot start from it.";
        if (cached is not null && cached.ResolvedTimestamp > DateTime.UtcNow.AddDays(-90))
        {
            throw new RequestValidationException(nameof(ProviderListQueryModel.NearPostalCode), unknown);
        }

        var result = (await _geolocation.Resolve([zip5])).Single();
        if (result.Outcome == ZipLookupOutcome.Unavailable)
        {
            throw new GeolocationUnavailableException("The location service is not available right now, so a distance search cannot be run. Try again later, or search by state, city or ZIP code.");
        }

        var resolved = result.Outcome == ZipLookupOutcome.Resolved;
        try
        {
            var row = cached is null ? new DbEntity.ZipGeo { Zip5 = zip5 } : await _context.ZipGeo.FirstAsync(z => z.Zip5 == zip5);
            row.IsResolved = resolved;
            row.Latitude = resolved ? result.Latitude : null;
            row.Longitude = resolved ? result.Longitude : null;
            row.StateCode = resolved && result.StateCode is { Length: 2 } state ? state.ToUpperInvariant() : null;
            row.ResolvedTimestamp = DateTime.UtcNow;
            if (cached is null)
            {
                _context.ZipGeo.Add(row);
            }

            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Another request cached the same ZIP first, or the database is read-only for the API: the answer is still good for this search.
        }
        finally
        {
            _context.ChangeTracker.Clear();
        }

        if (!resolved)
        {
            throw new RequestValidationException(nameof(ProviderListQueryModel.NearPostalCode), unknown);
        }

        return (result.Latitude!.Value, result.Longitude!.Value);
    }

    /// <summary>
    /// True for a last-name prefix search in the default order. The default order (<c>last_name</c> in <c>ci_collation</c>, then NPI) cannot be read
    /// from the prefix index, so with a LIMIT the planner walks the (last_name, first_name) index from "A" and filters, which took tens of seconds
    /// for a common name late in the alphabet. <see cref="OrderByLastNamePrefix"/> orders by the expression the prefix filter and
    /// <c>ix_provider_last_name_lc_npi</c> use, so one range scan returns the rows already sorted and stops after the page.
    /// Not used with other-name matching (an OR over two columns), a distance search, an explicit other sort, or the in-memory test provider.
    /// </summary>
    private bool UsesLastNamePrefixOrder(ProviderListQueryModel query, NearArea? near)
    {
        if (near is not null || query.IncludeOtherNames || string.IsNullOrWhiteSpace(query.LastName) || !_context.Database.IsRelational())
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(query.Order))
        {
            return true;
        }

        var parts = query.Order.Split(',', StringSplitOptions.TrimEntries);
        return parts[0].Equals("LastName", StringComparison.OrdinalIgnoreCase)
            && (parts.Length < 2 || parts[1].Equals("asc", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary><c>ORDER BY lower(last_name COLLATE "C"), npi</c>: the order of <c>ix_provider_last_name_lc_npi</c>. NPI keeps paging stable.</summary>
    private static IQueryable<DbEntity.Provider> OrderByLastNamePrefix(IQueryable<DbEntity.Provider> source)
        => source.OrderBy(x => EF.Functions.Collate(x.LastName!, "C").ToLower()).ThenBy(x => x.Npi);

    /// <summary>True when the list is to be ordered by distance: nothing asked for (the default of a distance search) or <c>DistanceMiles</c>.</summary>
    private static bool SortsByDistance(string? order, out bool ascending)
    {
        ascending = true;
        if (string.IsNullOrWhiteSpace(order))
        {
            return true;
        }

        var parts = order.Split(',', StringSplitOptions.TrimEntries);
        if (!parts[0].Equals("DistanceMiles", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        ascending = parts.Length < 2 || !parts[1].Equals("desc", StringComparison.OrdinalIgnoreCase);
        return true;
    }

    /// <summary>
    /// Orders by the haversine distance to the practice ZIP's coordinates (a correlated lookup on the unique <c>zip_geo(zip5)</c> index), then
    /// last name and NPI so paging is stable. Written with <c>Math</c> calls the PostgreSQL provider translates to <c>sin</c>, <c>cos</c>,
    /// <c>asin</c>, <c>sqrt</c> and <c>least</c>.
    /// </summary>
    private IQueryable<DbEntity.Provider> OrderByDistance(IQueryable<DbEntity.Provider> source, NearArea near, bool ascending, bool includeSecondary)
    {
        const double rad = Math.PI / 180;
        double lat = near.Latitude, lng = near.Longitude, cosLat = Math.Cos(lat * rad);
        var zipGeo = _context.ZipGeo;

        // Nullable in the secondary case, so a ZIP with no coordinates is "unknown" (ignored by the minimum) and not "0 miles".
        Expression<Func<DbEntity.Provider, double>> distance;
        if (includeSecondary)
        {
            // Nearest of the practice address and the secondary locations.
            distance = x => Math.Min(
                zipGeo.Where(z => z.Zip5 == x.PracticePostalCode5).Select(z => (double?)(2 * EarthRadiusMiles * Math.Asin(Math.Min(1.0,
                    Math.Sqrt(
                        Math.Sin((z.Latitude!.Value - lat) * rad / 2) * Math.Sin((z.Latitude!.Value - lat) * rad / 2)
                        + cosLat * Math.Cos(z.Latitude!.Value * rad) * Math.Sin((z.Longitude!.Value - lng) * rad / 2) * Math.Sin((z.Longitude!.Value - lng) * rad / 2)))))).FirstOrDefault() ?? 1e9,
                x.PracticeLocationList.Select(l => zipGeo.Where(z => z.Zip5 == l.PostalCode5).Select(z => (double?)(2 * EarthRadiusMiles * Math.Asin(Math.Min(1.0,
                    Math.Sqrt(
                        Math.Sin((z.Latitude!.Value - lat) * rad / 2) * Math.Sin((z.Latitude!.Value - lat) * rad / 2)
                        + cosLat * Math.Cos(z.Latitude!.Value * rad) * Math.Sin((z.Longitude!.Value - lng) * rad / 2) * Math.Sin((z.Longitude!.Value - lng) * rad / 2)))))).FirstOrDefault()).Min() ?? 1e9);
        }
        else
        {
            distance = x => zipGeo
                .Where(z => z.Zip5 == x.PracticePostalCode5)
                .Select(z => 2 * EarthRadiusMiles * Math.Asin(Math.Min(1.0,
                    Math.Sqrt(
                        Math.Sin((z.Latitude!.Value - lat) * rad / 2) * Math.Sin((z.Latitude!.Value - lat) * rad / 2)
                        + cosLat * Math.Cos(z.Latitude!.Value * rad) * Math.Sin((z.Longitude!.Value - lng) * rad / 2) * Math.Sin((z.Longitude!.Value - lng) * rad / 2)))))
                .FirstOrDefault();
        }

        var ordered = ascending ? source.OrderBy(distance) : source.OrderByDescending(distance);
        return ordered.ThenBy(x => x.LastName).ThenBy(x => x.Npi);
    }

    /// <summary>The providers with the main practice address, or (when asked) any secondary location, in one of the ZIP codes.</summary>
    private static Expression<Func<DbEntity.Provider, bool>> NearPredicate(List<string> zips, bool includeSecondary)
        => includeSecondary
            ? x => (x.PracticePostalCode5 != null && zips.Contains(x.PracticePostalCode5))
                || x.PracticeLocationList.Any(l => l.PostalCode5 != null && zips.Contains(l.PostalCode5))
            : x => x.PracticePostalCode5 != null && zips.Contains(x.PracticePostalCode5);

    /// <summary>
    /// Fills what comes from the secondary locations, after paging, with one query on the page's NPIs: <c>SecondaryLocationCount</c>, the
    /// <c>MatchedLocation</c> (only when a secondary location matched the location filters and the main address did not) and <c>DistanceMiles</c>
    /// (to the nearest location). Runs before suppression, which cuts the street lines.
    /// </summary>
    private async Task FillLocations(List<ProviderListModel> items, ProviderListQueryModel query, NearArea? near)
    {
        if (items.Count == 0)
        {
            return;
        }

        var npis = items.Select(x => x.Npi).ToList();
        var rows = await (from l in _context.ProviderPracticeLocation.AsNoTracking()
                          join p in _context.Provider.AsNoTracking() on l.ProviderId equals p.Id
                          where npis.Contains(p.Npi)
                          orderby p.Npi, l.Ordinal
                          select new { p.Npi, Location = l }).ToListAsync();
        var byNpi = rows.GroupBy(x => x.Npi).ToDictionary(g => g.Key, g => g.Select(x => x.Location).ToList());

        var states = query.StateFilter?.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).ToList() is { Count: > 0 } s ? s : null;
        var city = string.IsNullOrWhiteSpace(query.City) ? null : query.City.Trim();
        var zip5 = string.IsNullOrWhiteSpace(query.PostalCode) ? null : new string(query.PostalCode.Where(char.IsAsciiDigit).ToArray())[..5];
        var locationSearched = states is not null || city is not null || zip5 is not null || near is not null;
        var useSecondary = query.IncludeSecondaryLocations && query.AddressType != ProviderSearchAddressConstants.Mailing;

        foreach (var item in items)
        {
            byNpi.TryGetValue(item.Npi, out var locations);
            locations ??= [];
            item.SecondaryLocationCount = locations.Count;

            double? mainMiles = item.PracticePostalCode is { Length: >= 5 } mz && near is not null && near.Zips.TryGetValue(mz[..5], out var m) ? m : null;
            double? best = mainMiles;
            DbEntity.ProviderPracticeLocation? nearest = null;
            if (near is not null && query.IncludeSecondaryLocations)
            {
                foreach (var l in locations)
                {
                    if (l.PostalCode5 is { } z && near.Zips.TryGetValue(z, out var miles) && (best is null || miles < best))
                    {
                        best = miles;
                        nearest = l;
                    }
                }
            }

            if (near is not null)
            {
                item.DistanceMiles = best is null ? null : Math.Round(best.Value, 1);
            }

            if (!locationSearched || !useSecondary || locations.Count == 0)
            {
                continue;
            }

            if (near is not null)
            {
                item.MatchedLocation = nearest?.ToModel();
                continue;
            }

            // State, city and ZIP must all hold on the same address: if the main address satisfies them, it is the match.
            bool Matches(string? st, string? ct, string? zp) =>
                (states is null || (st is not null && states.Contains(st, StringComparer.OrdinalIgnoreCase)))
                && (city is null || string.Equals(ct, city, StringComparison.OrdinalIgnoreCase))
                && (zip5 is null || zp == zip5);

            if (Matches(item.PracticeState, item.PracticeCity, item.PracticePostalCode is { Length: >= 5 } pz ? pz[..5] : null))
            {
                continue;
            }

            item.MatchedLocation = locations.FirstOrDefault(l => Matches(l.State, l.City, l.PostalCode5))?.ToModel();
        }
    }

    /// <summary>Great-circle distance in miles between two points given in degrees.</summary>
    internal static double HaversineMiles(double lat1, double lng1, double lat2, double lng2)
    {
        const double rad = Math.PI / 180;
        var a = Math.Pow(Math.Sin((lat2 - lat1) * rad / 2), 2) + Math.Cos(lat1 * rad) * Math.Cos(lat2 * rad) * Math.Pow(Math.Sin((lng2 - lng1) * rad / 2), 2);
        return 2 * EarthRadiusMiles * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
    }

    public async Task<ProviderModel> Get(string npi)
    {
        npi = (npi ?? string.Empty).Trim();
        if (!NpiValidator.IsValid(npi))
            throw new RequestValidationException(nameof(npi), "The NPI must be 10 digits with a valid check digit.");

        var names = await _taxonomyService.GetNames();
        var provider = await _context.Provider.AsNoTracking()
            .WithProviderIncludes()
            .FirstOrDefaultAsync(x => x.Npi == npi)
            .ThrowIfNotFoundAsync(nameof(_context.Provider));
        var facilities = await FacilityLookup([provider]);
        var model = provider.ToModel(names, facilities, Today());
        await AttachShortageAreas([provider], [model]);
        await AttachAreaContext([provider], [model]);
        await AttachMedicareRates([provider], [model]);
        await AttachStateLicenses([provider], [model]);
        await AttachMedicarePpef([provider], [model]);
        await AttachSignals([provider], [model]);
        await ApplySuppressions([model], x => x.Npi, (x, flags) => x.ApplySuppression(flags));
        return model;
    }

    public async Task<ListItemsModel<ProviderModel>> Get(ProviderBatchQueryModel query)
    {
        query.Validate();
        var npis = query.NpiFilter.Select(x => x.Trim()).Distinct().ToList();
        var names = await _taxonomyService.GetNames();

        var providers = await _context.Provider.AsNoTracking()
            .WithProviderIncludes()
            .Where(x => npis.Contains(x.Npi))
            .OrderBy(x => x.Npi)
            .ToListAsync();
        var facilities = await FacilityLookup(providers);
        var today = Today();

        var items = providers.Select(x => x.ToModel(names, facilities, today)).ToList();
        await AttachShortageAreas(providers, items);
        await AttachAreaContext(providers, items);
        await AttachMedicareRates(providers, items);
        await AttachStateLicenses(providers, items);
        await AttachMedicarePpef(providers, items);
        await AttachSignals(providers, items);
        await ApplySuppressions(items, x => x.Npi, (x, flags) => x.ApplySuppression(flags));
        return new ListItemsModel<ProviderModel> { Items = items };
    }

    /// <summary>
    /// Sets <see cref="ProviderModel.Signals"/> from <c>provider_signal</c> in one query, only while <c>Features:RecruiterSignals</c> is on. A provider without a
    /// signal row keeps <c>null</c>.
    /// </summary>
    private async Task AttachSignals(IReadOnlyList<DbEntity.Provider> providers, IReadOnlyList<ProviderModel> models)
    {
        if (!_features.RecruiterSignals || providers.Count == 0)
            return;

        var ids = providers.Select(x => x.Id).ToList();
        var rows = (await _context.ProviderSignal.AsNoTracking().Where(x => ids.Contains(x.ProviderId)).ToListAsync()).ToDictionary(x => x.ProviderId);
        for (var i = 0; i < providers.Count; i++)
        {
            if (!rows.TryGetValue(providers[i].Id, out var row))
                continue;
            models[i].Signals = new ProviderSignalModel
            {
                LicenseStateCount = row.LicenseStateCount,
                LatestOutOfStateLicenseState = row.LatestOutOfStateLicenseState,
                LatestOutOfStateLicenseIssueDate = row.LatestOutOfStateLicenseIssueDate?.ToLocalDate(),
                BillingOrganizationCount = row.BillingOrganizationCount,
            };
        }
    }

    /// <summary>The most enrollment locations one clinician's page lists (an organization can have thousands; a clinician rarely more than a handful).</summary>
    public const int MaxEnrollmentLocations = 50;

    /// <summary>
    /// Sets <see cref="MedicareStatusModel.BillsThrough"/>, <see cref="MedicareStatusModel.MedicareSpecialties"/> and <see cref="MedicareStatusModel.EnrollmentLocations"/>
    /// from the CMS PPEF tables: four queries for all the providers (billing organizations with their NPPES identity, secondary specialties, practice
    /// locations, the crosswalk names). Only providers that already have a Medicare section get them, so "no Medicare data" stays null. The date of each
    /// section is the as-of date of its source (<c>CmsPpefReassignment</c>, <c>CmsPublicEnrollment</c>, <c>CmsPpefSecondarySpecialty</c>, <c>CmsPpefPracticeLocation</c>), which the page shows.
    /// </summary>
    private async Task AttachMedicarePpef(IReadOnlyList<DbEntity.Provider> providers, IReadOnlyList<ProviderModel> models)
    {
        var withMedicare = Enumerable.Range(0, providers.Count).Where(i => models[i].Medicare is not null && providers[i].MedicareEnrollmentList.Count > 0).ToList();
        if (withMedicare.Count == 0)
        {
            return;
        }

        var providerIds = withMedicare.Select(i => providers[i].Id).ToList();
        var enrollmentIds = withMedicare.SelectMany(i => providers[i].MedicareEnrollmentList.Select(e => e.EnrollmentId)).Distinct().ToList();

        var billing = await (
            from b in _context.ProviderBillingOrganization.AsNoTracking()
            join o in _context.Provider.AsNoTracking() on b.OrganizationProviderId equals o.Id
            where providerIds.Contains(b.ProviderId)
            select new { b.ProviderId, o.Npi, o.OrganizationName, b.EnrollmentState }).ToListAsync();
        var secondary = await _context.MedicareEnrollmentSpecialty.AsNoTracking().Where(x => enrollmentIds.Contains(x.EnrollmentId)).ToListAsync();
        var locations = await _context.MedicareEnrollmentLocation.AsNoTracking().Where(x => enrollmentIds.Contains(x.EnrollmentId)).ToListAsync();

        var specialtyCodes = withMedicare
            .SelectMany(i => providers[i].MedicareEnrollmentList.Select(e => e.ProviderTypeCode))
            .Concat(secondary.Select(x => x.ProviderTypeCode))
            .Where(x => !string.IsNullOrEmpty(x))
            .Select(x => x!.ToCrosswalkCode())
            .Distinct()
            .ToList();
        var crosswalk = specialtyCodes.Count == 0
            ? []
            : (await _context.MedicareSpecialtyTaxonomy.AsNoTracking().Where(x => specialtyCodes.Contains(x.MedicareSpecialtyCode)).Select(x => new { x.MedicareSpecialtyCode, x.TaxonomyDescription }).ToListAsync())
                .GroupBy(x => x.MedicareSpecialtyCode, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.Select(x => x.TaxonomyDescription).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).Take(MedicareSpecialtyModel.MaxNuccNames).ToList(), StringComparer.OrdinalIgnoreCase);

        var billingByProvider = billing.ToLookup(x => x.ProviderId);
        var secondaryByEnrollment = secondary.ToLookup(x => x.EnrollmentId, StringComparer.Ordinal);
        var locationsByEnrollment = locations.ToLookup(x => x.EnrollmentId, StringComparer.Ordinal);

        foreach (var i in withMedicare)
        {
            var medicare = models[i].Medicare!;
            var enrollments = providers[i].MedicareEnrollmentList;
            medicare.BillsThrough = billingByProvider[providers[i].Id]
                .GroupBy(x => x.Npi, StringComparer.Ordinal)
                .Select(g => new MedicareBillsThroughModel { OrganizationNpi = g.Key, OrganizationName = g.First().OrganizationName, EnrollmentState = g.Select(x => x.EnrollmentState).FirstOrDefault(x => x != null) })
                .OrderBy(x => x.OrganizationName, StringComparer.Ordinal)
                .ThenBy(x => x.OrganizationNpi, StringComparer.Ordinal)
                .ToList();
            medicare.MedicareSpecialties = MedicareSpecialtyBuilder.Build(
                enrollments.Select(e => (e.ProviderTypeCode, e.ProviderTypeDescription)),
                enrollments.SelectMany(e => secondaryByEnrollment[e.EnrollmentId]).Select(s => (s.ProviderTypeCode, s.ProviderTypeDescription)),
                crosswalk);
            medicare.EnrollmentLocations = enrollments
                .SelectMany(e => locationsByEnrollment[e.EnrollmentId])
                .Select(x => (x.State, x.City, x.Zip5))
                .Distinct()
                .OrderBy(x => x.State, StringComparer.Ordinal).ThenBy(x => x.City, StringComparer.Ordinal).ThenBy(x => x.Zip5, StringComparer.Ordinal)
                .Take(MaxEnrollmentLocations)
                .Select(x => new MedicareEnrollmentLocationModel { State = x.State, City = x.City, Zip5 = x.Zip5 })
                .ToList();
        }
    }

    /// <summary>
    /// Sets <see cref="ProviderModel.StateLicenses"/>: for each license NPPES lists in a state whose board file is loaded, the board's row when the
    /// normalized number matches (<see cref="NpiNormalization.LicenseNumberNormalized(string?, string?, int)"/>, the importer's rule) or "not found". Two queries for all the
    /// providers. States with no board data produce no entry. Several board rows for one number (different license types): the one with the latest expiry.
    /// </summary>
    private async Task AttachStateLicenses(IReadOnlyList<DbEntity.Provider> providers, IReadOnlyList<ProviderModel> models)
    {
        var wanted = providers
            .SelectMany(p => p.ProviderTaxonomyList)
            .Where(t => t.LicenseStateCode != null && t.LicenseNumber != null)
            .Select(t => (State: t.LicenseStateCode!.ToUpperInvariant(), Number: NpiNormalization.LicenseNumberNormalized(t.LicenseStateCode, t.LicenseNumber)))
            .Where(x => x.Number != null)
            .Distinct()
            .ToList();
        if (wanted.Count == 0)
        {
            return;
        }

        var states = wanted.Select(x => x.State).Distinct().ToList();
        var loaded = (await _context.StateLicense.AsNoTracking().Where(x => states.Contains(x.StateCode)).Select(x => x.StateCode).Distinct().ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (loaded.Count == 0)
        {
            return;
        }

        var numbers = wanted.Where(x => loaded.Contains(x.State)).Select(x => x.Number!).Distinct().ToList();
        var rows = await _context.StateLicense.AsNoTracking()
            .Where(x => loaded.Contains(x.StateCode) && numbers.Contains(x.LicenseNumberNormalized))
            .ToListAsync();
        var byKey = rows
            .GroupBy(x => (x.StateCode.ToUpperInvariant(), x.LicenseNumberNormalized))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ExpirationDate).ThenBy(x => x.LicenseType, StringComparer.Ordinal).First());

        for (var i = 0; i < providers.Count; i++)
        {
            var list = new List<StateLicenseModel>();
            foreach (var t in providers[i].ProviderTaxonomyList.OrderBy(x => x.Slot))
            {
                if (t.LicenseStateCode is null || t.LicenseNumber is null || !loaded.Contains(t.LicenseStateCode))
                {
                    continue;
                }

                var state = t.LicenseStateCode.ToUpperInvariant();
                var key = (state, NpiNormalization.LicenseNumberNormalized(state, t.LicenseNumber) ?? string.Empty);
                if (list.Any(x => x.LicenseStateCode == state && NpiNormalization.LicenseNumberNormalized(state, x.LicenseNumber) == key.Item2))
                {
                    continue;
                }

                list.Add(byKey.TryGetValue(key, out var row) ? row.ToModel(state, t.LicenseNumber) : new StateLicenseModel { LicenseStateCode = state, LicenseNumber = t.LicenseNumber, Found = false });
            }

            if (list.Count > 0)
            {
                models[i].StateLicenses = list;
            }
        }
    }

    /// <summary>
    /// Sets <see cref="ProviderModel.ShortageAreas"/> (one query for all the providers' practice ZIP codes): the geographic and population HRSA designations
    /// in the county each ZIP maps to. Left null when there is none, so a county without a designation and a ZIP with no county look the same.
    /// </summary>
    private async Task AttachShortageAreas(IReadOnlyList<DbEntity.Provider> providers, IReadOnlyList<ProviderModel> models)
    {
        var zips = providers.Select(x => x.PracticePostalCode5).Where(x => x != null).Distinct().Cast<string>().ToList();
        if (zips.Count == 0)
        {
            return;
        }

        var rows = await (
            from z in _context.ZipCounty.AsNoTracking()
            join s in _context.ShortageArea.AsNoTracking() on z.CountyFips equals s.CountyFips
            where zips.Contains(z.Zip5) && s.DesignationType != HpsaDesignationTypeConstants.Facility
            select new { z.Zip5, Area = s }).ToListAsync();
        if (rows.Count == 0)
        {
            return;
        }

        var byZip = rows.GroupBy(x => x.Zip5, StringComparer.Ordinal).ToDictionary(
            g => g.Key,
            g => g.Select(x => x.Area)
                .OrderBy(x => x.Discipline).ThenBy(x => x.DesignationType).ThenByDescending(x => x.Score).ThenBy(x => x.HpsaId, StringComparer.Ordinal)
                .Select(x => x.ToModel())
                .ToList(),
            StringComparer.Ordinal);
        for (var i = 0; i < providers.Count; i++)
        {
            if (providers[i].PracticePostalCode5 is { } zip && byZip.TryGetValue(zip, out var list))
            {
                models[i].ShortageAreas = list;
            }
        }
    }

    /// <summary>
    /// Sets <see cref="ProviderModel.AreaContext"/> from the county of each practice ZIP code: one batch of queries for all the providers. Describes the
    /// place only; the provider's primary taxonomy picks the field and the occupation.
    /// </summary>
    private async Task AttachAreaContext(IReadOnlyList<DbEntity.Provider> providers, IReadOnlyList<ProviderModel> models)
    {
        var inputs = providers
            .Select(x => new ProviderAreaInput(x.PracticePostalCode5, x.ProviderTaxonomyList.Where(t => t.IsPrimary).Select(t => t.TaxonomyCode).FirstOrDefault()))
            .ToList();
        var contexts = await _areaService.GetProviderContexts(inputs);
        for (var i = 0; i < models.Count; i++)
        {
            models[i].AreaContext = contexts[i];
        }
    }

    /// <summary>
    /// Sets <see cref="PracticeTopServiceModel.MedicareRate"/> on each top service from the locality of the practice ZIP code: one batch of queries for all
    /// the providers.
    /// </summary>
    private async Task AttachMedicareRates(IReadOnlyList<DbEntity.Provider> providers, IReadOnlyList<ProviderModel> models)
    {
        var inputs = providers
            .Select((x, i) => new ProviderRateInput(x.PracticePostalCode5, models[i].PracticeActivity?.TopServices.Select(t => t.HcpcsCode).ToList() ?? []))
            .ToList();
        var rates = await _feeScheduleService.GetProviderRates(inputs);
        for (var i = 0; i < models.Count; i++)
        {
            foreach (var service in models[i].PracticeActivity?.TopServices ?? [])
            {
                service.MedicareRate = rates[i].GetValueOrDefault(service.HcpcsCode);
            }
        }
    }

    private LocalDate Today() => LocalDate.FromDateTime(_dateService.CurrentDate);

    /// <summary>
    /// Applies the operator-entered display suppressions (plan W-D9) to mapped models: one query on their NPIs, never one per row, and none at all
    /// when the table is empty for them. Every path that returns a provider calls this, so a suppressed street address cannot leak through one shape.
    /// </summary>
    private async Task ApplySuppressions<T>(IReadOnlyCollection<T> items, Func<T, string> npiOf, Action<T, Extensions.AddressSuppression> apply)
    {
        if (items.Count == 0)
        {
            return;
        }

        var npis = items.Select(npiOf).ToList();
        var rows = await _context.ProviderDisplaySuppression.AsNoTracking()
            .Where(x => npis.Contains(x.Provider.Npi))
            .Select(x => new { x.Provider.Npi, x.SuppressPracticeAddress, x.SuppressMailingAddress })
            .ToListAsync();
        if (rows.Count == 0)
        {
            return;
        }

        var byNpi = rows.ToDictionary(x => x.Npi, x => new Extensions.AddressSuppression(x.SuppressPracticeAddress, x.SuppressMailingAddress), StringComparer.Ordinal);
        foreach (var item in items)
        {
            if (byNpi.TryGetValue(npiOf(item), out var flags))
            {
                apply(item, flags);
            }
        }
    }

    /// <summary>Sets <see cref="ProviderListModel.IsExcluded"/> for a set of results: one query on their NPIs, never one per row.</summary>
    /// <summary>
    /// Sets <see cref="ProviderListModel.BillingClinicianCount"/> on the organizations of a page: active individuals with a <c>ProviderBillingOrganization</c> row for
    /// the organization (the same roster as the organization page), counted in one grouped query keyed by the page's organization NPIs.
    /// </summary>
    private async Task FillBillingClinicianCounts(IReadOnlyCollection<ProviderListModel> items)
    {
        var npis = items.Where(x => x.EntityType == NpiEntityTypeConstants.Organization).Select(x => x.Npi).ToList();
        if (npis.Count == 0)
        {
            return;
        }

        var organizations = await _context.Provider.AsNoTracking().Where(p => npis.Contains(p.Npi)).Select(p => new { p.Id, p.Npi }).ToListAsync();
        var organizationIds = organizations.Select(x => x.Id).ToList();
        var perId = await _context.ProviderBillingOrganization.AsNoTracking()
            .Where(b => organizationIds.Contains(b.OrganizationProviderId))
            .Join(_context.Provider.AsNoTracking().Where(p => p.EntityType == NpiEntityTypeConstants.Individual && (p.DeactivationDate == null || p.ReactivationDate > p.DeactivationDate)),
                b => b.ProviderId, p => p.Id, (b, _) => b.OrganizationProviderId)
            .GroupBy(id => id)
            .Select(g => new { Id = g.Key, Count = g.Count() })
            .ToListAsync();
        var counts = organizations.Join(perId, o => o.Id, c => c.Id, (o, c) => new { o.Npi, c.Count }).ToDictionary(x => x.Npi, x => x.Count, StringComparer.Ordinal);
        foreach (var item in items.Where(x => x.EntityType == NpiEntityTypeConstants.Organization))
        {
            item.BillingClinicianCount = counts.TryGetValue(item.Npi, out var count) ? count : null;
        }
    }

    private async Task MarkExcluded(IReadOnlyCollection<ProviderListModel> items)
    {
        var npis = items.Select(x => x.Npi).ToList();
        if (npis.Count == 0)
        {
            return;
        }

        var todayStart = Today().ToUtcStart();
        var excluded = (await _context.ProviderExclusion.AsNoTracking()
            .Where(x => x.ReinstatementDate == null && npis.Contains(x.Provider.Npi))
            .Select(x => x.Provider.Npi)
            .Distinct()
            .ToListAsync()).ToHashSet(StringComparer.Ordinal);
        excluded.UnionWith(await _context.ProviderSamExclusion.AsNoTracking()
            .Where(x => (x.TerminationDate == null || x.TerminationDate >= todayStart) && npis.Contains(x.Provider.Npi))
            .Select(x => x.Provider.Npi)
            .Distinct()
            .ToListAsync());
        excluded.UnionWith(await _context.ProviderStateMedicaidExclusion.AsNoTracking()
            .Where(x => x.ReinstatementDate == null && (x.EndDate == null || x.EndDate >= todayStart) && npis.Contains(x.Provider.Npi))
            .Select(x => x.Provider.Npi)
            .Distinct()
            .ToListAsync());
        foreach (var item in items)
        {
            item.IsExcluded = excluded.Contains(item.Npi);
        }
    }

    /// <summary>The facility lookup rows for every CCN the providers are affiliated with (one query). A CCN with no row is simply absent.</summary>
    private async Task<IReadOnlyDictionary<string, DbEntity.Facility>> FacilityLookup(IEnumerable<DbEntity.Provider> providers)
    {
        var ccns = providers.SelectMany(x => x.FacilityAffiliationList).Select(x => x.FacilityCcn).Distinct().ToList();
        if (ccns.Count == 0)
        {
            return new Dictionary<string, DbEntity.Facility>();
        }

        return (await _context.Facility.AsNoTracking().Where(x => ccns.Contains(x.Ccn)).ToListAsync()).ToDictionary(x => x.Ccn, StringComparer.Ordinal);
    }

    public async Task<ProviderVerifyResultModel> Verify(ProviderVerifyModel model)
    {
        model.Validate();
        var npi = model.Npi.Trim();

        var matches = _context.Provider.AsNoTracking()
            .Where(x => x.Npi == npi)
            .WhereActive()
            .WhereEqualsCi(_context.Database, model.LastName.Trim(), x => x.LastName);
        var isMatch = await matches.AnyAsync();

        // Only for a verified NPI + name: a mismatch answers false to both, so nothing is revealed about an NPI that was not named correctly.
        var todayStart = Today().ToUtcStart();
        var isExcluded = isMatch && await matches.AnyAsync(x => x.ExclusionList.Any(e => e.ReinstatementDate == null)
            || x.SamExclusionList.Any(e => e.TerminationDate == null || e.TerminationDate >= todayStart)
            || x.StateMedicaidExclusionList.Any(e => e.ReinstatementDate == null && (e.EndDate == null || e.EndDate >= todayStart)));

        return new ProviderVerifyResultModel { IsMatch = isMatch, IsExcluded = isExcluded };
    }

    /// <summary>
    /// The search chain. The status filter and the exact NPI come first, then the filters in the order of
    /// how much they usually narrow. PostgreSQL plans it as one statement either way; the order is for the reader.
    /// </summary>
    private async Task<IQueryable<DbEntity.Provider>> ProviderBaseQuery(ProviderListQueryModel query)
    {
        var db = _context.Database;
        var search = query.Search?.Trim();
        var searchIsNpi = NpiValidator.IsTenDigits(search);
        var npiFilter = query.NpiFilter?.Select(x => x.Trim()).Distinct().ToList();

        var source = _context.Provider.AsNoTracking()
            .WhereStatus(query.Status)
            .WhereNotNull(searchIsNpi ? search : null, value => x => x.Npi == value)
            .WhereAnyMatch(npiFilter, x => x.Npi)
            .WhereAnyMatch(query.EntityTypeFilter, x => x.EntityType)
            .WhereAnyMatch(query.SexFilter, x => x.Sex)
            .WhereAnyMatch(NormalizedCredentials(query.CredentialFilter), x => x.CredentialNormalized);

        // Free text: every word must appear in one of the name columns.
        if (!searchIsNpi)
        {
            foreach (var token in Tokens(search))
            {
                source = query.IncludeOtherNames
                    ? source.WhereOrSkip(DbExtensions.StartsWithCiPredicate<DbEntity.Provider>(db, token, x => x.LastName, x => x.FirstName, x => x.OrganizationName, x => x.OtherLastName, x => x.OtherFirstName)
                        .OrElse(DbExtensions.AnyChildPredicate<DbEntity.Provider, DbEntity.ProviderOtherName>(x => x.OtherNameList, DbExtensions.ContainsCiPredicate<DbEntity.ProviderOtherName>(db, token, o => o.Name))))
                    : source.WhereStartsWithCi(db, token, x => x.LastName, x => x.FirstName, x => x.OrganizationName);
            }
        }

        source = query.IncludeOtherNames
            ? source
                .WhereStartsWithCi(db, query.LastName, x => x.LastName, x => x.OtherLastName)
                .WhereStartsWithCi(db, query.FirstName, x => x.FirstName, x => x.OtherFirstName)
            : source
                .WhereStartsWithCi(db, query.LastName, x => x.LastName)
                .WhereStartsWithCi(db, query.FirstName, x => x.FirstName);

        source = query.IncludeOtherNames
            ? source.WhereOrSkip(DbExtensions.StartsWithCiPredicate<DbEntity.Provider>(db, query.OrganizationName, x => x.OrganizationName)
                .OrElse(DbExtensions.AnyChildPredicate<DbEntity.Provider, DbEntity.ProviderOtherName>(x => x.OtherNameList, DbExtensions.ContainsCiPredicate<DbEntity.ProviderOtherName>(db, query.OrganizationName, o => o.Name))))
            : source.WhereStartsWithCi(db, query.OrganizationName, x => x.OrganizationName);

        source = source
            .WhereStartsWithCi(db, query.AuthorizedOfficialLastName, x => x.AuthorizedOfficialLastName)
            .WhereOrSkip(LocationPredicate(query));

        // Phone: digits only, any of the three phone columns.
        if (NpiNormalization.PhoneDigits(query.Phone) is { } phone)
        {
            source = source.Where(x => x.PracticePhone == phone || x.MailingPhone == phone || x.AuthorizedOfficialPhone == phone);
        }

        source = await WhereTaxonomy(source, query);

        if (!string.IsNullOrWhiteSpace(query.LicenseStateCode))
        {
            var state = query.LicenseStateCode.Trim().ToUpperInvariant();
            var number = string.IsNullOrWhiteSpace(query.LicenseNumber) ? null : query.LicenseNumber.Trim();
            source = number is null
                ? source.Where(x => x.ProviderTaxonomyList.Any(t => t.LicenseStateCode == state))
                : source.Where(x => x.ProviderTaxonomyList.Any(t => t.LicenseStateCode == state && t.LicenseNumber == number));
        }

        source = WhereEnrichment(source, query);
        if (query.EndpointTypeFilter is { Count: > 0 } endpointTypes)
        {
            var types = endpointTypes.Select(x => x.Trim().ToUpperInvariant()).Distinct().ToList();
            source = source.Where(x => x.EndpointList.Any(e => types.Contains(e.EndpointType)));
        }

        if (query.PerformsHcpcsFilter is { Count: > 0 } hcpcs)
        {
            var codes = hcpcs.Select(x => x.Trim().ToUpperInvariant()).Distinct().ToList();
            source = source.Where(x => x.TopServiceList.Any(t => codes.Contains(t.HcpcsCode)));
        }

        if (query.InShortageCountyFilter is { Count: > 0 } disciplines)
        {
            var wanted = disciplines.Distinct().ToList();
            source = source.Where(x => x.PracticePostalCode5 != null
                && _context.ZipCounty.Any(z => z.Zip5 == x.PracticePostalCode5
                    && _context.ShortageArea.Any(s => s.CountyFips == z.CountyFips && wanted.Contains(s.Discipline) && s.DesignationType != HpsaDesignationTypeConstants.Facility)));
        }

        if (query.InUnderservedCounty == true)
        {
            source = source.Where(x => x.PracticePostalCode5 != null
                && _context.ZipCounty.Any(z => z.Zip5 == x.PracticePostalCode5 && _context.UnderservedArea.Any(u => u.CountyFips == z.CountyFips)));
        }

        if (query.CountyFipsFilter is { Count: > 0 } counties)
        {
            var fipsCodes = counties.Select(x => x.Trim()).Distinct().ToList();
            source = source.Where(x => x.PracticePostalCode5 != null
                && _context.ZipCounty.Any(z => z.Zip5 == x.PracticePostalCode5 && fipsCodes.Contains(z.CountyFips)));
        }

        if (query.PrescribesInPartD == true)
        {
            source = source.Where(x => x.PartDSummary != null);
        }

        if (query.MedicareEnrolled == true)
        {
            source = source.Where(x => x.MedicareEnrollmentList.Any());
        }

        // PPEF: the clinicians who bill Medicare through one organization. The organization's provider row is looked up by its unique NPI once, then one EXISTS.
        if (!string.IsNullOrWhiteSpace(query.ReassignsToNpi))
        {
            var organizationNpi = query.ReassignsToNpi.Trim();
            var organizationId = _context.Provider.Where(x => x.Npi == organizationNpi && x.EntityType == NpiEntityTypeConstants.Organization).Select(x => x.Id);
            source = source.Where(x => _context.ProviderBillingOrganization.Any(b => b.ProviderId == x.Id && organizationId.Contains(b.OrganizationProviderId)));
        }

        // PPEF: a provider type code on an enrollment (primary) or among its secondary specialties, in one EXISTS
        if (query.MedicareSpecialtyFilter is { Count: > 0 } medicareTypes)
        {
            var typeCodes = medicareTypes.Select(x => x.Trim()).Distinct().ToList();
            source = source.Where(x => x.MedicareEnrollmentList.Any(e => typeCodes.Contains(e.ProviderTypeCode!)
                || _context.MedicareEnrollmentSpecialty.Any(s => s.EnrollmentId == e.EnrollmentId && typeCodes.Contains(s.ProviderTypeCode))));
        }

        // Recruiter signals (executive release, V6): dated facts from ProviderSignal in one EXISTS, only when the release switch is on. The export and bulk paths
        // share this query, so they ignore the filters with the switch off as well.
        if (_features.RecruiterSignals)
        {
            source = WhereRecruiterSignals(source, query);
            if (query.PracticeAddressChangedWithinDays is { } movedDays && await HasChangeHistory(RecentlyMovedMinimumHistoryDays))
            {
                var since = _serviceConfiguration.DateService.CurrentDate.AddDays(-movedDays);
                source = source.Where(x => _context.ProviderChange.Any(c => c.ProviderId == x.Id && c.ChangeType == ProviderChangeTypeConstants.PracticeAddressChanged && c.DetectedTimestamp >= since));
            }
        }

        if (query.CanOrderAndRefer == true)
        {
            source = source.Where(x => x.OrderReferring != null
                && (x.OrderReferring.CanOrderPartB || x.OrderReferring.CanOrderDme || x.OrderReferring.CanOrderHomeHealth || x.OrderReferring.CanOrderPowerMobility || x.OrderReferring.CanOrderHospice));
        }

        if (query.MedicareEnrollmentPending == true)
        {
            source = source.Where(x => x.PendingList.Any());
        }

        if (query.IsOpioidTreatmentProgram == true)
        {
            source = source.Where(x => x.OtpEnrollment != null);
        }

        if (query.MedicareOptedOut == true)
        {
            var start = Today().ToUtcStart();
            var endExclusive = Today().ToUtcEndExclusive();
            source = source.Where(x => x.OptOutList.Any(o => o.OptOutEffectiveDate < endExclusive && (o.OptOutEndDate == null || o.OptOutEndDate >= start)));
        }

        var exclusionToday = Today().ToUtcStart();
        source = query.ExclusionStatus switch
        {
            ExclusionFilterConstants.ExcludedOnly => source.Where(x => x.ExclusionList.Any(e => e.ReinstatementDate == null) || x.SamExclusionList.Any(e => e.TerminationDate == null || e.TerminationDate >= exclusionToday) || x.StateMedicaidExclusionList.Any(e => e.ReinstatementDate == null && (e.EndDate == null || e.EndDate >= exclusionToday))),
            ExclusionFilterConstants.NotExcluded => source.Where(x => !x.ExclusionList.Any(e => e.ReinstatementDate == null) && !x.SamExclusionList.Any(e => e.TerminationDate == null || e.TerminationDate >= exclusionToday) && !x.StateMedicaidExclusionList.Any(e => e.ReinstatementDate == null && (e.EndDate == null || e.EndDate >= exclusionToday))),
            _ => source,
        };

        // The columns carry a time component; each "From" is that date's midnight (UTC) and each "To" is
        // exclusive of the next midnight, so a record stamped later on the boundary date is still included.
        return source
            .WhereNotNull(query.EnumerationDateFrom, value => x => x.EnumerationDate >= value.ToUtcStart())
            .WhereNotNull(query.EnumerationDateTo, value => x => x.EnumerationDate < value.ToUtcEndExclusive())
            .WhereNotNull(query.LastUpdateDateFrom, value => x => x.LastUpdateDate >= value.ToUtcStart())
            .WhereNotNull(query.LastUpdateDateTo, value => x => x.LastUpdateDate < value.ToUtcEndExclusive());
    }

    /// <summary>
    /// The CMS clinician filters. Each is an <c>EXISTS</c> on a child table (never a join), so a clinician with several groups is still
    /// one row. A clinician CMS does not know has no row and never matches any of them. <c>OffersTelehealth</c> and
    /// <c>AcceptsMedicareAssignment</c> only filter when <c>true</c>: CMS publishes no "no", so absence is not a match for "false".
    /// </summary>
    /// <summary>The "recently moved" filter needs the change feed to reach back this far; a shorter feed would make every provider look as if they had not moved.</summary>
    public const int RecentlyMovedMinimumHistoryDays = FeatureFlagsModel.ChangeHistoryDaysForRecentlyMoved;

    private async Task<bool> HasChangeHistory(int days)
    {
        var cutoff = _serviceConfiguration.DateService.CurrentDate.AddDays(-days);
        return await _context.ProviderChange.AsNoTracking().AnyAsync(x => x.DetectedTimestamp <= cutoff);
    }

    /// <summary>All supplied signal filters ANDed on one <c>provider_signal</c> row, so a provider must satisfy every one of them on the same facts.</summary>
    private IQueryable<DbEntity.Provider> WhereRecruiterSignals(IQueryable<DbEntity.Provider> source, ProviderListQueryModel query)
    {
        if (query.MinLicenseStateCount is null && query.OutOfStateLicenseWithinDays is null && query.MinBillingOrganizationCount is null
            && query.MaxGroupSize is null && query.MinMedicareVolumePercentile is null)
        {
            return source;
        }

        IQueryable<DbEntity.ProviderSignal> signals = _context.ProviderSignal;
        if (query.MinLicenseStateCount is { } licenseStates)
        {
            signals = signals.Where(s => s.LicenseStateCount >= licenseStates);
        }

        if (query.OutOfStateLicenseWithinDays is { } days)
        {
            var since = _serviceConfiguration.DateService.CurrentDate.AddDays(-days);
            signals = signals.Where(s => s.LatestOutOfStateLicenseIssueDate != null && s.LatestOutOfStateLicenseIssueDate >= since);
        }

        if (query.MinBillingOrganizationCount is { } organizations)
        {
            signals = signals.Where(s => s.BillingOrganizationCount >= organizations);
        }

        if (query.MaxGroupSize is { } groupSize)
        {
            signals = signals.Where(s => s.LargestGroupSize != null && s.LargestGroupSize <= groupSize);
        }

        if (query.MinMedicareVolumePercentile is { } percentile)
        {
            signals = signals.Where(s => s.MedicareVolumePercentile != null && s.MedicareVolumePercentile >= percentile);
        }

        return source.Where(x => signals.Any(s => s.ProviderId == x.Id));
    }

    private IQueryable<DbEntity.Provider> WhereEnrichment(IQueryable<DbEntity.Provider> source, ProviderListQueryModel query)
    {
        // All the filters on the clinician profile narrow one profile query, used as a single EXISTS.
        var profiles = _context.ProviderClinicianProfile.AsNoTracking()
            .WhereContainsCi(_context.Database, query.MedicalSchool, x => x.MedicalSchool)
            .WhereNotNull(query.GraduationYearFrom, value => c => c.GraduationYear >= value)
            .WhereNotNull(query.GraduationYearTo, value => c => c.GraduationYear <= value);

        var profileFilter = query.GraduationYearFrom is not null || query.GraduationYearTo is not null || !string.IsNullOrWhiteSpace(query.MedicalSchool);
        if (query.OffersTelehealth == true)
        {
            profiles = profiles.Where(c => c.OffersTelehealth == true);
            profileFilter = true;
        }

        if (query.AcceptsMedicareAssignment == true)
        {
            profiles = profiles.Where(c => c.AcceptsMedicareAssignment == MedicareAssignmentConstants.Yes);
            profileFilter = true;
        }

        if (profileFilter)
        {
            source = source.Where(x => profiles.Any(c => c.ProviderId == x.Id));
        }

        if (query.FacilityCcnFilter is { Count: > 0 } ccns)
        {
            var codes = ccns.Select(x => x.Trim().ToUpperInvariant()).Distinct().ToList();
            source = source.Where(x => x.FacilityAffiliationList.Any(a => codes.Contains(a.FacilityCcn)));
        }

        if (!string.IsNullOrWhiteSpace(query.GroupPacId))
        {
            var pac = query.GroupPacId.Trim();
            source = source.Where(x => x.GroupAffiliationList.Any(g => g.GroupPacId == pac));
        }

        return source;
    }

    /// <summary>
    /// State, city and ZIP for the practice address, the mailing address, or either (OR of the two address
    /// predicates). <c>null</c> when none of the three is given.
    /// </summary>
    private Expression<Func<DbEntity.Provider, bool>>? LocationPredicate(ProviderListQueryModel query)
    {
        var db = _context.Database;
        var zip5 = string.IsNullOrWhiteSpace(query.PostalCode) ? null : new string(query.PostalCode.Where(char.IsAsciiDigit).ToArray())[..5];

        Expression<Func<DbEntity.Provider, bool>>? practice = DbExtensions.AnyEqualCiPredicate<DbEntity.Provider>(db, query.StateFilter, x => x.PracticeState)
            .AndAlso(DbExtensions.EqualsCiPredicate<DbEntity.Provider>(db, query.City, x => x.PracticeCity))
            .AndAlso(zip5 is null ? null : (Expression<Func<DbEntity.Provider, bool>>)(x => x.PracticePostalCode5 == zip5));

        Expression<Func<DbEntity.Provider, bool>>? mailing = DbExtensions.AnyEqualCiPredicate<DbEntity.Provider>(db, query.StateFilter, x => x.MailingState)
            .AndAlso(DbExtensions.EqualsCiPredicate<DbEntity.Provider>(db, query.City, x => x.MailingCity))
            .AndAlso(DbExtensions.StartsWithCiPredicate<DbEntity.Provider>(db, zip5, x => x.MailingPostalCode));

        // A secondary location matches when it satisfies state, city and ZIP together (one EXISTS, so all three hold on the same row).
        Expression<Func<DbEntity.Provider, bool>>? secondary = null;
        if (query.IncludeSecondaryLocations && query.AddressType != ProviderSearchAddressConstants.Mailing)
        {
            Expression<Func<DbEntity.ProviderPracticeLocation, bool>>? onLocation = DbExtensions.AnyEqualCiPredicate<DbEntity.ProviderPracticeLocation>(db, query.StateFilter, x => x.State)
                .AndAlso(DbExtensions.EqualsCiPredicate<DbEntity.ProviderPracticeLocation>(db, query.City, x => x.City))
                .AndAlso(zip5 is null ? null : (Expression<Func<DbEntity.ProviderPracticeLocation, bool>>)(x => x.PostalCode5 == zip5));
            secondary = DbExtensions.AnyChildPredicate<DbEntity.Provider, DbEntity.ProviderPracticeLocation>(x => x.PracticeLocationList, onLocation);
        }

        return query.AddressType switch
        {
            ProviderSearchAddressConstants.Mailing => mailing,
            ProviderSearchAddressConstants.Any => practice.OrElse(secondary).OrElse(mailing),
            _ => practice.OrElse(secondary),
        };
    }

    /// <summary>
    /// The taxonomy filters: <c>TaxonomyFilter</c> codes and the <c>Specialty</c> text (resolved to codes). Each
    /// applies on its own, so both given means both must hold. "Any slot" is an <c>EXISTS</c> on the child
    /// table; "primary only" uses the derived <c>PrimaryTaxonomyCode</c> column and never touches it.
    /// </summary>
    private async Task<IQueryable<DbEntity.Provider>> WhereTaxonomy(IQueryable<DbEntity.Provider> source, ProviderListQueryModel query)
    {
        var codes = query.TaxonomyFilter?.Select(x => x.Trim().ToUpperInvariant()).Distinct().ToList();
        if (codes is { Count: > 0 })
        {
            source = WhereAnyTaxonomy(source, codes, query.PrimaryTaxonomyOnly);
        }

        if (!string.IsNullOrWhiteSpace(query.Specialty))
        {
            var resolved = (await _taxonomyService.Resolve(query.Specialty)).Select(x => x.ToUpperInvariant()).ToList();
            source = resolved.Count == 0
                ? source.Where(x => false)
                : WhereAnyTaxonomy(source, resolved, query.PrimaryTaxonomyOnly);
        }

        return source;
    }

    private static IQueryable<DbEntity.Provider> WhereAnyTaxonomy(IQueryable<DbEntity.Provider> source, List<string> codes, bool primaryOnly)
        => primaryOnly
            ? source.Where(x => codes.Contains(x.PrimaryTaxonomyCode!))
            : source.Where(x => x.ProviderTaxonomyList.Any(t => codes.Contains(t.TaxonomyCode)));

    private static List<string>? NormalizedCredentials(List<string>? credentials)
        => credentials?.Select(x => NpiNormalization.CredentialNormalized(x)).Where(x => x is not null).Select(x => x!).Distinct().ToList();

    private static IEnumerable<string> Tokens(string? text)
        => (text ?? string.Empty)
            .Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(ProviderListQueryModel.MaxSearchTokens);
}

internal static class ProviderQueryExtensions
{
    /// <summary>Active: never deactivated, or reactivated after the deactivation.</summary>
    public static IQueryable<DbEntity.Provider> WhereActive(this IQueryable<DbEntity.Provider> source)
        => source.Where(x => x.DeactivationDate == null || x.ReactivationDate > x.DeactivationDate);

    public static IQueryable<DbEntity.Provider> WhereStatus(this IQueryable<DbEntity.Provider> source, ProviderStatusFilterConstants status)
        => status switch
        {
            ProviderStatusFilterConstants.Deactivated => source.Where(x => x.DeactivationDate != null && (x.ReactivationDate == null || x.ReactivationDate <= x.DeactivationDate)),
            ProviderStatusFilterConstants.All => source,
            _ => source.WhereActive(),
        };
}
