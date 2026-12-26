using Nullref.Analyzers.CommandQueryGenerator;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Services;

public interface IFeeScheduleService
{
    /// <summary>What Medicare pays for one code in every payment locality for a year (the newest loaded when none is given), next to the previous year. 404 when the code is not priced that year.</summary>
    [QueryMethod("Code")]
    Task<FeeScheduleCodeModel> Get(string hcpcsCode, int? year);

    /// <summary>The amount of one code in every county's locality, for coloring a map. A county no locality resolved to is absent.</summary>
    [QueryMethod("CountyAmounts")]
    Task<ListItemsModel<FeeScheduleCountyAmountModel>> GetCountyAmounts(string hcpcsCode, int? year);

    /// <summary>
    /// The amounts of provider codes where each provider practices (internal use, no CQRS attribute): for each input in order, the rate of every priced code,
    /// keyed by code. Three queries at most, however many providers. A provider without a county, a county without a locality or a code the schedule does not
    /// price simply has no entry.
    /// </summary>
    Task<IReadOnlyList<IReadOnlyDictionary<string, FeeScheduleProviderRateModel>>> GetProviderRates(IReadOnlyList<ProviderRateInput> providers);
}

/// <summary>A provider's practice ZIP code and the codes to price.</summary>
public sealed record ProviderRateInput(string? Zip5, IReadOnlyCollection<string> HcpcsCodes);

/// <summary>
/// Medicare Physician Fee Schedule amounts (plan W6). Only the global row of a code is used (not the 26 / TC component rows). A county reaches its
/// locality through the importer's resolved county file; a ZIP code reaches a county through <c>ZipCounty</c>, which is approximate.
/// </summary>
[ScopedLifetime]
public class FeeScheduleService : ServiceBase, IFeeScheduleService
{
    private static readonly TimeSpan CacheTime = TimeSpan.FromHours(1);
    internal const string DescriptionCachePrefix = "fee-schedule-description:";

    public FeeScheduleService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<FeeScheduleCodeModel> Get(string hcpcsCode, int? year)
    {
        var code = NormalizeCode(hcpcsCode);
        var years = await YearsOf(code);
        var chosen = await ChooseYear(code, year, years);

        var rates = await GlobalRates(code, chosen);
        var previousYear = years.Where(x => x < chosen).Cast<int?>().FirstOrDefault();
        var previous = previousYear is { } py ? await GlobalRates(code, py) : [];

        var localities = await _context.FeeScheduleLocality.AsNoTracking().Where(x => x.Year == chosen).ToListAsync();
        var counties = await _context.FeeScheduleLocalityCounty.AsNoTracking().Where(x => x.Year == chosen).Select(x => new { x.CarrierNumber, x.LocalityCode }).ToListAsync();
        var countyCounts = counties.GroupBy(x => (x.CarrierNumber, x.LocalityCode)).ToDictionary(x => x.Key, x => x.Count());
        var nameByKey = localities.ToDictionary(x => (x.CarrierNumber, x.LocalityCode));

        var items = new List<FeeScheduleLocalityRateModel>();
        foreach (var rate in rates.Values)
        {
            var key = (rate.CarrierNumber, rate.LocalityCode);
            nameByKey.TryGetValue(key, out var locality);
            previous.TryGetValue(key, out var before);
            items.Add(new FeeScheduleLocalityRateModel
            {
                CarrierNumber = rate.CarrierNumber,
                LocalityCode = rate.LocalityCode,
                Name = locality?.Name ?? $"Locality {rate.CarrierNumber}-{rate.LocalityCode}",
                State = locality?.State,
                CountyCount = countyCounts.GetValueOrDefault(key),
                NonFacilityAmount = rate.NonFacilityAmount,
                FacilityAmount = rate.FacilityAmount,
                PreviousNonFacilityAmount = before?.NonFacilityAmount,
                PreviousFacilityAmount = before?.FacilityAmount,
            });
        }

        return new FeeScheduleCodeModel
        {
            HcpcsCode = code,
            Year = chosen,
            PreviousYear = previous.Count > 0 ? previousYear : null,
            Description = await DescriptionOf(code),
            Years = years,
            Localities = items
                .OrderBy(x => x.State ?? "~", StringComparer.Ordinal)
                .ThenBy(x => x.Name, StringComparer.Ordinal)
                .ThenBy(x => x.CarrierNumber, StringComparer.Ordinal)
                .ThenBy(x => x.LocalityCode, StringComparer.Ordinal)
                .ToList(),
        };
    }

    public async Task<ListItemsModel<FeeScheduleCountyAmountModel>> GetCountyAmounts(string hcpcsCode, int? year)
    {
        var code = NormalizeCode(hcpcsCode);
        var chosen = await ChooseYear(code, year, await YearsOf(code));
        var rates = await GlobalRates(code, chosen);
        var counties = await _context.FeeScheduleLocalityCounty.AsNoTracking().Where(x => x.Year == chosen).ToListAsync();

        var items = counties
            .Where(x => rates.ContainsKey((x.CarrierNumber, x.LocalityCode)))
            .Select(x =>
            {
                var rate = rates[(x.CarrierNumber, x.LocalityCode)];
                return new FeeScheduleCountyAmountModel { CountyFips = x.CountyFips, CarrierNumber = x.CarrierNumber, LocalityCode = x.LocalityCode, NonFacilityAmount = rate.NonFacilityAmount, FacilityAmount = rate.FacilityAmount };
            })
            .OrderBy(x => x.CountyFips, StringComparer.Ordinal)
            .ToList();
        return new ListItemsModel<FeeScheduleCountyAmountModel> { Items = items };
    }

