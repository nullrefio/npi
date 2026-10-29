using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Services;

public interface IMapPointService
{
    /// <summary>The markers of one optional shortage map layer, cached for an hour: <c>Hrsa340B</c> (entities that currently participate, at their ZIP code's centre) or <c>VaFacilities</c>.</summary>
    [QueryMethod("Layer")]
    Task<ListItemsModel<MapPointModel>> Get(string layer);

    /// <summary>Enrolled facilities with an organization owner CMS marked yes for the flag, at their ZIP code's centre when the facility lookup has a ZIP code; cached for an hour.</summary>
    [QueryMethod("Ownership")]
    Task<ListItemsModel<MapPointModel>> Get(OwnershipMapPointQueryModel query);
}

/// <summary>The marker layers of the shortage map (plan W8). Loaded only when a visitor switches the layer on.</summary>
[ScopedLifetime]
public class MapPointService : ServiceBase, IMapPointService
{
    internal const string CachePrefix = "map-points:";
    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(1);

    public MapPointService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<ListItemsModel<MapPointModel>> Get(string layer)
    {
        var name = (layer ?? string.Empty).Trim();
        var known = MapPointLayers.All.FirstOrDefault(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase))
            ?? throw new RequestValidationException(nameof(layer), $"The layer must be one of: {string.Join("; ", MapPointLayers.All)}.");

        var key = CachePrefix + known;
        if (_localCache.TryGet(key, out List<MapPointModel>? cached) && cached is not null)
        {
            return new ListItemsModel<MapPointModel> { Items = cached };
        }

        var items = known == MapPointLayers.VaFacilities ? await VaPoints() : await Points340B();
        _localCache.GetOrAdd(key, items, CacheTime);
        return new ListItemsModel<MapPointModel> { Items = items };
    }

    public async Task<ListItemsModel<MapPointModel>> Get(OwnershipMapPointQueryModel query)
    {
        var errors = new List<System.ComponentModel.DataAnnotations.ValidationResult>();
        if (!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(query, new System.ComponentModel.DataAnnotations.ValidationContext(query), errors, true))
            throw new RequestValidationException(errors.SelectMany(x => x.MemberNames).FirstOrDefault() ?? nameof(query), errors[0].ErrorMessage ?? "Invalid query.");

        var key = $"{CachePrefix}{MapPointLayers.Ownership}:{query.Flag}:{query.FacilityType}".ToLowerInvariant();
        if (_localCache.TryGet(key, out List<MapPointModel>? cached) && cached is not null)
        {
            return new ListItemsModel<MapPointModel> { Items = cached };
        }

        var owners = _context.FacilityOwner.AsNoTracking().Where(o => o.OwnerType == OwnerTypeConstants.Organization);
        owners = query.Flag switch
        {
            OwnershipFlagConstants.PrivateEquity => owners.Where(o => o.IsPrivateEquity == true),
            OwnershipFlagConstants.HoldingCompany => owners.Where(o => o.IsHoldingCompany == true),
            OwnershipFlagConstants.Reit => owners.Where(o => o.IsReit == true),
            OwnershipFlagConstants.ForProfit => owners.Where(o => o.IsForProfit == true),
            OwnershipFlagConstants.NonProfit => owners.Where(o => o.IsNonProfit == true),
            _ => owners,
        };
        var enrollments = _context.FacilityEnrollment.AsNoTracking().Where(e => e.Ccn != null);
        if (query.FacilityType is { } type)
        {
            enrollments = enrollments.Where(e => e.FacilityType == type);
        }

        var rows = await (
            from e in enrollments
            join f in _context.Facility.AsNoTracking() on e.Ccn equals f.Ccn
            join z in _context.ZipGeo.AsNoTracking() on f.PostalCode!.Substring(0, 5) equals z.Zip5
            where z.Latitude != null && z.Longitude != null && owners.Any(o => o.EnrollmentId == e.EnrollmentId)
            select new { e.EnrollmentId, e.Ccn, e.OrganizationName, e.FacilityType, f.City, f.State, z.Latitude, z.Longitude })
            .ToListAsync();
        var items = rows
            .GroupBy(x => x.Ccn!, StringComparer.Ordinal)
            .Select(g => g.OrderBy(x => x.EnrollmentId, StringComparer.Ordinal).First())
            .OrderBy(x => x.Ccn, StringComparer.Ordinal)
            .Select(x => new MapPointModel
            {
                Id = x.Ccn!, Name = x.OrganizationName, Detail = x.FacilityType.ToString(), City = x.City, State = x.State, Ccn = x.Ccn, Latitude = x.Latitude!.Value, Longitude = x.Longitude!.Value,
            })
            .ToList();
        _localCache.GetOrAdd(key, items, CacheTime);
        return new ListItemsModel<MapPointModel> { Items = items };
    }

    private async Task<List<MapPointModel>> VaPoints() =>
        (await _context.VaFacility.AsNoTracking()
            .Where(x => x.Latitude != null && x.Longitude != null)
            .Select(x => new { x.VaFacilityId, x.Name, x.Classification, x.City, x.State, x.Latitude, x.Longitude })
            .ToListAsync())
        .OrderBy(x => x.VaFacilityId, StringComparer.Ordinal)
        .Select(x => new MapPointModel
        {
            Id = x.VaFacilityId, Name = x.Name, Detail = x.Classification, City = x.City, State = x.State, Latitude = x.Latitude!.Value, Longitude = x.Longitude!.Value,
        })
        .ToList();

    private async Task<List<MapPointModel>> Points340B()
    {
        var now = _dateService.CurrentDate;
        var rows = await (
            from e in _context.Facility340BEntity.AsNoTracking()
            join z in _context.ZipGeo.AsNoTracking() on e.Zip5 equals z.Zip5
            where (e.TerminatedDate == null || e.TerminatedDate > now) && z.Latitude != null && z.Longitude != null
            select new { e.Entity340BId, e.Name, e.EntityType, e.City, e.State, e.Ccn, z.Latitude, z.Longitude })
            .ToListAsync();
        return rows
            .OrderBy(x => x.Entity340BId, StringComparer.Ordinal)
            .Select(x => new MapPointModel
            {
                Id = x.Entity340BId, Name = x.Name, Detail = x.EntityType, City = x.City, State = x.State, Ccn = x.Ccn, Latitude = x.Latitude!.Value, Longitude = x.Longitude!.Value,
            })
            .ToList();
    }
}
