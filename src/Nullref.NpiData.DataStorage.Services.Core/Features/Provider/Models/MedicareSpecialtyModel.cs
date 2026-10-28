using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>A Medicare provider type of a clinician's enrollments: the primary type of an enrollment or one of its secondary specialties (PPEF).</summary>
[ReadOnly(true)]
public class MedicareSpecialtyModel : AbstractValidatableModel, IModel
{
    /// <summary>The most NUCC names listed for one Medicare specialty (a few specialties map to dozens of taxonomies).</summary>
    public const int MaxNuccNames = 5;

    /// <summary>The CMS provider type code as published, for example <c>14-08</c>.</summary>
    [Required]
    [MaxLength(DbEntity.MedicareEnrollmentSpecialty.MaxLengthValues.ProviderTypeCode)]
    public string ProviderTypeCode { get; internal set; }

    [MaxLength(DbEntity.MedicareEnrollmentSpecialty.MaxLengthValues.ProviderTypeDescription)]
    public string? ProviderTypeDescription { get; internal set; }

    /// <summary>True when the type is the primary type of at least one enrollment; false when it appears only as a secondary specialty.</summary>
    [Required]
    public bool IsPrimary { get; internal set; }

    /// <summary>
    /// The NUCC taxonomies CMS's crosswalk lists for the Medicare specialty (the part of the code after the hyphen), as "type, classification, specialization"; empty
    /// when the crosswalk has none. Sorted and at most <see cref="MaxNuccNames"/>.
    /// </summary>
    [Required]
    public List<string> NuccNames { get; internal set; } = [];
}
