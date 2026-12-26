using System.Globalization;
using CsvHelper;
using CsvHelper.Configuration;

namespace Nullref.NpiData.Import.FeeSchedule;

/// <summary>One county or county equivalent of the Census boundary list the website maps (3,221 rows, Connecticut as the former counties HRSA still uses).</summary>
public sealed record CountyRef(string Fips, string Name, string State)
{
    /// <summary>True for an independent city (Virginia, Maryland's Baltimore, Missouri's St. Louis, Nevada's Carson City): county code 500 or above in those states.</summary>
    public bool IsIndependentCity => State is "VA" or "MD" or "MO" or "NV" && int.TryParse(Fips.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out var code) && code >= 500;

    /// <summary>The name as the CMS locality file spells it, normalized for matching: upper case, letters and digits only, "CITY" for an independent city.</summary>
    public string Key
    {
        get
        {
            var key = CountyDirectory.Normalize(Name);
            return IsIndependentCity && !key.EndsWith("CITY", StringComparison.Ordinal) ? key + "CITY" : key;
        }
    }
}

/// <summary>
/// The county list the fee-schedule crosswalk is resolved against: the same list the shortage map draws (<c>Data/us-counties.csv</c>, written from
/// <c>public/geo/us-counties.geojson</c>: regenerate it when that file changes). It is complete, unlike <c>zip_county</c>, which holds only the county
/// each ZIP code mostly lies in.
/// </summary>
public static class CountyDirectory
{
    private static readonly Lazy<IReadOnlyList<CountyRef>> Embedded = new(LoadEmbedded);

    public static IReadOnlyList<CountyRef> All => Embedded.Value;

    /// <summary>Upper case, letters and digits only: "St. Clair" and "ST CLAIR" and "Prince George's" and "PRINCE GEORGES" match.</summary>
    public static string Normalize(string text)
    {
        var chars = text.Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray();
        return new string(chars);
    }

    public static IReadOnlyList<CountyRef> Parse(TextReader reader)
    {
        using var csv = new CsvReader(reader, new CsvConfiguration(CultureInfo.InvariantCulture) { HasHeaderRecord = true });
        var list = new List<CountyRef>();
        csv.Read();
        csv.ReadHeader();
        while (csv.Read())
        {
            list.Add(new CountyRef(csv.GetField("geoid")!.Trim(), csv.GetField("name")!.Trim(), csv.GetField("state")!.Trim()));
        }

        return list;
    }

    private static IReadOnlyList<CountyRef> LoadEmbedded()
    {
        var assembly = typeof(CountyDirectory).Assembly;
        var name = assembly.GetManifestResourceNames().Single(x => x.EndsWith("us-counties.csv", StringComparison.Ordinal));
        using var reader = new StreamReader(assembly.GetManifestResourceStream(name)!);
        return Parse(reader);
    }
}