    public async Task<IReadOnlyList<IReadOnlyDictionary<string, FeeScheduleProviderRateModel>>> GetProviderRates(IReadOnlyList<ProviderRateInput> providers)
    {
        var empty = new Dictionary<string, FeeScheduleProviderRateModel>();
        var result = new IReadOnlyDictionary<string, FeeScheduleProviderRateModel>[providers.Count];
        Array.Fill(result, empty);

        var zips = providers.Where(x => x.HcpcsCodes.Count > 0).Select(x => x.Zip5).Where(x => !string.IsNullOrEmpty(x)).Distinct().Cast<string>().ToList();
        if (zips.Count == 0)
        {
            return result;
        }

        var year = await _context.FeeScheduleRate.AsNoTracking().Select(x => (int?)x.Year).MaxAsync();
        if (year is not { } latest)
        {
            return result;
        }

        var countyByZip = (await _context.ZipCounty.AsNoTracking().Where(x => zips.Contains(x.Zip5)).Select(x => new { x.Zip5, x.CountyFips }).ToListAsync())
            .ToDictionary(x => x.Zip5, x => x.CountyFips, StringComparer.OrdinalIgnoreCase);
        var fips = countyByZip.Values.Distinct().ToList();
        if (fips.Count == 0)
        {
            return result;
        }

        var localityByCounty = (await _context.FeeScheduleLocalityCounty.AsNoTracking().Where(x => x.Year == latest && fips.Contains(x.CountyFips)).ToListAsync())
            .ToDictionary(x => x.CountyFips, x => (x.CarrierNumber, x.LocalityCode), StringComparer.Ordinal);
        if (localityByCounty.Count == 0)
        {
            return result;
        }

        var codes = providers.SelectMany(x => x.HcpcsCodes).Distinct().ToList();
        var carriers = localityByCounty.Values.Select(x => x.CarrierNumber).Distinct().ToList();
        var rates = (await _context.FeeScheduleRate.AsNoTracking()
                .Where(x => x.Year == latest && x.Modifier == null && codes.Contains(x.HcpcsCode) && carriers.Contains(x.CarrierNumber))
                .ToListAsync())
            .GroupBy(x => (x.HcpcsCode.ToUpperInvariant(), x.CarrierNumber, x.LocalityCode))
            .ToDictionary(x => x.Key, x => x.First());
        var names = (await _context.FeeScheduleLocality.AsNoTracking().Where(x => x.Year == latest && carriers.Contains(x.CarrierNumber)).ToListAsync())
            .ToDictionary(x => (x.CarrierNumber, x.LocalityCode), x => x.Name);

        for (var i = 0; i < providers.Count; i++)
        {
            if (providers[i].Zip5 is not { } zip || !countyByZip.TryGetValue(zip, out var county) || !localityByCounty.TryGetValue(county, out var locality))
            {
                continue;
            }

            var own = new Dictionary<string, FeeScheduleProviderRateModel>(StringComparer.OrdinalIgnoreCase);
            foreach (var code in providers[i].HcpcsCodes)
            {
                if (rates.TryGetValue((code.ToUpperInvariant(), locality.CarrierNumber, locality.LocalityCode), out var rate))
                {
                    own[code] = new FeeScheduleProviderRateModel
                    {
                        Year = latest,
                        LocalityName = names.GetValueOrDefault(locality) ?? $"Locality {locality.CarrierNumber}-{locality.LocalityCode}",
                        NonFacilityAmount = rate.NonFacilityAmount,
                        FacilityAmount = rate.FacilityAmount,
                    };
                }
            }

            result[i] = own;
        }

        return result;
    }

    private static string NormalizeCode(string? hcpcsCode)
    {
        var code = (hcpcsCode ?? string.Empty).Trim().ToUpperInvariant();
        if (code.Length != DbEntity.FeeScheduleRate.MaxLengthValues.HcpcsCode || !code.All(char.IsAsciiLetterOrDigit))
            throw new RequestValidationException(nameof(hcpcsCode), "The code must be five letters or digits.");
        return code;
    }

    /// <summary>The years that price the code, newest first.</summary>
    private async Task<List<int>> YearsOf(string code) =>
        (await _context.FeeScheduleRate.AsNoTracking().Where(x => x.HcpcsCode == code && x.Modifier == null).Select(x => x.Year).Distinct().ToListAsync())
        .OrderByDescending(x => x)
        .ToList();

    private static Task<int> ChooseYear(string code, int? year, List<int> years)
    {
        if (year is { } wanted)
        {
            return years.Contains(wanted) ? Task.FromResult(wanted) : throw new EntityNotFoundException($"fee-schedule:{code}:{wanted}");
        }

        return years.Count > 0 ? Task.FromResult(years[0]) : throw new EntityNotFoundException($"fee-schedule:{code}");
    }

    private async Task<Dictionary<(string CarrierNumber, string LocalityCode), DbEntity.FeeScheduleRate>> GlobalRates(string code, int year) =>
        (await _context.FeeScheduleRate.AsNoTracking().Where(x => x.Year == year && x.HcpcsCode == code && x.Modifier == null).ToListAsync())
        .GroupBy(x => (x.CarrierNumber, x.LocalityCode))
        .ToDictionary(x => x.Key, x => x.First());

    private async Task<string?> DescriptionOf(string code)
    {
        var key = DescriptionCachePrefix + code;
        if (_localCache.TryGet(key, out string? cached) && cached is not null)
        {
            return cached;
        }

        var description = await _context.ProviderTopService.AsNoTracking().Where(x => x.HcpcsCode == code).Select(x => x.Description).FirstOrDefaultAsync();
        if (description is not null)
        {
            _localCache.GetOrAdd(key, description, CacheTime);
        }

        return description;
    }
}
