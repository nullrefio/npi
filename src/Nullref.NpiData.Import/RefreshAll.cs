using System.Text.RegularExpressions;
using Microsoft.Extensions.Logging;
using Npgsql;
using Nullref.NpiData.Import.Sources;
using Nullref.NpiData.Infrastructure.Ops;

namespace Nullref.NpiData.Import;

/// <summary>What <c>refresh-all</c> will do for one source.</summary>
public sealed record RefreshStep(string Source, string? File, int? DataYear, bool Import, string Reason);

/// <summary>
/// The plan behind <c>refresh-all</c> (plan E9): which enrichment sources have a new file in a drop folder. A file belongs to a source when its name
/// starts with the source's name (<c>OigLeie.csv</c>, <c>CmsPartDByProvider_2023.csv</c>); a yearly source also takes its data year from a trailing
/// <c>_yyyy</c> in the name (or <c>--DataYear</c>). A file counts as new unless a run of the same kind already succeeded with the same file name and
/// size, so running the command again changes nothing. The order is the dependency-safe one: lookups first, then the sources keyed by NPI, then the
/// license boards. NPPES itself is not here: <c>update</c> owns it (monthly full and weekly files), and the ZIP location fill runs right after it.
/// </summary>
public static class RefreshPlanner
{
    /// <summary>Sources in load order. The planner only reads the registry for the source object, never for the order.</summary>
    public static readonly string[] Order =
    [
        nameof(ImportFileKindConstants.CensusZctaCounty),
        nameof(ImportFileKindConstants.CensusCbsaDelineation),
        nameof(ImportFileKindConstants.CensusAcs),
        nameof(ImportFileKindConstants.BlsOews),
        nameof(ImportFileKindConstants.CmsFacility),
        nameof(ImportFileKindConstants.CmsClinicians),
        nameof(ImportFileKindConstants.CmsFacilityAffiliation),
        nameof(ImportFileKindConstants.CmsFacilityEnrollment),
        nameof(ImportFileKindConstants.CmsFacilityOwners),
        nameof(ImportFileKindConstants.CmsHospitalCostReport),
        nameof(ImportFileKindConstants.CmsPbjNurseStaffing),
        nameof(ImportFileKindConstants.CmsNursingHomeProviderInfo),
        nameof(ImportFileKindConstants.OigLeie),
        nameof(ImportFileKindConstants.GsaSamExclusions),
        "StateMedicaidNy",
        "StateMedicaidAz",
        "StateMedicaidIa",
        "StateMedicaidMa",
        "StateMedicaidMd",
        nameof(ImportFileKindConstants.CmsPublicEnrollment),
        nameof(ImportFileKindConstants.CmsPpefReassignment),
        nameof(ImportFileKindConstants.CmsPpefPracticeLocation),
        nameof(ImportFileKindConstants.CmsPpefSecondarySpecialty),
        nameof(ImportFileKindConstants.CmsPpefAdditionalNpi),
        nameof(ImportFileKindConstants.CmsOrderReferring),
        nameof(ImportFileKindConstants.CmsOptOut),
        nameof(ImportFileKindConstants.CmsOtpProviders),
        nameof(ImportFileKindConstants.CmsMipsClinician),
        nameof(ImportFileKindConstants.CmsTaxonomyCrosswalk),
        nameof(ImportFileKindConstants.CmsRevoked),
        nameof(ImportFileKindConstants.CmsPendingPhysician),
        nameof(ImportFileKindConstants.CmsPendingNonPhysician),
        nameof(ImportFileKindConstants.CmsRevalidationDue),
        nameof(ImportFileKindConstants.CmsDmeSuppliers),
        nameof(ImportFileKindConstants.CmsUtilizationByProvider),
        nameof(ImportFileKindConstants.CmsUtilizationByService),
        nameof(ImportFileKindConstants.CmsPartDByProvider),
        nameof(ImportFileKindConstants.HrsaHpsa),
        nameof(ImportFileKindConstants.HrsaMuaP),
        nameof(ImportFileKindConstants.HrsaHealthCenterSites),
        nameof(ImportFileKindConstants.Hrsa340B),
        nameof(ImportFileKindConstants.VaFacilities),
        "CmsOpenPaymentsGeneral",
        "CmsOpenPaymentsResearch",
        "CmsOpenPaymentsOwnership",
        nameof(ImportFileKindConstants.StateBoardTx),
        nameof(ImportFileKindConstants.StateBoardCa),
        nameof(ImportFileKindConstants.StateBoardWa),
        nameof(ImportFileKindConstants.StateBoardDe),
    ];

    private static readonly Regex YearSuffix = new(@"_(?<y>(19|20)\d\d)(?=\.|_|$)", RegexOptions.Compiled);

