using System.Globalization;
using System.Text;
using System.Text.Json;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import;

/// <summary>
/// The <c>fetch-acs</c> command (plan W7.1): downloads the ACS 5-year data profile for every county and ZCTA from the Census API and writes the
/// one CSV the <c>CensusAcs</c> source reads. The API needs a free key (<c>Census:ApiKey</c>, never committed and never logged). Two requests; the
/// county call and the ZCTA call return a JSON array of arrays, the first row being the header.
/// </summary>
internal static class AcsFetcher
{
    internal const string BaseUrl = "https://api.census.gov/data";

    internal static string Url(int year, string geography, string apiKey) =>
        $"{BaseUrl}/{year.ToString(CultureInfo.InvariantCulture)}/acs/acs5/profile?get=NAME,{string.Join(',', CensusAcsSource.Variables)}&for={geography}:*&key={Uri.EscapeDataString(apiKey)}";

    public static async Task<int> Run(HttpClient http, int year, string apiKey, string outputFile, TextWriter output, CancellationToken cancellationToken)
    {
        var total = 0;
        await using var stream = new FileStream(outputFile, FileMode.Create, FileAccess.Write, FileShare.None);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n" };
        await writer.WriteLineAsync(string.Join(',', ["geo_type", "geo_code", "name", .. CensusAcsSource.Variables]));

        foreach (var (type, geography) in new[] { ("county", "county"), ("zcta", "zip code tabulation area") })
        {
            using var response = await http.GetAsync(Url(year, geography, apiKey), cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                // The status only: the response body and the URL (which holds the key) are never logged.
                throw new InvalidOperationException($"The Census API answered HTTP {(int)response.StatusCode} for the {type} table.");
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var rows = await WriteCsv(json, type, writer);
            output.WriteLine($"{type}: {rows:N0} rows");
            total += rows;
        }

        return total;
    }

    /// <summary>Converts one API answer to CSV lines (without the header). Returns the number of data rows.</summary>
    internal static async Task<int> WriteCsv(string json, string geoType, TextWriter writer)
    {
        if (!json.TrimStart().StartsWith('['))
        {
            // The Census API answers HTTP 200 with an HTML page for a missing, invalid or not yet activated key. The body never holds the key.
            var text = System.Text.RegularExpressions.Regex.Replace(json, "<[^>]*>", " ").Trim();
            text = System.Text.RegularExpressions.Regex.Replace(text, "\\s+", " ");
            throw new InvalidOperationException($"The Census API did not return JSON for {geoType}: {(text.Length > 200 ? text[..200] : text)}. Check Census__ApiKey (a valid, activated key).");
        }

        using var document = JsonDocument.Parse(json);
        var rows = document.RootElement;
        if (rows.ValueKind != JsonValueKind.Array || rows.GetArrayLength() < 2)
        {
            throw new InvalidOperationException($"The Census API answer for {geoType} has no data rows.");
        }

        var header = rows[0].EnumerateArray().Select(x => x.GetString() ?? string.Empty).ToList();
        int Index(string name) => header.IndexOf(name) is var i and >= 0 ? i : throw new InvalidOperationException($"The Census API answer lacks the column '{name}'.");
        var name = Index("NAME");
        var variables = CensusAcsSource.Variables.Select(Index).ToArray();
        var stateIndex = geoType == "county" ? Index("state") : -1;
        var countyIndex = geoType == "county" ? Index("county") : -1;
        var zctaIndex = geoType == "zcta" ? Index("zip code tabulation area") : -1;

        var count = 0;
        for (var i = 1; i < rows.GetArrayLength(); i++)
        {
            var row = rows[i];
            string Cell(int index) => row[index].ValueKind == JsonValueKind.Null ? string.Empty : row[index].ToString();
            var code = geoType == "county" ? Cell(stateIndex) + Cell(countyIndex) : Cell(zctaIndex);
            var fields = new List<string> { geoType, code, Quote(Cell(name)) };
            fields.AddRange(variables.Select(Cell));
            await writer.WriteLineAsync(string.Join(',', fields));
            count++;
        }

        return count;
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
