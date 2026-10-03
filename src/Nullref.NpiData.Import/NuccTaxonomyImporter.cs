using System.Globalization;
using System.Text.RegularExpressions;
using CsvHelper;
using CsvHelper.Configuration;
using Microsoft.Extensions.Logging;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.Import;

/// <summary>One data row of the NUCC Health Care Provider Taxonomy CSV, cleaned.</summary>
internal sealed record NuccRow(string Code, string? Grouping, string Classification, string? Specialization, string DisplayName, string? Section);

/// <summary>
/// Loads the NUCC taxonomy code set (<c>nucc_taxonomy_NNN.csv</c> from nucc.org) into <see cref="Taxonomy"/>:
/// upsert by <c>Code</c> through EF, since the file has fewer than 1,000 rows. Codes missing from a newer file are
/// kept, because providers may still carry a retired code and the website should still name it.
/// </summary>
public sealed class NuccTaxonomyImporter(string connectionString, ILoggerFactory loggerFactory, TimeProvider timeProvider)
{
    private static readonly string[] RequiredColumns = ["Code", "Classification"];

    private readonly ILogger _logger = loggerFactory.CreateLogger<NuccTaxonomyImporter>();

    public async Task<TaxonomyImportResult> Run(string file, CancellationToken cancellationToken = default)
    {
        var (rows, rejections) = Parse(file);
        var version = VersionFromFileName(file);

        var options = new DbContextOptionsBuilder<DataContext>().UseNpiDataNpgsql(connectionString, loggerFactory).Options;
        await using var context = new DataContext(new ContextStartup(NppesImporter.AuditUser), options);

        var run = new ImportRun
        {
            FileName = Path.GetFileName(file),
            FileKind = ImportFileKindConstants.NuccTaxonomy,
            FileSizeBytes = new FileInfo(file).Length,
            StartedTimestamp = timeProvider.GetUtcNow().UtcDateTime,
            Status = ImportRunStatusConstants.Running,
        };
        context.ImportRun.Add(run);
        await context.SaveChangesAsync(cancellationToken);

        try
        {
            var result = await Upsert(context, rows, rejections.Count, cancellationToken);
            run.RowsRead = rows.Count + rejections.Count;
            run.Inserted = result.Inserted;
            run.Updated = result.Updated;
            run.Unchanged = result.Unchanged;
            run.Rejected = rejections.Count;
            run.Status = ImportRunStatusConstants.Succeeded;
            run.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
            run.Message = version is null ? null : $"NUCC taxonomy version {version}.";
            foreach (var (rowNumber, message) in rejections.Take(NppesImporter.MaxErrorsPerRun))
            {
                context.ImportRunError.Add(new ImportRunError { ImportRunId = run.Id, RowNumber = rowNumber, Message = message });
            }

            await context.SaveChangesAsync(cancellationToken);
            _logger.LogInformation("NUCC taxonomy {Version}: inserted {Inserted}, updated {Updated}, unchanged {Unchanged}, rejected {Rejected}", version, result.Inserted, result.Updated, result.Unchanged, rejections.Count);
            return result with { Rejected = rejections.Count, Version = version };
        }
        catch (Exception ex)
        {
            context.ChangeTracker.Clear();
            run.Status = ImportRunStatusConstants.Failed;
            run.FinishedTimestamp = timeProvider.GetUtcNow().UtcDateTime;
            run.Message = ex.Message;
            context.ImportRun.Update(run);
            await context.SaveChangesAsync(CancellationToken.None);
            throw;
        }
    }

