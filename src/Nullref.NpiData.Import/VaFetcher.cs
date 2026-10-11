using System.Text;
using System.Text.Json;
using Nullref.NpiData.Import.Sources;

namespace Nullref.NpiData.Import;

/// <summary>
/// The <c>fetch-va</c> command (plan W8.2): pages through the VA Lighthouse Facilities API (<c>type=health</c>) and writes the one CSV the
/// <c>VaFacilities</c> source reads. The API needs a free key (<c>Va:ApiKey</c>, sent in the <c>apikey</c> header, never committed and never
/// logged; the URL carries none). Reads the v1 answer: <c>data[].attributes</c> with <c>name</c>, <c>classification</c>, <c>lat</c>, <c>long</c>,
/// <c>address.physical</c>, <c>phone.main</c> and <c>services.health[].name</c>, and <c>meta.pagination</c> for the page count.
/// <b>Not run against the live API</b> (no key was available); the shape is the published one.
/// </summary>
internal static class VaFetcher
{
    internal const string BaseUrl = "https://api.va.gov/services/va_facilities/v1/facilities";
    internal const int PageSize = 500;
    private const int MaxPages = 50;

    internal static string Url(int page) => $"{BaseUrl}?type=health&per_page={PageSize}&page={page}";

    public static async Task<int> Run(HttpClient http, string apiKey, string outputFile, TextWriter output, CancellationToken cancellationToken)
    {
        var total = 0;
        await using var stream = new FileStream(outputFile, FileMode.Create, FileAccess.Write, FileShare.None);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false)) { NewLine = "\r\n" };
        await writer.WriteLineAsync(string.Join(',', VaFacilitiesSource.Header));

        for (var page = 1; page <= MaxPages; page++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, Url(page));
            request.Headers.Add("apikey", apiKey);
            using var response = await http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                // The status only: the body is not logged and the key is never part of an exception message.
                throw new InvalidOperationException($"The VA Facilities API answered HTTP {(int)response.StatusCode} for page {page}.");
            }

            var json = await response.Content.ReadAsStringAsync(cancellationToken);
            var (rows, totalPages) = await WriteCsv(json, writer);
            output.WriteLine($"page {page}: {rows:N0} facilities");
            total += rows;
            if (rows == 0 || page >= totalPages)
            {
                return total;
            }
        }

        throw new InvalidOperationException($"The VA Facilities API had more than {MaxPages} pages; stopped.");
    }

    /// <summary>Converts one API page to CSV lines (without the header). Returns the number of facilities and the page count the answer reports (1 when it reports none).</summary>
    internal static async Task<(int Rows, int TotalPages)> WriteCsv(string json, TextWriter writer)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("The VA Facilities API answer has no data array.");
        }

        var totalPages = 1;
        if (root.TryGetProperty("meta", out var meta) && meta.TryGetProperty("pagination", out var pagination) && pagination.TryGetProperty("totalPages", out var pages) && pages.TryGetInt32(out var n))
        {
            totalPages = Math.Max(1, n);
        }

        var count = 0;
        foreach (var item in data.EnumerateArray())
        {
            var id = Text(item, "id");
            if (item.TryGetProperty("attributes", out var attributes) is false || string.IsNullOrWhiteSpace(id))
            {
                continue;
            }

            var physical = Child(Child(attributes, "address"), "physical");
            var services = Child(attributes, "services");
            var serviceNames = services.ValueKind == JsonValueKind.Object && services.TryGetProperty("health", out var health) && health.ValueKind == JsonValueKind.Array
                ? health.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.Object ? Text(x, "name") : x.ToString()).Where(x => !string.IsNullOrWhiteSpace(x))
                : [];

            var fields = new[]
            {
                id,
                Text(attributes, "name"),
                Text(attributes, "classification"),
                Text(physical, "address1"),
                Text(physical, "city"),
                Text(physical, "state"),
                Text(physical, "zip"),
                Text(attributes, "lat"),
                Text(attributes, "long"),
                Text(Child(attributes, "phone"), "main"),
                string.Join("; ", serviceNames),
            };
            await writer.WriteLineAsync(string.Join(',', fields.Select(Quote)));
            count++;
        }

        return (count, totalPages);
    }

    private static JsonElement Child(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var child) ? child : default;

    private static string Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null && value.ValueKind != JsonValueKind.Undefined
            ? value.ToString()
            : string.Empty;

    private static string Quote(string value) => "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
}
