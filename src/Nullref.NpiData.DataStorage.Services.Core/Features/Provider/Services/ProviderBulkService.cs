using Microsoft.Extensions.Logging;
using System.Text;
using NodaTime;
using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;

public interface IProviderBulkService
{
    /// <summary>Checks a list of NPIs (with optional last name and license) and returns one CSV row per input row. Off unless <c>Features:BulkVerify</c> is on: answers "not found".</summary>
    [QueryMethod("VerifyBatch")]
    Task<ProviderBulkCsvModel> Verify(ProviderVerifyBatchModel model);

    /// <summary>The same check for a CSV the caller uploaded.</summary>
    [QueryMethod("VerifyBatchCsv")]
    Task<ProviderBulkCsvModel> Verify(ProviderVerifyBatchCsvModel model);

    /// <summary>The first 10,000 rows of a provider search as CSV, in the search's own order.</summary>
    [QueryMethod("Export")]
    Task<ProviderBulkCsvModel> Export(ProviderListQueryModel query);
}

/// <summary>
/// Bulk reads (plan W4). Both operations go through <see cref="IProviderService"/>, so a row here is exactly what the single-provider and search
/// endpoints say. Nothing is stored and nothing but a row count is logged: the list a caller sends is theirs.
/// </summary>
/// <remarks>
/// Verify runs in chunks of <see cref="ChunkRows"/> rows; each chunk looks its distinct NPIs up through the same query as <c>FindMany</c>
/// (<see cref="ProviderBatchQueryModel.BatchMaxItems"/> at a time) and its license numbers with one query against the board files.
/// </remarks>
[ScopedLifetime]
public class ProviderBulkService : ServiceBase, IProviderBulkService
{
    public const int ChunkRows = 500;

    /// <summary>The most rows an export holds: the same as the deepest page a search can reach (plan W-D6).</summary>
    public const int ExportMaxRows = ProviderListQueryModel.MaxResultWindow;

    internal static readonly string[] VerifyHeader =
    [
        "row", "npi", "npi_valid", "found", "status", "deactivation_date", "last_name_match", "name", "credential", "primary_taxonomy",
        "excluded", "exclusion_sources", "medicare_status", "license_found", "license_status", "license_expiration",
        "as_of_nppes", "as_of_oig_leie", "as_of_cms_enrollment", "as_of_cms_opt_out", "as_of_cms_revoked", "as_of_license_board",
    ];

    internal static readonly string[] ExportHeader =
    [
        "npi", "name", "entity_type", "last_name", "first_name", "organization_name", "credential", "sex", "primary_taxonomy_code", "primary_taxonomy",
        "practice_city", "practice_state", "practice_postal_code", "practice_phone", "status", "excluded", "enumeration_date", "last_update_date",
        "as_of_nppes", "as_of_oig_leie",
    ];

    private static readonly ImportFileKindConstants[] NppesKinds = [ImportFileKindConstants.NppesFull, ImportFileKindConstants.NppesWeekly];

    private static readonly ImportFileKindConstants[] SourceKinds =
    [
        ImportFileKindConstants.NppesFull, ImportFileKindConstants.NppesWeekly, ImportFileKindConstants.OigLeie, ImportFileKindConstants.GsaSamExclusions, ImportFileKindConstants.CmsPublicEnrollment,
        ImportFileKindConstants.CmsOptOut, ImportFileKindConstants.CmsRevoked, ImportFileKindConstants.StateBoardTx, ImportFileKindConstants.StateBoardCa, ImportFileKindConstants.StateBoardWa, ImportFileKindConstants.StateBoardDe,
    ];

    private readonly IProviderService _providers;
    private readonly FeatureSettings _features;

    public ProviderBulkService(IServiceConfiguration serviceConfiguration, IProviderService providers, FeatureSettings features)
        : base(serviceConfiguration)
    {
        _providers = providers.ThrowIfArgumentNull();
        _features = features.ThrowIfArgumentNull();
    }

    public Task<ProviderBulkCsvModel> Verify(ProviderVerifyBatchCsvModel model)
    {
        RequireFeature();
        model.Validate();
        return Run(ParseRows(model.Csv));
    }

    public Task<ProviderBulkCsvModel> Verify(ProviderVerifyBatchModel model)
    {
        RequireFeature();
        model.Validate();
        return Run(model.Rows);
    }

    private void RequireFeature()
    {
        if (!_features.BulkVerify)
            throw new EntityNotFoundException("verify-batch");
    }

