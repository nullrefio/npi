namespace Nullref.NpiData.Domain.Types;

/// <summary>The kind of place an <c>area_demographics</c> row describes.</summary>
public enum AreaGeographyConstants
{
    /// <summary>A ZIP Code Tabulation Area (five digits).</summary>
    [Display(Name = "ZCTA")]
    [Description("A ZIP Code Tabulation Area.")]
    Zcta = 1,

    /// <summary>A county or county equivalent (five digit state + county FIPS).</summary>
    [Display(Name = "County")]
    [Description("A county or county equivalent.")]
    County = 2,

    /// <summary>A core based statistical area (five digit code).</summary>
    [Display(Name = "CBSA")]
    [Description("A core based statistical area.")]
    Cbsa = 3,
}
