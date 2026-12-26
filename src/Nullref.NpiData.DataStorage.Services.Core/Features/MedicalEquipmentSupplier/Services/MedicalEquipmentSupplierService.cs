using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Services;

public interface IMedicalEquipmentSupplierService
{
    /// <summary>Searches the CMS Medical Equipment Suppliers directory by name or city, state, ZIP code and kinds of equipment.</summary>
    [QueryMethod]
    Task<PaginatedResponseModel<MedicalEquipmentSupplierListModel>> Get(MedicalEquipmentSupplierListQueryModel query);

    /// <summary>One supplier location by CMS's id, with every kind of equipment it lists.</summary>
    [QueryMethod("Find")]
    Task<MedicalEquipmentSupplierModel> Get(string supplierId);

    /// <summary>The kinds of equipment and supplies in the directory with the number of locations that carry each.</summary>
    [QueryMethod("GetCategories")]
    Task<ListItemsModel<MedicalEquipmentSupplierCategoryCountModel>> GetCategories();
}

/// <summary>Read-only access to the Medical Equipment Suppliers lookup (no NPI, so no link to providers).</summary>
[ScopedLifetime]
public class MedicalEquipmentSupplierService : ServiceBase, IMedicalEquipmentSupplierService
{
    internal const string CategoryCacheKey = "equipment-supplier-categories";

    /// <summary>The grouping reads every category row (about 700,000 on the real file, 0.5 s), and the list changes only when the importer reloads the directory.</summary>
    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(1);

    public MedicalEquipmentSupplierService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PaginatedResponseModel<MedicalEquipmentSupplierListModel>> Get(MedicalEquipmentSupplierListQueryModel query)
    {
        query.Validate();
        var states = query.StateFilter?.Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        var lambda = _context.MedicalEquipmentSupplier.AsNoTracking()
            .WhereAnyEqualCi(_context.Database, states, x => x.State);

        if (query.Zip5Filter?.Trim() is { Length: 5 } zip)
        {
            lambda = lambda.Where(x => x.Zip5 == zip);
        }

        if (query.AcceptsAssignment == true)
        {
            lambda = lambda.Where(x => x.AcceptsAssignment == true);
        }

        foreach (var category in (query.CategoryFilter ?? []).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var wanted = category;
            lambda = lambda.Where(x => x.CategoryList.Any(c => c.Category == wanted));
        }

        foreach (var token in Tokens(query.Search))
        {
            lambda = lambda.WhereContainsCi(_context.Database, token, x => x.BusinessName, x => x.PracticeName, x => x.City);
        }

        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

        return await lambda
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel(cacher);
    }

    public async Task<MedicalEquipmentSupplierModel> Get(string supplierId)
    {
        supplierId = (supplierId ?? string.Empty).Trim();
        if (supplierId.Length is 0 or > DbEntity.MedicalEquipmentSupplier.MaxLengthValues.SupplierId || !supplierId.All(char.IsAsciiDigit))
            throw new RequestValidationException(nameof(supplierId), "The supplier id must be 1 to 12 digits.");

        var supplier = await _context.MedicalEquipmentSupplier.AsNoTracking()
            .FirstOrDefaultAsync(x => x.SupplierId == supplierId)
            .ThrowIfNotFoundAsync(nameof(_context.MedicalEquipmentSupplier));
        var categories = await _context.MedicalEquipmentSupplierCategory.AsNoTracking().Where(x => x.SupplierId == supplier.Id).Select(x => x.Category).ToListAsync();
        return supplier.ToModel(categories);
    }

    public async Task<ListItemsModel<MedicalEquipmentSupplierCategoryCountModel>> GetCategories()
    {
        if (_localCache.TryGet(CategoryCacheKey, out List<MedicalEquipmentSupplierCategoryCountModel>? cached) && cached is not null)
        {
            return new ListItemsModel<MedicalEquipmentSupplierCategoryCountModel> { Items = cached };
        }

        var rows = await _context.MedicalEquipmentSupplierCategory.AsNoTracking()
            .GroupBy(x => x.Category)
            .Select(g => new { Category = g.Key, Count = g.Count() })
            .ToListAsync();
        var items = rows
            .OrderBy(x => x.Category, StringComparer.OrdinalIgnoreCase)
            .Select(x => new MedicalEquipmentSupplierCategoryCountModel { Category = x.Category, SupplierCount = x.Count })
            .ToList();
        _localCache.GetOrAdd(CategoryCacheKey, items, CacheTime);
        return new ListItemsModel<MedicalEquipmentSupplierCategoryCountModel> { Items = items };
    }

    private static IEnumerable<string> Tokens(string? text)
        => (text ?? string.Empty)
            .Split([' ', ',', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(5);
}