    /// <summary>Reads the uploaded CSV into rows: columns by header name (any case), or one NPI per line when the first line is already an NPI.</summary>
    private static List<ProviderVerifyBatchRowModel> ParseRows(string csv)
    {
        List<List<string>> records;
        try
        {
            records = BulkCsv.Read(csv);
        }
        catch (FormatException e)
        {
            throw new RequestValidationException(nameof(ProviderVerifyBatchCsvModel.Csv), e.Message);
        }

        if (records.Count == 0)
            throw new RequestValidationException(nameof(ProviderVerifyBatchCsvModel.Csv), "The file has no rows.");

        var columns = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var first = records[0];
        var hasHeader = first.Any(x => x.Length > 0 && !x.All(char.IsDigit));
        if (hasHeader)
        {
            for (var i = 0; i < first.Count; i++)
            {
                var name = first[i].Trim().Replace(' ', '_').Replace('-', '_');
                columns.TryAdd(name, i);
            }

            if (!columns.ContainsKey("npi"))
                throw new RequestValidationException(nameof(ProviderVerifyBatchCsvModel.Csv), "The first line must name an \"npi\" column.");
        }
        else
        {
            columns["npi"] = 0;
            columns["last_name"] = 1;
            columns["license_state"] = 2;
            columns["license_number"] = 3;
        }

        string? Get(List<string> record, string column)
            => columns.TryGetValue(column, out var index) && index < record.Count && record[index].Length > 0 ? record[index] : null;

        var rows = new List<ProviderVerifyBatchRowModel>();
        foreach (var record in records.Skip(hasHeader ? 1 : 0))
        {
            rows.Add(new ProviderVerifyBatchRowModel
            {
                Npi = Get(record, "npi"),
                LastName = Get(record, "last_name"),
                LicenseState = Get(record, "license_state"),
                LicenseNumber = Get(record, "license_number"),
            });
        }

        if (rows.Count == 0)
            throw new RequestValidationException(nameof(ProviderVerifyBatchCsvModel.Csv), "The file has a header but no rows.");

        new ProviderVerifyBatchModel { Rows = rows }.Validate();
        return rows;
    }

    private async Task<ProviderBulkCsvModel> Run(IReadOnlyList<ProviderVerifyBatchRowModel> rows)
    {
        var asOf = await LoadAsOfDates();
        var csv = new StringBuilder();
        csv.Append(BulkCsv.Line(VerifyHeader));

        for (var start = 0; start < rows.Count; start += ChunkRows)
        {
            var chunk = rows.Skip(start).Take(ChunkRows).ToList();
            var providers = await Lookup(chunk);
            var licenses = await LookupLicenses(chunk);
            for (var i = 0; i < chunk.Count; i++)
            {
                csv.Append(BulkCsv.Line(VerifyCells(start + i + 1, chunk[i], providers, licenses, asOf)));
            }
        }

        // The only thing recorded about the request: how many rows it had.
        _logger.LogInformation("Bulk verify of {RowCount} rows", rows.Count);
        return new ProviderBulkCsvModel
        {
            FileName = $"npi-verify-{_dateService.CurrentDate:yyyyMMdd}.csv",
            Content = Encoding.UTF8.GetBytes(csv.ToString()),
            RowCount = rows.Count,
            TotalMatches = rows.Count,
        };
    }

    private async Task<Dictionary<string, ProviderModel>> Lookup(IReadOnlyList<ProviderVerifyBatchRowModel> chunk)
    {
        var npis = chunk.Select(x => x.Npi?.Trim()).Where(x => NpiValidator.IsValid(x)).Distinct(StringComparer.Ordinal).Cast<string>().ToList();
        var found = new Dictionary<string, ProviderModel>(StringComparer.Ordinal);
        foreach (var group in npis.Chunk(ProviderBatchQueryModel.BatchMaxItems))
        {
            var page = await _providers.Get(new ProviderBatchQueryModel { NpiFilter = [.. group] });
            foreach (var provider in page.Items)
            {
                found[provider.Npi] = provider;
            }
        }

        return found;
    }

