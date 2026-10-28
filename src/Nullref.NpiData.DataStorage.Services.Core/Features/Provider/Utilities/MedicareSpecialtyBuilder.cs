using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities;

/// <summary>Builds the Medicare specialty list of a clinician from the primary types of the enrollments and their secondary specialties. Pure, so the rules are tested without a database.</summary>
public static class MedicareSpecialtyBuilder
{
    /// <summary>
    /// One entry per provider type code: primary when any enrollment has it as its primary type, otherwise secondary. Primary types come first, then secondary,
    /// each by code. The NUCC names come from <paramref name="crosswalk"/> keyed by <see cref="Extensions.ToCrosswalkCode(string)"/>; a code the crosswalk lacks has none.
    /// </summary>
    public static List<MedicareSpecialtyModel> Build(
        IEnumerable<(string? Code, string? Description)> primary,
        IEnumerable<(string? Code, string? Description)> secondary,
        IReadOnlyDictionary<string, List<string>> crosswalk)
    {
        var byCode = new Dictionary<string, MedicareSpecialtyModel>(StringComparer.OrdinalIgnoreCase);

        void Add((string? Code, string? Description) item, bool isPrimary)
        {
            if (string.IsNullOrWhiteSpace(item.Code))
            {
                return;
            }

            var code = item.Code.Trim();
            if (!byCode.TryGetValue(code, out var model))
            {
                model = new MedicareSpecialtyModel
                {
                    ProviderTypeCode = code,
                    ProviderTypeDescription = item.Description,
                    NuccNames = crosswalk.TryGetValue(code.ToCrosswalkCode(), out var names) ? [.. names] : [],
                };
                byCode[code] = model;
            }

            model.ProviderTypeDescription ??= item.Description;
            model.IsPrimary |= isPrimary;
        }

        foreach (var item in primary)
        {
            Add(item, true);
        }

        foreach (var item in secondary)
        {
            Add(item, false);
        }

        return byCode.Values.OrderByDescending(x => x.IsPrimary).ThenBy(x => x.ProviderTypeCode, StringComparer.Ordinal).ToList();
    }
}
