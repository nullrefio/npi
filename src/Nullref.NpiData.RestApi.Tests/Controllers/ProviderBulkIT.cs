using System.Net.Http.Headers;
using System.Text;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Utilities;
using Nullref.NpiData.MockData;
using Nullref.NpiData.RestApi.Controllers;

namespace Nullref.NpiData.RestApi.Tests.Controllers;

/// <summary>Bulk verify and CSV export over HTTP: the release switch, both input shapes, the CSV answer, and the limits.</summary>
public class ProviderBulkIT(BulkVerifyWebApplicationFactory factory) : IClassFixture<BulkVerifyWebApplicationFactory>
{
    private static readonly string VerifyUrl = $"api/v1/{ProviderController.ControllerMainPath}/{ProviderController.VerifyBatchPath}";
    private static readonly string UploadUrl = $"api/v1/{ProviderController.ControllerMainPath}/{ProviderController.VerifyBatchUploadPath}";
    private static readonly string ExportUrl = $"api/v1/{ProviderController.ControllerMainPath}/{ProviderController.ExportPath}";

    private readonly HttpClient _client = factory.CreateClient();

    private static List<List<string>> Csv(string text) => BulkCsv.Read(text);

    private static MultipartFormDataContent Upload(string csv, string fileName = "list.csv")
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        content.Add(file, "file", fileName);
        return content;
    }

    [Fact]
    public async Task PostJson_ReturnsOneCsvRowPerInputRow_AsAnAttachmentWithNoCredentials()
    {
        var response = await _client.PostAsJsonAsync(VerifyUrl, new { rows = new object[] { new { npi = MockNpis.SmithJane, lastName = "Smith" }, new { npi = MockNpis.AdamsCarlDeactivated } } });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.StartsWith("npi-verify-", response.Content.Headers.ContentDisposition?.FileName?.Trim('"'));
        var rows = Csv(await response.Content.ReadAsStringAsync());
        Assert.Equal(3, rows.Count);
        var status = rows[0].IndexOf("status");
        Assert.Equal(["Active", "Deactivated"], [rows[1][status], rows[2][status]]);
    }

    [Fact]
    public async Task PostMultipart_ReadsTheUploadedFile()
    {
        var response = await _client.PostAsync(UploadUrl, Upload($"npi,last_name\r\n{MockNpis.SmithJane},Smith\r\n{MockNpis.LeeSam},\r\n"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        var rows = Csv(await response.Content.ReadAsStringAsync());
        Assert.Equal(3, rows.Count);
        Assert.Equal("Yes", rows[1][rows[0].IndexOf("last_name_match")]);
        Assert.Equal("NotProvided", rows[2][rows[0].IndexOf("last_name_match")]);
    }

    [Fact]
    public async Task PostMultipart_AFileWithNoNpiColumn_Is422WithTheReason()
    {
        var response = await _client.PostAsync(UploadUrl, Upload("name\r\nSmith\r\n"));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("npi", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PostJson_NoRows_Is422()
        => Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.PostAsJsonAsync(VerifyUrl, new { rows = Array.Empty<object>() })).StatusCode);

    [Fact]
    public async Task PostJson_FiveThousandAndOneRows_Is422()
    {
        var rows = Enumerable.Range(0, 5_001).Select(_ => new { npi = MockNpis.SmithJane });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.PostAsJsonAsync(VerifyUrl, new { rows })).StatusCode);
    }

    [Fact]
    public async Task Get_Export_IsTheSearchAsCsv_WithTheTotalInHeaders_AndNeedsNoSwitch()
    {
        var onScreen = await _client.GetFromJsonAsync<System.Text.Json.JsonElement>($"api/v1/{ProviderController.ControllerMainPath}?lastName=smith&pageSize=100");

        var response = await _client.GetAsync($"{ExportUrl}?lastName=smith");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(onScreen.GetProperty("totalItems").GetInt32().ToString(), response.Headers.GetValues("X-Export-Total").Single());
        Assert.Equal("false", response.Headers.GetValues("X-Export-Truncated").Single());
        var rows = Csv(await response.Content.ReadAsStringAsync());
        var npis = rows.Skip(1).Select(r => r[0]).ToList();
        Assert.Equal(onScreen.GetProperty("items").EnumerateArray().Select(x => x.GetProperty("npi").GetString()), npis);
    }

    [Fact]
    public async Task Get_Export_ABadFilter_Is422()
        => Assert.Equal(HttpStatusCode.UnprocessableEntity, (await _client.GetAsync($"{ExportUrl}?npiFilter=123")).StatusCode);
}

/// <summary>With the release switch at its default (off), the verify endpoint is not there.</summary>
public class ProviderBulkOffIT(CustomWebApplicationFactory factory) : IClassFixture<CustomWebApplicationFactory>
{
    private static readonly string VerifyUrl = $"api/v1/{ProviderController.ControllerMainPath}/{ProviderController.VerifyBatchPath}";
    private static readonly string UploadUrl = $"api/v1/{ProviderController.ControllerMainPath}/{ProviderController.VerifyBatchUploadPath}";

    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task PostJson_SwitchOff_Is404()
        => Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsJsonAsync(VerifyUrl, new { rows = new[] { new { npi = MockNpis.SmithJane } } })).StatusCode);

    [Fact]
    public async Task PostMultipart_SwitchOff_Is404()
    {
        using var content = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(MockNpis.SmithJane)), "file", "list.csv" } };

        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync(UploadUrl, content)).StatusCode);
    }

    [Fact]
    public async Task Get_Export_StillWorks()
        => Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"api/v1/{ProviderController.ControllerMainPath}/{ProviderController.ExportPath}?lastName=smith")).StatusCode);
}
