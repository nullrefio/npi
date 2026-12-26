using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.ImportRun.Services;

public interface IImportRunService
{
    [QueryMethod]
    Task<PaginatedResponseModel<ImportRunListModel>> Get(ImportRunListQueryModel query);

    [QueryMethod("Find")]
    Task<ImportRunModel> Get(Guid id);

    /// <summary>The last successful NPPES import (full or weekly): the "data current as of" the website shows.</summary>
    [QueryMethod("Latest")]
    Task<ImportRunModel> Get();

    /// <summary>The last successful run of one source (for example the last LEIE load): the "as of" date of one profile section. When the source has never loaded or is not a source, returns an empty run whose Errors holds a "Not found." entry.</summary>
    [QueryMethod("LatestBySource")]
    Task<ImportRunModel> Get(ImportFileKindConstants fileKind);

    /// <summary>The last successful run of every source that has one, for the About page's sources table. Newest first.</summary>
    [QueryMethod("Sources")]
    Task<ListItemsModel<ImportRunListModel>> Sources();

    /// <summary>The state Medicaid exclusion lists that are loaded, one per state and list, with what each holds. Anonymous, for the About page's coverage table.</summary>
    [QueryMethod("StateExclusionCoverage")]
    Task<ListItemsModel<StateExclusionCoverageModel>> StateExclusionCoverage();
}

/// <summary>Read-only access to the importer's run history.</summary>
[ScopedLifetime]
public class ImportRunService : ServiceBase, IImportRunService
{
    private static readonly ImportFileKindConstants[] ProviderFileKinds = [ImportFileKindConstants.NppesFull, ImportFileKindConstants.NppesWeekly];

    public ImportRunService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PaginatedResponseModel<ImportRunListModel>> Get(ImportRunListQueryModel query)
    {
        query.Validate();
        var lambda = _context.ImportRun.AsNoTracking()
            .WhereAnyMatch(query.StatusFilter, x => x.Status)
            .WhereAnyMatch(query.FileKindFilter, x => x.FileKind);
        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

        return await lambda
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel(cacher);
    }

    public async Task<ImportRunModel> Get(Guid id)
    {
        return await _context.ImportRun.AsNoTracking()
            .Include(x => x.ImportRunErrorList)
            .FirstOrDefaultAsync(x => x.Id == id)
            .ThrowIfNotFoundAsync(nameof(_context.ImportRun))
            .ReturnAsync(x => x.ToModel());
    }

    public async Task<ImportRunModel> Get()
    {
        return await _context.ImportRun.AsNoTracking()
            .Include(x => x.ImportRunErrorList)
            .Where(x => x.Status == ImportRunStatusConstants.Succeeded && ProviderFileKinds.Contains(x.FileKind))
            .OrderByDescending(x => x.FinishedTimestamp)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync()
            .ThrowIfNotFoundAsync(nameof(_context.ImportRun))
            .ReturnAsync(x => x.ToModel());
    }

    public async Task<ImportRunModel> Get(ImportFileKindConstants fileKind)
    {
        if (fileKind == ImportFileKindConstants.Unknown || !Enum.IsDefined(fileKind))
            return NotFoundModel(fileKind);

        var run = await _context.ImportRun.AsNoTracking()
            .Include(x => x.ImportRunErrorList)
            .Where(x => x.Status == ImportRunStatusConstants.Succeeded && x.FileKind == fileKind)
            .OrderByDescending(x => x.FinishedTimestamp)
            .ThenByDescending(x => x.Id)
            .FirstOrDefaultAsync();

        return run?.ToModel() ?? NotFoundModel(fileKind);
    }

    private static ImportRunModel NotFoundModel(ImportFileKindConstants fileKind)
    {
        return new ImportRunModel
        {
            FileKind = fileKind,
            Errors = [new ImportRunErrorModel { Message = "Not found." }],
        };
    }

    public async Task<ListItemsModel<ImportRunListModel>> Sources()
    {
        // The latest succeeded run of each kind, as one statement: a run is the latest of its kind when no other
        // succeeded run of that kind finished after it (ties broken by id).
        var latest = await _context.ImportRun.AsNoTracking()
            .Where(x => x.Status == ImportRunStatusConstants.Succeeded)
            .Where(x => !_context.ImportRun.Any(y => y.Status == ImportRunStatusConstants.Succeeded && y.FileKind == x.FileKind
                && (y.FinishedTimestamp > x.FinishedTimestamp || (y.FinishedTimestamp == x.FinishedTimestamp && y.Id.CompareTo(x.Id) > 0))))
            .OrderByDescending(x => x.FinishedTimestamp)
            .ToListAsync();

        return new ListItemsModel<ImportRunListModel> { Items = latest.Select(x => x.ToListModel()).ToList() };
    }

    public async Task<ListItemsModel<StateExclusionCoverageModel>> StateExclusionCoverage()
    {
        var rows = await _context.ProviderStateMedicaidExclusion.AsNoTracking()
            .GroupBy(x => new { x.StateCode, x.ListName })
            .Select(g => new { g.Key.StateCode, g.Key.ListName, Listings = g.Count(), Providers = g.Select(x => x.ProviderId).Distinct().Count(), Loaded = g.Max(x => x.ModifiedTimestamp) })
            .OrderBy(x => x.StateCode)
            .ToListAsync();

        return new ListItemsModel<StateExclusionCoverageModel>
        {
            Items = rows.Select(x => new StateExclusionCoverageModel
            {
                StateCode = x.StateCode,
                ListName = x.ListName,
                Listings = x.Listings,
                Providers = x.Providers,
                LoadedTimestamp = x.Loaded.ToLocalDateTime(),
            }).ToList(),
        };
    }
}
