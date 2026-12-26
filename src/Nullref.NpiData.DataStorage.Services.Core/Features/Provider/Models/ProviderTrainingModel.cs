using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>
/// What CMS publishes about a clinician's training and Medicare specialty (Doctors and Clinicians file). <c>null</c> on the
/// provider when CMS has no record of the NPI; a field is null when CMS leaves it blank (an unpublished value is never a "no").
/// </summary>
[ReadOnly(true)]
public class ProviderTrainingModel : AbstractValidatableModel, IModel
{
    [MaxLength(DbEntity.ProviderClinicianProfile.MaxLengthValues.MedicalSchool)]
    public string? MedicalSchool { get; internal set; }

    public int? GraduationYear { get; internal set; }

    /// <summary>Whole years from the graduation year to the current year (a rough "years in practice"); null when the year is unknown or in the future.</summary>
    public int? YearsSinceGraduation { get; internal set; }

    /// <summary>The specialty as CMS words it (its own vocabulary, not NUCC).</summary>
    [MaxLength(DbEntity.ProviderClinicianProfile.MaxLengthValues.PrimarySpecialty)]
    public string? CmsPrimarySpecialty { get; internal set; }

    [MaxLength(DbEntity.ProviderClinicianProfile.MaxLengthValues.SecondarySpecialties)]
    public string? CmsSecondarySpecialties { get; internal set; }
}
