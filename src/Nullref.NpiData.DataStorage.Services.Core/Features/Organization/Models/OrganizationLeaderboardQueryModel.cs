using System.ComponentModel.DataAnnotations;
using Nullref.NpiData.DataStorage.Services.Core.Features.Market.Models;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;

/// <summary>
/// The billing-organization leaderboard: organizations ranked by the clinicians who bill Medicare through them, optionally only the clinicians of one primary
/// specialty (a taxonomy code, or a field from <see cref="TaxonomyGroups"/>) and one practice state. At most one of <see cref="TaxonomyCode"/> and <see cref="Group"/>.
/// </summary>
public class OrganizationLeaderboardQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 50;

    public OrganizationLeaderboardQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    [AutoTrim]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Code)]
    public string? TaxonomyCode { get; set; }

    /// <summary>A field such as <c>Primary care</c> from the taxonomy groups the shortage map uses.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.AreaProviderSupply.MaxLengthValues.TaxonomyGroup)]
    public string? Group { get; set; }

    /// <summary>A two-letter state code of the clinicians' practice address.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeState)]
    public string? State { get; set; }

    /// <summary>A five digit metro area (CBSA) code: the clinicians whose practice ZIP is in one of its counties. At most one of State, CbsaCode and CountyFips.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.CountyCbsa.MaxLengthValues.CbsaCode)]
    public string? CbsaCode { get; set; }

    /// <summary>A five digit county FIPS code: the clinicians whose practice ZIP is in the county. At most one of State, CbsaCode and CountyFips.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.MarketSupply.MaxLengthValues.CountyFips)]
    public string? CountyFips { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PageNumber < 1)
            yield return new ValidationResult("The page number must be 1 or more.", [nameof(PageNumber)]);

        if (PageSize < 1 || PageSize > MaxPageSize)
            yield return new ValidationResult($"The page size must be between 1 and {MaxPageSize}.", [nameof(PageSize)]);

        if (Search is { Length: > ModelMaxLengthValues.SearchText })
            yield return new ValidationResult($"The search text can be at most {ModelMaxLengthValues.SearchText} characters.", [nameof(Search)]);

        if (TaxonomyCode is { Length: > 0 } code && (code.Length != DbEntity.Taxonomy.MaxLengthValues.Code || !code.All(char.IsAsciiLetterOrDigit)))
            yield return new ValidationResult("TaxonomyCode must be a 10-character taxonomy code.", [nameof(TaxonomyCode)]);

        if (!string.IsNullOrEmpty(TaxonomyCode) && !string.IsNullOrEmpty(Group))
            yield return new ValidationResult("Give a taxonomy code or a group, not both.", [nameof(TaxonomyCode), nameof(Group)]);

        if (Group is { Length: > 0 } group && !TaxonomyGroups.All.Any(x => string.Equals(x, group, StringComparison.OrdinalIgnoreCase)))
            yield return new ValidationResult($"Group must be one of: {string.Join("; ", TaxonomyGroups.All)}.", [nameof(Group)]);

        if (State is { Length: > 0 } state && (state.Length != 2 || !state.All(char.IsAsciiLetter)))
            yield return new ValidationResult("State must be a 2-letter state code.", [nameof(State)]);

        foreach (var result in MarketAreaRules.Validate(State, CbsaCode, CountyFips))
            yield return result;
    }
}
