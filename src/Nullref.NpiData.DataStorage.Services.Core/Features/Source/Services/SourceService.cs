using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Ops;
using Nullref.NpiData.DataStorage.Services.Core.Features.Source.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Source.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Source.Services;

public interface ISourceService
{
    /// <summary>Every data source, grouped, with the state of its last load, its freshness against the configured cadence and its match rate. Anonymous; carries no provider data.</summary>
    [QueryMethod]
    Task<SourceCatalogModel> Get();

    /// <summary>One source by name (for example <c>OigLeie</c>). An unknown name is a 404.</summary>
    [QueryMethod("Find")]
    Task<SourceModel> Get(ImportFileKindConstants kind);
}

/// <summary>
/// The source catalog: the descriptions in <see cref="SourceCatalog"/> joined to the newest successful run of each kind in <c>import_run</c>, and to
/// <see cref="SourceFreshnessEvaluator"/> for the sources the <c>SourceCadence</c> setting monitors. Nothing here reads provider data.
/// </summary>
[ScopedLifetime]
public class SourceService : ServiceBase, ISourceService
{
    private readonly SourceCadenceSettings _settings;

    public SourceService(IServiceConfiguration serviceConfiguration, SourceCadenceSettings settings)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<SourceCatalogModel> Get()
    {
        var now = _dateService.CurrentDate;
        var models = await Build(now);

        var groups = SourceCatalog.Groups
            .Select(g => new SourceGroupModel
            {
                Title = g.Title,
                Value = g.Value,
                Sources = models.Where(x => x.Group == g.Title).ToList(),
            })
            .Where(g => g.Sources.Count > 0)
            .ToList();

        return new SourceCatalogModel
        {
            CheckedTimestamp = now.ToLocalDateTime(),
            SourceCount = models.Count,
            LoadedCount = models.Count(x => x.LastLoadedTimestamp is not null),
            FreshCount = models.Count(x => x.State == SourceFreshnessConstants.Fresh),
            StaleCount = models.Count(x => x.State == SourceFreshnessConstants.Stale),
            Groups = groups,
        };
    }

    public async Task<SourceModel> Get(ImportFileKindConstants kind)
    {
        if (SourceCatalog.Find(kind) is null)
        {
            throw new EntityNotFoundException($"source:{kind}");
        }

        var models = await Build(_dateService.CurrentDate);
        return models.First(x => x.Kind == kind);
    }

    private sealed record LatestRun(ImportFileKindConstants Kind, DateTime? Finished, DateTime? AsOf, int? DataYear, int RowsRead, int Rejected, int Unmatched);

    private async Task<List<SourceModel>> Build(DateTime now)
    {
        // The newest successful run of each kind, as one statement (ties on the finish time are broken by id).
        // Picked in memory, one row per kind: a statement that excludes "the newer run" returns two rows for a kind whose newest runs have no finish time (NULL is
        // never greater than NULL), and a dictionary over two rows of one kind was a 500 on /source. Runs with a finish time win over those without; ties go to the larger id.
        var succeeded = await _context.ImportRun.AsNoTracking()
            .Where(x => x.Status == ImportRunStatusConstants.Succeeded)
            .Select(x => new { x.Id, Run = new LatestRun(x.FileKind, x.FinishedTimestamp, x.SourceAsOfDate, x.SourceDataYear, x.RowsRead, x.Rejected, x.Unmatched) })
            .ToListAsync();
        var runs = succeeded
            .GroupBy(x => x.Run.Kind)
            .Select(g => g.OrderByDescending(x => x.Run.Finished ?? DateTime.MinValue).ThenByDescending(x => x.Id).First().Run)
            .ToList();
        var byKind = runs.ToDictionary(x => x.Kind);

        var lastSucceeded = runs.Where(x => x.Finished is not null).ToDictionary(x => x.Kind, x => x.Finished!.Value);
        var freshness = SourceFreshnessEvaluator.Evaluate(_settings, lastSucceeded, now).ToDictionary(x => x.Kind);

        return SourceCatalog.Entries.Select(entry =>
        {
            // NPPES is one registry loaded two ways: the registry's own date is the newer of its full and weekly loads, as everywhere else on the site.
            var run = entry.Kind == ImportFileKindConstants.NppesFull ? Newer(byKind.GetValueOrDefault(entry.Kind), byKind.GetValueOrDefault(ImportFileKindConstants.NppesWeekly)) : byKind.GetValueOrDefault(entry.Kind);
            freshness.TryGetValue(entry.Kind, out var monitored);

            var isRegistry = entry.Kind is ImportFileKindConstants.NppesFull or ImportFileKindConstants.NppesWeekly;
            var matchesByNpi = entry.KeyedBy == SourceKeyConstants.Npi && !isRegistry;
            var readable = run is null ? 0 : run.RowsRead - run.Rejected;

            return new SourceModel
            {
                Kind = entry.Kind,
                Name = entry.Name,
                Publisher = entry.Publisher,
                Group = entry.Group,
                KeyedBy = entry.KeyedBy,
                UpdateSchedule = entry.UpdateSchedule,
                Coverage = entry.Coverage,
                OfficialUrl = entry.OfficialUrl,
                State = monitored?.State ?? SourceFreshnessConstants.Unknown,
                CadenceHours = monitored is null ? null : (int)monitored.Cadence.TotalHours,
                LastLoadedTimestamp = run?.Finished?.ToLocalDateTime(),
                DueByTimestamp = monitored?.DueBy?.ToLocalDateTime(),
                SourceAsOfDate = run?.AsOf?.ToLocalDate(),
                SourceDataYear = run?.DataYear,
                RowsRead = run?.RowsRead,
                Rejected = run?.Rejected,
                Unmatched = matchesByNpi ? run?.Unmatched : null,
                MatchedShare = matchesByNpi && readable > 0 ? Math.Round(Math.Clamp(1.0 - (double)run!.Unmatched / readable, 0.0, 1.0), 4) : null,
            };
        }).ToList();
    }

    private static LatestRun? Newer(LatestRun? a, LatestRun? b)
        => a is null ? b : b is null ? a : (b.Finished ?? DateTime.MinValue) > (a.Finished ?? DateTime.MinValue) ? b : a;
}
