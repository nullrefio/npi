using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Models;

/// <summary>One row of a provider search: enough to recognize the provider and open the full record.</summary>
[ReadOnly(true)]
public class ProviderListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.Provider.Npi))]
    [MaxLength(DbEntity.Provider.MaxLengthValues.Npi)]
    public string Npi { get; internal set; } = string.Empty;

    /// <summary>"LAST, First Middle Suffix" for a person, the legal business name for an organization.</summary>
    [Required]
    [MaxLength(ModelMaxLengthValues.DisplayName)]
    public string DisplayName { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(NpiEntityTypeConstants))]
    public NpiEntityTypeConstants EntityType { get; internal set; }

    [Sortable(IsDefault = true)]
    [MaxLength(DbEntity.Provider.MaxLengthValues.LastName)]
    public string? LastName { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.Provider.MaxLengthValues.FirstName)]
    public string? FirstName { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.Provider.MaxLengthValues.OrganizationName)]
    public string? OrganizationName { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.Credential)]
    public string? Credential { get; internal set; }

    [Required]
    [EnumDataType(typeof(ProviderSexConstants))]
    public ProviderSexConstants Sex { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PrimaryTaxonomyCode)]
    public string? PrimaryTaxonomyCode { get; internal set; }

    /// <summary>The NUCC name of <see cref="PrimaryTaxonomyCode"/>, or null when the code is not in the loaded NUCC set.</summary>
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.DisplayName)]
    public string? PrimaryTaxonomy { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeCity)]
    public string? PracticeCity { get; internal set; }

    [Sortable]
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeState)]
    public string? PracticeState { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticePostalCode)]
    public string? PracticePostalCode { get; internal set; }

    /// <summary>
    /// Miles from the searched ZIP (<c>NearPostalCode</c>) to the practice ZIP, center to center, to one decimal; null when no distance search
    /// was made. Sorting by it needs a distance search; without one it sorts by practice ZIP (the same ordering of places, not of distance).
    /// </summary>
    [Sortable(MappedField = nameof(DbEntity.Provider.PracticePostalCode5))]
    public double? DistanceMiles { get; internal set; }

    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticePhone)]
    public string? PracticePhone { get; internal set; }

    /// <summary>How many secondary practice locations NPPES lists for the provider (0 when none). The list view shows the main address and "+N locations".</summary>
    [Required]
    public int SecondaryLocationCount { get; internal set; }

    /// <summary>
    /// Set when a location search (state, city, ZIP or a distance search) was matched by a secondary practice location and not by the main practice
    /// address: the secondary location that matched, or the nearest one in a distance search. <c>null</c> means the main practice address is the match, or no
    /// location was searched.
    /// </summary>
    public ProviderLocationModel? MatchedLocation { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }

    /// <summary>True when the NPI is on the HHS-OIG exclusion list with no reinstatement (exact NPI match only).</summary>
    [Required]
    public bool IsExcluded { get; internal set; }

    /// <summary>
    /// For an organization: how many active individual clinicians bill Medicare through it (the roster of its organization page), filled in one grouped query per
    /// page. Null for an individual and for an organization nobody bills through. Billing is not employment.
    /// </summary>
    public int? BillingClinicianCount { get; internal set; }

    /// <summary>True when the street address is withheld at the provider's documented request (plan W-D9). The provider is still found by ZIP and distance search.</summary>
    [Required]
    public bool AddressSuppressed { get; internal set; }

    [Sortable]
    [LocalDateRange]
    public LocalDate? EnumerationDate { get; internal set; }

    [Sortable]
    [LocalDateRange]
    public LocalDate? LastUpdateDate { get; internal set; }
}
