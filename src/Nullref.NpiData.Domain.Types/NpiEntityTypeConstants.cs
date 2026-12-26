namespace Nullref.NpiData.Domain.Types;

/// <summary>
/// Whether an NPI belongs to a person or an organization (NPPES <c>Entity Type Code</c>). Stored as its
/// underlying <c>int</c> in <c>provider.entity_type</c>; values are contractual, append only.
/// </summary>
public enum NpiEntityTypeConstants
{
    /// <summary>Not stated. Deactivated NPI-only rows have no entity type.</summary>
    [Display(Name = "Unknown")]
    [Description("Not stated. Deactivated NPI-only rows have no entity type.")]
    Unknown = 0,

    /// <summary>A person (NPPES code 1).</summary>
    [Display(Name = "Individual")]
    [Description("A person (NPPES code 1).")]
    Individual = 1,

    /// <summary>An organization (NPPES code 2).</summary>
    [Display(Name = "Organization")]
    [Description("An organization (NPPES code 2).")]
    Organization = 2,
}
