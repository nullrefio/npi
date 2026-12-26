using System.ComponentModel.DataAnnotations;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.Market.Models;

/// <summary>
/// The area of a market brief: the whole country (nothing given), one state, one metro (a CBSA code) or one county (a FIPS code). At most one of the three.
/// </summary>
public class MarketAreaQueryModel : IValidatableObject, IModel
{
    /// <summary>A two-letter state code.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeState)]
    public string? State { get; set; }

    /// <summary>A five digit core based statistical area (metro or micro) code.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.CountyCbsa.MaxLengthValues.CbsaCode)]
    public string? Cbsa { get; set; }

    /// <summary>A five digit county FIPS code.</summary>
    [AutoTrim]
    [MaxLength(DbEntity.MarketSupply.MaxLengthValues.CountyFips)]
    public string? County { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => MarketAreaRules.Validate(State, Cbsa, County);
}

/// <summary>The paged billing organizations of a specialty in an area. The area rules are those of <see cref="MarketAreaQueryModel"/>.</summary>
public class MarketEmployersQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public const int DefaultPageSize = 25;
    public const int MaxPageSize = 50;

    public MarketEmployersQueryModel()
    {
        PageSize = DefaultPageSize;
    }

    [AutoTrim]
    [MaxLength(DbEntity.Provider.MaxLengthValues.PracticeState)]
    public string? State { get; set; }

    [AutoTrim]
    [MaxLength(DbEntity.CountyCbsa.MaxLengthValues.CbsaCode)]
    public string? Cbsa { get; set; }

    [AutoTrim]
    [MaxLength(DbEntity.MarketSupply.MaxLengthValues.CountyFips)]
    public string? County { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (PageNumber < 1)
            yield return new ValidationResult("The page number must be 1 or more.", [nameof(PageNumber)]);

        if (PageSize < 1 || PageSize > MaxPageSize)
            yield return new ValidationResult($"The page size must be between 1 and {MaxPageSize}.", [nameof(PageSize)]);

        foreach (var result in MarketAreaRules.Validate(State, Cbsa, County))
            yield return result;
    }
}

/// <summary>The one-area rule shared by the market queries (and the organization leaderboard).</summary>
public static class MarketAreaRules
{
    public static IEnumerable<ValidationResult> Validate(string? state, string? cbsa, string? county)
    {
        if (state is { Length: > 0 } && (state.Length != 2 || !state.All(char.IsAsciiLetter)))
            yield return new ValidationResult("State must be a 2-letter state code.", [nameof(MarketAreaQueryModel.State)]);

        if (cbsa is { Length: > 0 } && (cbsa.Length != 5 || !cbsa.All(char.IsAsciiDigit)))
            yield return new ValidationResult("Cbsa must be a 5-digit metro area code.", [nameof(MarketAreaQueryModel.Cbsa)]);

        if (county is { Length: > 0 } && (county.Length != 5 || !county.All(char.IsAsciiDigit)))
            yield return new ValidationResult("County must be a 5-digit county FIPS code.", [nameof(MarketAreaQueryModel.County)]);

        var given = new[] { state, cbsa, county }.Count(x => !string.IsNullOrEmpty(x));
        if (given > 1)
            yield return new ValidationResult("Give at most one of state, cbsa and county.", [nameof(MarketAreaQueryModel.State), nameof(MarketAreaQueryModel.Cbsa), nameof(MarketAreaQueryModel.County)]);
    }
}

/// <summary>
/// One county metric for the opportunity map: the metric and exactly one of a specialty (a landing slug) or a field (a taxonomy group name).
/// </summary>
public class MarketMetricQueryModel : IValidatableObject, IModel
{
    [Required]
    [EnumDataType(typeof(MarketMetricConstants))]
    public MarketMetricConstants Metric { get; set; }

    /// <summary>A landing specialty slug, for example family-medicine.</summary>
    [AutoTrim]
    [MaxLength(80)]
    public string? Slug { get; set; }

    /// <summary>A taxonomy group name from the supply groups list, for example Primary care.</summary>
    [AutoTrim]
    [MaxLength(80)]
    public string? Group { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Metric == MarketMetricConstants.Unknown)
            yield return new ValidationResult("Give a metric.", [nameof(Metric)]);

        if (string.IsNullOrEmpty(Slug) == string.IsNullOrEmpty(Group))
            yield return new ValidationResult("Give exactly one of slug and group.", [nameof(Slug), nameof(Group)]);
    }
}