    /// <summary>The board row for each (state, normalized number) the chunk asks about, and the states whose board file is loaded at all.</summary>
    private async Task<LicenseLookup> LookupLicenses(IReadOnlyList<ProviderVerifyBatchRowModel> chunk)
    {
        var wanted = chunk
            .Where(x => !string.IsNullOrWhiteSpace(x.LicenseState) && !string.IsNullOrWhiteSpace(x.LicenseNumber))
            .Select(x => (State: x.LicenseState!.Trim().ToUpperInvariant(), Number: NpiNormalization.LicenseNumberNormalized(x.LicenseState, x.LicenseNumber)))
            .Where(x => x.Number != null)
            .Distinct()
            .ToList();
        if (wanted.Count == 0)
        {
            return new LicenseLookup([], new Dictionary<(string, string), DbEntity.StateLicense>());
        }

        var states = wanted.Select(x => x.State).Distinct().ToList();
        var loaded = (await _context.StateLicense.AsNoTracking().Where(x => states.Contains(x.StateCode)).Select(x => x.StateCode).Distinct().ToListAsync())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var numbers = wanted.Where(x => loaded.Contains(x.State)).Select(x => x.Number!).Distinct().ToList();
        var boardRows = numbers.Count == 0
            ? []
            : await _context.StateLicense.AsNoTracking().Where(x => loaded.Contains(x.StateCode) && numbers.Contains(x.LicenseNumberNormalized)).ToListAsync();
        var byKey = boardRows
            .GroupBy(x => (x.StateCode.ToUpperInvariant(), x.LicenseNumberNormalized))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ExpirationDate).ThenBy(x => x.LicenseType, StringComparer.Ordinal).First());
        return new LicenseLookup(loaded, byKey);
    }

    private sealed record LicenseLookup(HashSet<string> LoadedStates, Dictionary<(string State, string Number), DbEntity.StateLicense> Rows);

    /// <summary>The lists that currently name the NPI, semicolon separated: <c>LEIE</c>, <c>SAM</c> and <c>MEDICAID-XX</c> per state.</summary>
    private static string ExclusionSources(ProviderModel provider)
    {
        var sources = new List<string>(2);
        if (provider.Exclusions.Any(x => x.IsCurrent))
        {
            sources.Add("LEIE");
        }

        if (provider.SamExclusions.Any(x => x.IsCurrent))
        {
            sources.Add("SAM");
        }

        sources.AddRange(provider.StateMedicaidExclusions.Where(x => x.IsCurrent).Select(x => $"MEDICAID-{x.StateCode}").Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

        return string.Join(';', sources);
    }

    private static string[] VerifyCells(int rowNumber, ProviderVerifyBatchRowModel input, Dictionary<string, ProviderModel> providers, LicenseLookup licenses, AsOfDates asOf)
    {
        var npiText = input.Npi?.Trim() ?? string.Empty;
        var valid = NpiValidator.IsValid(npiText);
        providers.TryGetValue(npiText, out var provider);
        var found = valid && provider is not null;

        var status = !found ? "NotFound" : provider!.IsActive ? "Active" : "Deactivated";
        var nameGiven = !string.IsNullOrWhiteSpace(input.LastName);
        var nameMatch = !nameGiven
            ? "NotProvided"
            : found && string.Equals(provider!.LastName?.Trim(), input.LastName!.Trim(), StringComparison.OrdinalIgnoreCase) ? "Yes" : "No";

        var excluded = !found ? string.Empty : provider!.IsExcluded ? BulkCsv.Yes(true) : asOf.OigLeie is null ? "NotLoaded" : BulkCsv.Yes(false);
        var exclusionSources = found && provider!.IsExcluded ? ExclusionSources(provider) : string.Empty;

        // License columns: what the board's file says about the number the caller gave, not about the provider's own NPPES licenses.
        string licenseFound;
        string licenseStatus = string.Empty;
        string licenseExpiration = string.Empty;
        string licenseBoardAsOf = string.Empty;
        var state = input.LicenseState?.Trim().ToUpperInvariant();
        var number = NpiNormalization.LicenseNumberNormalized(input.LicenseState, input.LicenseNumber);
        if (string.IsNullOrEmpty(state) || number is null)
        {
            licenseFound = "NotProvided";
        }
        else if (!licenses.LoadedStates.Contains(state))
        {
            licenseFound = licenseStatus = licenseExpiration = "NotLoaded";
        }
        else if (licenses.Rows.TryGetValue((state, number), out var board))
        {
            licenseFound = "Yes";
            licenseStatus = board.Status ?? string.Empty;
            licenseExpiration = BulkCsv.Date(board.ExpirationDate.ToLocalDate());
            licenseBoardAsOf = BulkCsv.Date(asOf.Board(state));
        }
        else
        {
            licenseFound = "No";
            licenseBoardAsOf = BulkCsv.Date(asOf.Board(state));
        }

        return
        [
            rowNumber.ToString(System.Globalization.CultureInfo.InvariantCulture),
            npiText,
            BulkCsv.Yes(valid),
            BulkCsv.Yes(found),
            status,
            found ? BulkCsv.Date(provider!.DeactivationDate) : string.Empty,
            nameMatch,
            found ? provider!.DisplayName : string.Empty,
            found ? provider!.Credential ?? string.Empty : string.Empty,
            found ? provider!.PrimaryTaxonomy ?? string.Empty : string.Empty,
            excluded,
            exclusionSources,
            found ? MedicareStatus(provider!.Medicare) : string.Empty,
            licenseFound,
            licenseStatus,
            licenseExpiration,
            BulkCsv.Date(asOf.Nppes),
            BulkCsv.Date(asOf.OigLeie),
            BulkCsv.Date(asOf.CmsEnrollment),
            BulkCsv.Date(asOf.CmsOptOut),
            BulkCsv.Date(asOf.CmsRevoked),
            licenseBoardAsOf,
        ];
    }

    /// <summary>
    /// One word for the CMS lists. Revoked wins over OptedOut wins over Enrolled wins over Pending (listed in a pending enrollment file and nothing else); <c>OrderReferringOnly</c> when the provider is only on the order-and-referring list;
    /// <c>NoData</c> when no CMS file has the NPI (which says nothing about whether the provider is enrolled).
    /// </summary>
    internal static string MedicareStatus(MedicareStatusModel? medicare)
    {
        if (medicare is null) return "NoData";
        if (medicare.Revoked) return "Revoked";
        if (medicare.OptedOut) return "OptedOut";
        if (medicare.Enrolled) return "Enrolled";
        if (medicare.EnrollmentPending) return "Pending";
        return medicare.CanOrderAndRefer == true ? "OrderReferringOnly" : "NoData";
    }

    public async Task<ProviderBulkCsvModel> Export(ProviderListQueryModel query)
    {
        query.Validate();
        var asOf = await LoadAsOfDates();
        var csv = new StringBuilder();
        csv.Append(BulkCsv.Line(ExportHeader));

        var export = await _providers.Export(query, ExportMaxRows);
        foreach (var item in export.Items)
        {
            csv.Append(BulkCsv.Line(ExportCells(item, asOf)));
        }

        var rows = export.Items.Count;
        var total = export.TotalMatches;

        _logger.LogInformation("Export of {RowCount} rows", rows);
        return new ProviderBulkCsvModel
        {
            FileName = $"npi-search-{_dateService.CurrentDate:yyyyMMdd}.csv",
            Content = Encoding.UTF8.GetBytes(csv.ToString()),
            RowCount = rows,
            TotalMatches = total,
            Truncated = total > rows,
        };
    }

    private static string[] ExportCells(ProviderListModel x, AsOfDates asOf) =>
    [
        x.Npi, x.DisplayName, x.EntityType.ToString(), x.LastName ?? string.Empty, x.FirstName ?? string.Empty, x.OrganizationName ?? string.Empty,
        x.Credential ?? string.Empty, x.Sex.ToString(), x.PrimaryTaxonomyCode ?? string.Empty, x.PrimaryTaxonomy ?? string.Empty,
        x.PracticeCity ?? string.Empty, x.PracticeState ?? string.Empty, x.PracticePostalCode ?? string.Empty, x.PracticePhone ?? string.Empty,
        x.IsActive ? "Active" : "Deactivated", BulkCsv.Yes(x.IsExcluded), BulkCsv.Date(x.EnumerationDate), BulkCsv.Date(x.LastUpdateDate),
        BulkCsv.Date(asOf.Nppes), BulkCsv.Date(asOf.OigLeie),
    ];

    /// <summary>The date of the last successful load of each source, from one query. A source that never loaded has no date.</summary>
    private async Task<AsOfDates> LoadAsOfDates()
    {
        var rows = await _context.ImportRun.AsNoTracking()
            .Where(x => x.Status == ImportRunStatusConstants.Succeeded && x.FinishedTimestamp != null && SourceKinds.Contains(x.FileKind))
            .GroupBy(x => x.FileKind)
            .Select(g => new { Kind = g.Key, Finished = g.Max(x => x.FinishedTimestamp) })
            .ToListAsync();
        var byKind = rows.Where(x => x.Finished != null).ToDictionary(x => x.Kind, x => LocalDate.FromDateTime(x.Finished!.Value));
        LocalDate? Of(ImportFileKindConstants kind) => byKind.TryGetValue(kind, out var date) ? date : null;
        var nppes = NppesKinds.Select(Of).Where(x => x != null).DefaultIfEmpty(null).Max();
        return new AsOfDates(nppes, Of(ImportFileKindConstants.OigLeie), Of(ImportFileKindConstants.CmsPublicEnrollment), Of(ImportFileKindConstants.CmsOptOut),
            Of(ImportFileKindConstants.CmsRevoked), Of(ImportFileKindConstants.StateBoardTx), Of(ImportFileKindConstants.StateBoardCa), Of(ImportFileKindConstants.GsaSamExclusions), Of(ImportFileKindConstants.StateBoardWa), Of(ImportFileKindConstants.StateBoardDe));
    }

    private sealed record AsOfDates(LocalDate? Nppes, LocalDate? OigLeie, LocalDate? CmsEnrollment, LocalDate? CmsOptOut, LocalDate? CmsRevoked, LocalDate? BoardTx, LocalDate? BoardCa, LocalDate? Sam, LocalDate? BoardWa, LocalDate? BoardDe)
    {
        public LocalDate? Board(string state) => state switch { "TX" => BoardTx, "CA" => BoardCa, "WA" => BoardWa, "DE" => BoardDe, _ => null };
    }
}