    /// <param name="files">File names (not paths) in the drop folder with their sizes.</param>
    /// <param name="loaded">Succeeded runs as (kind, file name, size).</param>
    /// <param name="only">When set, plan just these sources (<c>--Only</c>); the rest are left out of the plan altogether.</param>
    /// <param name="force">Load the file even when the same file was already loaded (<c>--Force</c>).</param>
    public static IReadOnlyList<RefreshStep> Plan(
        IReadOnlyCollection<(string Name, long Size)> files,
        IReadOnlySet<(ImportFileKindConstants Kind, string File, long Size)> loaded,
        int? dataYear,
        IReadOnlySet<string>? only = null,
        bool force = false)
    {
        if (force)
        {
            loaded = new HashSet<(ImportFileKindConstants, string, long)>();
        }

        var steps = new List<RefreshStep>();
        foreach (var name in Order)
        {
            if (only is not null && !only.Contains(name))
            {
                continue;
            }

            var source = SourceRegistry.Find(name) as ISnapshotImportSource;
            if (source is null)
            {
                steps.Add(new RefreshStep(name, null, null, false, "source is not registered"));
                continue;
            }

            var candidates = files
                .Where(f => f.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase) && NextCharIsBoundary(f.Name, name.Length))
                .OrderByDescending(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (candidates.Count == 0)
            {
                steps.Add(new RefreshStep(name, null, null, false, "no file in the folder"));
                continue;
            }

            if (source.AcceptsSeveralFiles)
            {
                // a family of files (six facility types): every new one, in name order, each its own run
                foreach (var (familyFile, familySize) in candidates.OrderBy(f => f.Name, StringComparer.OrdinalIgnoreCase))
                {
                    steps.Add(loaded.Contains((source.Kind, familyFile, familySize))
                        ? new RefreshStep(name, familyFile, null, false, "already loaded")
                        : new RefreshStep(name, familyFile, null, true, "new file"));
                }

                continue;
            }

            // several files for one source (two years, say): the last by name, which for _yyyy names is the latest year
            var (file, size) = candidates[0];
            if (loaded.Contains((source.Kind, file, size)))
            {
                steps.Add(new RefreshStep(name, file, null, false, "already loaded"));
                continue;
            }

            int? year = null;
            if (source.RequiresDataYear)
            {
                year = YearSuffix.Match(file) is { Success: true } m ? int.Parse(m.Groups["y"].Value, System.Globalization.CultureInfo.InvariantCulture) : dataYear;
                if (year is null)
                {
                    steps.Add(new RefreshStep(name, file, null, false, "needs a data year: name the file Source_yyyy.csv or pass --DataYear"));
                    continue;
                }
            }

            steps.Add(new RefreshStep(name, file, year, true, "new file"));
        }

        return steps;
    }

    /// <summary>The character after the source's name must not continue another source's name (<c>CmsOpenPayments</c> style prefixes stay apart).</summary>
    private static bool NextCharIsBoundary(string file, int length) => file.Length == length || !char.IsLetterOrDigit(file[length]);
}

/// <summary>Runs <see cref="RefreshPlanner"/>'s plan, one source after another; a failed source is reported and the rest still run.</summary>
public sealed class RefreshAllRunner(string connectionString, ILoggerFactory loggerFactory, IOpsNotifier? notifier = null)
{
    public async Task<IReadOnlyList<RefreshStep>> Plan(string directory, int? dataYear, IReadOnlySet<string>? only = null, bool force = false, CancellationToken cancellationToken = default)
    {
        var files = new DirectoryInfo(directory).EnumerateFiles().Select(f => (f.Name, f.Length)).ToList();
        return RefreshPlanner.Plan(files, await Loaded(cancellationToken), dataYear, only, force);
    }

    private async Task<IReadOnlySet<(ImportFileKindConstants, string, long)>> Loaded(CancellationToken cancellationToken)
    {
        var set = new HashSet<(ImportFileKindConstants, string, long)>();
        await using var connection = new NpgsqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);
        await using var command = new NpgsqlCommand("SELECT file_kind, file_name, file_size_bytes FROM public.import_run WHERE status = 2", connection);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            set.Add(((ImportFileKindConstants)reader.GetInt32(0), reader.GetString(1), reader.GetInt64(2)));
        }

        return set;
    }

    /// <summary>Returns the number of sources that failed.</summary>
    public async Task<int> Run(string directory, IReadOnlyList<RefreshStep> plan, CancellationToken cancellationToken = default)
    {
        var failed = 0;
        foreach (var step in plan.Where(x => x.Import))
        {
            try
            {
                var source = (ISnapshotImportSource)SourceRegistry.Find(step.Source)!;
                var result = await new SnapshotImporter(connectionString, loggerFactory, TimeProvider.System).Run(
                    source,
                    new SnapshotImportOptions { File = Path.Combine(directory, step.File!), SourceDataYear = step.DataYear },
                    cancellationToken);
                Console.WriteLine($"SOURCE={step.Source} FILE={step.File} ROWS={result.RowsRead} INSERTED={result.Inserted} UNMATCHED={result.Unmatched} REJECTED={result.Rejected} {(result.Finished ? "DONE" : "STOPPED_EARLY")}");
                if (!result.Finished)
                {
                    failed++;
                }
                else if (notifier is not null)
                {
                    await OpsChecks.CheckUnmatchedSpike(connectionString, source.Kind, notifier, loggerFactory.CreateLogger("Ops"), cancellationToken);
                }
            }
            catch (Exception ex) when (ex is SourceFormatException or IOException)
            {
                failed++;
                Console.WriteLine($"SOURCE={step.Source} FILE={step.File} FAILED {ex.Message}");
            }
        }

        return failed;
    }
}
