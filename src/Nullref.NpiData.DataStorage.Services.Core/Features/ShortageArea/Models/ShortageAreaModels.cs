using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Nullref.Common.ModelBases.Attributes;

namespace Nullref.NpiData.DataStorage.Services.Core.Features.ShortageArea.Models;

/// <summary>
/// One county and one map layer: how many designations the county has in it and the score the map colours by. Counties with no designation in a
/// layer have no row. Facility designations are not counted: they describe one clinic, not an area. Designations often cover only part of a county.
/// </summary>
[ReadOnly(true)]
public class ShortageCountySummaryModel : AbstractValidatableModel, IModel
{
    /// <summary>State and county FIPS, five digits.</summary>
    [Required]
    [MaxLength(DbEntity.ShortageArea.MaxLengthValues.CountyFips)]
    public string CountyFips { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(ShortageMapLayerConstants))]
    public ShortageMapLayerConstants Layer { get; internal set; }

    [Required]
    public int DesignationCount { get; internal set; }

    /// <summary>
    /// For the three HPSA layers, the highest HPSA score of the county's designations (higher means a greater shortage, 0 to 25 or so; null when none states one).
    /// For <see cref="ShortageMapLayerConstants.MedicallyUnderserved"/>, the lowest Index of Medical Underservice score (lower means more underserved; null when none states one).
    /// </summary>
    public decimal? Score { get; internal set; }
}

/// <summary>One designation in a county, as the county panel lists it.</summary>
[ReadOnly(true)]
public class ShortageCountyDesignationModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(ShortageMapLayerConstants))]
    public ShortageMapLayerConstants Layer { get; internal set; }

    /// <summary>The HPSA ID or the MUA/P ID, as HRSA numbers it.</summary>
    [Required]
    [MaxLength(DbEntity.UnderservedArea.MaxLengthValues.MuaId)]
    public string DesignationId { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.ShortageArea.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    /// <summary>Geographic, Population, Facility (never listed here), Mua, Mup and so on, as the constant is named.</summary>
    [Required]
    [MaxLength(40)]
    public string DesignationType { get; internal set; } = string.Empty;

    /// <summary>Designated or ProposedForWithdrawal for HPSAs; the status text HRSA gives for an MUA/P.</summary>
    [Required]
    [MaxLength(40)]
    public string Status { get; internal set; } = string.Empty;

    public decimal? Score { get; internal set; }

    public bool? IsRural { get; internal set; }
}

/// <summary>A specialty (primary taxonomy) with how many active providers practise it in the county.</summary>
[ReadOnly(true)]
public class ShortageCountySpecialtyModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.Code)]
    public string TaxonomyCode { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Taxonomy.MaxLengthValues.DisplayName)]
    public string DisplayName { get; internal set; } = string.Empty;

    [Required]
    public int ProviderCount { get; internal set; }
}

/// <summary>What the county panel shows: the designations, how many providers the registry has there and their most common specialties.</summary>
[ReadOnly(true)]
public class ShortageCountyDetailModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.ShortageArea.MaxLengthValues.CountyFips)]
    public string CountyFips { get; internal set; } = string.Empty;

    /// <summary>The county name from the ZIP to county file; null when no ZIP maps to the county.</summary>
    [MaxLength(DbEntity.ZipCounty.MaxLengthValues.CountyName)]
    public string? CountyName { get; internal set; }

    [Required]
    public List<ShortageCountyDesignationModel> Designations { get; internal set; } = [];

    /// <summary>Active providers whose practice ZIP code maps to this county. Approximate: a ZIP can cross a county line.</summary>
    [Required]
    public int ActiveProviderCount { get; internal set; }

    /// <summary>Up to ten primary specialties, most common first.</summary>
    [Required]
    public List<ShortageCountySpecialtyModel> TopSpecialties { get; internal set; } = [];
}
