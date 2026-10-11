using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.RestApi.Controllers;

/// <summary>The multipart form of a bulk verify upload: one CSV file in the part named <c>file</c>. A wrapper because Swagger cannot describe a bare <c>[FromForm] IFormFile</c>.</summary>
public class ProviderBulkUploadModel : IModel
{
    /// <summary>A CSV of up to 5,000 rows: an <c>npi</c> column, optionally <c>last_name</c>, <c>license_state</c>, <c>license_number</c>; or one NPI per line.</summary>
    [Required]
    public IFormFile File { get; set; } = null!;
}
