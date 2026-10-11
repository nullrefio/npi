using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>One line of a bulk verify list. Only the NPI is needed; the rest narrows the check. Nothing here is stored.</summary>
public class ProviderVerifyBatchRowModel : IModel
{
    public const int MaxFieldLength = 100;

    /// <summary>As the caller wrote it. A value that is not 10 digits with a valid check digit comes back as <c>npi_valid = No</c>, not as an error.</summary>
    [MaxLength(MaxFieldLength)]
    public string? Npi { get; set; }

    /// <summary>When given, compared with the provider's last name (case-insensitive, exact).</summary>
    [MaxLength(MaxFieldLength)]
    public string? LastName { get; set; }

    /// <summary>Two-letter state of a license to look up on that state's board file.</summary>
    [MaxLength(MaxFieldLength)]
    public string? LicenseState { get; set; }

    [MaxLength(MaxFieldLength)]
    public string? LicenseNumber { get; set; }
}

/// <summary>A bulk verify list sent as JSON. Up to <see cref="MaxRows"/> rows.</summary>
public class ProviderVerifyBatchModel : IValidatableObject, IModel
{
    /// <summary>The most rows one request takes (plan W-D5).</summary>
    public const int MaxRows = 5_000;

    [Required]
    public List<ProviderVerifyBatchRowModel> Rows { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Rows.Count == 0)
            yield return new ValidationResult("Give at least one row.", [nameof(Rows)]);

        if (Rows.Count > MaxRows)
            yield return new ValidationResult($"No more than {MaxRows:N0} rows can be checked at once. Send a longer list in batches.", [nameof(Rows)]);

        for (var i = 0; i < Rows.Count && i < MaxRows; i++)
        {
            var row = Rows[i];
            if (row is null || new[] { row.Npi, row.LastName, row.LicenseState, row.LicenseNumber }.Any(x => x is { Length: > ProviderVerifyBatchRowModel.MaxFieldLength }))
                yield return new ValidationResult($"Row {i + 1} is empty or has a value longer than {ProviderVerifyBatchRowModel.MaxFieldLength} characters.", [nameof(Rows)]);
        }
    }
}

/// <summary>A bulk verify list as CSV text (the uploaded file's content). First line: a header with an <c>npi</c> column and optionally <c>last_name</c>, <c>license_state</c>, <c>license_number</c>; a plain list of NPIs with no header also works.</summary>
public class ProviderVerifyBatchCsvModel : IValidatableObject, IModel
{
    /// <summary>About 200 characters a row at the 5,000 row limit.</summary>
    public const int MaxLength = 1_000_000;

    [Required]
    [MaxLength(MaxLength)]
    public string Csv { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Csv))
            yield return new ValidationResult("The file is empty.", [nameof(Csv)]);
    }
}

/// <summary>A finished CSV: the body of a verify-batch or export response. Built in memory (at most 10,000 rows) and never stored.</summary>
[ReadOnly(true)]
public class ProviderBulkCsvModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(100)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    public byte[] Content { get; internal set; } = [];

    /// <summary>Data rows in the file.</summary>
    [Required]
    public int RowCount { get; internal set; }

    /// <summary>Export only: how many providers the search matches in all.</summary>
    [Required]
    public long TotalMatches { get; internal set; }

    /// <summary>Export only: true when the search matched more rows than the file holds.</summary>
    [Required]
    public bool Truncated { get; internal set; }
}