    internal static async Task<TaxonomyImportResult> Upsert(DataContext context, IReadOnlyList<NuccRow> rows, int rejected, CancellationToken cancellationToken)
    {
        var existing = await context.Taxonomy.ToDictionaryAsync(x => x.Code, StringComparer.OrdinalIgnoreCase, cancellationToken);
        int inserted = 0, updated = 0, unchanged = 0;

        foreach (var row in rows)
        {
            if (!existing.TryGetValue(row.Code, out var entity))
            {
                var created = new Taxonomy
                {
                    Code = row.Code,
                    Grouping = row.Grouping,
                    Classification = row.Classification,
                    Specialization = row.Specialization,
                    DisplayName = row.DisplayName,
                    Section = row.Section,
                };
                context.Taxonomy.Add(created);
                existing[row.Code] = created;
                inserted++;
                continue;
            }

            if (entity.Grouping == row.Grouping && entity.Classification == row.Classification && entity.Specialization == row.Specialization
                && entity.DisplayName == row.DisplayName && entity.Section == row.Section)
            {
                unchanged++;
                continue;
            }

            entity.Grouping = row.Grouping;
            entity.Classification = row.Classification;
            entity.Specialization = row.Specialization;
            entity.DisplayName = row.DisplayName;
            entity.Section = row.Section;
            updated++;
        }

        await context.SaveChangesAsync(cancellationToken);
        return new TaxonomyImportResult(inserted, updated, unchanged, rejected, null);
    }

    /// <summary>Reads the NUCC CSV. Columns are found by name (the file has added columns over the years); a row without a code or classification is rejected.</summary>
    internal static (List<NuccRow> Rows, List<(int RowNumber, string Message)> Rejections) Parse(string file)
    {
        var configuration = new CsvConfiguration(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            BadDataFound = null,
            MissingFieldFound = null,
            HeaderValidated = null,
            PrepareHeaderForMatch = args => args.Header.Trim().ToLowerInvariant(),
        };

        using var reader = new StreamReader(file, new System.Text.UTF8Encoding(false), detectEncodingFromByteOrderMarks: true);
        using var csv = new CsvReader(reader, configuration);
        if (!csv.Read() || !csv.ReadHeader())
        {
            throw new NppesFormatException("The taxonomy file is empty.");
        }

        var headers = csv.HeaderRecord!.Select(x => x.Trim().ToLowerInvariant()).ToHashSet();
        var missing = RequiredColumns.Where(x => !headers.Contains(x.ToLowerInvariant())).ToList();
        if (missing.Count > 0)
        {
            throw new NppesFormatException($"The file is not a NUCC taxonomy CSV: missing column(s) {string.Join(", ", missing)}.");
        }

        var rows = new List<NuccRow>();
        var rejections = new List<(int, string)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var number = 0;
        while (csv.Read())
        {
            number++;
            var code = Normalizer.Clean(csv.GetField("code"), Taxonomy.MaxLengthValues.Code, out _);
            var classification = Normalizer.Clean(csv.GetField("classification"), Taxonomy.MaxLengthValues.Classification, out _);
            if (code is null || classification is null)
            {
                rejections.Add((number, "The row has no Code or no Classification."));
                continue;
            }

            if (!seen.Add(code))
            {
                rejections.Add((number, $"Code {code} appears more than once; the first row is used."));
                continue;
            }

            var grouping = Normalizer.Clean(csv.GetField("grouping"), Taxonomy.MaxLengthValues.Grouping, out _);
            var specialization = Normalizer.Clean(csv.GetField("specialization"), Taxonomy.MaxLengthValues.Specialization, out _);
            var displayName = headers.Contains("display name")
                ? Normalizer.Clean(csv.GetField("display name"), Taxonomy.MaxLengthValues.DisplayName, out _)
                : null;
            displayName ??= specialization is null ? classification : $"{classification} - {specialization}";
            var section = Normalizer.Clean(headers.Contains("section") ? csv.GetField("section") : null, Taxonomy.MaxLengthValues.Section, out _);
            rows.Add(new NuccRow(code, grouping, classification, specialization, displayName, section));
        }

        return (rows, rejections);
    }

    /// <summary><c>nucc_taxonomy_250.csv</c> gives <c>250</c>; anything else gives <c>null</c>.</summary>
    internal static string? VersionFromFileName(string file)
    {
        var match = Regex.Match(Path.GetFileNameWithoutExtension(file), @"(\d+(?:_\d+)?)$");
        return match.Success ? match.Groups[1].Value : null;
    }
}

public sealed record TaxonomyImportResult(int Inserted, int Updated, int Unchanged, int Rejected, string? Version);
