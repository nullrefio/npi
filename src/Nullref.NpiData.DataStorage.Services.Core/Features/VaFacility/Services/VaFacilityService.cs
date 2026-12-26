using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.VaFacility.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.VaFacility.Services;

public interface IVaFacilityService
{
    /// <summary>Searches the VA health facilities by name, city or id, optionally by state.</summary>
    [QueryMethod]
    Task<PaginatedResponseModel<VaFacilityModel>> Get(VaFacilityListQueryModel query);

    /// <summary>One VA facility by its Lighthouse id (for example <c>vha_508</c>).</summary>
    [QueryMethod("Find")]
    Task<VaFacilityModel> Get(string vaFacilityId);
}

/// <summary>Read-only access to the VA health facility lookup (plan W8.2).</summary>
[ScopedLifetime]
public class VaFacilityService : ServiceBase, IVaFacilityService
{
    public VaFacilityService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PaginatedResponseModel<VaFacilityModel>> Get(VaFacilityListQueryModel query)
    {
        query.Validate();
        var states = query.StateFilter?.Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        var lambda = _context.VaFacility.AsNoTracking()
            .WhereAnyEqualCi(_context.Database, states, x => x.State);

        foreach (var token in Tokens(query.Search))
        {
            lambda = lambda.WhereContainsCi(_context.Database, token, x => x.Name, x => x.City, x => x.VaFacilityId);
        }

        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

        return await lambda
            .Mapper(query, x => ToModel(x))
            .ApplySort()
            .ToPagedModel(cacher);
    }

    public async Task<VaFacilityModel> Get(string vaFacilityId)
    {
        var id = (vaFacilityId ?? string.Empty).Trim();
        if (id.Length is 0 or > DbEntity.VaFacility.MaxLengthValues.VaFacilityId || !id.All(c => char.IsAsciiLetterOrDigit(c) || c == '_'))
            throw new RequestValidationException(nameof(vaFacilityId), "The VA facility id must be letters, digits or underscores (at most 20).");

        var facility = await _context.VaFacility.AsNoTracking()
            .FirstOrDefaultAsync(x => x.VaFacilityId == id)
            .ThrowIfNotFoundAsync(nameof(_context.VaFacility));
        return ToModel(facility);
    }

    private static VaFacilityModel ToModel(DbEntity.VaFacility item) =>
        new()
        {
            VaFacilityId = item.VaFacilityId,
            Name = item.Name,
            Classification = item.Classification,
            AddressLine1 = item.AddressLine1,
            City = item.City,
            State = item.State,
            Zip5 = item.Zip5,
            Phone = item.Phone,
            Latitude = item.Latitude,
            Longitude = item.Longitude,
            Services = item.Services,
        };

    private static IEnumerable<string> Tokens(string? text)
        => (text ?? string.Empty)
            .Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(5);
}
